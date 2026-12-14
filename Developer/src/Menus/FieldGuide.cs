using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using Obj = StardewValley.Object;

namespace FishCatchCount
{
    internal static class FieldGuide
    {
        internal sealed record Spot(GameLocation Location, Point Tile, string Name, ForageEntry Resource = null, Bookmark Place = null)
        {
            public int Distance => Location == Game1.currentLocation
                ? Math.Abs(Tile.X - Game1.player.TilePoint.X) + Math.Abs(Tile.Y - Game1.player.TilePoint.Y) : int.MaxValue;
        }
        internal static Spot Goal;
        private static bool morning, late, bag;
        private static int checkAt;
        private static HashSet<Obj> ready = new();
        private static readonly Dictionary<Point,int> existing = new();
        private static readonly HashSet<Point> proposed = new();
        private static (GameLocation Map, Obj Item, int Radius) cache;
        private static Point? lastTile;
        private static ModConfig C => ModEntry.Config;
        private static string T(string key) => ModEntry.Instance.Helper.Translation.Get("field." + key);
        internal static bool Allowed(RestrictedFeature feature) => !RestrictionPolicy.Blocks(feature);

        internal static IEnumerable<GameLocation> Maps()
        {
            yield return Game1.getFarm();
            foreach (var name in new[] { "Greenhouse", "IslandWest" })
            {
                if (name == "Greenhouse" ? !C.InspectGreenhouse : !C.InspectIsland) continue;
                var location = Game1.getLocationFromName(name);
                if (location != null && MapTravel.AccessIssue(location) == null)
                    yield return location;
            }
        }

        private static bool Machine(Obj obj) => obj.bigCraftable.Value && obj.readyForHarvest.Value && obj.heldObject.Value != null;
        internal static List<Spot> Inspect()
        {
            List<Spot> results = new();
            if (!Allowed(RestrictedFeature.FarmInspection)) return results;
            foreach (var map in Maps())
            {
                bool rain = map.IsOutdoors && map.IsRainingHere();
                foreach (var (tile, feature) in map.terrainFeatures.Pairs)
                {
                    string reason = null;
                    if (feature is HoeDirt soil && soil.crop is Crop crop && !crop.dead.Value && !crop.forageCrop.Value)
                    {
                        if (soil.readyForHarvest()) reason = "ripe";
                        else if (!rain && !soil.isWatered() && !(soil.hasPaddyCrop() && soil.paddyWaterCheck(false)))
                            reason = crop.GetData() == null ? "unknown" : crop.GetData().NeedsWatering ? "dry" : null;
                    }
                    else if (feature is FruitTree tree && tree.growthStage.Value < 4 && !tree.stump.Value && FruitTree.IsGrowthBlocked(tile, map))
                        reason = "blocked";
                    if (reason != null) results.Add(new(map, tile.ToPoint(), T(reason)));
                }
                foreach (var (tile, obj) in map.objects.Pairs)
                    if (Machine(obj)) results.Add(new(map, tile.ToPoint(), T("ready") + " · " + obj.DisplayName));
            }
            return results.OrderBy(s => s.Distance).ThenBy(s => s.Name).ToList();
        }

        internal static void Reset()
        {
            Goal = null;
            Invalidate();
            morning = late = bag = false;
            ready.Clear();
            checkAt = 0;
        }
        internal static void StartDay()
        {
            Reset();
            morning = true;
            NativeWorldMap.Invalidate();
        }
        internal static void Invalidate()
        {
            cache = default;
            lastTile = null;
            existing.Clear();
            proposed.Clear();
            if (!GoalAllowed()) Goal = null;
        }

        private static bool GoalAllowed() => Goal != null &&
            (Goal.Resource != null ? Allowed(RestrictedFeature.ForageTracking) && Goal.Resource.IsPresent()
             : Goal.Place != null ? Allowed(RestrictedFeature.Waypoints) && Preferences.Places.Contains(Goal.Place)
             : Allowed(RestrictedFeature.FarmInspection));

        private static void Notify(string message) => Game1.addHUDMessage(new HUDMessage(message));
        internal static void Update()
        {
            if (!Context.IsPlayerFree || Game1.ticks < checkAt || Game1.fadeToBlack) return;
            checkAt = Game1.ticks + 120;
            if (!GoalAllowed()) Goal = null;
            bool wake = morning;
            morning = false;
            if (!Allowed(RestrictedFeature.Reminders)) return;
            if (wake && C.MorningReport && Allowed(RestrictedFeature.FarmInspection))
            {
                var list = Inspect();
                if (list.Count > 0) Notify(T("morning") + "  " + list.Count);
            }
            if (C.AlertLate && !late && Game1.timeOfDay >= C.LateTime)
            {
                late = true;
                Notify(T("late"));
            }
            int slots = Game1.player.freeSpotsInInventory();
            if (C.AlertBackpack && slots <= C.FreeSlots && !bag) Notify(T("slots") + "  " + slots);
            bag = slots <= C.FreeSlots;
            if (C.AlertMachines && Allowed(RestrictedFeature.FarmInspection))
            {
                var next = Maps().SelectMany(m => m.objects.Values).Where(Machine).ToHashSet();
                int count = next.Count(obj => !ready.Contains(obj));
                if (count > 0 && !wake) Notify(T("ready") + "  +" + count);
                ready = next;
            }
        }

        private static IEnumerable<Point> Area(Obj obj, Point center)
        {
            if (obj.IsSprinkler())
            {
                foreach (Vector2 tile in obj.GetSprinklerTiles())
                    if (tile != obj.TileLocation) yield return center + (tile - obj.TileLocation).ToPoint();
                yield break;
            }
            int radius = obj.GetRadiusForScarecrow();
            for (int dx = 1-radius; dx < radius; dx++)
                for (int dy = 1-radius; dy < radius; dy++)
                    if ((dx != 0 || dy != 0) && dx*dx + dy*dy < radius*radius)
                        yield return center + new Point(dx, dy);
        }

        internal static void Draw(SpriteBatch b)
        {
            if (!Context.IsWorldReady || Game1.activeClickableMenu != null || Game1.eventUp || Game1.fadeToBlack || Game1.currentMinigame != null) return;
            if (C.GuideArrow && GoalAllowed()) DrawGuide(b);
            if (!Allowed(RestrictedFeature.Coverage) || Game1.player.ActiveObject is not Obj held) return;
            bool sprinkler = held.IsSprinkler();
            if (!(sprinkler ? C.PreviewSprinklers : held.IsScarecrow() && C.PreviewScarecrows)) return;
            GameLocation map = Game1.currentLocation;
            Point center = ModEntry.Instance.Helper.Input.GetCursorPosition().Tile.ToPoint();
            int radius = sprinkler ? held.GetModifiedRadiusForSprinkler() : held.GetRadiusForScarecrow();
            if (cache != (map, held, radius))
            {
                cache = (map, held, radius);
                existing.Clear();
                lastTile = null;
                foreach (var (pos, obj) in map.objects.Pairs)
                    if (sprinkler ? obj.IsSprinkler() : obj.IsScarecrow())
                        foreach (var point in Area(obj, pos.ToPoint()))
                            existing[point] = existing.GetValueOrDefault(point) + 1;
            }
            if (lastTile != center)
            {
                lastTile = center;
                proposed.Clear();
                proposed.UnionWith(Area(held, center));
            }
            for (int x = Math.Max(0, Game1.viewport.X / 64); x <= (Game1.viewport.X+Game1.viewport.Width) / 64; x++)
            for (int y = Math.Max(0, Game1.viewport.Y / 64); y <= (Game1.viewport.Y+Game1.viewport.Height) / 64; y++)
            {
                Point p = new(x,y);
                if (!map.isTileOnMap(p.ToVector2())) continue;
                bool add = proposed.Contains(p);
                int count = existing.GetValueOrDefault(p) + (add ? 1 : 0);
                Color color;
                if (count > 1 && C.CoverageOverlap) color = Color.Gold;
                else if (add) color = Color.LimeGreen;
                else if (count > 0) color = Color.CornflowerBlue;
                else if (C.CoverageGaps && map.terrainFeatures.TryGetValue(p.ToVector2(), out var f)
                    && f is HoeDirt d && d.crop != null && !d.crop.dead.Value
                    && (!sprinkler || d.crop.GetData()?.NeedsWatering == true && !(d.hasPaddyCrop() && d.paddyWaterCheck(false))))
                    color = Color.OrangeRed;
                else continue;
                b.Draw(Game1.fadeToBlackRect, new Rectangle(x*64 - Game1.viewport.X+2, y*64 - Game1.viewport.Y+2, 60,60), color * .36f);
            }
            Caption(b, T("legend"), 96);
        }

        private static void DrawGuide(SpriteBatch b)
        {
            var goal = Goal;
            string text = $"{goal.Name} · {ForageReport.DisplayName(goal.Location)} ({goal.Tile.X},{goal.Tile.Y})";
            if (goal.Location == Game1.currentLocation)
            {
                text += $"   {goal.Distance} {T("steps")}";
                Vector2 v = goal.Tile.ToVector2()*64 + new Vector2(32) - Game1.player.GetBoundingBox().Center.ToVector2();
                float angle = MathF.Atan2(v.Y,v.X);
                var center = new Vector2(Game1.viewport.Width/2f-Game1.smallFont.MeasureString(text).X / 2 - 29, 30);
                var dir = new Vector2(MathF.Cos(angle),MathF.Sin(angle));
                for (int i=-1;i<=1;i++)
                    b.Draw(Game1.fadeToBlackRect, center + dir*12, null, Color.Gold, angle + i*.65f,
                        new Vector2(1,.5f), new Vector2(i==0?26:13,4), SpriteEffects.None, 1);
            }
            Caption(b, text, 12);
        }

        internal static void Caption(SpriteBatch b, string text, int top)
        {
            var size = Game1.smallFont.MeasureString(text);
            float scale = Math.Min(1, (Game1.viewport.Width - 54) / Math.Max(size.X, 1));
            var rect = new Rectangle((Game1.viewport.Width - (int)(size.X*scale))/2-9, top, (int)(size.X*scale)+18, (int)(size.Y*scale)+8);
            b.Draw(Game1.fadeToBlackRect, rect, new Color(44, 26, 18)*.86f);
            b.DrawString(Game1.smallFont, text, new Vector2(rect.X+9,top+4), Color.Wheat, 0, Vector2.Zero, scale, SpriteEffects.None, 1);
        }
    }
}
