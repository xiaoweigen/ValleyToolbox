using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using Spot = FishCatchCount.FieldGuide.Spot;

namespace FishCatchCount
{
    internal sealed partial class PainPointMenu
    {
        private readonly List<Spot> _source = new();
        private List<Spot> _results = new();
        private int _first;
        private string _query = "", _filter = "", _notice;
        private bool _unlocked, _here, _sortName, _confirmReset;
        private TextBox _input;
        private Bookmark _editingPlace;
        private enum InputKind { Nav, Filter, Rename, Picker }
        private InputKind _kind;
        internal bool Editing => _input != null;
        private bool IsJournal => _page is Page.Inspection or Page.Places or Page.Routes;
        private Rectangle Search => new(_navViewport.X, _navViewport.Top-46, _navViewport.Width, 38);
        private Rectangle ResetPage => new(Math.Max(xPositionOnScreen+188,ContentLeft), HeaderRow.Top, 150, HeaderRow.Height);
        private bool ShowHeaderReset => CanReset && width >= 710;
        private bool CanReset => _page is not (Page.Restriction or Page.Help or Page.Preferences or Page.Hotkeys) && !IsJournal;
        private Rectangle Toolbar(int index)
        {
            int w = _settingsBody.Width / 4;
            return new Rectangle(_settingsBody.X+index*w, _settingsBody.Y, w-6, 38);
        }
        private Rectangle JournalRow(int i) => new(_settingsBody.X, _settingsBody.Y+48+i*46, _settingsBody.Width, 41);
        private int JournalCapacity => Math.Max(1, (_settingsBody.Height-48)/46);
        private void LoadPage()
        {
            _confirmReset = false;
            _notice = null;
            if (_page == Page.Forage)
            {
                if (_mapLocations.Count == 0) Rebuild();
                EnsureMapTexture();
            }
            if (IsJournal)
            {
                _filter = "";
                LoadJournal();
            }
        }

        private void BeginText(InputKind kind, string value, Bookmark place = null)
        {
            EndText();
            _kind = kind;
            _editingPlace = place;
            _input = new TextBox(null, null, Game1.smallFont, Game1.textColor)
                { Width=500, Height=40, limitWidth=false, textLimit=24, Text=value };
            _input.OnEnterPressed += ConfirmText;
            _input.Selected = true;
        }
        private void ConfirmText(TextBox box) => EndText(true);
        private void EndText(bool keep = false)
        {
            if (!Editing) return;
            UpdateText();
            string name = _input.Text.Trim();
            _input.Selected = false;
            _input.OnEnterPressed -= ConfirmText;
            _input = null;
            if (_kind == InputKind.Rename && keep && name.Length > 0)
            {
                int index = Preferences.Places.IndexOf(_editingPlace);
                if (index >= 0)
                {
                    Preferences.Places[index] = _editingPlace with { Name = name };
                    Preferences.SaveProfile();
                    LoadJournal();
                }
            }
        }
        private void UpdateText()
        {
            if (!Editing) return;
            if (_kind == InputKind.Nav && _query != _input.Text)
            {
                _query = _input.Text;
                _navFirst = 0;
                LayoutNav();
            }
            if (_kind == InputKind.Picker && _picking != null && _pickQuery != _input.Text)
            {
                _pickQuery = _input.Text;
                FilterPicker();
            }
            if (_kind == InputKind.Filter && _filter != _input.Text)
            {
                _filter = _input.Text;
                FilterJournal();
            }
        }
        private bool PinPage(int x,int y)
        {
            if (Search.Contains(x,y))
            {
                EndText();
                _query = "";
                RevealPage();
                return true;
            }
            int i = _navRects.FindIndex(rect => rect.Contains(x,y));
            if (i < 0) return false;
            var pinned = ModEntry.Config.PinnedPages;
            string key = ((Page)i).ToString();
            if (!pinned.Remove(key)) pinned.Add(key);
            SaveConfig();
            RevealPage();
            Game1.playSound("smallSelect");
            return true;
        }

        private void DrawExtras(SpriteBatch b)
        {
            Panel(b, Search, Fill);
            Label(b, Search, Editing && _kind == InputKind.Nav ? _query+"|" : _query.Length == 0 ? Text("prefs.search") : _query, Game1.textColor);
            if (ShowHeaderReset)
                DrawButton(b, ResetPage, Text(_confirmReset ? "prefs.confirm" : "prefs.reset"));
            if (_drop == null && Search.Contains(Game1.getMouseX(),Game1.getMouseY()))
                drawHoverText(b, Text("prefs.pin"), Game1.smallFont);
            if (_drop == null && IsSettingsPage && _picking == null)
            {
                int mouseY = Game1.getMouseY(), mouseX = Game1.getMouseX();
                if (_settingsBody.Contains(mouseX,mouseY))
                {
                    int row = (mouseY-_settingsBody.Top)/SettingHeight;
                    var setting = Settings().ElementAtOrDefault(row+_settingsFirst);
                    if (setting != null && row < SettingsCapacity && mouseX < SettingControl(SettingsRow(row)).Left)
                    {
                        string tip = setting.Title == Text("chain.cross") ? Text("chain.warning") : setting.Title;
                        if (tip != setting.Title || Game1.smallFont.MeasureString(tip).X > SettingControl(SettingsRow(row)).Left - _settingsBody.X - 48)
                            drawHoverText(b,tip,Game1.smallFont);
                    }
                }
            }
        }
        private bool ClickExtra(int x,int y)
        {
            if (_drop != null) return false;
            if (Search.Contains(x,y)) { BeginText(InputKind.Nav, _query); return true; }
            EndText();
            if (ShowHeaderReset && ResetPage.Contains(x,y))
            {
                if (!_confirmReset) { _confirmReset = true; return true; }
                ResetCurrent();
                _confirmReset = false;
                return true;
            }
            _confirmReset = false;
            return false;
        }

        private void ResetCurrent()
        {
            var c = ModEntry.Config;
            var defaults = new ModConfig();
            foreach (var property in typeof(ModConfig).GetProperties())
            {
                string key = property.Name;
                bool reset = _page switch
                {
                    Page.Chains => (key.StartsWith("Chain") && key != "ChainModifier") || key.StartsWith("Protect"),
                    Page.SmartTools => (key.StartsWith("Smart") && key != "SmartToolsKey") || key == "PreferredSlot",
                    Page.Saving => key is "QuickSave" or "AutoQuickSave" or "AutoSaveMinutes",
                    Page.WorldMap => key.StartsWith("WorldMap") && (key switch
                    {
                        "WorldMapTravel" => FieldGuide.Allowed(RestrictedFeature.MapTravel) && FieldGuide.Allowed(RestrictedFeature.NativeMapWarp),
                        "WorldMapRegions" => FieldGuide.Allowed(RestrictedFeature.WorldMapRegions),
                        _ => FieldGuide.Allowed(RestrictedFeature.ForageTracking)
                    }),
                    Page.ToolMotion => key == "CursorFacing" ? FieldGuide.Allowed(RestrictedFeature.MouseFacing)
                        : key.Contains("Drift") && FieldGuide.Allowed(RestrictedFeature.ToolMovement),
                    Page.Passage => key.StartsWith("Pass") || key == "FarmPassage",
                    Page.Forage => FieldGuide.Allowed(RestrictedFeature.MapTravel) && (key is "ForageWarp" or "MapWarp"),
                    Page.Fishing => IsSettingsPage ? key.StartsWith("AutoFish") && key != "AutoFishStopKey"
                        : FieldGuide.Allowed(RestrictedFeature.FishingRewards) && (key is "Enabled" or "FishCount" or "TargetFish"),
                    Page.Monsters => key.StartsWith("Monster"),
                    Page.Crops => key.EndsWith("GrowthDays") || key is "CropTweaks" or "AnySeasonCrops",
                    Page.Coverage => key.StartsWith("Preview") || key.StartsWith("Coverage"),
                    Page.Recycle => key == "BinAuto",
                    Page.Backpack => key is "BagAuto" or "BagKeepBar" or "BagGuard",
                    Page.Storage => key is "BoxDeposit" or "BoxAutoDeposit" or "BoxWithdrawProtection" or "BoxFind" or "BoxRadius" or "BoxKeepBar",
                    Page.BlackHole => key.StartsWith("BlackHole") && key is not ("BlackHoleKey" or "BlackHoleProtect" or "BlackHoleCustomMaps"),
                    Page.Reminders => key.StartsWith("Alert") || key is "FreeSlots" or "LateTime" or "MorningReport",
                    _ => false
                };
                if (reset && property.CanWrite) property.SetValue(c,property.GetValue(defaults));
            }
            CancelPicker();
            if (_page == Page.Chains) FarmChains.Reset();
            if (_page == Page.Fishing) { AutoFishing.Stop(); ModEntry.InvalidateFishIndex(); }
            _settingsFirst = 0;
            SaveConfig();
            LayoutHelp(_helpBody);
            Game1.playSound("coin");
        }

        private void LoadJournal()
        {
            _source.Clear();
            if (_page == Page.Inspection) _source.AddRange(FieldGuide.Inspect());
            else if (_page == Page.Routes && IsVisible(Page.Routes))
            {
                if (_mapLocations.Count == 0) Rebuild();
                _source.AddRange(_entries.Where(e => !e.IsDebris && e.IsPresent())
                    .Select(e => new Spot(e.Location, new Point(e.TileX,e.TileY),e.ItemName,e)));
            }
            else if (_page == Page.Places && IsVisible(Page.Places))
            {
                foreach (var place in Preferences.Places)
                {
                    var map = Game1.getLocationFromName(place.Map) ?? Game1.getLocationFromName(place.Map, true);
                    _source.Add(new Spot(map, new Point(place.X,place.Y), place.Name, Place:place));
                }
            }
            FilterJournal();
        }
        private void FilterJournal()
        {
            string[] words = _filter.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var list = _source.Where(p => (_page != Page.Routes || (!_here || p.Location == Game1.currentLocation)
                    && (!_unlocked || MapTravel.AccessIssue(p.Location) == null))
                && words.All(word => (p.Name+" "+MapName(p)).Contains(word,StringComparison.CurrentCultureIgnoreCase)));
            _results = (_page == Page.Places && _sortName ? list.OrderBy(p => p.Name)
                : list.OrderBy(p => p.Distance).ThenBy(MapName).ThenBy(p => p.Name)).ToList();
            _first = 0;
        }
        private static string MapName(Spot spot) => spot.Location == null ? spot.Place.Map : ForageReport.DisplayName(spot.Location);
        private void MoveJournal(int delta) => _first = Math.Clamp(_first+delta,0,Math.Max(0,_results.Count-JournalCapacity));
        private static bool InspectionTravelAllowed => SessionAccess.Solo && ModEntry.Config.InspectionWarp
            && !RestrictionPolicy.Blocks(RestrictedFeature.MapTravel)
            && !RestrictionPolicy.Blocks(RestrictedFeature.FarmInspectionWarp);
        private void DrawJournal(SpriteBatch b)
        {
            MoveJournal(0);
            bool rename = Editing && _kind == InputKind.Rename;
            DrawButton(b, Toolbar(0), Editing && _kind != InputKind.Nav ? _input.Text+"|" : _filter.Length == 0 ? Text("field.search") : _filter);
            string Toggle(bool on, string label) => (on ? "[+] " : "[-] ") + Text("field."+label);
            if (_page == Page.Inspection)
            {
                DrawButton(b,Toolbar(1),Toggle(ModEntry.Config.InspectGreenhouse,"greenhouse"));
                DrawButton(b,Toolbar(2),Toggle(ModEntry.Config.InspectIsland,"island"));
            }
            else if (_page == Page.Routes)
            {
                DrawButton(b,Toolbar(1),Toggle(_here,"here"));
                DrawButton(b,Toolbar(2),Toggle(_unlocked,"open"));
            }
            else
            {
                DrawButton(b,Toolbar(1),Text("field.add"));
                DrawButton(b,Toolbar(2),Text(_sortName?"field.name":"field.distance"));
            }
            DrawButton(b,Toolbar(3),Text("field.clear"));
            if (_results.Count == 0) Label(b,JournalRow(0),Text("field.empty"),Game1.textColor);
            for (int i=0; i<JournalCapacity && i+_first<_results.Count; i++)
            {
                var p = _results[i+_first];
                var row = JournalRow(i);
                bool hot = row.Contains(Game1.getMouseX(),Game1.getMouseY());
                DrawSettingCard(b,row,hot || FieldGuide.Goal == p);
                string distance = p.Distance == int.MaxValue ? "" : $"  ·  {p.Distance} {Text("field.steps")}";
                string status = MapTravel.AccessIssue(p.Location) == "map.travel-locked" ? "  "+Text("map.travel-locked") : "";
                var bounds = row;
                if (_page == Page.Places)
                {
                    bounds.Width -= 142;
                    DrawButton(b,new Rectangle(row.Right-140,row.Y+3,84,35),Text("field.rename"));
                    DrawButton(b,new Rectangle(row.Right-48,row.Y+3,42,35),_remove == p.Place ? "?" : "X");
                }
                LabelLeft(b,bounds,$"{p.Name}   ·   {MapName(p)}  ({p.Tile.X},{p.Tile.Y}){distance}{status}",Game1.textColor,12);
            }
            LabelLeft(b,new Rectangle(_settingsBody.X,_settingsBody.Bottom+6,_settingsBody.Width-96,32),
                $"{Math.Min(_first+1,_results.Count)}–{Math.Min(_first+JournalCapacity,_results.Count)} / {_results.Count}    " + Text("field.refresh"), Game1.textColor, 0);
            DrawButton(b,_settingsPrevious,"<",_first>0);
            DrawButton(b,_settingsNext,">",_first+JournalCapacity<_results.Count);
            var hint = new Rectangle(ContentLeft,_saveNow.Y,xPositionOnScreen+width-Pad-ContentLeft,_saveNow.Height);
            if (_page == Page.Routes)
            {
                DrawButton(b,_refreshRect,Text("field.back-map"));
                hint.Width = _refreshRect.X - ContentLeft - 12;
            }
            DrawSettingCard(b,hint,true);
            string instructions = _page == Page.Inspection ? (InspectionTravelAllowed ? "field.inspection-travel" : "field.walk") : !RestrictionPolicy.Blocks(RestrictedFeature.MapTravel)
                && (_page == Page.Places ? ModEntry.Config.MapWarp : ModEntry.Config.ForageWarp) ? "field.travel" : "field.walk";
            LabelLeft(b,hint,rename ? Text("field.enter") : _notice ?? Text(instructions),Game1.textColor,12);
        }

        private Bookmark _remove;
        private void JournalClick(int x,int y,bool right)
        {
            if (!IsVisible(_page)) return;
            _notice = null;
            var c = ModEntry.Config;
            if (!right)
            {
                if (Toolbar(0).Contains(x,y)) { BeginText(InputKind.Filter,_filter); return; }
                if (Toolbar(3).Contains(x,y)) { FieldGuide.Goal = null; return; }
                if (_settingsPrevious.Contains(x,y)) { MoveJournal(-JournalCapacity); return; }
                if (_settingsNext.Contains(x,y)) { MoveJournal(JournalCapacity); return; }
                bool first = Toolbar(1).Contains(x,y);
                if (first || Toolbar(2).Contains(x,y))
                {
                    if (_page == Page.Routes) { if (first) _here=!_here; else _unlocked=!_unlocked; FilterJournal(); }
                    else if (_page == Page.Inspection)
                    {
                        if (first) c.InspectGreenhouse=!c.InspectGreenhouse; else c.InspectIsland=!c.InspectIsland;
                        SaveConfig(); LoadJournal();
                    }
                    else if (first)
                    {
                        var map = Game1.currentLocation;
                        if (map.IsTemporary || MapTravel.AccessIssue(map) != null) { _notice=Text("map.travel-unverified"); return; }
                        var tile = Game1.player.TilePoint;
                        var p = new Bookmark(map.NameOrUniqueName,tile.X,tile.Y,ForageReport.DisplayName(map));
                        if (!Preferences.Places.Any(b => b.Map == p.Map && b.X == p.X && b.Y == p.Y))
                        {
                            Preferences.Places.Add(p);
                            Preferences.SaveProfile();
                            _filter="";
                            LoadJournal();
                            BeginText(InputKind.Rename,p.Name,p);
                        }
                        else _notice=Text("field.duplicate");
                    }
                    else { _sortName=!_sortName; FilterJournal(); }
                    return;
                }
            }
            for (int i=0; i<JournalCapacity && i+_first<_results.Count; i++)
            {
                var row = JournalRow(i);
                if (!row.Contains(x,y)) continue;
                var p = _results[i+_first];
                if (_page == Page.Places && x >= row.Right-140)
                {
                    if (right) return;
                    if (x < row.Right-50) BeginText(InputKind.Rename,p.Name,p.Place);
                    else if (_remove != p.Place) { _remove=p.Place; _notice=Text("field.remove"); }
                    else
                    {
                        Preferences.Places.Remove(p.Place);
                        Preferences.SaveProfile();
                        _remove=null;
                        LoadJournal();
                    }
                    return;
                }
                if (p.Location == null || p.Resource != null && !p.Resource.IsPresent())
                {
                    _notice=Text("travel.gone");
                    _mapLocations.Clear();
                    LoadJournal();
                    return;
                }
                if (!right)
                {
                    FieldGuide.Goal=p;
                    SelectPage(Page.Forage);
                    ViewLocation(p.Location);
                    _zoom=1.6f;
                    _centerPending=false;
                    var dest=MapDestination();
                    if (_locTilesW>0 && _locTilesH>0)
                    {
                        _pan = new Vector2(_mapRect.Width/2f-(p.Tile.X+.5f)*dest.Width/_locTilesW,
                            _mapRect.Height/2f-(p.Tile.Y+.5f)*dest.Height/_locTilesH);
                        ClampPan();
                    }
                    return;
                }
                if (_page == Page.Inspection)
                {
                    if (!InspectionTravelAllowed){_notice=Text("field.inspection-travel-locked");return;}
                    if (!FieldGuide.Inspect().Any(s=>ReferenceEquals(s.Location,p.Location)&&s.Tile==p.Tile&&s.Name==p.Name))
                    {
                        _notice=Text("travel.gone");LoadJournal();return;
                    }
                    if (MapTravel.TryPlan(p.Location,p.Tile,true,out var inspectionRequest,out var inspectionLanding,out int inspectionFace,out var inspectionMessage))
                    {
                        exitThisMenu(false);
                        Game1.warpFarmer(inspectionRequest,inspectionLanding.X,inspectionLanding.Y,inspectionFace);
                    }
                    else _notice=Text(inspectionMessage ?? "travel.unavailable");
                    return;
                }
                if (RestrictionPolicy.Blocks(RestrictedFeature.MapTravel)
                    || !(p.Resource == null ? c.MapWarp : c.ForageWarp)) return;
                LocationRequest request;
                Point landing;
                int face;
                string message;
                bool ok = p.Resource != null ? ForageTravel.TryPlan(p.Resource,out request,out landing,out face,out message)
                    : MapTravel.TryPlan(p.Location,p.Tile,false,out request,out landing,out face,out message);
                if (ok) { exitThisMenu(false); Game1.warpFarmer(request,landing.X,landing.Y,face); }
                else _notice=Text(message ?? "travel.unavailable");
                return;
            }
        }

        private void DrawGoal(SpriteBatch b,Rectangle dest)
        {
            if (FieldGuide.Goal is not Spot spot || spot.Location != _mapLocation || _locTilesW<=0 || _locTilesH<=0) return;
            int x = (int)(dest.X+(spot.Tile.X+.5f)*dest.Width/_locTilesW);
            int y = (int)(dest.Y+(spot.Tile.Y+.5f)*dest.Height/_locTilesH);
            if (!_mapRect.Contains(x-16,y-16) || !_mapRect.Contains(x+16,y+16)) return;
            Color c = Game1.ticks%60 < 30 ? Color.Gold : Color.White;
            foreach(int side in new[]{-1,1})
            {
                b.Draw(Game1.fadeToBlackRect,new Rectangle(x-14,y+side*14-2,30,4),c);
                b.Draw(Game1.fadeToBlackRect,new Rectangle(x+side*14-2,y-14,4,30),c);
            }
        }
    }
}
