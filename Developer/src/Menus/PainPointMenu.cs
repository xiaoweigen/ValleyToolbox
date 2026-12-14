using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Menus;

namespace FishCatchCount
{
    /// <summary>独立的星谷百宝匣菜单。</summary>
    internal sealed partial class PainPointMenu : IClickableMenu
    {
        private const int Pad = 20;
        private const int HeaderH = 72;
        private const int FooterH = 76;
        private const int RowH = 34;
        private const int FishRowH = 34;
        private const int StripH = 38;
        private const float MaxZoom = 4f;

        private enum Page { Forage, Fishing, Monsters, Crops, Saving, Passage, Chains, SmartTools, Hotkeys, Restriction, WorldMap, ToolMotion, Inspection, Coverage, Routes, Places, Reminders, BlackHole, Backpack, Recycle, Storage, Preferences, Help }

        private static readonly int TabCount = Enum.GetValues<Page>().Length;
        private static List<FishChoice> _fishChoices;

        // 面板配色，取自原版菜单：米色底、棕色描边
        private static readonly Color Fill = new Color(247, 232, 194);
        private static readonly Color FillActive = new Color(232, 204, 148);
        private static readonly Color LineBrown = new Color(110, 66, 28);
        private static readonly Color LineLight = new Color(255, 246, 214);

        private sealed class FishChoice
        {
            public string Name;
            public string Id;
            public Texture2D Texture;
            public Rectangle Source;
        }

        private sealed class Row
        {
            public bool Header;
            public string Text;
            public string Extra;
            public ForageEntry Entry;
            public GameLocation Loc;
        }

        private readonly List<Rectangle> _navRects = new List<Rectangle>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<ForageEntry> _entries = new List<ForageEntry>();
        private List<GameLocation> _mapLocations = new();

        private RenderTarget2D _mapTexture;
        private string _mapKey;
        private int _locTilesW;
        private int _locTilesH;

        private Rectangle _mapRect;
        private Rectangle _listRect;
        private Rectangle _prevLocRect;
        private Rectangle _nextLocRect;
        private Rectangle _hereRect;
        private Rectangle _mapsButton;
        private Rectangle _mapWarpCheck;
        private Rectangle _fishAutomationButton;
        private Rectangle _fishRewardsButton;
        private Rectangle _normalSettingsArea;
        private Rectangle _fishSettingsArea;
        private Rectangle _forageCheckRect;
        private Rectangle _debrisCheckRect;
        private int _forageLabelX;
        private int _debrisLabelX;
        private Rectangle _refreshRect;
        private Rectangle _saveNow;
        private Rectangle _navViewport;
        private Rectangle _sectionHeader;
        private int _navFirst;
        private int _navCapacity;
        private int ContentLeft => _navViewport.Right + 18;

        private static Page _lastPage = Page.Forage;
        private Page _page = Page.Forage;
        private bool _showForage = true;
        private bool _showDebris = false;
        private bool _showDirectory;
        private bool _fishAutomation = true;

        private int _listPage;
        private int _perPage = 1;
        private string _scannedAt = "";

        private GameLocation _mapLocation;
        private string _mapTitle = "";
        private float _zoom = 1f;
        private Vector2 _pan;
        private bool _centerPending;
        private bool _dragging;
        private string _travelNotice;
        private Rectangle _listPrevious;
        private Rectangle _listNext;
        private Point _dragLast;

        // 钓鱼设置页控件
        private Rectangle _toggleRect;
        private Rectangle _minusRect;
        private Rectangle _countBoxRect;
        private Rectangle _plusRect;
        private Rectangle _fishListRect;
        private Rectangle _fishPrevRect;
        private Rectangle _fishNextRect;
        private int _fishPage;

        // 怪物页控件
        private Rectangle _monsterToggleRect;
        private Rectangle _lootMinusRect;
        private Rectangle _lootBoxRect;
        private Rectangle _lootPlusRect;
        private Rectangle _rareMinusRect;
        private Rectangle _rareBoxRect;
        private Rectangle _rarePlusRect;
        private Rectangle _spawnMinusRect;
        private Rectangle _spawnBoxRect;
        private Rectangle _spawnPlusRect;

        // 作物调整页控件
        private Rectangle _cropToggleRect;
        private Rectangle _cropDaysMinusRect;
        private Rectangle _cropDaysBoxRect;
        private Rectangle _cropDaysPlusRect;
        private Rectangle _seasonToggleRect;
        private Rectangle _stageRect;
        private Rectangle _ripenRect;
        private Rectangle _treeStageRect;
        private Rectangle _treeRipenRect;
        private Rectangle _treeDaysMinusRect;
        private Rectangle _treeDaysBoxRect;
        private Rectangle _treeDaysPlusRect;
        private Rectangle _fruitStageRect;
        private Rectangle _fruitRipenRect;
        private Rectangle _fruitDaysMinusRect;
        private Rectangle _fruitDaysBoxRect;
        private Rectangle _fruitDaysPlusRect;
        private Rectangle _cropCard;
        private Rectangle _treeCard;
        private Rectangle _fruitCard;
        private int _plantNoteY;

        private sealed record HelpRow(string Topic, string Text, int Height);
        private HelpRow[] _helpRows = Array.Empty<HelpRow>();
        private Rectangle _helpBody;
        private Rectangle _helpPrevious;
        private Rectangle _helpNext;
        private int _helpTopicWidth;
        private int _helpFirst;
        private int _helpLastStart;

        public PainPointMenu() : base(0, 0, 1, 1, true)
        {
            _page = IsVisible(_lastPage) ? _lastPage : Page.Forage;

            FitMenu();
            LoadPage();
        }

        private void FitMenu()
        {
            int screenW = Game1.uiViewport.Width;
            int screenH = Game1.uiViewport.Height;

            width = Math.Min(screenW - 40, 1192);
            height = Math.Min(screenH - 36, 750);
            xPositionOnScreen = (screenW - width) / 2;
            yPositionOnScreen = (screenH - height) / 2;

            initializeUpperRightCloseButton();
            RecalcLayout();
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            FitMenu();
            _listPage = Math.Clamp(_listPage, 0, PageCount - 1);
            _centerPending = true;
        }

        protected override void cleanupBeforeExit()
        {
            EndText();
            FlushEffectIntensity();
            _lastPage = _page;
            ReleaseMapTexture();
            base.cleanupBeforeExit();
        }

        private void ReleaseMapTexture()
        {
            _mapTexture?.Dispose();
            _mapTexture = null;
        }

        // ---------------- 布局 ----------------

        private void RecalcLayout()
        {
            int contentTop = yPositionOnScreen + HeaderH;
            int contentBottom = yPositionOnScreen + height - FooterH;

            int navWidth = Math.Clamp(width / 6, 112, 176);
            _navViewport = new Rectangle(xPositionOnScreen + Pad, contentTop + 46, navWidth, contentBottom - contentTop - 46);
            _navCapacity = Math.Max(1, _navViewport.Height / 46);
            RevealPage();

            int left = ContentLeft;
            int right = xPositionOnScreen + width - Pad;
            int sectionHeight = height >= 620 ? 48 : 36;
            _sectionHeader = new Rectangle(left, contentTop, right - left, sectionHeight);
            contentTop = _sectionHeader.Bottom + 8;
            int listW = MathHelper.Clamp((int)((right - left) * 0.36f), 205, 380);

            _saveNow = new Rectangle(_navViewport.X, contentBottom + 11, _navViewport.Width, 39);
            _normalSettingsArea = new Rectangle(left + 10, contentTop + 6, right - left - 20, Math.Max(58, contentBottom - contentTop - 45));
            _fishSettingsArea = new Rectangle(_normalSettingsArea.X, _normalSettingsArea.Y + 43,
                _normalSettingsArea.Width, Math.Max(58, _normalSettingsArea.Height - 43));
            LayoutSettings(_page == Page.Fishing ? _fishSettingsArea : _normalSettingsArea);
            LayoutHelp(new Rectangle(left, contentTop + 12, right - left, contentBottom - contentTop - 12));

            int stripY = contentTop + 6;

            _prevLocRect = new Rectangle(left, stripY, StripH, StripH);
            _nextLocRect = new Rectangle(left + StripH + 4, stripY, StripH, StripH);

            int hereW = (int)Game1.smallFont.MeasureString(Text("ui.here")).X + 24;
            _hereRect = new Rectangle(_nextLocRect.Right + 6, stripY, hereW, StripH);
            _mapsButton = new Rectangle(_hereRect.Right + 8, stripY, 120, StripH);
            _mapWarpCheck = new Rectangle(_mapsButton.Right + 12, stripY + 8, 22, 22);

            // 两个勾选框：分开控制采集物和杂物
            string forageLabel = Text("ui.forage");
            string debrisLabel = Text("ui.debris");
            int debrisW = (int)Game1.smallFont.MeasureString(debrisLabel).X;
            int forageW = (int)Game1.smallFont.MeasureString(forageLabel).X;

            _debrisCheckRect = new Rectangle(right - debrisW - 26, stripY + (StripH - 22) / 2, 22, 22);
            _debrisLabelX = _debrisCheckRect.Right + 6;

            _forageCheckRect = new Rectangle(_debrisCheckRect.X - forageW - 46, stripY + (StripH - 22) / 2, 22, 22);
            _forageLabelX = _forageCheckRect.Right + 6;

            int mapTop = stripY + StripH + 12;
            _mapRect = new Rectangle(left, mapTop, right - listW - 10 - left, Math.Max(200, contentBottom - mapTop - 4));
            _listRect = new Rectangle(_mapRect.Right + 10, mapTop, listW, _mapRect.Height);
            _listPrevious = new Rectangle(_listRect.X + 8, _listRect.Bottom - 34, 30, 28);
            _listNext = new Rectangle(_listRect.Right - 38, _listRect.Bottom - 34, 30, 28);

            _refreshRect = new Rectangle(right - 158, yPositionOnScreen + height - FooterH + 12, 158, 38);

            int listRows = Math.Max(1, (_listRect.Height - 44) / RowH);
            _perPage = listRows;

            // 钓鱼设置页
            _fishAutomationButton = new Rectangle(left + 10, contentTop + 4, 145, 36);
            _fishRewardsButton = new Rectangle(_fishAutomationButton.Right + 8, contentTop + 4, 145, 36);
            int setY = contentTop + 83;
            int fishW = MathHelper.Clamp((int)((right - left) * 0.36f), 218, 360);
            int fishControlsX = left + Math.Min(200, right - fishW - left - 160);
            _toggleRect = new Rectangle(left + 16, setY, 24, 24);
            _minusRect = new Rectangle(fishControlsX, setY + 54, 32, 32);
            _countBoxRect = new Rectangle(fishControlsX + 40, setY + 54, 56, 32);
            _plusRect = new Rectangle(fishControlsX + 104, setY + 54, 32, 32);
            _fishListRect = new Rectangle(right - fishW, contentTop + 52, fishW, contentBottom - contentTop - 62);
            _fishPrevRect = new Rectangle(_fishListRect.X, _fishListRect.Bottom - 34, 36, 32);
            _fishNextRect = new Rectangle(_fishListRect.X + 44, _fishListRect.Bottom - 34, 36, 32);

            // 怪物调整页
            int monX = left + 236;
            _monsterToggleRect = new Rectangle(left, contentTop + 24, 26, 26);

            int rowY = contentTop + 76;
            _lootMinusRect = new Rectangle(monX, rowY, 34, 32);
            _lootBoxRect = new Rectangle(monX + 40, rowY, 88, 32);
            _lootPlusRect = new Rectangle(monX + 134, rowY, 34, 32);

            int rareY = rowY + 56;
            _rareMinusRect = new Rectangle(monX, rareY, 34, 32);
            _rareBoxRect = new Rectangle(monX + 40, rareY, 88, 32);
            _rarePlusRect = new Rectangle(monX + 134, rareY, 34, 32);

            int spawnY = rareY + 56;
            _spawnMinusRect = new Rectangle(monX, spawnY, 34, 32);
            _spawnBoxRect = new Rectangle(monX + 40, spawnY, 88, 32);
            _spawnPlusRect = new Rectangle(monX + 134, spawnY, 34, 32);

            int cardArea = right - left;
            bool threeAcross = cardArea >= 1000;
            const int gap = 16;
            int cardWidth = (cardArea - (threeAcross ? gap * 2 : gap)) / (threeAcross ? 3 : 2);
            int cardY = contentTop + 50;
            _cropToggleRect = new Rectangle(left, contentTop + 12, 26, 26);
            _cropCard = new Rectangle(left, cardY, cardWidth, 206);
            _treeCard = new Rectangle(left + cardWidth + gap, cardY, cardWidth, 206);
            _fruitCard = threeAcross
                ? new Rectangle(_treeCard.Right + gap, cardY, cardWidth, 206)
                : new Rectangle(left, _cropCard.Bottom + 12, cardWidth, 172);
            LayoutPlantCard(_cropCard, out _cropDaysMinusRect, out _cropDaysBoxRect, out _cropDaysPlusRect,
                out _stageRect, out _ripenRect);
            LayoutPlantCard(_treeCard, out _treeDaysMinusRect, out _treeDaysBoxRect, out _treeDaysPlusRect,
                out _treeStageRect, out _treeRipenRect);
            LayoutPlantCard(_fruitCard, out _fruitDaysMinusRect, out _fruitDaysBoxRect, out _fruitDaysPlusRect,
                out _fruitStageRect, out _fruitRipenRect);
            _seasonToggleRect = new Rectangle(_cropCard.X + 16, _cropCard.Y + 120, 22, 22);
            _plantNoteY = Math.Max(_cropCard.Bottom, _fruitCard.Bottom) + 26;
        }

        private static void LayoutPlantCard(Rectangle card, out Rectangle minus, out Rectangle value, out Rectangle plus,
            out Rectangle advance, out Rectangle ripen)
        {
            int x = card.X + 16;
            int y = card.Y + 78;
            minus = new Rectangle(x, y, 34, 32);
            value = new Rectangle(x + 40, y, 84, 32);
            plus = new Rectangle(value.Right + 6, y, 34, 32);

            int buttonWidth = Math.Min(132, (card.Width - 44) / 2);
            advance = new Rectangle(x, card.Bottom - 48, buttonWidth, 34);
            ripen = new Rectangle(advance.Right + 8, advance.Y, buttonWidth, 34);
        }

        // ---------------- 数据 ----------------

        private void Rebuild()
        {
            _mapKey = null;
            _centerPending = true;

            NativeWorldMap.Invalidate();
            _entries.Clear();
            _entries.AddRange(ForageReport.Scan(out int totalLocations));
            _mapLocations = MapTravel.MapLocations();
            _scannedAt = $"{SeasonName(Game1.currentSeason)} {Game1.dayOfMonth}  · {totalLocations} {Text("ui.locations")}";

            if (_mapLocation == null || !_mapLocations.Contains(_mapLocation))
                _mapLocation = Game1.currentLocation ?? _mapLocations.FirstOrDefault();

            _mapTitle = _mapLocation != null ? ForageReport.DisplayName(_mapLocation) : "";
            BuildRows();
            LogScan();
        }

        /// <summary>把扫描结果写进 SMAPI 日志，方便确认采集物/杂物有没有分对。</summary>
        private void LogScan()
        {
            var monitor = ModEntry.Instance?.Monitor;
            if (monitor == null)
                return;

            int forage = _entries.Count(e => !e.IsDebris);
            int debris = _entries.Count - forage;

            string sample = "";
            foreach (ForageEntry entry in _entries.Where(e => ReferenceEquals(e.Location, _mapLocation)).Take(10))
                sample += $"{entry.ItemName}{(entry.IsDebris ? "[杂物]" : "")}@{entry.TileX},{entry.TileY} ";

            monitor.Log($"扫描：采集物 {forage} · 杂物 {debris}；{_mapLocation?.Name} 样本：{sample}",
                StardewModdingAPI.LogLevel.Info);
        }

        /// <summary>按两个开关过滤，重建右栏清单（不改动扫描结果）。</summary>
        private void BuildRows()
        {
            _rows.Clear();
            _listPage = 0;
            if (_showDirectory)
            {
                var directory = _mapLocations.Select(map => (Map: map, Name: ForageReport.DisplayName(map), Issue: MapTravel.AccessIssue(map)))
                    .OrderBy(row => row.Issue == null ? 0 : row.Issue == "map.travel-locked" ? 1 : 2)
                    .ThenBy(row => row.Name, StringComparer.CurrentCulture).ToList();
                var duplicateNames = directory.GroupBy(entry => entry.Name)
                    .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
                var counts = new Dictionary<string, int>();
                foreach (var entry in directory)
                {
                    counts.TryGetValue(entry.Name, out int ordinal);
                    counts[entry.Name] = ++ordinal;
                    string name = duplicateNames.Contains(entry.Name) ? $"{entry.Name} {ordinal}" : entry.Name;
                    _rows.Add(new Row { Header = true, Text = name, Loc = entry.Map,
                        Extra = Text(RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) ? "map.status.view" : entry.Issue == "map.travel-locked"
                            ? "map.status.locked" : entry.Issue == null ? "map.status.allowed" : "map.status.view") });
                }
                return;
            }

            IEnumerable<ForageEntry> filtered = _entries.Where(e =>
                e.IsDebris ? _showDebris : _showForage);

            GameLocation current = null;
            int groupStart = 0;
            int count = 0;

            foreach (ForageEntry entry in filtered)
            {
                if (!ReferenceEquals(entry.Location, current))
                {
                    if (current != null)
                        _rows[groupStart].Extra = count.ToString();

                    current = entry.Location;
                    count = 0;
                    groupStart = _rows.Count;
                    _rows.Add(new Row
                    {
                        Header = true,
                        Text = entry.LocationName,
                        Extra = "0",
                        Loc = entry.Location
                    });
                }

                _rows.Add(new Row
                {
                    Text = entry.ItemName,
                    Extra = $"({entry.TileX}, {entry.TileY})",
                    Entry = entry,
                    Loc = entry.Location
                });
                count++;
            }

            if (current != null && _rows.Count > groupStart)
                _rows[groupStart].Extra = count.ToString();

            if (_rows.Count == 0)
            {
                _rows.Add(new Row
                {
                    Text = RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking) ? Text("map.status.view") : _showForage || _showDebris ? Text("ui.empty") : Text("ui.filters"),
                    Loc = _mapLocation
                });
            }

            _perPage = Math.Max(1, (_listRect.Height - 44) / RowH);
        }

        private int LocationCount => _rows.Count(r => r.Header);
        private int PageCount => Math.Max(1, (_rows.Count + _perPage - 1) / _perPage);

        private static string SeasonName(string season)
        {
            switch (season)
            {
                case "spring": return Text("ui.spring");
                case "summer": return Text("ui.summer");
                case "fall": return Text("ui.fall");
                case "winter": return Text("ui.winter");
                default: return season ?? "";
            }
        }

        /// <summary>有采集物的地点列表（去重，按显示名排序）。</summary>
        private List<GameLocation> KnownLocations()
        {
            var seen = new HashSet<GameLocation>();
            var list = new List<GameLocation>();
            foreach (ForageEntry entry in _entries)
            {
                if (entry.Location != null && seen.Add(entry.Location))
                    list.Add(entry.Location);
            }

            list.Sort((a, b) => string.Compare(ForageReport.DisplayName(a), ForageReport.DisplayName(b), StringComparison.CurrentCulture));
            return list;
        }

        private void CycleLocation(int direction)
        {
            List<GameLocation> locations = _mapLocations;
            if (locations.Count == 0)
                return;

            int index = _mapLocation == null ? -1 : locations.FindIndex(l => ReferenceEquals(l, _mapLocation));
            index = index < 0 ? 0 : (index + direction + locations.Count) % locations.Count;

            ViewLocation(locations[index]);
        }

        private void ViewLocation(GameLocation location)
        {
            _mapLocation = location;
            _mapTitle = ForageReport.DisplayName(location);
            _zoom = 1f;
            _centerPending = true;
            _mapKey = null;
            EnsureMapTexture();
            Game1.playSound("smallSelect");
        }

        // ---------------- 地图贴图 ----------------

        private string CurrentMapKey()
        {
            return "loc:" + (_mapLocation?.Name ?? "-") + ":" + (_mapLocation?.map?.GetHashCode() ?? 0) + ":" + (_showDebris ? 1 : 0);
        }

        private void EnsureMapTexture()
        {
            string key = CurrentMapKey();
            bool rebuild = _mapKey != key || _mapTexture?.IsDisposed == true;
            if (rebuild)
                BuildLocationTexture(key);
            if (_mapTexture == null)
                return;

            if (_centerPending)
            {
                _centerPending = false;
                CenterView();
            }
            else if (rebuild)
            {
                ClampPan();
            }
        }

        private void BuildLocationTexture(string key)
        {
            var next = LocationPreview.Build(_mapLocation, _showDebris, out int columns, out int rows);
            ReleaseMapTexture();
            _mapTexture = next;
            _locTilesW = columns;
            _locTilesH = rows;
            _mapKey = key;
        }

        // ---------------- 视图变换 ----------------

        private float BaseScale()
        {
            if (_mapTexture == null || _mapTexture.IsDisposed)
                return 1f;

            return Math.Max(_mapRect.Width / (float)_mapTexture.Width, _mapRect.Height / (float)_mapTexture.Height);
        }

        private Rectangle MapDestination()
        {
            if (_mapTexture == null || _mapTexture.IsDisposed)
                return Rectangle.Empty;

            float scale = BaseScale() * _zoom;
            int w = (int)MathF.Round(_mapTexture.Width * scale);
            int h = (int)MathF.Round(_mapTexture.Height * scale);
            return new Rectangle(_mapRect.X + (int)MathF.Round(_pan.X), _mapRect.Y + (int)MathF.Round(_pan.Y), w, h);
        }

        private void ClampPan()
        {
            Rectangle dest = MapDestination();
            if (dest.Width <= 0 || dest.Height <= 0)
                return;

            _pan.X = dest.Width <= _mapRect.Width
                ? (_mapRect.Width - dest.Width) / 2f
                : MathHelper.Clamp(_pan.X, _mapRect.Width - dest.Width, 0);

            _pan.Y = dest.Height <= _mapRect.Height
                ? (_mapRect.Height - dest.Height) / 2f
                : MathHelper.Clamp(_pan.Y, _mapRect.Height - dest.Height, 0);
        }

        private void CenterView()
        {
            Rectangle dest = MapDestination();
            if (dest.Width <= 0)
                return;

            _pan = new Vector2((_mapRect.Width - dest.Width) / 2f, (_mapRect.Height - dest.Height) / 2f);
            ClampPan();
        }

        private void ZoomAt(float factor, Point mouse)
        {
            Rectangle before = MapDestination();
            if (before.Width <= 0 || _mapTexture == null)
                return;

            float scaleBefore = before.Width / (float)_mapTexture.Width;
            Vector2 anchor = new Vector2((mouse.X - before.X) / scaleBefore, (mouse.Y - before.Y) / scaleBefore);

            _zoom = MathHelper.Clamp(_zoom * factor, 1f, MaxZoom);

            Rectangle after = MapDestination();
            float scaleAfter = after.Width / (float)_mapTexture.Width;
            _pan.X = mouse.X - _mapRect.X - anchor.X * scaleAfter;
            _pan.Y = mouse.Y - _mapRect.Y - anchor.Y * scaleAfter;
            ClampPan();
        }

        // ---------------- 绘制 ----------------

        public override void update(GameTime time)
        {
            base.update(time);
            UpdateText();
            if (_page == Page.Forage)
                EnsureMapTexture();

            if (_dragging)
            {
                if (Game1.input.GetMouseState().LeftButton == ButtonState.Released)
                {
                    _dragging = false;
                }
                else
                {
                    Point now = new Point(Game1.getMouseX(), Game1.getMouseY());
                    _pan += new Vector2(now.X - _dragLast.X, now.Y - _dragLast.Y);
                    _dragLast = now;
                    ClampPan();
                }
            }
        }

        public override void draw(SpriteBatch b)
        {
            b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.42f);

            Box(b, xPositionOnScreen, yPositionOnScreen, width, height, Game1.menuTexture, Color.White);
            DrawHeader(b);
            DrawNav(b);
            DrawSectionHeader(b);
            DrawFooter(b);
            if (!RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave))
                DrawButton(b, _saveNow, Text("tools.save.now"), ModEntry.Config.QuickSave);

            switch (_page)
            {
                case Page.Forage:
                    DrawForagePage(b);
                    break;
                case Page.Fishing:
                    DrawFishingTabs(b);
                    break;
                case Page.Monsters:
                    DrawMonsterPage(b);
                    break;
                case Page.Crops:
                    DrawCropPage(b);
                    break;
                case Page.Inspection:
                case Page.Routes:
                case Page.Places:
                    DrawJournal(b);
                    break;
                case Page.Coverage:
                case Page.Recycle:
                case Page.Backpack:
                case Page.Storage:
                case Page.BlackHole:
                case Page.Reminders:
                case Page.Preferences:
                case Page.Saving:
                case Page.Passage:
                case Page.Chains:
                case Page.SmartTools:
                case Page.WorldMap:
                case Page.ToolMotion:
                    DrawSettings(b);
                    break;
                case Page.Restriction:
                    DrawSettings(b);
                    if (RestrictionPolicy.Locked)
                        DrawNotes(b, _settingsBody.X + 18, _settingsBody.Y + 4, Text("restriction.locked"),
                            Text("restriction.scope"));
                    break;
                case Page.Hotkeys:
                    DrawBindings(b);
                    break;
                default:
                    DrawHelp(b);
                    break;
            }

            DrawExtras(b);
            upperRightCloseButton?.draw(b);
            drawMouse(b);
        }

        // Keep the header content centered between the inside top border
        // and the divider. Drawing, hover and clicks use the same reset bounds.
        private Rectangle HeaderRow => new(xPositionOnScreen + 27, yPositionOnScreen + (HeaderH - 36) / 2,
            Math.Max(1, width - 75), 36);

        private void DrawHeader(SpriteBatch b)
        {
            var row = HeaderRow;
            int metadataLeft = ShowHeaderReset ? ResetPage.Right + 14 : row.Right - Math.Min(190, row.Width / 2);
            int titleRight = ShowHeaderReset ? ResetPage.Left - 14 : metadataLeft - 14;
            string titleText = Text("ui.title");
            var titleSize = Game1.dialogueFont.MeasureString(titleText);
            float scale = Math.Min(1f, Math.Min(Math.Max(1, titleRight - row.Left) / Math.Max(1f, titleSize.X),
                (row.Height - 4) / Math.Max(1f, titleSize.Y)));
            Vector2 title = new(row.Left, row.Center.Y - titleSize.Y * scale / 2f);
            b.DrawString(Game1.dialogueFont, titleText, title + new Vector2(2, 2), new Color(255, 241, 198),
                0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            b.DrawString(Game1.dialogueFont, titleText, title, new Color(83, 36, 14),
                0f, Vector2.Zero, scale, SpriteEffects.None, 0f);

            string version = Text("ui.version") + (ModEntry.Instance?.ModManifest.Version.ToString() ?? "?");
            string sub = _page == Page.Forage && width >= 820 ? $"{_scannedAt}  ·  {version}" : version;
            LabelRight(b, new Rectangle(metadataLeft, row.Top, Math.Max(12, row.Right - metadataLeft), row.Height),
                sub, Game1.textColor * 0.72f, 0);

            b.Draw(Game1.fadeToBlackRect,
                new Rectangle(xPositionOnScreen + Pad, yPositionOnScreen + HeaderH - 12, width - Pad * 2, 2),
                new Color(120, 74, 32) * 0.75f);
        }

        private void DrawSectionHeader(SpriteBatch b)
        {
            DrawSettingCard(b, _sectionHeader, true);
            string title = PageName(_page);
            Vector2 size = Game1.dialogueFont.MeasureString(title);
            float scale = Math.Min(.84f, (_sectionHeader.Width - 48) / Math.Max(1f, size.X));
            Vector2 center = _sectionHeader.Center.ToVector2();
            int start = _sectionHeader.Left + 24;
            int end = _sectionHeader.Right - 24;
            int leftEdge = (int)(center.X - size.X * scale / 2) - 15;
            int rightEdge = (int)(center.X + size.X * scale / 2) + 15;
            if (leftEdge > start && end > rightEdge)
            {
                Color rule = new(199, 136, 60);
                b.Draw(Game1.fadeToBlackRect, new Rectangle(start, (int)center.Y, leftEdge - start, 2), rule);
                b.Draw(Game1.fadeToBlackRect, new Rectangle(rightEdge, (int)center.Y, end - rightEdge, 2), rule);
            }
            b.DrawString(Game1.dialogueFont, title, center - size * scale / 2, new Color(113, 55, 21), 0f,
                Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        private static string PageName(Page page) => page switch
        {
            Page.SmartTools => Text("smart-tools.title"),
            Page.Forage => Text("map.page"),
            Page.Restriction => Text("restriction.page"),
            Page.WorldMap => Text("world-map.page"),
            Page.ToolMotion => Text("tool-motion.page"),
            _ => Text("page." + page)
        };

        private static bool IsVisible(Page page) => page switch
        {
            Page.Inspection => !RestrictionPolicy.Blocks(RestrictedFeature.FarmInspection),
            Page.Coverage => !RestrictionPolicy.Blocks(RestrictedFeature.Coverage),
            Page.Recycle => !RestrictionPolicy.Blocks(RestrictedFeature.Recycle),
            Page.Backpack => !RestrictionPolicy.Blocks(RestrictedFeature.Backpack),
            Page.Storage => !RestrictionPolicy.Blocks(RestrictedFeature.Storage),
            Page.BlackHole => !RestrictionPolicy.Blocks(RestrictedFeature.BlackHole),
            Page.Reminders => !RestrictionPolicy.Blocks(RestrictedFeature.Reminders),
            Page.Routes => !RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking),
            Page.Places => !RestrictionPolicy.Blocks(RestrictedFeature.Waypoints) && Preferences.CanEdit,
            Page.WorldMap => !RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) || !RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking)
                || !RestrictionPolicy.Blocks(RestrictedFeature.WorldMapRegions),
            Page.ToolMotion => !RestrictionPolicy.Blocks(RestrictedFeature.MouseFacing) || !RestrictionPolicy.Blocks(RestrictedFeature.ToolMovement),
            Page.Monsters => !RestrictionPolicy.Blocks(RestrictedFeature.MonsterAdjustments),
            Page.Crops => !RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth),
            Page.Saving => !RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave),
            Page.Passage => !RestrictionPolicy.Blocks(RestrictedFeature.FarmPassage),
            Page.Chains => !RestrictionPolicy.Blocks(RestrictedFeature.Chains),
            Page.SmartTools => !RestrictionPolicy.Blocks(RestrictedFeature.SmartTools),
            _ => true
        };
        private static readonly Page[] DefaultNavigation =
        {
            // Actions and lists players revisit during a regular day.
            Page.BlackHole, Page.Storage, Page.Recycle, Page.Inspection,
            Page.Forage, Page.Backpack, Page.Places, Page.Fishing, Page.Coverage,
            // Mostly configured once; pinning can still bring any of them to the top.
            Page.Saving, Page.WorldMap, Page.Reminders, Page.SmartTools,
            Page.Chains, Page.Passage, Page.Crops, Page.Monsters, Page.ToolMotion,
            Page.Hotkeys, Page.Restriction, Page.Preferences, Page.Help
        };

        private static Page[] VisiblePages() => DefaultNavigation.Concat(Enum.GetValues<Page>())
            .Distinct().Where(p=>p!=Page.Routes && IsVisible(p)).ToArray();

        private void RevealPage()
        {
            int page = Array.IndexOf(Navigation(), _page == Page.Routes ? Page.Forage : _page);
            if (page < 0)
                page = 0;
            _navFirst = Math.Clamp(_navFirst, Math.Max(0, page - _navCapacity + 1), page);
            LayoutNav();
        }

        private Page[] Navigation() => VisiblePages().Where(p => string.IsNullOrEmpty(_query)
            || PageName(p).Contains(_query, StringComparison.CurrentCultureIgnoreCase)
            || p == Page.Forage && IsVisible(Page.Routes) && PageName(Page.Routes).Contains(_query, StringComparison.CurrentCultureIgnoreCase)
            || p.ToString().Contains(_query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => ModEntry.Config.PinnedPages.Contains(p.ToString())).ToArray();

        private void LayoutNav()
        {
            var visible = Navigation();
            _navFirst = Math.Clamp(_navFirst, 0, Math.Max(0, visible.Length - _navCapacity));
            _navRects.Clear();
            for (int i = 0; i < TabCount; i++)
            {
                int slot = Array.IndexOf(visible, (Page)i) - _navFirst;
                _navRects.Add(slot >= 0 && slot < _navCapacity
                    ? new Rectangle(_navViewport.X, _navViewport.Y + slot * 46, _navViewport.Width, 42) : Rectangle.Empty);
            }
        }

        private void SelectPage(Page page)
        {
            if (_page == page || !IsVisible(page))
                return;

            EndText();
            _query = "";
            CancelPicker();
            _catalog = null;
            _storageTab = 0;
            _page = _lastPage = page;
            _settingsFirst = 0;
            _drop = null;
            _slider = null;
            _capture = null;
            LayoutSettings(_page == Page.Fishing ? _fishSettingsArea : _normalSettingsArea);
            RevealPage();
            LoadPage();
            Game1.playSound("smallSelect");
        }

        private void DrawNav(SpriteBatch b)
        {
            for (int i = 0; i < _navRects.Count; i++)
            {
                Rectangle rect = _navRects[i];
                if (rect.IsEmpty)
                    continue;
                bool active = (int)(_page == Page.Routes ? Page.Forage : _page) == i;
                bool hover = rect.Contains(Game1.getMouseX(), Game1.getMouseY());

                b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X + 2, rect.Y + 3, rect.Width, rect.Height), new Color(117, 61, 24) * .66f);
                WoodButton(b, rect, active ? new Color(255, 235, 159) : hover ? new Color(255, 222, 166) : new Color(243, 171, 106));
                Rectangle inside = new(rect.X + 6, rect.Y + 5, rect.Width - 12, rect.Height - 10);
                Color rim = active ? new Color(255, 250, 196) : new Color(255, 194, 129);
                b.Draw(Game1.fadeToBlackRect, new Rectangle(inside.X, inside.Y, inside.Width, 2), rim);
                b.Draw(Game1.fadeToBlackRect, new Rectangle(inside.X, inside.Bottom - 2, inside.Width, 2), rim);
                string label = (ModEntry.Config.PinnedPages.Contains(((Page)i).ToString()) ? "+ " : "") + PageName((Page)i);
                Rectangle shadow = rect;
                shadow.Offset(1, 2);
                Label(b, shadow, label, new Color(109, 46, 16));
                Label(b, rect, label, new Color(255, 247, 214));
            }
        }

        private Rectangle RoutesButton => new(_refreshRect.X - 138, _refreshRect.Y, 130, _refreshRect.Height);

        private void DrawFooter(SpriteBatch b)
        {
            var hint = new Rectangle(ContentLeft, _saveNow.Y, xPositionOnScreen + width - Pad - ContentLeft, _saveNow.Height);
            if (IsSettingsPage)
            {
                DrawSettingCard(b, hint, true);
                string key = _page switch
                {
                    Page.SmartTools when ModEntry.Instance.Helper.ModRegistry.IsLoaded(SmartToolSelection.OtherToolModId) => "smart-tools.other-mod",
                    Page.Fishing => "fish.auto.hint",
                    Page.Recycle => "bin.hint",
                    Page.Backpack => "bag.hint",
                    Page.Storage => "box.hint",
                    Page.Saving => "save.status",
                    Page.Coverage => "field.legend",
                    Page.Preferences => "prefs.hint",
                    Page.Chains => "chain.safety",
                    Page.Restriction => RestrictionPolicy.Locked ? "restriction.lock-hint" : "restriction.pick-hint",
                    Page.WorldMap => RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) ? "restriction.map" : "world-map.hint",
                    Page.ToolMotion => "tool-motion.hint",
                    _ => "settings.saved-immediately"
                };
                string status = _page switch
                {
                    Page.Saving => "  " + CheckpointSave.Status(),
                    Page.Recycle => $"  {InventoryAid.Recoverable.Count()}/{InventoryAid.BinLimit}",
                    _ => ""
                };
                LabelLeft(b, hint, Text(key) + status, Game1.textColor, 16);
                return;
            }
            if (_page != Page.Forage)
                return;

            DrawButton(b, _refreshRect, Text("ui.refresh"));
            if (IsVisible(Page.Routes)) DrawButton(b, RoutesButton, PageName(Page.Routes));
            hint.Width = (IsVisible(Page.Routes) ? RoutesButton.X : _refreshRect.X) - ContentLeft - 12;
            DrawSettingCard(b, hint, true);
            LabelLeft(b, hint,
                RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) ? Text("restriction.map")
                    : _travelNotice ?? Text(ModEntry.Config.MapWarp ? "map.hint"
                    : ModEntry.Config.ForageWarp ? "travel.hint" : "travel.disabled"), Game1.textColor, 6);
        }

        private void DrawForagePage(SpriteBatch b)
        {
            DrawToolbar(b);

            Box(b, _mapRect.X - 4, _mapRect.Y - 4, _mapRect.Width + 8, _mapRect.Height + 8, Game1.menuTexture, Color.White);
            b.Draw(Game1.fadeToBlackRect, _mapRect, new Color(26, 28, 24));

            if (_mapTexture != null && !_mapTexture.IsDisposed)
            {
                Rectangle dest = MapDestination();
                DrawCropped(b, _mapTexture, dest, _mapRect, Color.White);
                DrawMarkers(b, dest);
                DrawPlayerMark(b, dest);
                DrawGoal(b, dest);
            }
            else
                Label(b, _mapRect, Text("map.no-preview"), Color.White * 0.85f);

            // 地图名 + 缩放比例，压在地图左上角
            string title = MapTitle();
            Rectangle pill = MapTitleBounds(title);
            Panel(b, pill, new Color(238, 216, 168));
            Label(b, pill, title, new Color(70, 40, 16));

            DrawList(b);
        }

        private Rectangle MapTitleBounds(string title)
        {
            Vector2 size = Game1.smallFont.MeasureString(title);
            return new Rectangle(_mapRect.X + 6, _mapRect.Y + 6,
                Math.Min(_mapRect.Width - 12, (int)size.X + 16), (int)size.Y + 6);
        }

        private string MapTitle() => (string.IsNullOrEmpty(_mapTitle) ? Text("ui.map") : _mapTitle) + $"  {(int)(_zoom * 100f)}%";

        private void DrawToolbar(SpriteBatch b)
        {
            DrawButton(b, _prevLocRect, "<");
            DrawButton(b, _nextLocRect, ">");
            DrawButton(b, _hereRect, Text("ui.here"));
            DrawButton(b, _mapsButton, Text(_showDirectory ? "map.list.forage" : "map.list.maps"));
            if (!RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) && _mapWarpCheck.Right + 100 < _forageCheckRect.Left)
                DrawCheck(b, _mapWarpCheck, ModEntry.Config.MapWarp, Text("map.switch"), _mapWarpCheck.Right + 6, null);

            if (!RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking))
            {
                DrawCheck(b, _forageCheckRect, _showForage, Text("ui.forage"), _forageLabelX, null);
                DrawCheck(b, _debrisCheckRect, _showDebris, Text("ui.debris"), _debrisLabelX, null);
            }
        }

        private void DrawCheck(SpriteBatch b, Rectangle box, bool value, string label, int labelX, string tooltip, bool enabled = true)
        {
            Rectangle glyph = value ? OptionsCheckbox.sourceRectChecked : OptionsCheckbox.sourceRectUnchecked;
            b.Draw(Game1.mouseCursors, box, glyph, enabled ? Color.White : Color.White * .55f);

            Vector2 size = Game1.smallFont.MeasureString(label);
            Color color = !enabled ? Game1.textColor * 0.4f : value ? Game1.textColor : Game1.textColor * 0.5f;
            b.DrawString(Game1.smallFont, label, new Vector2(labelX, box.Center.Y - size.Y / 2f + 1), color);
        }

        private void DrawMarkers(SpriteBatch b, Rectangle dest)
        {
            if (_mapLocation == null || _locTilesW <= 0)
                return;

            foreach (ForageEntry entry in _entries)
            {
                if (!ReferenceEquals(entry.Location, _mapLocation))
                    continue;

                if (entry.IsDebris ? !_showDebris : !_showForage)
                    continue;

                Rectangle rect = MarkerBounds(dest, entry);
                if (IsMarkerVisible(rect))
                    DrawMarker(b, rect, entry);
            }
        }

        private bool IsMarkerVisible(Rectangle rect)
        {
            rect.Inflate(1, 1);
            return _mapRect.Contains(rect);
        }

        private Rectangle MarkerBounds(Rectangle dest, ForageEntry entry)
        {
            float cx = dest.X + (entry.TileX + .5f) / _locTilesW * dest.Width;
            float cy = dest.Y + (entry.TileY + .5f) / _locTilesH * dest.Height;
            int size = (int)MathHelper.Clamp(20f * MathF.Sqrt(_zoom), 18, 34);
            return new Rectangle((int)cx - size / 2, (int)cy - size / 2, size, size);
        }

        private void DrawMarker(SpriteBatch b, Rectangle rect, ForageEntry entry)
        {
            int x = rect.X, y = rect.Y, size = rect.Width;

            b.Draw(entry.Texture, new Rectangle(x, y, size, size), entry.SourceRect, entry.IsDebris ? Color.White * 0.75f : Color.White);
        }

        private void DrawPlayerMark(SpriteBatch b, Rectangle dest)
        {
            if (_mapLocation == null || _locTilesW <= 0)
                return;
            if (Game1.player == null || !ReferenceEquals(Game1.player.currentLocation, _mapLocation))
                return;

            Vector2 tile = Game1.player.Tile;
            float cx = dest.X + (tile.X + 0.5f) / _locTilesW * dest.Width;
            float cy = dest.Y + (tile.Y + 0.5f) / _locTilesH * dest.Height;
            var outer = Rectangle.Intersect(new Rectangle((int)cx - 5, (int)cy - 5, 10, 10), _mapRect);
            var inner = Rectangle.Intersect(new Rectangle((int)cx - 3, (int)cy - 3, 6, 6), _mapRect);
            if (outer.Width > 0 && outer.Height > 0)
                b.Draw(Game1.fadeToBlackRect, outer, new Color(30, 90, 150));
            if (inner.Width > 0 && inner.Height > 0)
                b.Draw(Game1.fadeToBlackRect, inner, new Color(120, 200, 255));
        }

        private void DrawList(SpriteBatch b)
        {
            Box(b, _listRect.X - 4, _listRect.Y - 4, _listRect.Width + 8, _listRect.Height + 8, Game1.menuTexture, Color.White);
            b.Draw(Game1.fadeToBlackRect, _listRect, new Color(252, 246, 222));

            int start = _listPage * _perPage;
            int end = Math.Min(_rows.Count, start + _perPage);

            for (int i = start; i < end; i++)
            {
                Row row = _rows[i];
                Rectangle rowRect = ForageRowBounds(i - start);
                if (row.Entry != null && rowRect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                    b.Draw(Game1.fadeToBlackRect, rowRect, FillActive);

                if (row.Header)
                {
                    bool selected = row.Loc != null && ReferenceEquals(row.Loc, _mapLocation);
                    b.Draw(Game1.fadeToBlackRect, rowRect,
                        selected ? new Color(206, 162, 92) : new Color(232, 210, 158));

                    LabelLeft(b, RowTextBounds(rowRect, row.Extra), row.Text, new Color(96, 52, 24), 8);

                    if (!string.IsNullOrEmpty(row.Extra))
                        LabelRight(b, rowRect, row.Extra, Game1.textColor * 0.7f, 8);
                    continue;
                }

                if (row.Entry == null)
                {
                    LabelLeft(b, rowRect, row.Text, Game1.textColor * 0.8f, 10);
                    continue;
                }

                b.Draw(row.Entry.Texture, new Rectangle(rowRect.X + 14, rowRect.Y + 4, 24, 24), row.Entry.SourceRect,
                    row.Entry.IsDebris ? Color.White * 0.8f : Color.White);

                LabelLeft(b, RowTextBounds(new Rectangle(rowRect.X + 46, rowRect.Y, rowRect.Width - 46, rowRect.Height), row.Extra), row.Text, Game1.textColor, 0);
                LabelRight(b, rowRect, row.Extra, Game1.textColor * 0.65f, 8);
            }

            DrawButton(b, _listPrevious, "<", _listPage > 0);
            DrawButton(b, _listNext, ">", _listPage < PageCount - 1);
            Label(b, new Rectangle(_listPrevious.Right + 4, _listPrevious.Y,
                _listNext.X - _listPrevious.Right - 8, _listPrevious.Height),
                $"{_listPage + 1}/{PageCount} · {LocationCount} {Text("ui.locations")}", Game1.textColor);
        }

        private Rectangle ForageRowBounds(int visibleRow) =>
            new Rectangle(_listRect.X + 2, _listRect.Y + 6 + visibleRow * RowH, _listRect.Width - 4, RowH - 4);

        private static Rectangle RowTextBounds(Rectangle row, string rightText)
        {
            row.Width = Math.Max(1, row.Width - (int)Game1.smallFont.MeasureString(rightText ?? "").X - 18);
            return row;
        }

        private Row ForageRowAt(int x, int y)
        {
            int start = _listPage * _perPage;
            for (int i = 0; i < _perPage && start + i < _rows.Count; i++)
            {
                if (ForageRowBounds(i).Contains(x, y))
                    return _rows[start + i];
            }
            return null;
        }

        // ---------------- 钓鱼设置 ----------------

        private void DrawFishingTabs(SpriteBatch b)
        {
            bool auto = !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing);
            bool rewards = !RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards);
            if (!auto && !rewards)
            {
                DrawNotes(b, ContentLeft + 12, _fishAutomationButton.Y + 8, Text("restriction.fish"));
                return;
            }
            if (auto)
                DrawButton(b, _fishAutomationButton, Text("fish.auto.tab"));
            if (rewards)
                DrawButton(b, _fishRewardsButton, Text("fish.rewards.tab"));
            if (auto && (_fishAutomation || !rewards))
                DrawSettings(b);
            else
                DrawFishingPage(b);
        }

        private void DrawFishingPage(SpriteBatch b)
        {
            ModConfig cfg = ModEntry.Config ?? new ModConfig();
            int left = ContentLeft;

            int panelWidth = _fishListRect.Left - left - 16;
            FlatCard(b, new Rectangle(left, _toggleRect.Y - 18, panelWidth, 184));
            DrawCheck(b, _toggleRect, cfg.Enabled, Text("ui.adjust-catch"), _toggleRect.Right + 8, null);
            DrawValueRow(b, left + 16, _minusRect.X - left - 16, Text("ui.count"),
                _minusRect, _countBoxRect, _plusRect, cfg.FishCount.ToString(), true);

            string current = string.IsNullOrWhiteSpace(cfg.TargetFish) ? Text("ui.random") : cfg.TargetFish;
            LabelLeft(b, new Rectangle(left + 16, _minusRect.Bottom + 18, panelWidth - 32, 30),
                Text("ui.target") + current, Game1.textColor, 0);

            // 鱼种列表
            Box(b, _fishListRect.X - 4, _fishListRect.Y - 4, _fishListRect.Width + 8, _fishListRect.Height + 8, Game1.menuTexture, Color.White);
            b.Draw(Game1.fadeToBlackRect, _fishListRect, new Color(252, 246, 222));

            List<FishChoice> fish = GetFishChoices();
            int perPage = Math.Max(1, (_fishListRect.Height - 72) / FishRowH);
            int pages = Math.Max(1, (fish.Count + perPage) / perPage);
            _fishPage = MathHelper.Clamp(_fishPage, 0, pages - 1);

            string head = $"{Text("ui.fish")} {fish.Count} · {_fishPage + 1}/{pages}";
            b.DrawString(Game1.smallFont, head, new Vector2(_fishListRect.X + 10, _fishListRect.Y + 6), Game1.textColor * 0.75f);

            int start = _fishPage * perPage;
            for (int row = 0; row < perPage; row++)
            {
                int index = start + row;
                Rectangle rowRect = new Rectangle(_fishListRect.X + 2, _fishListRect.Y + 32 + row * FishRowH, _fishListRect.Width - 4, FishRowH - 4);

                if (index == 0)
                {
                    if (string.IsNullOrWhiteSpace(cfg.TargetFish))
                        b.Draw(Game1.fadeToBlackRect, rowRect, new Color(232, 210, 158));

                    LabelLeft(b, rowRect, Text("ui.random-fish"), Game1.textColor, 10);
                    continue;
                }

                int fishIndex = index - 1;
                if (fishIndex >= fish.Count)
                    break;

                FishChoice choice = fish[fishIndex];
                bool isCurrent = string.Equals(cfg.TargetFish, choice.Name, StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(cfg.TargetFish, choice.Id, StringComparison.OrdinalIgnoreCase);

                if (isCurrent)
                    b.Draw(Game1.fadeToBlackRect, rowRect, new Color(226, 190, 118));

                b.Draw(choice.Texture, new Rectangle(rowRect.X + 10, rowRect.Y + 4, 24, 24), choice.Source, Color.White);
                LabelLeft(b, new Rectangle(rowRect.X + 42, rowRect.Y, rowRect.Width - 42, rowRect.Height), choice.Name, Game1.textColor, 0);
            }

            DrawButton(b, _fishPrevRect, "<", _fishPage > 0);
            DrawButton(b, _fishNextRect, ">", _fishPage < pages - 1);
        }

        private static List<FishChoice> GetFishChoices()
        {
            if (_fishChoices != null)
                return _fishChoices;

            var list = new List<FishChoice>();
            try
            {
                foreach (var pair in Game1.objectData)
                {
                    ParsedItemData data;
                    try
                    {
                        data = ItemRegistry.GetData(pair.Key);
                    }
                    catch
                    {
                        continue;
                    }

                    if (data == null)
                        continue;

                    bool fish = ModEntry.IsFish(data);
                    if (!fish)
                        continue;

                    Texture2D texture = data.GetTexture();
                    if (texture == null)
                        continue;

                    list.Add(new FishChoice
                    {
                        Name = string.IsNullOrEmpty(data.DisplayName) ? data.InternalName : data.DisplayName,
                        Id = data.QualifiedItemId,
                        Texture = texture,
                        Source = data.GetSourceRect(0, null)
                    });
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Monitor.Log($"读取鱼类列表失败：{ex.Message}", StardewModdingAPI.LogLevel.Warn);
            }

            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
            _fishChoices = list;
            return list;
        }

        // ---------------- 怪物调整 ----------------

        private void DrawMonsterPage(SpriteBatch b)
        {
            ModConfig cfg = ModEntry.Config ?? new ModConfig();
            int left = ContentLeft;
            int right = xPositionOnScreen + width - Pad;
            bool on = cfg.MonsterTweaks;
            var card = new Rectangle(left, _monsterToggleRect.Bottom + 12, 430, 180);

            DrawCheck(b, _monsterToggleRect, on, Text("ui.adjust-monsters"), _monsterToggleRect.Right + 10, null);
            FlatCard(b, card);

            DrawPercentRow(b, left + 16, 220, Text("ui.loot"), _lootMinusRect, _lootBoxRect, _lootPlusRect, cfg.MonsterLootPercent, on);
            DrawPercentRow(b, left + 16, 220, Text("ui.rare"), _rareMinusRect, _rareBoxRect, _rarePlusRect, cfg.MonsterRarePercent, on);
            DrawPercentRow(b, left + 16, 220, Text("ui.spawn"), _spawnMinusRect, _spawnBoxRect, _spawnPlusRect, cfg.MonsterSpawnPercent, on);

            int noteX = right - card.Right > 250 ? card.Right + 24 : left;
            int noteY = noteX == left ? card.Bottom + 20 : card.Y + 12;
            DrawNotes(b, noteX, noteY,
                Text("ui.drop-hint"),
                Text("ui.spawn-hint"));
        }

        /// <summary>一行「标签 [-] 数值% [+]，总开关关掉时整体变灰。</summary>
        private void DrawPercentRow(SpriteBatch b, int left, int labelW, string label,
            Rectangle minus, Rectangle box, Rectangle plus, int value, bool enabled)
        {
            DrawValueRow(b, left, labelW, label, minus, box, plus, value + "%", enabled);
        }

        private void DrawValueRow(SpriteBatch b, int left, int labelW, string label,
            Rectangle minus, Rectangle box, Rectangle plus, string text, bool enabled)
        {
            LabelLeft(b, new Rectangle(left, minus.Y, labelW, minus.Height), label,
                enabled ? Game1.textColor : Game1.textColor * 0.5f, 0);

            DrawButton(b, minus, "-", enabled);
            Panel(b, box, enabled ? Fill : new Color(232, 224, 202));
            Label(b, box, text, enabled ? Game1.textColor : Game1.textColor * 0.5f);
            DrawButton(b, plus, "+", enabled);
        }

        // ---------------- 植物生长 ----------------

        private void DrawCropPage(SpriteBatch b)
        {
            ModConfig cfg = ModEntry.Config ?? new ModConfig();
            int left = ContentLeft;
            bool on = cfg.CropTweaks;

            DrawCheck(b, _cropToggleRect, on, Text("ui.adjust-growth"), _cropToggleRect.Right + 10, null);

            DrawPlantCard(b, _cropCard, Text("ui.crops"), Text("ui.ripen-days"), cfg.CropGrowthDays, on,
                _cropDaysMinusRect, _cropDaysBoxRect, _cropDaysPlusRect, _stageRect, _ripenRect);
            DrawCheck(b, _seasonToggleRect, cfg.AnySeasonCrops, Text("ui.season"), _seasonToggleRect.Right + 8, null, on);

            DrawPlantCard(b, _treeCard, Text("ui.trees"), Text("ui.tree-days"), cfg.TreeGrowthDays, on,
                _treeDaysMinusRect, _treeDaysBoxRect, _treeDaysPlusRect, _treeStageRect, _treeRipenRect);
            DrawPlantCard(b, _fruitCard, Text("ui.fruit"), Text("ui.fruit-days"), cfg.FruitTreeGrowthDays, on,
                _fruitDaysMinusRect, _fruitDaysBoxRect, _fruitDaysPlusRect, _fruitStageRect, _fruitRipenRect);

            DrawNotes(b, left, _plantNoteY,
                Text("ui.days-hint"),
                Text("ui.blocked"));
        }

        private void DrawPlantCard(SpriteBatch b, Rectangle card, string title, string label, int days, bool enabled,
            Rectangle minus, Rectangle value, Rectangle plus, Rectangle advance, Rectangle ripen)
        {
            FlatCard(b, card);
            var titleBand = new Rectangle(card.X + 5, card.Y + 5, card.Width - 10, 34);
            b.Draw(Game1.fadeToBlackRect, titleBand, new Color(233, 191, 129));
            LabelLeft(b, titleBand, title, Game1.textColor, 11);
            LabelLeft(b, new Rectangle(card.X + 16, titleBand.Bottom + 6, card.Width - 32, 30),
                label, enabled ? Game1.textColor : Game1.textColor * .5f, 0);

            DrawButton(b, minus, "-", enabled);
            Panel(b, value, Fill);
            Label(b, value, days <= 0 ? Text("ui.normal") : $"{days} {Text("ui.days")}", enabled ? Game1.textColor : Game1.textColor * .5f);
            DrawButton(b, plus, "+", enabled);
            DrawButton(b, advance, Text("ui.advance"), enabled);
            DrawButton(b, ripen, Text("ui.ripen"), enabled);
        }

        private void FlatCard(SpriteBatch b, Rectangle bounds)
        {
            Box(b, bounds.X, bounds.Y, bounds.Width, bounds.Height, Game1.menuTexture, Color.White);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(bounds.X + 5, bounds.Y + 5, bounds.Width - 10, bounds.Height - 10),
                new Color(248, 222, 174));
        }

        private void DrawNotes(SpriteBatch b, int left, int y, params string[] lines)
        {
            int right = xPositionOnScreen + width - Pad;
            int bottom = yPositionOnScreen + height - Pad;
            foreach (string line in lines)
            {
                string text = Game1.parseText(line, Game1.smallFont, right - left);
                int lineHeight = (int)Math.Ceiling(Game1.smallFont.MeasureString(text).Y);
                if (y + lineHeight > bottom)
                    break;

                b.DrawString(Game1.smallFont, text, new Vector2(left, y), Game1.textColor * .82f);
                y += lineHeight + 8;
            }
        }

        private void LayoutHelp(Rectangle body)
        {
            _helpBody = body;
            _helpPrevious = new Rectangle(body.X, body.Bottom + 9, 34, 32);
            _helpNext = new Rectangle(body.Right - 34, body.Bottom + 9, 34, 32);
            _helpTopicWidth = Math.Clamp(body.Width / 4, 110, 158);
            int textWidth = Math.Max(1, body.Width - _helpTopicWidth - 26);
            var translation = ModEntry.Instance.Helper.Translation;
            string KeyName(string key) => key switch
            {
                "MouseX1" => translation.Get("help.key.mouse-x1"),
                "MouseX2" => translation.Get("help.key.mouse-x2"),
                "LeftAlt" => translation.Get("help.key.left-alt"),
                _ => key
            };
            var tokens = new
            {
                menuKey = KeyName(ModEntry.Config.MenuKey.ToString()),
                chainKey = KeyName(ModEntry.Config.ChainModifier.ToString())
            };
            var help = new[] { "menu", "prefs", "forage", "world-map", "travel", "fishing", "rewards", "monsters", "crops", "save", "passage",
                "chains", "guards", "smart-tools", "tool-motion", "drift", "inspection", "coverage", "routes", "places", "reminders", "backpack", "recycle", "storage", "blackhole", "stop", "restriction" };
            _helpRows = help.Where(key => key switch
                {
                    "fishing" => !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing),
                    "rewards" => !RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards),
                    "forage" or "routes" => IsVisible(Page.Routes),
                    "travel" => !RestrictionPolicy.Blocks(RestrictedFeature.MapTravel),
                    "world-map" => !RestrictionPolicy.Blocks(RestrictedFeature.WorldMapRegions),
                    "guards" => IsVisible(Page.Chains),
                    "tool-motion" => !RestrictionPolicy.Blocks(RestrictedFeature.MouseFacing),
                    "drift" => !RestrictionPolicy.Blocks(RestrictedFeature.ToolMovement),
                    "inspection" => IsVisible(Page.Inspection),
                    "coverage" => IsVisible(Page.Coverage),
                    "places" => IsVisible(Page.Places),
                    "recycle" => IsVisible(Page.Recycle),
                    "backpack" => IsVisible(Page.Backpack),
                    "storage" => IsVisible(Page.Storage),
                    "blackhole" => IsVisible(Page.BlackHole),
                    "reminders" => IsVisible(Page.Reminders),
                    "stop" => Bindings().Any(b => b.Title == Text("keys.stop") || b.Title == Text("keys.pause")),
                    "monsters" => IsVisible(Page.Monsters),
                    "crops" => IsVisible(Page.Crops),
                    "save" => IsVisible(Page.Saving),
                    "passage" => IsVisible(Page.Passage),
                    "chains" => IsVisible(Page.Chains),
                    "smart-tools" => IsVisible(Page.SmartTools),
                    _ => true
                })
                .Select(key =>
                {
                    string topic = translation.Get($"help.{key}.title");
                    string message = translation.Get($"help.{key}.text", tokens);
                    string text = Game1.parseText(message, Game1.smallFont, textWidth);
                    return new HelpRow(topic, text, (int)Math.Ceiling(Game1.smallFont.MeasureString(text).Y) + 14);
                })
                .ToArray();

            _helpLastStart = _helpRows.Length - 1;
            int remaining = body.Height - _helpRows[_helpLastStart].Height;
            while (_helpLastStart > 0 && remaining >= _helpRows[_helpLastStart - 1].Height)
                remaining -= _helpRows[--_helpLastStart].Height;
            _helpFirst = Math.Min(_helpFirst, _helpLastStart);
        }

        private void DrawHelp(SpriteBatch b)
        {
            int y = _helpBody.Top;
            int index = _helpFirst;
            while (index < _helpRows.Length)
            {
                HelpRow row = _helpRows[index];
                if (y + row.Height > _helpBody.Bottom)
                    break;

                var rowRect = new Rectangle(_helpBody.X, y, _helpBody.Width, row.Height);
                var topic = new Rectangle(rowRect.X, rowRect.Y, _helpTopicWidth, rowRect.Height);
                b.Draw(Game1.fadeToBlackRect, rowRect, index % 2 == 0 ? new Color(248, 222, 174) : Fill);
                b.Draw(Game1.fadeToBlackRect, topic, new Color(233, 191, 129));
                LabelLeft(b, topic, row.Topic, Game1.textColor, 10);
                b.DrawString(Game1.smallFont, row.Text, new Vector2(topic.Right + 12, y + 7), Game1.textColor);
                y += row.Height;
                index++;
            }

            if (_helpLastStart == 0)
                return;

            DrawButton(b, _helpPrevious, "<", _helpFirst > 0);
            DrawButton(b, _helpNext, ">", _helpFirst < _helpLastStart);
            var counter = new Rectangle(_helpPrevious.Right + 4, _helpPrevious.Y,
                _helpNext.X - _helpPrevious.Right - 8, _helpPrevious.Height);
            Label(b, counter, $"{_helpFirst + 1}-{index} / {_helpRows.Length}", Game1.textColor);
        }

        private void MoveHelp(int direction)
        {
            _helpFirst = Math.Clamp(_helpFirst + direction, 0, _helpLastStart);
        }

        // ---------------- 小工具 ----------------

        private void Box(SpriteBatch b, int x, int y, int width, int height, Texture2D texture, Color tint)
        {
            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60), x, y, width, height, tint);
        }

        /// <summary>
        /// 小控件用的实心面板：2 像素棕描边 + 米色内衬 + 顶部高光。
        /// 不用九宫格木板，因为它的边框很粗，小尺寸会把内衬和文字挤掉。
        /// </summary>
        private void Panel(SpriteBatch b, Rectangle rect, Color fill)
        {
            b.Draw(Game1.fadeToBlackRect, rect, LineBrown);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4), fill);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, 1), LineLight * 0.85f);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X + 2, rect.Bottom - 3, rect.Width - 4, 1), LineBrown * 0.35f);
        }

        private static void DrawSettingCard(SpriteBatch b, Rectangle bounds, bool gold = false)
        {
            void Bevel(Rectangle rect, Color tint)
            {
                const int cut = 7;
                b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X + cut, rect.Y, rect.Width - cut * 2, rect.Height), tint);
                b.Draw(Game1.fadeToBlackRect, new Rectangle(rect.X, rect.Y + cut, rect.Width, rect.Height - cut * 2), tint);
            }

            Rectangle shadow = bounds;
            shadow.Offset(2, 3);
            Bevel(shadow, new Color(140, 77, 33) * .55f);
            Bevel(bounds, new Color(202, 146, 78));
            Rectangle face = bounds;
            face.Inflate(-2, -2);
            Bevel(face, gold ? new Color(255, 221, 141) : new Color(255, 236, 189));
            b.Draw(Game1.fadeToBlackRect, new Rectangle(face.X + 8, face.Y, face.Width - 16, 2),
                new Color(255, 248, 213));
        }
        /// <summary>文字在矩形内水平、垂直都居中。</summary>
        private void Label(SpriteBatch b, Rectangle rect, string text, Color color)
        {
            float scale = Math.Clamp((rect.Width - 12) / Math.Max(1, Game1.smallFont.MeasureString(text).X), .74f, 1f);
            text = FitText(text, (int)((rect.Width-8) / scale));
            Vector2 size = Game1.smallFont.MeasureString(text)*scale;
            b.DrawString(Game1.smallFont, text, rect.Center.ToVector2() - size / 2f + Vector2.UnitY,
                color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0);
        }

        private void LabelLeft(SpriteBatch b, Rectangle rect, string text, Color color, int padX)
        {
            text = FitText(text, rect.Width - 2 * padX - 4);
            Vector2 size = Game1.smallFont.MeasureString(text);
            b.DrawString(Game1.smallFont, text,
                new Vector2(rect.X + padX, rect.Center.Y - size.Y / 2f + 1), color);
        }

        private void LabelRight(SpriteBatch b, Rectangle rect, string text, Color color, int padX)
        {
            text = FitText(text, rect.Width - 2 * padX - 4);
            Vector2 size = Game1.smallFont.MeasureString(text);
            b.DrawString(Game1.smallFont, text,
                new Vector2(rect.Right - padX - size.X, rect.Center.Y - size.Y / 2f + 1), color);
        }

        private static string FitText(string text, int maxWidth)
        {
            if (Game1.smallFont.MeasureString(text).X <= maxWidth)
                return text;
            for (int length = text.Length - 1; length > 0; length--)
            {
                string shortened = text[..length] + "...";
                if (Game1.smallFont.MeasureString(shortened).X <= maxWidth)
                    return shortened;
            }
            return "";
        }

        private static void DrawCropped(SpriteBatch b, Texture2D texture, Rectangle dest, Rectangle clip, Color color)
        {
            Rectangle visible = Rectangle.Intersect(dest, clip);
            if (visible.Width <= 0 || visible.Height <= 0)
                return;

            float sx = texture.Width / (float)dest.Width;
            float sy = texture.Height / (float)dest.Height;

            Rectangle src = new Rectangle(
                (int)((visible.X - dest.X) * sx),
                (int)((visible.Y - dest.Y) * sy),
                (int)MathF.Ceiling(visible.Width * sx),
                (int)MathF.Ceiling(visible.Height * sy));

            src = Rectangle.Intersect(src, new Rectangle(0, 0, texture.Width, texture.Height));
            if (src.Width <= 0 || src.Height <= 0)
                return;

            b.Draw(texture, visible, src, color);
        }

        private static void WoodButton(SpriteBatch batch, Rectangle bounds, Color tint)
        {
            drawTextureBox(batch, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                bounds.X, bounds.Y, bounds.Width, bounds.Height, tint, .53f, false);
        }

        private void DrawButton(SpriteBatch b, Rectangle rect, string text, bool enabled = true)
        {
            bool hover = enabled && rect.Contains(Game1.getMouseX(), Game1.getMouseY());
            WoodButton(b, rect, !enabled ? new Color(191, 171, 148) : hover ? Color.White : new Color(252, 222, 183));
            Label(b, rect, text, enabled ? Game1.textColor : Game1.textColor * 0.45f);
        }

        // ---------------- 输入 ----------------

        private void SaveConfig()
        {
            try
            {
                Preferences.Save();
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Monitor.Log($"保存配置失败：{ex.Message}", StardewModdingAPI.LogLevel.Warn);
            }
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound);
            if (!ReferenceEquals(Game1.activeClickableMenu, this))
                return;

            if (ClickExtra(x,y)) return;
            if (ClickDrop(x, y))
                return;
            if (_saveNow.Contains(x, y) && !RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave) && ModEntry.Config.QuickSave)
            {
                CheckpointSave.Confirm(this);
                return;
            }

            for (int i = 0; i < _navRects.Count; i++)
            {
                if (_navRects[i].Contains(x, y))
                {
                    SelectPage((Page)i);
                    return;
                }
            }

            if (_page == Page.Forage && IsVisible(Page.Routes) && RoutesButton.Contains(x,y))
            {
                SelectPage(Page.Routes);
                return;
            }
            if (_page == Page.Routes && _refreshRect.Contains(x,y)) { SelectPage(Page.Forage); return; }
            if (IsJournal) { JournalClick(x,y,false); return; }
            if (_page == Page.Forage && _refreshRect.Contains(x, y))
            {
                Rebuild();
                Game1.playSound("shwip");
                return;
            }

            if (_page == Page.Forage)
                HandleForageClick(x, y);
            else if (_page == Page.Fishing)
                HandleFishingClick(x, y);
            else if (_page == Page.Monsters && IsVisible(Page.Monsters))
                HandleMonsterClick(x, y);
            else if (_page == Page.Crops && IsVisible(Page.Crops))
                HandleCropClick(x, y);
            else if (_page == Page.Help)
            {
                if (_helpPrevious.Contains(x, y))
                    MoveHelp(-1);
                else if (_helpNext.Contains(x, y))
                    MoveHelp(1);
            }
            else if (IsSettingsPage)
                ClickSettings(x, y);
            else if (_page == Page.Hotkeys)
                ClickBinding(x, y);
        }

        private void HandleMonsterClick(int x, int y)
        {
            ModConfig cfg = ModEntry.Config;
            if (cfg == null)
                return;

            if (_monsterToggleRect.Contains(x, y))
            {
                cfg.MonsterTweaks = !cfg.MonsterTweaks;
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            // 总开关关着时下面三行是灰的，点了也不改，免得以为没生效
            if (!cfg.MonsterTweaks)
                return;

            if (StepPercent(cfg, x, y, _lootMinusRect, _lootPlusRect, MonsterTweaks.LootStep, MonsterTweaks.LootMin, MonsterTweaks.LootMax,
                    v => cfg.MonsterLootPercent = v, cfg.MonsterLootPercent))
                return;

            if (StepPercent(cfg, x, y, _rareMinusRect, _rarePlusRect, MonsterTweaks.RareStep, MonsterTweaks.RareMin, MonsterTweaks.RareMax,
                    v => cfg.MonsterRarePercent = v, cfg.MonsterRarePercent))
                return;

            if (StepPercent(cfg, x, y, _spawnMinusRect, _spawnPlusRect, MonsterTweaks.SpawnStep, MonsterTweaks.SpawnMin, MonsterTweaks.SpawnMax,
                    v => cfg.MonsterSpawnPercent = v, cfg.MonsterSpawnPercent))
                return;
        }

        private void HandleCropClick(int x, int y)
        {
            ModConfig cfg = ModEntry.Config;
            if (cfg == null)
                return;

            if (_cropToggleRect.Contains(x, y))
            {
                cfg.CropTweaks = !cfg.CropTweaks;
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (!cfg.CropTweaks)
                return;

            if (_seasonToggleRect.Contains(x, y))
            {
                cfg.AnySeasonCrops = !cfg.AnySeasonCrops;
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_cropDaysMinusRect.Contains(x, y) || _cropDaysPlusRect.Contains(x, y))
            {
                int delta = _cropDaysPlusRect.Contains(x, y) ? CropTweaks.DaysStep : -CropTweaks.DaysStep;
                cfg.CropGrowthDays = Math.Clamp(cfg.CropGrowthDays + delta, CropTweaks.DaysMin, CropTweaks.DaysMax);
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_stageRect.Contains(x, y))
            {
                int n = CropTweaks.AdvanceAllStages();
                Game1.playSound(n > 0 ? "harvest" : "cancel");
                ModEntry.Instance?.Monitor.Log($"[{Game1.currentLocation?.NameOrUniqueName}] 推进阶段：{n} 株作物前进了一阶。", StardewModdingAPI.LogLevel.Trace);
                return;
            }

            if (_ripenRect.Contains(x, y))
            {
                int n = CropTweaks.RipenAll();
                Game1.playSound(n > 0 ? "harvest" : "cancel");
                ModEntry.Instance?.Monitor.Log($"[{Game1.currentLocation?.NameOrUniqueName}] 全部催熟：{n} 株作物已成熟。", StardewModdingAPI.LogLevel.Trace);
                return;
            }

            if (_treeDaysMinusRect.Contains(x, y) || _treeDaysPlusRect.Contains(x, y))
            {
                int delta = _treeDaysPlusRect.Contains(x, y) ? CropTweaks.TreeDaysStep : -CropTweaks.TreeDaysStep;
                cfg.TreeGrowthDays = Math.Clamp(cfg.TreeGrowthDays + delta, 0, CropTweaks.TreeDaysMax);
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_treeStageRect.Contains(x, y))
            {
                int n = CropTweaks.AdvanceAllTreeStages();
                Game1.playSound(n > 0 ? "harvest" : "cancel");
                ModEntry.Instance?.Monitor.Log($"[{Game1.currentLocation?.NameOrUniqueName}] 野树推进阶段：{n} 棵树前进了一级。", StardewModdingAPI.LogLevel.Trace);
                return;
            }

            if (_treeRipenRect.Contains(x, y))
            {
                int n = CropTweaks.RipenAllTrees();
                Game1.playSound(n > 0 ? "harvest" : "cancel");
                ModEntry.Instance?.Monitor.Log($"[{Game1.currentLocation?.NameOrUniqueName}] 野树催熟：{n} 棵树已长成。", StardewModdingAPI.LogLevel.Trace);
                return;
            }

            if (_fruitDaysMinusRect.Contains(x, y) || _fruitDaysPlusRect.Contains(x, y))
            {
                int delta = _fruitDaysPlusRect.Contains(x, y) ? CropTweaks.FruitDaysStep : -CropTweaks.FruitDaysStep;
                cfg.FruitTreeGrowthDays = Math.Clamp(cfg.FruitTreeGrowthDays + delta, 0, CropTweaks.FruitDaysMax);
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_fruitStageRect.Contains(x, y))
            {
                int n = CropTweaks.AdvanceAllFruitTreeStages();
                Game1.playSound(n > 0 ? "harvest" : "cancel");
                ModEntry.Instance?.Monitor.Log($"[{Game1.currentLocation?.NameOrUniqueName}] 果树推进阶段：{n} 棵果树前进了一级。", StardewModdingAPI.LogLevel.Trace);
                return;
            }

            if (_fruitRipenRect.Contains(x, y))
            {
                int n = CropTweaks.RipenAllFruitTrees();
                Game1.playSound(n > 0 ? "harvest" : "cancel");
                ModEntry.Instance?.Monitor.Log($"[{Game1.currentLocation?.NameOrUniqueName}] 果树催熟：{n} 棵果树已长成。", StardewModdingAPI.LogLevel.Trace);
            }
        }

        private bool StepPercent(ModConfig cfg, int x, int y, Rectangle minus, Rectangle plus,
            int step, int min, int max, Action<int> apply, int current)
        {
            if (!minus.Contains(x, y) && !plus.Contains(x, y))
                return false;

            int delta = plus.Contains(x, y) ? step : -step;
            apply(Math.Clamp(current + delta, min, max));
            SaveConfig();
            Game1.playSound("smallSelect");
            return true;
        }

        private void HandleForageClick(int x, int y)
        {
            if (_mapsButton.Contains(x, y))
            {
                _showDirectory = !_showDirectory;
                BuildRows();
                Game1.playSound("smallSelect");
                return;
            }
            if (!RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) && _mapWarpCheck.Right + 100 < _forageCheckRect.Left && _mapWarpCheck.Contains(x, y))
            {
                ModEntry.Config.MapWarp = !ModEntry.Config.MapWarp;
                _travelNotice = null;
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }
            if (_prevLocRect.Contains(x, y))
            {
                CycleLocation(-1);
                return;
            }

            if (_nextLocRect.Contains(x, y))
            {
                CycleLocation(1);
                return;
            }

            if (_hereRect.Contains(x, y))
            {
                if (Game1.currentLocation != null)
                    ViewLocation(Game1.currentLocation);

                return;
            }

            if (!RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking) && _forageCheckRect.Contains(x, y))
            {
                _showForage = !_showForage;
                BuildRows();
                Game1.playSound("smallSelect");
                return;
            }

            if (!RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking) && _debrisCheckRect.Contains(x, y))
            {
                _showDebris = !_showDebris;
                BuildRows();
                Game1.playSound("smallSelect");
                return;
            }

            if (_mapRect.Contains(x, y) && _mapTexture != null)
            {
                _dragging = true;
                _dragLast = new Point(x, y);
                return;
            }

            if (_listPrevious.Contains(x, y) || _listNext.Contains(x, y))
            {
                _listPage = Math.Clamp(_listPage + (_listNext.Contains(x, y) ? 1 : -1), 0, PageCount - 1);
                return;
            }

            Row row = ForageRowAt(x, y);
            if (row?.Loc != null)
                ViewLocation(row.Loc);
        }

        public override void receiveRightClick(int x, int y, bool playSound = true)
        {
            if (!ReferenceEquals(Game1.activeClickableMenu,this)) return;
            if (PinPage(x,y)) return;
            if (IsJournal) { JournalClick(x,y,true); return; }
            if (_page != Page.Forage || RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) || !ReferenceEquals(Game1.activeClickableMenu, this))
                return;

            bool forageWarp = ModEntry.Config.ForageWarp;
            ForageEntry target = forageWarp ? ForageRowAt(x, y)?.Entry : null;
            Point? clickedTile = null;
            if (target == null && _mapRect.Contains(x, y) && !MapTitleBounds(MapTitle()).Contains(x, y)
                && _locTilesW > 0 && _locTilesH > 0)
            {
                Rectangle dest = MapDestination();
                if (dest.Width > 0 && dest.Height > 0 && dest.Contains(x, y))
                {
                    var point = new Vector2(x, y);
                    clickedTile = new Point((x - dest.X) * _locTilesW / dest.Width, (y - dest.Y) * _locTilesH / dest.Height);
                    if (forageWarp)
                        target = _entries.Where(e => ReferenceEquals(e.Location, _mapLocation)
                            && (e.IsDebris ? _showDebris : _showForage))
                        .Select(e => (Entry: e, Bounds: MarkerBounds(dest, e)))
                        .Where(m => m.Bounds.Contains(x, y) && IsMarkerVisible(m.Bounds))
                        .OrderBy(m => Vector2.DistanceSquared(m.Bounds.Center.ToVector2(), point))
                        .Select(m => m.Entry).FirstOrDefault();
                }
            }
            if (target == null && (!clickedTile.HasValue || !ModEntry.Config.MapWarp))
                return;

            bool canTravel = target != null
                ? ForageTravel.TryPlan(target, out var location, out Point tile, out int facing, out string message)
                : MapTravel.TryPlan(_mapLocation, clickedTile.Value, false, out location, out tile, out facing, out message);
            if (!canTravel)
            {
                _travelNotice = ModEntry.Instance.Helper.Translation.Get(message);
                if (message == "travel.gone")
                    Rebuild();
                if (playSound)
                    Game1.playSound("cancel");
                return;
            }

            exitThisMenu(playSound: false);
            Game1.warpFarmer(location, tile.X, tile.Y, facing);
        }

        private void HandleFishingClick(int x, int y)
        {
            ModConfig cfg = ModEntry.Config;
            bool auto = !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing);
            bool rewards = !RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards);
            if (cfg == null || !auto && !rewards)
                return;
            if (auto && _fishAutomationButton.Contains(x, y) || rewards && _fishRewardsButton.Contains(x, y))
            {
                _fishAutomation = _fishAutomationButton.Contains(x, y);
                _settingsFirst = 0;
                _drop = null;
                Game1.playSound("smallSelect");
                return;
            }
            if (auto && (_fishAutomation || !rewards))
            {
                ClickSettings(x, y);
                return;
            }

            if (_toggleRect.Contains(x, y))
            {
                cfg.Enabled = !cfg.Enabled;
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_minusRect.Contains(x, y))
            {
                cfg.FishCount = Math.Max(ModEntry.MinCount, cfg.FishCount - 1);
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_plusRect.Contains(x, y))
            {
                cfg.FishCount = Math.Min(ModEntry.MaxCount, cfg.FishCount + 1);
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            if (_fishPrevRect.Contains(x, y))
            {
                _fishPage = Math.Max(0, _fishPage - 1);
                Game1.playSound("shiny4");
                return;
            }

            if (_fishNextRect.Contains(x, y))
            {
                _fishPage++;
                Game1.playSound("shiny4");
                return;
            }

            if (!_fishListRect.Contains(x, y))
                return;

            List<FishChoice> fish = GetFishChoices();
            int perPage = Math.Max(1, (_fishListRect.Height - 72) / FishRowH);
            int row = (y - _fishListRect.Y - 32) / FishRowH;
            if (y < _fishListRect.Y + 32 || row >= perPage
                || (y - _fishListRect.Y - 32) % FishRowH >= FishRowH - 4)
                return;

            int index = _fishPage * perPage + row;
            if (index == 0)
            {
                cfg.TargetFish = "";
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }

            int fishIndex = index - 1;
            if (fishIndex < 0 || fishIndex >= fish.Count)
                return;

            cfg.TargetFish = fish[fishIndex].Name;
            SaveConfig();
            ModEntry.InvalidateFishIndex();
            Game1.playSound("smallSelect");
        }

        public override void receiveScrollWheelAction(int direction)
        {
            base.receiveScrollWheelAction(direction);

            int mx = Game1.getMouseX();
            int my = Game1.getMouseY();

            if (_navViewport.Contains(mx, my))
            {
                _navFirst += direction > 0 ? -1 : 1;
                LayoutNav();
                return;
            }
            if (IsJournal) { MoveJournal(direction > 0 ? -1 : 1); return; }
            if (_page == Page.Hotkeys) { _settingsFirst = Math.Clamp(_settingsFirst + (direction > 0 ? -1 : 1),0,Math.Max(0,Bindings().Length-SettingsCapacity)); return; }
            if (IsSettingsPage && (_drop != null || _settingsBody.Contains(mx, my)))
            {
                MoveSettings(direction > 0 ? -1 : 1);
                return;
            }

            if (_page == Page.Forage && _mapRect.Contains(mx, my))
            {
                ZoomAt(direction > 0 ? 1.15f : 1f / 1.15f, new Point(mx, my));
                return;
            }

            if (_page == Page.Help && _helpBody.Contains(mx, my))
            {
                MoveHelp(direction > 0 ? -1 : 1);
                return;
            }

            if (_page == Page.Fishing && !RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards) && !IsSettingsPage && _fishListRect.Contains(mx, my))
            {
                _fishPage = Math.Max(0, _fishPage + (direction > 0 ? -1 : 1));
                return;
            }
            if (_page != Page.Forage || !_listRect.Contains(mx, my))
                return;
            if (direction > 0 && _listPage > 0)
                _listPage--;
            else if (direction < 0 && _listPage < PageCount - 1)
                _listPage++;
        }

        public override void receiveKeyPress(Keys key)
        {
            if (Editing)
            {
                if (key == Keys.Escape || key == Keys.Enter) EndText(key == Keys.Enter);
                return;
            }
            if (key == Keys.Escape)
            {
                if (_page == Page.Routes)
                    SelectPage(Page.Forage);
                else if (_pickDropdown)
                    _pickDropdown = false;
                else if (_picking != null)
                    CancelPicker();
                else if (_drop != null)
                    _drop = null;
                else
                    exitThisMenu();
                return;
            }

            if (_picking != null)
            {
                if (key is Keys.Down or Keys.Up or Keys.PageDown or Keys.PageUp)
                    ScrollPicker((key is Keys.Up or Keys.PageUp ? -1 : 1) * (key is Keys.PageDown or Keys.PageUp ? PickRows : 1));
                return;
            }

            if (key == Keys.R && IsJournal)
            {
                _mapLocations.Clear();
                LoadJournal();
                Game1.playSound("shwip");
                return;
            }
            if (key == Keys.R && _page == Page.Forage)
            {
                Rebuild();
                Game1.playSound("shwip");
                return;
            }

            if (key == Keys.Left || key == Keys.Right)
            {
                int delta = key == Keys.Right ? 1 : -1;
                if (_page == Page.Fishing && !RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards) && !IsSettingsPage)
                    _fishPage = Math.Max(0, _fishPage + delta);
                else if (_page == Page.Forage)
                    CycleLocation(delta);
                else if (_page == Page.Help)
                    MoveHelp(delta);
                return;
            }

            if (key == Keys.Up || key == Keys.Down)
            {
                int delta = key == Keys.Down ? 1 : -1;
                if (_drop != null)
                    MoveSettings(delta);
                else
                {
                    var visible = Navigation();
                    if (visible.Length == 0) return;
                    int position = Array.IndexOf(visible, _page);
                    SelectPage(visible[(position + delta + visible.Length) % visible.Length]);
                }
                return;
            }

            base.receiveKeyPress(key);
        }
    }
}












