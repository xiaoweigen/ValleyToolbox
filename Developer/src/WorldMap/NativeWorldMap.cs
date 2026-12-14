using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.WorldMaps;

namespace FishCatchCount
{
    internal static class NativeWorldMap
    {
        private enum View { Native, Valley, Desert, Island }
        private sealed class State
        {
            internal View View;
            internal Texture2D Desert;
            internal int DesertColumns, DesertRows;
            internal List<ForageEntry> Entries;
            internal Canvas Projection;
            internal List<Marker> Drawn;
            internal int Revision = -1;
            internal bool Debris;
            internal Marker Popup;
            internal int Start;
            internal Rectangle Panel;
            internal string Notice;
            internal int NoticeUntil;
            internal float Zoom=1f;
            internal Vector2 Pan;
            internal Point? DragFrom;
        }

        private sealed record Canvas(Rectangle Bounds, Rectangle Pixels, float Scale, MapRegion Region, GameLocation Detailed,
            int Columns, int Rows, bool DrawCustom, Rectangle Clip=default)
        {
            internal Rectangle Visible => Clip.IsEmpty ? Bounds : Clip;
            internal Vector2 Project(Vector2 pixel)
                => Bounds.Location.ToVector2() + (pixel - Pixels.Location.ToVector2()) * Scale;
            internal Vector2 Unproject(Point screen)
                => Pixels.Location.ToVector2() + (screen.ToVector2() - Bounds.Location.ToVector2()) / Scale;
        }

        private sealed record Marker(Rectangle Bounds, ForageEntry Entry)
        {
            public List<ForageEntry> Items { get; } = new() { Entry };
        }
        private static int revision;
        internal static void Invalidate() => revision++;
        private static string T(string key) => ModEntry.Instance.Helper.Translation.Get(key);
        private static readonly ConditionalWeakTable<MapPage, State> pages = new();
        private static readonly PerScreen<State> desertOwner = new();
        private static readonly AccessTools.FieldRef<MapPage, Rectangle> NativeBounds =
            AccessTools.FieldRefAccess<MapPage, Rectangle>("mapBounds");
        private static readonly AccessTools.FieldRef<MapPage, MapRegion> NativeRegion =
            AccessTools.FieldRefAccess<MapPage, MapRegion>("mapRegion");
        private static readonly AccessTools.FieldRef<MapAreaPosition, bool> FixedMapPosition =
            AccessTools.FieldRefAccess<MapAreaPosition, bool>("IsFixedMapPosition");

        private static bool MayTravel => ModEntry.Config.WorldMapTravel && !RestrictionPolicy.Blocks(RestrictedFeature.MapTravel)
            && !RestrictionPolicy.Blocks(RestrictedFeature.NativeMapWarp);
        private static bool MaySwitch => ModEntry.Config.WorldMapRegions && !RestrictionPolicy.Blocks(RestrictedFeature.WorldMapRegions);
        private static bool ShowMarkers => ModEntry.Config.WorldMapMarkers && !RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking);

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(MapPage), nameof(MapPage.draw), new[] { typeof(SpriteBatch) }),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeDraw)),
                postfix: new HarmonyMethod(typeof(NativeWorldMap), nameof(AfterDraw)));
            harmony.Patch(AccessTools.Method(typeof(MapPage), nameof(MapPage.drawScroll)),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeScroll)));
            harmony.Patch(AccessTools.Method(typeof(GameMenu), nameof(GameMenu.receiveLeftClick), new[] { typeof(int), typeof(int), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeLeftClick)));
            harmony.Patch(AccessTools.Method(typeof(GameMenu), nameof(GameMenu.receiveRightClick), new[] { typeof(int), typeof(int), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeRightClick)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(GameMenu), nameof(GameMenu.receiveScrollWheelAction)),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeZoom)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(GameMenu), nameof(GameMenu.leftClickHeld)),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeDrag)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(GameMenu), nameof(GameMenu.releaseLeftClick)),
                prefix: new HarmonyMethod(typeof(NativeWorldMap), nameof(BeforeDragEnd)));
        }

        private static bool InMap(MapPage page)
            => Context.IsWorldReady && Game1.activeClickableMenu is GameMenu menu && menu.GetCurrentPage() == page;

        private static void BeforeScroll(MapPage __instance, MapAreaPositionWithContext? ___mapPosition, ref string ___scrollText)
        {
            if (InMap(__instance) && (MayTravel || MaySwitch || ShowMarkers) && ___mapPosition?.Location is Farm)
                ___scrollText = ModEntry.Instance.Helper.Translation.Get("world-map.farm");
        }

        private static State GetState(MapPage page) => pages.GetValue(page, _ => new State());

        internal static void ReleasePreview()
        {
            if (desertOwner.Value is not State state)
                return;
            state.Desert?.Dispose();
            state.Desert = null;
            desertOwner.Value = null;
        }

        private static bool CanZoom => Context.IsWorldReady;

        private static Canvas GetCanvas(MapPage page, State state)
        {
            Canvas canvas=BaseCanvas(page,state);
            if(canvas==null || !CanZoom || state.Zoom<=1.001f)return canvas;

            int w=Math.Max(canvas.Bounds.Width,(int)MathF.Round(canvas.Bounds.Width*state.Zoom));
            int h=Math.Max(canvas.Bounds.Height,(int)MathF.Round(canvas.Bounds.Height*state.Zoom));
            int x=canvas.Bounds.Left+(int)MathF.Round(Math.Clamp(state.Pan.X,canvas.Bounds.Width-w,0));
            int y=canvas.Bounds.Top+(int)MathF.Round(Math.Clamp(state.Pan.Y,canvas.Bounds.Height-h,0));
            return canvas with { Bounds=new Rectangle(x,y,w,h), Scale=canvas.Scale*state.Zoom, DrawCustom=true, Clip=canvas.Bounds };
        }

        // Wheel zoom preserves the exact place under the pointer.
        internal static bool ZoomAt(MapPage page, Point at, int direction)
        {
            if(!CanZoom || direction==0)return false;
            var state=GetState(page);
            var old=GetCanvas(page,state);
            var baseline=BaseCanvas(page,state);
            if(state.Popup!=null || old==null || baseline==null || !old.Visible.Contains(at)
                || MaySwitch && Buttons(page).Any(button=>button.Bounds.Contains(at)))return false;
            var focus=old.Unproject(at);
            state.Zoom=Math.Clamp(state.Zoom*(direction>0?1.22f:1/1.22f),1f,2.75f);
            if(state.Zoom<=1.001f){state.Zoom=1f;state.Pan=Vector2.Zero;}
            else {
                float scale=baseline.Scale*state.Zoom;
                state.Pan=at.ToVector2()-baseline.Bounds.Location.ToVector2()-(focus-baseline.Pixels.Location.ToVector2())*scale;
                ClampPan(state,baseline);
            }
            state.DragFrom=null;
            state.Drawn=null;
            return true;
        }

        private static void ClampPan(State state,Canvas baseline)
        {
            state.Pan=Vector2.Clamp(state.Pan,baseline.Bounds.Size.ToVector2()*(1-state.Zoom),Vector2.Zero);
        }

        private static bool BeforeZoom(GameMenu __instance,int direction)
            => __instance.GetCurrentPage() is not MapPage page || !InMap(page)
                || !ZoomAt(page,new Point(Game1.getMouseX(true),Game1.getMouseY(true)),direction);

        private static bool BeforeDrag(GameMenu __instance,int x,int y)
        {
            if(__instance.GetCurrentPage() is not MapPage page || !InMap(page) || !CanZoom)return true;
            var state=GetState(page);
            if(state.DragFrom is not Point anchor || state.Zoom<=1.001f || BaseCanvas(page,state) is not Canvas baseline)return true;
            var next=new Point(x,y);
            state.Pan+=(next-anchor).ToVector2();
            ClampPan(state,baseline);
            state.DragFrom=next;
            state.Drawn=null;
            return false;
        }

        private static bool BeforeDragEnd(GameMenu __instance)
        {
            if(__instance.GetCurrentPage() is not MapPage page || !InMap(page))return true;
            var state=GetState(page);
            if(state.DragFrom==null)return true;
            state.DragFrom=null;
            return false;
        }

        private static Canvas BaseCanvas(MapPage page, State state)
        {
            MapRegion region = NativeRegion(page);
            View view = MaySwitch ? state.View : View.Native;
            if (view == View.Desert && state.Desert is { IsDisposed: false } desert)
            {
                var pixels = new Rectangle(0, 0, desert.Width, desert.Height);
                return Fit(page, pixels, null, Game1.getLocationFromName("Desert"), state.DesertColumns, state.DesertRows);
            }
            if (view is View.Island or View.Valley)
            {
                GameLocation anchor = Game1.getLocationFromName(view == View.Island ? "IslandSouth" : "Farm");
                MapRegion selected = anchor == null ? null
                    : WorldMapManager.GetPositionDataWithoutFallback(anchor, Point.Zero)?.Region;
                if (selected != null && selected.Id != region?.Id)
                {
                    Rectangle area = TextureBounds(selected);
                    if (area.Width > 0 && area.Height > 0)
                        return Fit(page, area, selected, null, 0, 0);
                }
            }
            if (region == null)
                return null;
            Rectangle pixelsNative = TextureBounds(region);
            Rectangle bounds = pixelsNative;
            bounds.Offset(NativeBounds(page).Location);
            return new Canvas(bounds, pixelsNative, 1f, region, null, 0, 0, false);
        }

        private static Canvas Fit(MapPage page, Rectangle pixels, MapRegion region, GameLocation detailed, int columns, int rows)
        {
            // Keep the region selector stationary. GameMenu includes a wider map than the inventory.
            Rectangle frame = NativeFrame(page);
            int top = Math.Max(78, frame.Top);
            int bottom = Math.Min(Game1.uiViewport.Height - 28, frame.Bottom);
            var viewport = new Rectangle(frame.X, top, frame.Width, Math.Max(120, bottom - top));
            float scale = Math.Min(viewport.Width / (float)pixels.Width, viewport.Height / (float)pixels.Height);
            int w = (int)(pixels.Width * scale), h = (int)(pixels.Height * scale);
            return new Canvas(new Rectangle(viewport.Center.X - w / 2, viewport.Center.Y - h / 2, w, h),
                pixels, scale, region, detailed, columns, rows, true);
        }

        private static IEnumerable<MapAreaTexture> Textures(MapRegion region)
        {
            if (region.GetBaseTexture() is MapAreaTexture baseTexture)
                yield return baseTexture;
            foreach (MapArea area in region.GetAreas())
                foreach (MapAreaTexture texture in area.GetTextures())
                    if (texture != null)
                        yield return texture;
        }

        private static Rectangle TextureBounds(MapRegion region)
        {
            Rectangle bounds = Rectangle.Empty;
            foreach (var item in Textures(region))
            {
                Rectangle area = item.GetOffsetMapPixelArea(0, 0);
                bounds = bounds.IsEmpty ? area : Rectangle.Union(bounds, area);
            }
            return bounds;
        }

        private static bool BeforeDraw(MapPage __instance, SpriteBatch b)
        {
            if (!InMap(__instance) || !CanZoom)
                return true;
            State state = GetState(__instance);
            Canvas canvas = GetCanvas(__instance, state);
            if (canvas?.DrawCustom != true)
                return true;

            var frame = canvas.Visible;
            frame.Inflate(9, 9);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                frame.X, frame.Y, frame.Width, frame.Height, Color.White, .65f);
            if (canvas.Detailed != null)
                Blit(b,state.Desert,canvas.Bounds,state.Desert.Bounds,canvas.Visible);
            else
            {
                foreach (MapAreaTexture image in Textures(canvas.Region))
                {
                    Rectangle area = image.GetOffsetMapPixelArea(0, 0);
                    Point to = canvas.Project(area.Location.ToVector2()).ToPoint();
                    Blit(b,image.Texture,new Rectangle(to.X,to.Y,(int)MathF.Ceiling(area.Width*canvas.Scale),
                        (int)MathF.Ceiling(area.Height*canvas.Scale)),image.SourceRect,canvas.Visible);
                }
            }
            return false;
        }

        private static void Blit(SpriteBatch b,Texture2D texture,Rectangle dest,Rectangle src,Rectangle clip)
        {
            if(dest.Width<=0 || dest.Height<=0)return;
            Rectangle shown=Rectangle.Intersect(dest,clip);
            if(shown.IsEmpty || shown.Width<=0 || shown.Height<=0)return;
            if(shown==dest){b.Draw(texture,dest,src,Color.White);return;}
            int x0=src.Left+(shown.Left-dest.Left)*src.Width/dest.Width;
            int y0=src.Top+(shown.Top-dest.Top)*src.Height/dest.Height;
            int x1=src.Left+(int)Math.Ceiling((shown.Right-dest.Left)*src.Width/(double)dest.Width);
            int y1=src.Top+(int)Math.Ceiling((shown.Bottom-dest.Top)*src.Height/(double)dest.Height);
            b.Draw(texture,shown,new Rectangle(x0,y0,x1-x0,y1-y0),Color.White);
        }

        private static void DrawZoomPlayers(SpriteBatch b,Canvas canvas)
        {
            if(canvas.Clip.IsEmpty)return;
            foreach(var farmer in Game1.getOnlineFarmers()){
                var map=farmer.currentLocation;
                if(map==null)continue;
                var tile=farmer.TilePoint;
                Vector2 pixel;
                if(canvas.Detailed!=null){
                    if(!ReferenceEquals(canvas.Detailed,map))continue;
                    pixel=new Vector2((tile.X+.5f)*canvas.Pixels.Width/canvas.Columns,(tile.Y+.5f)*canvas.Pixels.Height/canvas.Rows);
                }else{
                    var data=WorldMapManager.GetPositionDataWithoutFallback(map,tile);
                    if(data?.Region.Id!=canvas.Region?.Id || data==null)continue;
                    pixel=data.GetMapPixelPosition(map,tile);
                }
                var destination=canvas.Project(pixel);
                if(!canvas.Visible.Contains(destination.ToPoint()))continue;
                farmer.FarmerRenderer.drawMiniPortrat(b,destination-new Vector2(22,22),.00011f,2.75f,2,farmer,1f);
            }
        }

        private static void AfterDraw(MapPage __instance, SpriteBatch b)
        {
            if (!InMap(__instance) || !MayTravel && !MaySwitch && !ShowMarkers)
                return;
            State state = GetState(__instance);
            Canvas canvas = GetCanvas(__instance, state);
            if (canvas == null)
                return;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            string hover = null;
            DrawZoomPlayers(b,canvas);
            foreach (var marker in Markers(canvas, state))
            {
                b.Draw(marker.Entry.Texture, marker.Bounds, marker.Entry.SourceRect, Color.White);
                if (marker.Items.Count > 1)
                {
                    var badge = marker.Bounds.Location.ToVector2() + new Vector2(marker.Bounds.Width - 7, -8);
                    Utility.drawTinyDigits(marker.Items.Count, b, badge + Vector2.One, 2.5f, 1, Color.Black);
                    Utility.drawTinyDigits(marker.Items.Count, b, badge, 2.5f, 1, Color.Gold);
                }
                if (marker.Bounds.Contains(mouse))
                    hover ??= marker.Items.Count > 1 ? $"{marker.Items.Count} · {T("map.stack")}" : Describe(marker.Entry);

            }

            if (MaySwitch)
                foreach (var (view, rect, key) in Buttons(__instance))
                {
                    bool selected = state.View == view || state.View == View.Native
                        && (canvas.Region?.Id == "GingerIsland" ? view == View.Island : view == View.Valley);
                    IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                        rect.X, rect.Y, rect.Width, rect.Height, selected || rect.Contains(mouse) ? Color.White : new Color(235, 195, 140), .55f);
                    if (selected)
                        b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X + 14, rect.Bottom - 8, rect.Width - 28, 3), new Color(136,77,23));
                    string text = ModEntry.Instance.Helper.Translation.Get(key);
                    b.DrawString(Game1.smallFont, text, rect.Center.ToVector2() - Game1.smallFont.MeasureString(text) / 2,
                        Game1.textColor);
                }
            int above = MaySwitch ? Buttons(__instance).First().Bounds.Y : canvas.Visible.Top - 12;
            if (CanZoom && above > 58)
            {
                string hint = T("map.zoom-hint");
                if(ShowMarkers || MayTravel)hint=T(MayTravel ? (ShowMarkers ? "map.mhint" : "map.mtravel") : "map.mread")+"  ·  "+hint;
                var size = Game1.smallFont.MeasureString(hint);
                var bar = new Rectangle(canvas.Visible.Center.X-(int)size.X/2-16, above-52, (int)size.X+32, 38);
                IClickableMenu.drawTextureBox(b,Game1.menuTexture,new Rectangle(0,256,60,60),bar.X,bar.Y,bar.Width,bar.Height, Color.White,.55f);
                b.DrawString(Game1.smallFont,hint,bar.Center.ToVector2()-size/2,Game1.textColor);
            }
            if (ShowMarkers && state.Popup != null)
            {
                DrawPopup(b, state, mouse);
                hover = null;
            }
            else if (hover == null && MayTravel && canvas.Visible.Contains(mouse)
                && !(MaySwitch && Buttons(__instance).Any(button => button.Bounds.Contains(mouse)))
                && FindTarget(canvas, mouse) is (GameLocation loc, Point tile))
                hover = Describe(loc, tile.X, tile.Y);
            string notice = state.Notice != null && Game1.ticks < state.NoticeUntil ? state.Notice : hover;
            if (!string.IsNullOrEmpty(notice))
                IClickableMenu.drawHoverText(b, notice, Game1.smallFont);
        }

        private static string Describe(ForageEntry e) => e.ItemName + " · " + Describe(e.Location, e.TileX, e.TileY);
        private static string Describe(GameLocation map, int x, int y)
        {
            string issue = MapTravel.AccessIssue(map);
            string note = issue == "map.travel-locked" ? T("locked." + map.Name) : issue == null ? "" : T(issue);
            return $"{ForageReport.DisplayName(map)} ({x}, {y})  {note}";
        }

        private const int Rows = 6;
        private static void DrawPopup(SpriteBatch b, State state, Point mouse)
        {
            Rectangle r = state.Panel;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                r.X, r.Y, r.Width, r.Height, Color.White, .75f);
            for (int i = 0; i < Rows && i + state.Start < state.Popup.Items.Count; i++)
            {
                var e = state.Popup.Items[i + state.Start];
                Rectangle row = new(r.X + 10, r.Y + 10 + i * 36, r.Width - 20, 36);
                if (row.Contains(mouse)) b.Draw(Game1.fadeToBlackRect, row, Color.Goldenrod * .4f);
                b.Draw(e.Texture, new Rectangle(row.X + 2, row.Y + 3, 28, 28), e.SourceRect, Color.White);
                var title = $"{e.ItemName}  {ForageReport.DisplayName(e.Location)} ({e.TileX},{e.TileY})";
                float scale = Math.Min(1f, (row.Width - 38) / Math.Max(1, Game1.smallFont.MeasureString(title).X));
                b.DrawString(Game1.smallFont, title, new Vector2(row.X + 36, row.Y + 4), Game1.textColor, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
            }
            var label = $"<    {state.Start / Rows + 1} / {(state.Popup.Items.Count + Rows - 1) / Rows}    >     {T(MayTravel ? "map.pick" : "map.view")}";
            b.DrawString(Game1.smallFont, label, new Vector2(r.X + 16, r.Bottom - 38), Game1.textColor);
        }

        private static bool HandlePopup(GameMenu menu, State state, Point point, bool right)
        {
            if (!ShowMarkers || state.Popup == null) return false;
            var r = state.Panel;
            int y = point.Y - r.Y - 10;
            if (r.Contains(point) && y >= 0)
            {
                if (y >= Rows * 36)
                {
                    int pageCount = (state.Popup.Items.Count + Rows - 1) / Rows;
                    state.Start = ((state.Start / Rows + (point.X < r.X + 64 ? -1 : 1) + pageCount) % pageCount) * Rows;
                    return true;
                }
                int index = state.Start + y / 36;
                if (index < state.Popup.Items.Count)
                {
                    if (MayTravel && right) Travel(menu, state, state.Popup.Items[index], null);
                    return true;
                }
            }
            state.Popup = null;
            return true;
        }

        private static bool Pick(GameMenu menu, State state, Canvas canvas, Point point, bool right)
        {
            if (!ShowMarkers) return false;
            var marker = (state.Drawn ?? Markers(canvas, state)).Where(m => m.Bounds.Contains(point))
                .OrderBy(m => Vector2.DistanceSquared(m.Bounds.Center.ToVector2(), point.ToVector2())).FirstOrDefault();
            if (marker == null) return false;
            if (state.Projection != canvas || !marker.Items.Any(e => e.IsPresent()))
            {
                Gone(state);
                return true;
            }
            if (marker.Items.Count == 1)
            {
                if (right && MayTravel) Travel(menu, state, marker.Entry, null);
                return right && MayTravel;
            }
            state.Popup = marker;
            state.Start = 0;
            int w = Math.Min(430, Game1.uiViewport.Width - 24), h = Rows * 36 + 56;
            state.Panel = new Rectangle(Math.Clamp(point.X - w / 2, 8, Math.Max(8, Game1.uiViewport.Width - w - 8)),
                Math.Clamp(point.Y - 28, 8, Math.Max(8, Game1.uiViewport.Height - h - 8)), w, h);
            return true;
        }

        private static void Gone(State state)
        {
            state.Popup = null;
            state.Revision = -1;
            state.Notice = T("travel.gone");
            state.NoticeUntil = Game1.ticks + 160;
            Game1.playSound("cancel");
        }

        private static Rectangle NativeFrame(MapPage page)
        {
            var region = NativeRegion(page);
            var frame = region != null ? TextureBounds(region) : Rectangle.Empty;
            if (frame.IsEmpty)
                return new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height);
            frame.Offset(NativeBounds(page).Location);
            return frame;
        }

        private static IEnumerable<(View View, Rectangle Bounds, string Key)> Buttons(MapPage page)
        {
            Rectangle frame = NativeFrame(page);
            const int w = 116, gap = 8, h = 42;
            int x = Math.Clamp(frame.Center.X - (3 * w + 2 * gap) / 2, 8,
                Math.Max(8, Game1.uiViewport.Width - 3 * w - 2 * gap - 8));
            int y = Math.Max(8, frame.Top - h - 24);
            yield return (View.Valley, new Rectangle(x, y, w, h), "world-map.valley");
            yield return (View.Desert, new Rectangle(x + w + gap, y, w, h), "world-map.desert");
            yield return (View.Island, new Rectangle(x + 2 * (w + gap), y, w, h), "world-map.island");
        }

        private static List<Marker> Markers(Canvas canvas, State state)
        {
            var result = new List<Marker>();
            if (!ShowMarkers)
                return result;
            if (state.Revision != revision)
            {
                state.Entries = ForageReport.Scan(out _);
                state.Revision = revision;
                state.Drawn = null;
            }
            if (state.Drawn != null && state.Projection == canvas && state.Debris == ModEntry.Config.WorldMapDebris)
                return state.Drawn;
            state.Projection = canvas;
            state.Debris = ModEntry.Config.WorldMapDebris;
            int size = Math.Clamp(Game1.uiViewport.Width / 76, 20, 28);
            foreach (var entry in state.Entries)
            {
                if ((entry.IsDebris && !ModEntry.Config.WorldMapDebris) || !entry.IsPresent())
                    continue;
                Point tile = new(entry.TileX, entry.TileY);
                Vector2 pixel;
                if (canvas.Detailed != null)
                {
                    if (!ReferenceEquals(canvas.Detailed, entry.Location))
                        continue;
                    pixel = new Vector2((tile.X + .5f) * canvas.Pixels.Width / canvas.Columns,
                        (tile.Y + .5f) * canvas.Pixels.Height / canvas.Rows);
                }
                else
                {
                    MapAreaPosition data = WorldMapManager.GetPositionDataWithoutFallback(entry.Location, tile);
                    if (data?.Region.Id != canvas.Region?.Id)
                        continue;
                    pixel = data.GetMapPixelPosition(entry.Location, tile);
                }
                Point screen = canvas.Project(pixel).ToPoint();
                if (!canvas.Visible.Contains(screen))
                    continue;
                screen.X = Math.Clamp(screen.X, canvas.Visible.Left+size/2, canvas.Visible.Right-size/2);
                screen.Y = Math.Clamp(screen.Y, canvas.Visible.Top+size/2, canvas.Visible.Bottom-size/2);
                var overlap = result.FirstOrDefault(m => Math.Abs(m.Bounds.Center.X - screen.X) < size + 2 && Math.Abs(m.Bounds.Center.Y - screen.Y) < size + 2);
                if (overlap != null) overlap.Items.Add(entry);
                else result.Add(new Marker(new Rectangle(screen.X - size/2, screen.Y - size/2, size, size), entry));
            }
            return state.Drawn = result;
        }

        private static bool BeforeLeftClick(GameMenu __instance, int x, int y)
        {
            if (__instance.GetCurrentPage() is not MapPage page || !InMap(page))
                return true;
            State current = GetState(page);
            if (HandlePopup(__instance, current, new Point(x,y), false)) return false;
            if (ShowMarkers && (!MaySwitch || !Buttons(page).Any(button => button.Bounds.Contains(x,y)))
                && GetCanvas(page, current) is Canvas viewMap && viewMap.Visible.Contains(x,y)
                && Pick(__instance, current, viewMap, new Point(x,y), false)) return false;
            if(current.Zoom>1.001f && CanZoom && GetCanvas(page,current)?.Visible.Contains(x,y)==true
                && (!MaySwitch || !Buttons(page).Any(button=>button.Bounds.Contains(x,y)))){
                current.DragFrom=new Point(x,y);
                return false;
            }
            if (!MaySwitch) return true;
            foreach (var (view, bounds, _) in Buttons(page))
            {
                if (!bounds.Contains(x, y))
                    continue;
                State state = GetState(page);
                if (view == View.Desert && state.Desert == null)
                {
                    ReleasePreview();
                    state.Desert = LocationPreview.Build(Game1.getLocationFromName("Desert"), false, out state.DesertColumns, out state.DesertRows);
                    desertOwner.Value = state;
                }
                if (view != View.Desert)
                    ReleasePreview();
                state.View = view;
                state.Zoom=1f;
                state.Pan=Vector2.Zero;
                state.DragFrom=null;
                state.Drawn = null;
                state.Popup = null;
                Game1.playSound("smallSelect");
                return false;
            }
            return true;
        }

        private static bool BeforeRightClick(GameMenu __instance, int x, int y)
        {
            if (__instance.GetCurrentPage() is not MapPage page || !InMap(page) || !MayTravel && !ShowMarkers)
                return true;
            State state = GetState(page);
            Point point = new(x, y);
            if (HandlePopup(__instance, state, point, true)) return false;
            Canvas canvas = GetCanvas(page, state);
            if (canvas == null || !canvas.Visible.Contains(point) || MaySwitch && Buttons(page).Any(button => button.Bounds.Contains(point)))
                return true;
            if (Pick(__instance, state, canvas, point, true)) return false;
            if (!MayTravel || FindTarget(canvas, point) is not { } target) return true;
            return Travel(__instance, state, null, target);
        }

        private static bool Travel(GameMenu __instance, State state, ForageEntry marker, (GameLocation, Point)? ground)
        {
            if (!MayTravel) return false;
            if (marker != null && !marker.IsPresent()) { Gone(state); return false; }
            LocationRequest location;
            Point tile;
            int facing;
            string message;
            bool allowed;
            if (marker != null)
                allowed = ForageTravel.TryPlan(marker, out location, out tile, out facing, out message);
            else if (ground is (GameLocation target, Point worldTile))
                allowed = MapTravel.TryPlan(target, worldTile, false, out location, out tile, out facing, out message);
            else
                return true;

            if (allowed)
            {
                ReleasePreview();
                __instance.exitThisMenu(false);
                Game1.warpFarmer(location, tile.X, tile.Y, facing);
            }
            else
            {
                state.Notice = ModEntry.Instance.Helper.Translation.Get(message ?? "travel.unavailable");
                state.NoticeUntil = Game1.ticks + 200;
                Game1.playSound("cancel");
            }
            return false;
        }

        private static (GameLocation, Point)? FindTarget(Canvas canvas, Point screen)
        {
            Vector2 pixel = canvas.Unproject(screen);
            if (canvas.Detailed != null)
                return (canvas.Detailed, new Point((int)(pixel.X * canvas.Columns / canvas.Pixels.Width),
                    (int)(pixel.Y * canvas.Rows / canvas.Pixels.Height)));
            if (canvas.Region == null)
                return null;

            // The visible Mines icon is the Mountain tooltip; the matching interior
            // world position is only a one-pixel point, not the whole icon.
            Point mapPixel = pixel.ToPoint();
            if (canvas.Region.GetAreas().Where(area => area.Id == "Mountain")
                .SelectMany(area => area.GetTooltips())
                .Any(tooltip => tooltip.NamespacedId == "Mountain/Mines" && tooltip.GetPixelArea().Contains(mapPixel))
                && MapTravel.FindMineEntrance() is { } mineEntrance)
                return mineEntrance;

            var hits = canvas.Region.GetAreas().SelectMany(area => area.GetWorldPositions())
                .Where(position => position.GetPixelArea().Contains(pixel.ToPoint()))
                .OrderBy(position => (long)position.GetPixelArea().Width * position.GetPixelArea().Height);
            foreach (MapAreaPosition hit in hits)
            {
                var names = hit.Data.LocationNames ?? new List<string>();
                IEnumerable<string> candidates = string.IsNullOrEmpty(hit.Data.LocationName) ? names : names.Prepend(hit.Data.LocationName);
                foreach (string name in candidates)
                {
                    if (name is "Mines" or "Mine")
                        return MapTravel.FindMineEntrance();
                    GameLocation location = Game1.getLocationFromName(name);
                    if (location?.Map?.Layers.Count is not > 0)
                        continue;
                    Rectangle tiles = hit.Data.TileArea;
                    if (tiles.IsEmpty)
                    {
                        var back = location.Map.GetLayer("Back") ?? location.Map.Layers[0];
                        tiles = new Rectangle(0, 0, back.LayerWidth, back.LayerHeight);
                    }
                    Rectangle area = hit.GetPixelArea();
                    if (FixedMapPosition(hit))
                    {
                        return (location, location.Name == "Desert" ? new Point(35, 43) : tiles.Center);
                    }
                    var world = new Point(
                        tiles.X + Math.Clamp((int)MathF.Round((pixel.X - area.X) * tiles.Width / area.Width), 0, tiles.Width - 1),
                        tiles.Y + Math.Clamp((int)MathF.Round((pixel.Y - area.Y) * tiles.Height / area.Height), 0, tiles.Height - 1));
                    return (location, world);
                }
                if (candidates.Any()) return null;
            }
            return null;
        }
    }
}


