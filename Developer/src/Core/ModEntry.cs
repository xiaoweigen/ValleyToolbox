using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.Tools;

namespace FishCatchCount
{
    /// <summary>模组配置。</summary>
    public partial class ModConfig
    {
        /// <summary>是否启用数量改写。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>每次钓上鱼的固定数量。</summary>
        public int FishCount { get; set; } = 2;

        /// <summary>
        /// 指定钓上来的鱼。可填中文名、英文名或物品 ID；留空表示不指定（按原版随机）。
        /// </summary>
        public string TargetFish { get; set; } = "";
        public bool AutoFish { get; set; }
        public bool AutoFishHook { get; set; } = true;
        public bool AutoFishCollect { get; set; } = true;
        public bool AutoFishRecast { get; set; }
        public bool AutoFishTreasure { get; set; }
        public bool AutoFishAimTreasure { get; set; }
        public FishingAutomationMode AutoFishMinigame { get; set; }
        public int AutoFishBiteSpeed { get; set; } = 100;
        public int AutoFishDelay { get; set; } = 2;
        public int AutoFishStopTime { get; set; } = 2400;
        public int AutoFishMinStamina { get; set; } = 12;
        public KeybindList AutoFishStopKey { get; set; } = new KeybindList(SButton.F7);

        /// <summary>打开本模组独立菜单的快捷键，玩家可自行改。</summary>
        public KeybindList MenuKey { get; set; } = new KeybindList(SButton.F9);

        /// <summary>怪物调整总开关。</summary>
        public bool MonsterTweaks { get; set; } = false;

        /// <summary>怪物战利品掉率百分比，100 = 原版。</summary>
        public int MonsterLootPercent { get; set; } = 100;

        /// <summary>稀有掉落（原版概率 ≤10% 的条目）百分比，100 = 原版。</summary>
        public int MonsterRarePercent { get; set; } = 100;

        /// <summary>刷怪倍率百分比，100 = 原版，200 = 一瓶怪物麝香，最高 500。</summary>
        public int MonsterSpawnPercent { get; set; } = 100;

        /// <summary>作物调整总开关。</summary>
        public bool CropTweaks { get; set; } = false;

        /// <summary>作物成熟天数，0 = 保持原版，1–28。</summary>
        public int CropGrowthDays { get; set; } = 0;

        /// <summary>树木从树苗到成材的天数，0 = 保持原版，1–60。</summary>
        public int TreeGrowthDays { get; set; } = 0;

        /// <summary>果树从种下到成树的天数，0 = 保持原版（28 天），1–60。</summary>
        public int FruitTreeGrowthDays { get; set; } = 0;

        /// <summary>无视季节：任何季节都能种，换季也不枯。</summary>
        public bool AnySeasonCrops { get; set; } = false;

        public bool ForageWarp { get; set; } = true;
        public bool MapWarp { get; set; } = true;
        public bool WorldMapTravel { get; set; } = true;
        public bool WorldMapMarkers { get; set; } = true;
        public bool WorldMapDebris { get; set; }
        public bool WorldMapRegions { get; set; } = true;
        public bool CursorFacing { get; set; } = true;
        public bool ToolDrift { get; set; } = true;
        public bool WeaponDrift { get; set; } = true;
        public bool DriftFacing { get; set; } = true;
        public int DriftSpeed { get; set; } = 35;
        public int DriftLimit { get; set; } = 40;
        public bool QuickSave { get; set; } = true;
        public bool AutoQuickSave { get; set; }
        public int AutoSaveMinutes { get; set; } = 10;

        public bool FarmPassage { get; set; } = true;
        public bool PassSprinklers { get; set; } = true;
        public bool PassScarecrows { get; set; } = true;
        public bool PassTrellises { get; set; } = true;

        public bool SmartTools { get; set; }
        public bool SmartAxe { get; set; } = true;
        public bool SmartPickaxe { get; set; } = true;
        public bool SmartScythe { get; set; } = true;
        public bool SmartWater { get; set; } = true;
        public bool SmartHoe { get; set; } = true;
        public bool SmartCombat { get; set; } = true;
        public bool SmartYoungTrees { get; set; }
        public bool SmartBareSoil { get; set; }
        public KeybindList SmartToolsKey { get; set; } = new KeybindList();

        public bool ChainEnabled { get; set; }
        public KeybindList ChainModifier { get; set; } = new KeybindList(SButton.LeftAlt);
        public bool ChainArea { get; set; }
        public ChainMode? ChainPattern { get; set; }
        internal ChainMode ChainShape
        {
            get => ChainPattern ?? (ChainArea ? ChainMode.Area : ChainMode.Line);
            set => ChainPattern = value;
        }

        public bool ChainSameKind { get; set; } = true;
        public int ChainConnectedLimit { get; set; }
        public int ChainConnectedGap { get; set; }
        public int ChainWidth { get; set; } = 5;
        public int ChainDepth { get; set; } = 5;
        public bool ChainGrass { get; set; } = true;
        public bool ChainStumps { get; set; } = true;
        public bool ChainDebris { get; set; } = true;
        public KeybindList QuickSaveKey { get; set; } = new KeybindList();
        public int ChainGap { get; set; } = 2;
        public int ChainRadius { get; set; } = 6;
        public int ChainMaxTargets { get; set; } = 12;
        public int ChainTreeStage { get; set; } = -1;
        public int ChainCropStage { get; set; } = -2;
        public bool ChainAxe { get; set; } = true;
        public bool ChainWater { get; set; } = true;
        public bool ChainHarvest { get; set; } = true;
        public bool ChainFertilize { get; set; } = true;
        public bool ChainHoe { get; set; } = true;
        public bool ChainMine { get; set; } = true;
        public bool ChainToolAxe { get; set; } = true;
        public bool ChainToolPickaxe { get; set; } = true;
        public bool ChainToolHoe { get; set; } = true;
        public bool ChainToolCan { get; set; } = true;
        public bool ChainToolScythe { get; set; } = true;
    }

    public class ModEntry : Mod
    {
        internal const int MinCount = 1;
        internal const int MaxCount = 10;

        internal static ModConfig Config;
        internal static ModEntry Instance;

        /// <summary>GMCM 的 API 句柄，菜单快捷键要用它直接开配置页。</summary>
        private IGenericModConfigMenuApi _gmcm;

        /// <summary>鱼名 → 限定 ID 的索引，按需构建一次。</summary>
        private static Dictionary<string, string> _fishIndex;
        /// <summary>上次解析用的输入，避免每条鱼都重新查表。</summary>
        private static string _cachedInput;
        private static string _cachedId;

        public override void Entry(IModHelper helper)
        {
            Instance = this;
            Config = helper.ReadConfig<ModConfig>();
            Normalize(Config);
            RestrictionPolicy.Load(helper, this.Monitor);

            Harmony harmony = new Harmony(this.ModManifest.UniqueID);
            var target = AccessTools.Method(typeof(FishingRod), "pullFishFromWater", new[]
            {
                typeof(string), typeof(int), typeof(int), typeof(int), typeof(bool),
                typeof(bool), typeof(bool), typeof(string), typeof(bool), typeof(int)
            });

            if (target == null)
            {
                this.Monitor.Log("未找到 FishingRod.pullFishFromWater，补丁未应用（游戏版本可能已变更）。", LogLevel.Error);
            }
            else
            {
                harmony.Patch(
                    original: target,
                    prefix: new HarmonyMethod(typeof(ModEntry), nameof(BeforePullFishFromWater))
                );
                this.Monitor.Log("钓鱼数量补丁已应用。", LogLevel.Trace);
            }

            ApplyMonsterPatches(harmony);
            AutoFishing.Register(harmony);
            ApplyCropPatches(harmony);
            FarmPassage.Register(harmony);
            FarmChains.Register(harmony);
            SmartToolSelection.Register(harmony);
            ToolMotion.Register(harmony);
            NativeWorldMap.Register(harmony);
            SaveExitButtons.Register(harmony);
            CheckpointSave.Register(harmony);
            Singularity.Register(helper,harmony);
            InventoryAid.Register(helper,harmony);

            helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
            helper.Events.Input.ButtonPressed += this.OnButtonPressed;
            helper.Events.Input.ButtonReleased += (_, e) =>
            {
                if (Game1.activeClickableMenu is PainPointMenu menu)
                    menu.FinishModifierBinding(e.Button);
            };
            helper.Events.Display.RenderedWorld += (_, e) =>
            {
                FarmChains.DrawPreview(e);
                FieldGuide.Draw(e.SpriteBatch);
            };
            helper.Events.World.ObjectListChanged += (_, _) => { NativeWorldMap.Invalidate(); FieldGuide.Invalidate(); };
            helper.Events.GameLoop.DayStarted += (_, _) => FieldGuide.StartDay();
            helper.Events.Display.MenuChanged += (_, e) =>
            {
                if (e.OldMenu is StardewValley.Menus.GameMenu)
                    NativeWorldMap.ReleasePreview();
            };
            helper.Events.GameLoop.SaveLoaded += (_, __) =>
            {
                Preferences.Load();
                Normalize(Config);
                InvalidateFishIndex();
                CropTweaks.RestoreLegacyForage();
                CheckpointSave.SaveLoaded();
                if (Config.ChainEnabled && !Config.ChainSameKind && !Config.ChainCrossGroups && !RestrictionPolicy.Blocks(RestrictedFeature.Chains)
                    && !System.IO.File.Exists(System.IO.Path.Combine(helper.DirectoryPath, "profiles", "guard-hint.json")))
                {
                    Game1.addHUDMessage(new HUDMessage(helper.Translation.Get("chain.changed")));
                    helper.Data.WriteJsonFile("profiles/guard-hint.json", new Dictionary<string,bool> { ["Shown"] = true });
                }
            };
            helper.Events.Player.Warped += (_, e) =>
            {
                if (e.IsLocalPlayer)
                    MonsterTweaks.OnWarped(e.NewLocation);
            };
            helper.Events.GameLoop.ReturnedToTitle += (_, __) =>
            {
                MonsterTweaks.OnDayStarted();
                FarmChains.Reset();
                SmartToolSelection.Reset();
                ToolMotion.Reset();
                AutoFishing.Stop();
                CheckpointSave.ReturnedToTitle();
                Preferences.Close();
                FieldGuide.Reset();
            };
            helper.Events.GameLoop.DayEnding += (_, __) => CheckpointSave.EndDay();
            helper.Events.GameLoop.UpdateTicked += (_, __) =>
            {
                MonsterTweaks.Update();
                if (Context.IsMainPlayer && Preferences.Paused)
                    FarmChains.Cancel();
                FieldGuide.Update();
                FarmChains.Update();
                SmartToolSelection.Update();
                ToolMotion.Update();
                AutoFishing.Update();
                CheckpointSave.Update();
            };
            helper.Events.GameLoop.TimeChanged += (_, __) => MonsterTweaks.OnTimeChanged();
            helper.Events.GameLoop.DayStarted += (_, __) => MonsterTweaks.OnDayStarted();
        }

        /// <summary>按快捷键打开本模组的独立菜单。</summary>
        private void OnButtonPressed(object sender, ButtonPressedEventArgs e)
        {
            if (Config == null || !Context.IsWorldReady)
                return;

            if (Game1.activeClickableMenu is PainPointMenu { Editing: true }) return;
            if (Game1.activeClickableMenu is PainPointMenu capture && capture.CaptureBinding(e.Button))
            {
                this.Helper.Input.Suppress(e.Button);
                return;
            }
            if ((e.Cursor!=null && Game1.activeClickableMenu is (GameMenu or ItemGrabMenu)
                && InventoryAid.DepositMarkInput(Utility.ModifyCoordinatesForUIScale(e.Cursor.ScreenPixels)))
                || InventoryAid.Input()) { Helper.Input.Suppress(e.Button); return; }
            if (Singularity.Input(e)) { Helper.Input.Suppress(e.Button); return; }
            if ((Game1.activeClickableMenu == null || Game1.activeClickableMenu is BobberBar)
                && (Singularity.Active || !RestrictionPolicy.Blocks(RestrictedFeature.Chains) || !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing)
                    || !RestrictionPolicy.Blocks(RestrictedFeature.ToolMovement)) && Config.StopActionsKey.JustPressed())
            {
                this.Helper.Input.Suppress(e.Button);
                Singularity.Stop();
                FarmChains.Cancel();
                AutoFishing.Stop();
                ToolMotion.StopDrift();
                Game1.addHUDMessage(new HUDMessage(this.Helper.Translation.Get("assist.stopped")));
                return;
            }
            if (!RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing) && Config.AutoFish && Config.AutoFishStopKey.JustPressed())
            {
                this.Helper.Input.Suppress(e.Button);
                AutoFishing.Stop();
                Game1.addHUDMessage(new HUDMessage(this.Helper.Translation.Get("fish.auto.stopped")));
                return;
            }
            AutoFishing.ObserveInput(e.Button);
            if (SessionAccess.Solo && Context.IsPlayerFree && !RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave) && Config.QuickSave && Config.QuickSaveKey.JustPressed())
            {
                this.Helper.Input.Suppress(e.Button);
                CheckpointSave.Confirm(null);
                return;
            }
            if (Context.IsPlayerFree && !RestrictionPolicy.Blocks(RestrictedFeature.SmartTools) && Config.SmartToolsKey.JustPressed())
            {
                this.Helper.Input.Suppress(e.Button);
                Config.SmartTools = !Config.SmartTools;
                Preferences.Save();
                string message = this.Helper.Translation.Get(Config.SmartTools ? "smart-tools.enabled" : "smart-tools.disabled");
                Game1.addHUDMessage(new HUDMessage(message));
                return;
            }
            if (!Config.MenuKey.JustPressed())
            {
                FarmChains.ObserveInput(e);
                return;
            }

            // 已经开着本菜单时，同一个键再按一次就关掉
            if (Game1.activeClickableMenu is PainPointMenu open)
            {
                this.Helper.Input.Suppress(e.Button);
                open.exitThisMenu(false);
                return;
            }

            if (!Context.IsPlayerFree || Game1.activeClickableMenu != null)
                return;

            this.Helper.Input.Suppress(e.Button);
            Game1.activeClickableMenu = new PainPointMenu();
        }

        internal static void Normalize(ModConfig config)
        {
            if (config == null)
                return;

            if (config.FishCount < MinCount)
                config.FishCount = MinCount;
            if (config.FishCount > MaxCount)
                config.FishCount = MaxCount;

            config.MonsterLootPercent = Snap(
                Math.Clamp(config.MonsterLootPercent, MonsterTweaks.LootMin, MonsterTweaks.LootMax), MonsterTweaks.LootStep);

            config.MonsterRarePercent = Snap(
                Math.Clamp(config.MonsterRarePercent, MonsterTweaks.RareMin, MonsterTweaks.RareMax), MonsterTweaks.RareStep);

            config.MonsterSpawnPercent = Snap(
                Math.Clamp(config.MonsterSpawnPercent, MonsterTweaks.SpawnMin, MonsterTweaks.SpawnMax), MonsterTweaks.SpawnStep);

            config.CropGrowthDays = Math.Clamp(config.CropGrowthDays, CropTweaks.DaysMin, CropTweaks.DaysMax);
            config.TreeGrowthDays = Math.Clamp(config.TreeGrowthDays, 0, CropTweaks.TreeDaysMax);
            config.FruitTreeGrowthDays = Math.Clamp(config.FruitTreeGrowthDays, 0, CropTweaks.FruitDaysMax);
            config.AutoSaveMinutes = Math.Clamp(config.AutoSaveMinutes, 2, 60);
            config.ChainGap = Math.Clamp(config.ChainGap, 0, 4);
            config.ChainRadius = Math.Clamp(config.ChainRadius, 1, 12);
            config.ChainMaxTargets = Math.Clamp(config.ChainMaxTargets, 1, 128);
            config.ChainConnectedLimit = Math.Clamp(config.ChainConnectedLimit, 0, 256);
            config.ChainConnectedGap = Math.Clamp(config.ChainConnectedGap, 0, 2);
            config.ChainWidth = Math.Clamp(config.ChainWidth, 1, 11);
            config.ChainDepth = Math.Clamp(config.ChainDepth, 1, 12);
            if (!Enum.IsDefined(typeof(ChainMode), config.ChainShape))
                config.ChainShape = ChainMode.Line;
            InventoryAid.Normalize(config);
            config.ParcelKey ??= new KeybindList();
            config.BlackHoleKey ??= new KeybindList();
            config.BlackHoleScope=Math.Clamp(config.BlackHoleScope,0,2);
        if(config.BlackHoleAnimation<0 || config.BlackHoleAnimation>5)config.BlackHoleAnimation=0;
            config.BlackHoleAreas ??= Array.Empty<string>();
            config.BlackHoleShake=Math.Clamp(config.BlackHoleShake,0,100);
            config.BlackHoleScale=Math.Clamp(config.BlackHoleScale,50,150);
            config.BlackHoleWhaleScale=Math.Clamp(config.BlackHoleWhaleScale,50,150);
            config.BlackHoleSpeed=Math.Clamp(config.BlackHoleSpeed,25,250);
        config.BlackHolePullTiming=Math.Clamp(config.BlackHolePullTiming,0,2);
            config.BlackHoleParticles=Math.Clamp(config.BlackHoleParticles,0,96);
            config.BlackHoleDistortion=Math.Clamp(config.BlackHoleDistortion,0,100);
            config.BlackHoleFormationMs=Math.Clamp(config.BlackHoleFormationMs,400,5000);
            config.BlackHoleBreakMs=Math.Clamp(config.BlackHoleBreakMs,800,10000);
            config.BlackHoleAbsorbMs=Math.Clamp(config.BlackHoleAbsorbMs,1500,10000);
            config.BlackHoleBatch=Math.Clamp(config.BlackHoleBatch,4,200);
            config.ChainModifier ??= new KeybindList(SButton.LeftAlt);
            config.QuickSaveKey ??= new KeybindList();
            config.SmartToolsKey ??= new KeybindList();
            config.AutoFishStopKey ??= new KeybindList(SButton.F7);
            if (!Enum.IsDefined(typeof(FishingAutomationMode), config.AutoFishMinigame))
                config.AutoFishMinigame = FishingAutomationMode.Manual;
            config.AutoFishBiteSpeed = Math.Clamp(config.AutoFishBiteSpeed, 100, 400);
            config.AutoFishDelay = Math.Clamp(config.AutoFishDelay, 1, 12);
            config.AutoFishMinStamina = Math.Clamp(config.AutoFishMinStamina, 2, 100);
            config.DriftSpeed = Math.Clamp(config.DriftSpeed, 15, 60);
            config.DriftLimit = Math.Clamp(config.DriftLimit, 16, 64);
            config.AutoFishStopTime = Preferences.RoundTime(config.AutoFishStopTime);
            Preferences.Normalize(config);
            config.ChainTreeStage = Math.Clamp(config.ChainTreeStage, -2, 5);
            config.ChainCropStage = Math.Clamp(config.ChainCropStage, -2, 10);
        }

        private static int Snap(int value, int step)
        {
            return (int)Math.Round(value / (double)step) * step;
        }

        /// <summary>战利品掉率 + 常驻怪物麝香两个补丁。</summary>
        private void ApplyMonsterPatches(Harmony harmony)
        {
            try
            {
                MethodInfo parse = AccessTools.Method(typeof(Monster), "parseMonsterInfo", new[] { typeof(string) });
                if (parse != null)
                {
                    harmony.Patch(parse, postfix: new HarmonyMethod(typeof(MonsterTweaks), nameof(MonsterTweaks.AfterParseMonsterInfo)));
                    this.Monitor.Log("战利品掉率补丁已应用。", LogLevel.Trace);
                }
                else
                {
                    this.Monitor.Log("未找到 Monster.parseMonsterInfo，战利品掉率补丁未应用。", LogLevel.Warn);
                }

                MethodInfo populate = AccessTools.Method(typeof(StardewValley.Locations.MineShaft), "populateLevel");
                if (populate != null)
                {
                    // 生成那一刻数不准（原版之后还会陆续冒怪），补怪改走进层事件。
                    this.Monitor.Log("矿井补怪改为进层触发（不再挂 populateLevel）。", LogLevel.Trace);
                }
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"怪物补丁应用失败：{ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>作物成熟天数 + 无视季节。</summary>
        private void ApplyCropPatches(Harmony harmony)
        {
            try
            {
                int patched = 0;

                MethodInfo plant = AccessTools.Method(typeof(StardewValley.TerrainFeatures.HoeDirt), "plant",
                    new[] { typeof(string), typeof(Farmer), typeof(bool) });
                if (plant != null)
                {
                    harmony.Patch(plant, postfix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.AfterPlant)));
                    patched++;
                }

                MethodInfo seedsIgnore = AccessTools.Method(typeof(GameLocation), "SeedsIgnoreSeasonsHere");
                if (seedsIgnore != null)
                {
                    harmony.Patch(seedsIgnore, prefix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.BeforeSeedsIgnoreSeasons)));
                    patched++;
                }

                MethodInfo inSeason = AccessTools.Method(typeof(Crop), "IsInSeason", new[] { typeof(GameLocation) });
                if (inSeason != null)
                {
                    harmony.Patch(inSeason, prefix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.BeforeIsInSeason)));
                    patched++;
                }

                MethodInfo treeDay = AccessTools.Method(typeof(StardewValley.TerrainFeatures.Tree), "dayUpdate");
                if (treeDay != null)
                {
                    harmony.Patch(treeDay,
                        prefix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.BeforeTreeDayUpdate)),
                        postfix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.AfterTreeDayUpdate)));
                    patched++;
                }

                MethodInfo fruitDay = AccessTools.Method(typeof(StardewValley.TerrainFeatures.FruitTree), "dayUpdate");
                if (fruitDay != null)
                {
                    harmony.Patch(fruitDay,
                        prefix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.BeforeFruitTreeDayUpdate)),
                        postfix: new HarmonyMethod(typeof(CropTweaks), nameof(CropTweaks.AfterFruitTreeDayUpdate)));
                    patched++;
                }

                this.Monitor.Log($"作物补丁已应用（{patched} 处）。", LogLevel.Trace);
            }
            catch (Exception ex)
            {
                this.Monitor.Log($"作物补丁应用失败：{ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>
        /// 改写原方法收到的渔获：数量固定，鱼种可指定。
        /// 参数名必须与 FishingRod.pullFishFromWater 完全一致，Harmony 靠名字匹配。
        /// </summary>
        private static void BeforePullFishFromWater(ref string fishId, ref string setFlagOnCatch, ref int numCaught, bool fromFishPond, bool isBossFish)
        {
            ModConfig config = Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards) || config == null || !config.Enabled)
                return;

            if (fromFishPond || isBossFish || !string.IsNullOrEmpty(setFlagOnCatch) || string.IsNullOrEmpty(fishId) || !IsFish(fishId))
                return;
            numCaught = Math.Clamp(config.FishCount, MinCount, MaxCount);

            if (string.IsNullOrWhiteSpace(config.TargetFish))
                return;

            string wanted = GetTargetFishId(config.TargetFish);
            if (wanted == null)
                return;

            if (!string.Equals(fishId, wanted, StringComparison.Ordinal))
            {
                // 换了鱼种，原鱼种的通关标记不能再设，否则会给错鱼记账
                fishId = wanted;
                setFlagOnCatch = null;
            }
        }

        /// <summary>把用户填的名字解析成限定物品 ID，解析不了返回 null。</summary>
        internal static string GetTargetFishId(string input)
        {
            if (input == null)
                return null;

            input = input.Trim();
            if (input.Length == 0)
                return null;

            if (string.Equals(input, _cachedInput, StringComparison.Ordinal))
                return _cachedId;

            string id = ResolveFishId(input);
            _cachedInput = input;
            _cachedId = id;
            return id;
        }

        private static string ResolveFishId(string input)
        {
            // 1. 直接当 ID 用（支持 130 / (O)130）
            try
            {
                if (ItemRegistry.Exists(input) && IsFish(input))
                    return ItemRegistry.QualifyItemId(input);
            }
            catch
            {
                // ID 非法就当名字继续往下找
            }

            // 2. 按名称查表
            if (_fishIndex == null)
                BuildFishIndex();

            if (_fishIndex != null && _fishIndex.TryGetValue(input, out string found))
                return found;

            return null;
        }

        private static bool IsFish(string itemId)
        {
            try
            {
                ParsedItemData data = ItemRegistry.GetData(itemId);
                return data != null && IsFish(data);
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsFish(ParsedItemData data)
        {
            // ObjectType also contains trash and algae caught on the rod.
            return data.Category == StardewValley.Object.FishCategory && data.QualifiedItemId.StartsWith("(O)", StringComparison.Ordinal);
        }

        /// <summary>把全部鱼类做成"名字/ID → 限定 ID"的索引。</summary>
        private static void BuildFishIndex()
        {
            var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var objectData = Game1.objectData;
                if (objectData == null)
                    return;

                foreach (var pair in objectData)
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

                    if (data == null || !IsFish(data))
                        continue;

                    string qualified = data.QualifiedItemId;
                    if (string.IsNullOrEmpty(qualified))
                        continue;

                    AddKey(index, qualified, qualified);
                    AddKey(index, pair.Key, qualified);
                    AddKey(index, "(O)" + pair.Key, qualified);
                    AddKey(index, data.InternalName, qualified);
                    AddKey(index, data.DisplayName, qualified);
                }

                _fishIndex = index;
                Instance?.Monitor.Log($"鱼类索引建立完成，共 {index.Count} 个可匹配名称。", LogLevel.Trace);
            }
            catch (Exception ex)
            {
                Instance?.Monitor.Log($"建立鱼类索引失败：{ex.Message}", LogLevel.Warn);
            }
        }

        private static void AddKey(Dictionary<string, string> index, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key))
                return;

            // 先到先得：同一个中文名撞车时，保留第一次出现的
            if (!index.ContainsKey(key))
                index[key] = value;
        }

        internal static void InvalidateFishIndex()
        {
            _fishIndex = null;
            _cachedInput = null;
            _cachedId = null;
        }

        private void OnGameLaunched(object sender, StardewModdingAPI.Events.GameLaunchedEventArgs e)
        {
            var api = this.Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>("spacechase0.GenericModConfigMenu");
            if (api == null)
                return;

            this._gmcm = api;

            api.Register(
                mod: this.ModManifest,
                reset: () =>
                {
                    Config = new ModConfig();
                    InvalidateFishIndex();
                },
                save: () =>
                {
                    Normalize(Config);
                    InvalidateFishIndex();
                    Preferences.Save();
                }
            );

            api.AddSectionTitle(
                mod: this.ModManifest,
                text: () => this.Helper.Translation.Get("section.hotkey.name")
            );

            api.AddKeybindList(
                mod: this.ModManifest,
                getValue: () => Config.MenuKey ?? new KeybindList(),
                setValue: value => Config.MenuKey = value ?? new KeybindList(),
                name: () => this.Helper.Translation.Get("config.menukey.name"),
                tooltip: () => this.Helper.Translation.Get("config.menukey.description")
            );

            RegisterFieldTools(api);
        }

        internal bool HasSettingsMenu => this._gmcm != null;

        internal void OpenSettings() => this._gmcm?.OpenModMenu(this.ModManifest);

        private void RegisterFieldTools(IGenericModConfigMenuApi api)
        {
            string Text(string key) => this.Helper.Translation.Get(key);
            void Section(string key) => api.AddSectionTitle(this.ModManifest, () => Text(key));
            void Flag(string key, Func<bool> get, Action<bool> set)
                => api.AddBoolOption(this.ModManifest, get, set, () => Text(key));
            void Number(string key, Func<int> get, Action<int> set, int min, int max, Func<int, string> format = null)
                => api.AddNumberOption(this.ModManifest, get, set, () => Text(key), min: min, max: max, formatValue: format);
            string Stage(int value) => value switch
            {
                -2 => Text("tools.stage.any"),
                -1 => Text("tools.stage.mature"),
                _ => Text("tools.stage.number") + " " + value
            };


            if (!RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave))
            {
                Section("tools.save");
                Flag("tools.save.manual", () => Config.QuickSave, v => Config.QuickSave = v);
                Flag("tools.save.auto", () => Config.AutoQuickSave, v => Config.AutoQuickSave = v);
                Number("tools.save.minutes", () => Config.AutoSaveMinutes, v => Config.AutoSaveMinutes = v, 2, 60);
                api.AddKeybindList(this.ModManifest, () => Config.QuickSaveKey, v => Config.QuickSaveKey = v,
                    () => Text("keys.save"));
            }

            if (!RestrictionPolicy.Blocks(RestrictedFeature.FarmPassage))
            {
                Section("tools.passage");
                Flag("tools.passage.enabled", () => Config.FarmPassage, v => Config.FarmPassage = v);
                Flag("tools.passage.sprinkler", () => Config.PassSprinklers, v => Config.PassSprinklers = v);
                Flag("tools.passage.scarecrow", () => Config.PassScarecrows, v => Config.PassScarecrows = v);
                Flag("tools.passage.trellis", () => Config.PassTrellises, v => Config.PassTrellises = v);
            }

            if (!RestrictionPolicy.Blocks(RestrictedFeature.Chains))
            {
                Section("tools.chain");
                Flag("tools.chain.enabled", () => Config.ChainEnabled, v => Config.ChainEnabled = v);
                api.AddKeybindList(this.ModManifest, () => Config.ChainModifier, v => Config.ChainModifier = v,
                    () => Text("tools.chain.key"));
                api.AddTextOption(this.ModManifest, () => Config.ChainShape.ToString(),
                    value => Config.ChainShape = Enum.Parse<ChainMode>(value), () => Text("tools.chain.shape"),
                    allowedValues: Enum.GetNames<ChainMode>(),
                    formatAllowedValue: value => Text("tools.chain." + value.ToLowerInvariant()));
                Flag("chain.same", () => Config.ChainSameKind, v => Config.ChainSameKind = v);
                Number("chain.width", () => Config.ChainWidth, v => Config.ChainWidth = v, 1, 11);
                Number("chain.depth", () => Config.ChainDepth, v => Config.ChainDepth = v, 1, 12);
                Number("chain.connected-limit", () => Config.ChainConnectedLimit, v => Config.ChainConnectedLimit = v, 0, 256);
                Number("chain.connected-gap", () => Config.ChainConnectedGap, v => Config.ChainConnectedGap = v, 0, 2);
                Flag("chain.stumps", () => Config.ChainStumps, v => Config.ChainStumps = v);
                Flag("chain.debris", () => Config.ChainDebris, v => Config.ChainDebris = v);
                Flag("chain.grass", () => Config.ChainGrass, v => Config.ChainGrass = v);
                Number("tools.chain.gap", () => Config.ChainGap, v => Config.ChainGap = v, 0, 4);
                Number("tools.chain.radius", () => Config.ChainRadius, v => Config.ChainRadius = v, 1, 12);
                Number("tools.chain.limit", () => Config.ChainMaxTargets, v => Config.ChainMaxTargets = v, 1, 128);
                api.AddTextOption(this.ModManifest, () => Config.ChainTreeStage.ToString(),
                    value => Config.ChainTreeStage = int.Parse(value), () => Text("tools.chain.tree-stage"),
                    allowedValues: System.Linq.Enumerable.Range(-2, 8).Select(n => n.ToString()).ToArray(),
                    formatAllowedValue: value => Stage(int.Parse(value)));
                api.AddTextOption(this.ModManifest, () => Config.ChainCropStage.ToString(),
                    value => Config.ChainCropStage = int.Parse(value), () => Text("tools.chain.crop-stage"),
                    allowedValues: System.Linq.Enumerable.Range(-2, 13).Select(n => n.ToString()).ToArray(),
                    formatAllowedValue: value => Stage(int.Parse(value)));
                Flag("tools.chain.axe", () => Config.ChainAxe, v => Config.ChainAxe = v);
                Flag("tools.chain.water", () => Config.ChainWater, v => Config.ChainWater = v);
                Flag("tools.chain.harvest", () => Config.ChainHarvest, v => Config.ChainHarvest = v);
                Flag("tools.chain.fertilize", () => Config.ChainFertilize, v => Config.ChainFertilize = v);
                Flag("tools.chain.hoe", () => Config.ChainHoe, v => Config.ChainHoe = v);
                Flag("tools.chain.mine", () => Config.ChainMine, v => Config.ChainMine = v);
                Flag("chain.tool.axe", () => Config.ChainToolAxe, v => Config.ChainToolAxe = v);
                Flag("chain.tool.pickaxe", () => Config.ChainToolPickaxe, v => Config.ChainToolPickaxe = v);
                Flag("chain.tool.hoe", () => Config.ChainToolHoe, v => Config.ChainToolHoe = v);
                Flag("chain.tool.water", () => Config.ChainToolCan, v => Config.ChainToolCan = v);
                Flag("chain.tool.scythe", () => Config.ChainToolScythe, v => Config.ChainToolScythe = v);
            }
        }
    }
}




