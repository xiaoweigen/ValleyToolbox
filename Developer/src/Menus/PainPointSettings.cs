using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace FishCatchCount
{
    internal sealed partial class PainPointMenu
    {
        private sealed record Setting(string Title, Func<int> Get, Action<int> Set, string[] Choices,
            int Minimum, int Maximum, bool Check = false, bool Slider = false, Func<int, string> Format = null, Action Run = null, string Caption = null, string CompactGroup = null, bool DeferSave = false, bool ReadOnly = false);
        private sealed record Binding(string Title, Func<KeybindList> Get, Action<KeybindList> Set, SButton Reset);
        private Rectangle _settingsBody;
        private bool _recycleBlacklist;
        private int _storageTab;
        private Rectangle _settingsPrevious;
        private Rectangle _settingsNext;
        private int _settingsFirst;
        private Setting _drop;
        private Rectangle _dropBounds;
        private int _dropFirst;
        private Setting _slider;
        private Rectangle _sliderTrack;
        private Binding _capture;
        private SButton _singleModifier;
        private string _bindingNotice;
        private ModConfig _pendingEffectProfile;
        private bool _originalLowEffects;

        private void SetEffectIntensity(bool reduced)
        {
            var c=ModEntry.Config;
            if(c.BlackHoleLowFX==reduced)return;
            if(!ReferenceEquals(_pendingEffectProfile,c))
            {
                _pendingEffectProfile=c;
                _originalLowEffects=c.BlackHoleLowFX;
            }
            c.BlackHoleLowFX=reduced;
        }

        private void FlushEffectIntensity()
        {
            var c=_pendingEffectProfile;
            _pendingEffectProfile=null;
            if(c==null || !ReferenceEquals(c,ModEntry.Config) || c.BlackHoleLowFX==_originalLowEffects)return;
            try { Preferences.SaveVisualSettings(); }
            catch(Exception ex) { ModEntry.Instance.Monitor.Log($"Cannot save effect settings: {ex.Message}",LogLevel.Warn); }
        }

        private static readonly SButton[] Modifiers =
        {
            SButton.LeftControl, SButton.RightControl, SButton.LeftShift, SButton.RightShift, SButton.LeftAlt, SButton.RightAlt
        };

        private const int ChoiceHeight = 32;
        private int SettingHeight => _page is Page.Saving or Page.Passage ? 88 : 58;

        // Only labelled siblings in a meaningful group share a row. Never pair
        // numeric fields, dropdowns, destructive actions, or unrelated master switches.
        private static string ToggleGroup(string label) => label switch
        {
            "fish.auto.collect" or "fish.auto.treasure" => "fish-rewards",
            "tools.passage.sprinkler" or "tools.passage.scarecrow" or "tools.passage.trellis" => "walk-through",
            "field.sprinklers" or "field.crows" => "coverage-sources",
            "field.gaps" or "field.overlap" => "coverage-details",
            "field.wake" or "field.machines" => "farm-reminders",
            "world-map.markers" or "world-map.debris" or "world-map.regions" => "world-map-overlays",
            "tool-motion.tools" or "tool-motion.weapons" => "tool-drift",
            "smart-tools.axe" or "smart-tools.pickaxe" or "smart-tools.scythe" or "smart-tools.water" or "smart-tools.hoe" => "tool-pick",
            "tools.chain.axe" or "chain.stumps" => "chain-wood",
            "chain.debris" or "chain.grass" => "chain-ground",
            "tools.chain.water" or "tools.chain.harvest" or "tools.chain.fertilize" or "tools.chain.hoe" => "chain-farming",
            "tools.chain.mine" or "chain.rocks" => "chain-rock",
            "chain.young" or "chain.fruit" or "chain.ripe" or "chain.tapper" => "chain-protection",
            "chain.tool.axe" or "chain.tool.pickaxe" or "chain.tool.hoe" or "chain.tool.water" or "chain.tool.scythe" => "chain-tools",
            "bh.pick-forage" or "bh.harvest-crops" => "cleanup-harvest",
            "bh.ground" or "bh.auto" => "cleanup-parcel-handling",
            "bh.tree" or "bh.stone" or "bh.brush" or "bh.clump" or "bh.grass" => "cleanup-targets",
            "bh.music" or "bh.audio" => "cleanup-audio",
            "prefs.travel" or "prefs.forage" => "travel-permissions",
            _ when label.StartsWith("bh.area.", StringComparison.Ordinal) => "cleanup-area",
            _ => null
        };

        private static string Text(string key) => ModEntry.Instance.Helper.Translation.Get(key);

        private void LayoutSettings(Rectangle body)
        {
            _settingsBody = body;
            _settingsPrevious = new Rectangle(body.Right - 82, body.Bottom + 7, 36, 32);
            _settingsNext = new Rectangle(body.Right - 36, body.Bottom + 7, 36, 32);
            _drop = null;
            _slider = null;
        }

        private (string Id, string Label)[] _catalog;
        private List<Setting> Settings()
        {
            ModConfig c = ModEntry.Config;
            var rows = new List<Setting>();
            void Flag(string label, Func<bool> get, Action<bool> set)
                => rows.Add(new Setting(Text(label), () => get() ? 1 : 0, value => set(value == 1), null, 0, 1, Check: true, CompactGroup: ToggleGroup(label)));
            void Number(string label, Func<int> get, Action<int> set, int min, int max, bool slider = false, Func<int, string> format = null)
                => rows.Add(new Setting(Text(label), get, set, null, min, max, Slider: slider, Format: format));
            void Choice(string label, Func<int> get, Action<int> set, string[] values,bool deferSave=false)
                => rows.Add(new Setting(Text(label), get, set, values, 0, values.Length - 1,DeferSave:deferSave));
            string[] Stages(int max) => Enumerable.Range(-2, max + 3).Select(value => value switch
            {
                -2 => Text("tools.stage.any"),
                -1 => Text("tools.stage.mature"),
                _ => $"{Text("tools.stage.number")} {value}"
            }).ToArray();

            void ActionRow(string title, string caption, Action run)
                => rows.Add(new Setting(title, () => 0, null, null, 0, 0, Run:run, Caption:Text(caption)));
            string held = Game1.player.CurrentItem?.DisplayName ?? Text("bag.no-hand");
            switch (_page)
            {
                case Page.Backpack:
                    Flag("bag.auto", () => c.BagAuto, v => c.BagAuto = v);
                    Flag("bag.keep", () => c.BagKeepBar, v => c.BagKeepBar = v);
                    ActionRow(Text("bag.sort"), "bag.now", () => InventoryAid.Run("sort"));
                    Flag("bag.guard", () => c.BagGuard, v => c.BagGuard = v);
                    if (c.BagGuard)
                    {
                        ActionRow(held, InventoryAid.Marked(Game1.player.CurrentItem) ? "bag.unlock" : "bag.lock", () => InventoryAid.Run("guard"));
                        foreach (var id in InventoryAid.Protected.Where(id => id != Game1.player.CurrentItem?.QualifiedItemId))
                            ActionRow(ItemRegistry.GetDataOrErrorItem(id).DisplayName, "bag.unlock", () => InventoryAid.Run("guard", id));
                    }
                    break;
                case Page.Storage:
                    if (_storageTab==0)
                    {
                        Number("box.radius", () => c.BoxRadius, v => { c.BoxRadius = v; _catalog = null; }, 1, 16, true);
                        Flag("box.keep", () => c.BoxKeepBar, v => c.BoxKeepBar = v);
                        Flag("box.deposit", () => c.BoxDeposit, v => c.BoxDeposit = v);
                        if (c.BoxDeposit) ActionRow(Text("box.match"), "box.now", () => InventoryAid.Run("deposit"));
                        Flag("box.auto", () => c.BoxAutoDeposit, v => c.BoxAutoDeposit = v);
                        Flag("box.withdraw", () => c.BoxWithdrawProtection, v => c.BoxWithdrawProtection = v);
                        Flag("box.find", () => c.BoxFind, v => { c.BoxFind = v; _catalog = null; });
                        if (c.BoxFind)
                        {
                            ActionRow(held, "box.locate", () => InventoryAid.Run("find"));
                            ActionRow(Text("box.contents"), "box.scan", () => { ScanStorage(); SwitchStorageTab(2); });
                        }
                    }
                    else if (_storageTab==1)
                    {
                        var markedStorage=InventoryAid.AutoDepositKinds.ToArray();
                        var heldId=Game1.player.CurrentItem?.QualifiedItemId;
                        if (heldId!=null)
                            ActionRow(Text("box.auto.held")+" · "+held,markedStorage.Contains(heldId)?"box.auto.remove":"box.auto.mark",()=>InventoryAid.ToggleDepositMark());
                        foreach (var id in markedStorage.Where(id=>id!=heldId).OrderBy(id=>ItemRegistry.GetDataOrErrorItem(id).DisplayName,StringComparer.CurrentCulture))
                            ActionRow(ItemRegistry.GetDataOrErrorItem(id).DisplayName,"box.auto.remove",()=>InventoryAid.ToggleDepositMark(id));
                        foreach(var (id,quality) in InventoryAid.WithdrawnKinds.Where(k=>markedStorage.Contains(k.Id))
                            .OrderBy(k=>ItemRegistry.GetDataOrErrorItem(k.Id).DisplayName,StringComparer.CurrentCulture).ThenBy(k=>k.Quality))
                        {
                            string qualityLabel=quality switch
                            {
                                0=>Text("box.quality.normal"),1=>Text("box.quality.silver"),
                                2=>Text("box.quality.gold"),4=>Text("box.quality.iridium"),_=>"★"+quality
                            };
                            rows.Add(new Setting(ItemRegistry.GetDataOrErrorItem(id).DisplayName+" · "+qualityLabel,
                                ()=>0,null,null,0,0,Caption:Text("box.withdraw.badge"),ReadOnly:true));
                        }
                    }
                    else if (c.BoxFind && _catalog!=null)
                        foreach (var pair in _catalog)
                            ActionRow(pair.Label, "box.locate", () => InventoryAid.Run("find", pair.Id));
                    break;
                case Page.Recycle:
                    if (!_recycleBlacklist)
                    {
                        foreach (var item in InventoryAid.Recoverable)
                            if (item != null)
                                ActionRow(item.DisplayName + (item.Quality > 0 ? " ★" + item.Quality : "") + " × " + item.Stack,
                                    "bin.take", () => InventoryAid.Recover(item));
                        break;
                    }
                    Flag("bin.auto", () => c.BinAuto, v => c.BinAuto = v);
                    if (Game1.player.CurrentItem != null && !InventoryAid.Blacklist.Contains(Game1.player.CurrentItem.QualifiedItemId))
                        ActionRow(held, "bin.add", () => InventoryAid.ToggleBlacklist());
                    ActionRow(Text("bin.candidates")+"  ("+InventoryAid.Blacklist.Count()+")", "bin.pick", BeginPicker);
                    foreach (var id in InventoryAid.Blacklist.OrderBy(id=>ItemRegistry.GetDataOrErrorItem(id).DisplayName,StringComparer.CurrentCulture).ThenBy(id=>id,StringComparer.Ordinal))
                        ActionRow(ItemRegistry.GetDataOrErrorItem(id).DisplayName, "bin.remove", () => InventoryAid.ToggleBlacklist(id));
                    break;

                case Page.BlackHole:
                    void Button(string row,string caption,Action action)=>rows.Add(new Setting(Text("bh."+row),()=>0,null,null,0,0,Run:action,Caption:Text("bh."+caption)));
                    Button("bulk","unpack",SingularityPacks.UnpackAll);
                    if(SingularityPacks.HasPending)Button("reserve","take",SingularityPacks.Claim);
                    Flag("bh.enabled",()=>c.BlackHoleEnabled,v=>c.BlackHoleEnabled=v);
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.BlackHoleCheats))
                        Flag("bh.cheat",()=>c.BlackHoleCheats,v=>c.BlackHoleCheats=v);
                    if(SingularityCore.CanClaimCheat)
                    {
                        Button("cheat.region","cheat.claim",()=>SingularityCore.ClaimCheat(false));
                        Button("cheat.world","cheat.claim",()=>SingularityCore.ClaimCheat(true));
                    }
                    Choice("bh.scope",()=>c.BlackHoleScope,v=>{c.BlackHoleScope=v;_settingsFirst=0;},new[]{Text("bh.current"),Text("bh.areas"),Text("bh.world")});
                    Flag("bh.effects",()=>c.BlackHoleShowEffects,v=>c.BlackHoleShowEffects=v);
                    if(c.BlackHoleShowEffects)
                    {
                    Choice("bh.animation",()=>c.BlackHoleAnimation,v=>c.BlackHoleAnimation=v,
                        new[]{Text("bh.animation.classic"),Text("bh.animation.pressure"),Text("bh.animation.void"),Text("bh.animation.whale"),Text("bh.animation.fold"),Text("bh.animation.direct")});
                    if(c.BlackHoleAnimation==3)
                    {
                        Choice("bh.whale.detail",()=>c.BlackHoleWhaleHD?1:0,v=>c.BlackHoleWhaleHD=v==1,
                            new[]{Text("bh.whale.pixel"),Text("bh.whale.hd")});
                        Number("bh.whale.size",()=>c.BlackHoleWhaleScale,v=>c.BlackHoleWhaleScale=v,50,150,true);
                    }
                    else if(c.BlackHoleAnimation is not (4 or 5))Choice("bh.canvas",()=>c.BlackHoleLocalFX?1:0,v=>c.BlackHoleLocalFX=v==1,
                        new[]{Text("bh.canvas.full"),Text("bh.canvas.local")});
                    Button("demo","play",()=>Singularity.Demo(this));
                    }
                    Button("warning","preview",()=>Singularity.Preview(this,false));
                    Flag("bh.destroy",()=>c.BlackHoleDestroy,v=>c.BlackHoleDestroy=v);
                    Flag("bh.collect-drops",()=>c.BlackHoleCollectDrops,v=>c.BlackHoleCollectDrops=v);
                    Flag("bh.pick-forage",()=>c.BlackHolePickForage,v=>c.BlackHolePickForage=v);
                    Flag("bh.harvest-crops",()=>c.BlackHoleHarvestCrops,v=>c.BlackHoleHarvestCrops=v);
                    if(c.BlackHoleDestroy)Flag("bh.all",()=>c.BlackHoleAll,v=>c.BlackHoleAll=v);
                    if(c.BlackHoleCollectDrops && c.BlackHoleShowEffects)Flag("bh.packmode",()=>c.BlackHolePack,v=>c.BlackHolePack=v);
                    Flag("bh.ground",()=>c.BlackHoleGround,v=>c.BlackHoleGround=v);
                    Flag("bh.auto",()=>c.BlackHoleAutoClaim,v=>c.BlackHoleAutoClaim=v);
                    Flag("bh.confirm.always",()=>c.BlackHoleConfirmEveryUse,v=>c.BlackHoleConfirmEveryUse=v);
                    if(Singularity.Confirmed)Button("reminder","reset",Singularity.ResetReminder);
                    Button("recipe.region","craft.region",()=>SingularityCore.Craft(false));
                    Button("recipe","craft",()=>SingularityCore.Craft(true));
                    Flag("bh.cost",()=>c.BlackHoleRequireCore,v=>c.BlackHoleRequireCore=v);
                    if(c.BlackHoleScope==1)
                        foreach(string area in SingularityWorld.Areas)
                            Flag("bh.area."+area,()=>c.BlackHoleAreas.Contains(area,StringComparer.OrdinalIgnoreCase),
                                v=>c.BlackHoleAreas.Where(a=>!string.Equals(a,area,StringComparison.OrdinalIgnoreCase)).Concat(v?new[]{area}:Array.Empty<string>()).ToArray());
                    if(c.BlackHoleDestroy && !c.BlackHoleAll)
                    {
                        Flag("bh.tree",()=>c.BlackHoleTrees,v=>c.BlackHoleTrees=v);
                        Flag("bh.stone",()=>c.BlackHoleStones,v=>c.BlackHoleStones=v);
                        Flag("bh.brush",()=>c.BlackHoleBrush,v=>c.BlackHoleBrush=v);
                        Flag("bh.clump",()=>c.BlackHoleClumps,v=>c.BlackHoleClumps=v);
                        Flag("bh.grass",()=>c.BlackHoleGrass,v=>c.BlackHoleGrass=v);
                    }
                    if(c.BlackHoleShowEffects)
                    {
                    Flag("bh.live",()=>c.BlackHoleLiveFX,v=>c.BlackHoleLiveFX=v);
                    Flag("bh.music",()=>c.BlackHoleMuteMusic,v=>c.BlackHoleMuteMusic=v);
                    Flag("bh.audio",()=>c.BlackHoleAudio,v=>c.BlackHoleAudio=v);
                    if(c.BlackHoleAudio)
                    {
                        Flag("bh.audio.current",()=> (c.BlackHoleMutedAnimations & (1 << Math.Clamp(c.BlackHoleAnimation,0,5))) == 0,
                            v=>RiftAudio.SetStyleEnabled(c,c.BlackHoleAnimation,v));
                        Choice("bh.audio.source",()=>c.BlackHoleCustomAudio?1:0,v=>c.BlackHoleCustomAudio=v==1,
                            new[]{Text("bh.audio.built-in"),Text("bh.audio.custom")});
                        Number("bh.audio.volume",()=>c.BlackHoleAudioVolume,v=>c.BlackHoleAudioVolume=v,0,100,true);
                    }
                    Number("bh.shake",()=>c.BlackHoleShake,v=>c.BlackHoleShake=v,0,100,true);
                    if(c.BlackHoleAnimation is not (3 or 4 or 5))Number("bh.scale",()=>c.BlackHoleScale,v=>c.BlackHoleScale=v,50,150,true);
                    Number("bh.speed",()=>c.BlackHoleSpeed,v=>c.BlackHoleSpeed=v,25,250,true);
                    if(c.BlackHoleAnimation is >=0 and <=2 && (c.BlackHoleCollectDrops || c.BlackHoleHarvestCrops))
                        Number("bh.pull-timing",()=>Math.Clamp(c.BlackHolePullTiming,0,2),v=>c.BlackHolePullTiming=v,0,2,true,
                            v=>Text(v==0?"bh.pull-timing.clear":v==1?"bh.pull-timing.recede":"bh.pull-timing.restored"));
                    Button("visual.defaults","visual.reset",()=>{
                        var defaults=new ModConfig();
                        c.BlackHoleAudioVolume=defaults.BlackHoleAudioVolume;
                        c.BlackHoleShake=defaults.BlackHoleShake;
                        c.BlackHoleScale=defaults.BlackHoleScale;
                        c.BlackHoleSpeed=defaults.BlackHoleSpeed;
                        c.BlackHolePullTiming=defaults.BlackHolePullTiming;
                        Preferences.SaveVisualSettings();
                        Game1.playSound("smallSelect");
                    });
                    if(c.BlackHoleAnimation is >=0 and <=3)
                        Flag("bh.performance.near",()=>c.BlackHoleKeepNativeNearFX,v=>c.BlackHoleKeepNativeNearFX=v);
                    Choice("bh.intensity",()=>c.BlackHoleLowFX?1:0,v=>SetEffectIntensity(v==1),
                        new[]{Text("bh.intensity.native"),Text("bh.intensity.reduced")},deferSave:true);
                    }
                    Number("bh.batch",()=>c.BlackHoleBatch,v=>c.BlackHoleBatch=v,4,200,true);
                    break;
                case Page.Preferences:
                    if (Preferences.CanEdit)
                        Flag("prefs.local", () => Preferences.Independent, v =>
                        {
                            FlushEffectIntensity();
                            Preferences.Toggle(v);
                            _mapLocations.Clear();
                            RevealPage();
                            LayoutHelp(_helpBody);
                        });
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.MapTravel))
                    {
                        Flag("prefs.travel", () => c.MapWarp, v => c.MapWarp = v);
                        if (!RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking))
                            Flag("prefs.forage", () => c.ForageWarp, v => c.ForageWarp = v);
                    }
                    Flag("prefs.arrow", () => c.GuideArrow, v => c.GuideArrow = v);
                    break;
                case Page.Coverage:
                    Flag("field.sprinklers", () => c.PreviewSprinklers, v => c.PreviewSprinklers = v);
                    Flag("field.crows", () => c.PreviewScarecrows, v => c.PreviewScarecrows = v);
                    Flag("field.gaps", () => c.CoverageGaps, v => c.CoverageGaps = v);
                    Flag("field.overlap", () => c.CoverageOverlap, v => c.CoverageOverlap = v);
                    break;
                case Page.Reminders:
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.FarmInspection))
                    {
                        Flag("field.wake", () => c.MorningReport, v => c.MorningReport = v);
                        Flag("field.machines", () => c.AlertMachines, v => c.AlertMachines = v);
                    }
                    Flag("field.pack", () => c.AlertBackpack, v => c.AlertBackpack = v);
                    Number("field.remaining", () => c.FreeSlots, v => c.FreeSlots = v, 0, 12);
                    Flag("field.bed", () => c.AlertLate, v => c.AlertLate = v);
                    Number("field.time", () => c.LateTime / 100 * 2 + (c.LateTime % 100 >= 30 ? 1 : 0),
                        v => c.LateTime = v / 2 * 100 + v % 2 * 30, 12, 51, format: v => $"{v/2:00}:{v%2*30:00}");
                    break;
                case Page.Restriction:
                    if (!RestrictionPolicy.Locked)
                    {
                        Flag("restriction.enable", () => RestrictionPolicy.Active, value =>
                        {
                            RestrictionPolicy.SetForSession(value);
                            RefreshRestrictionLayout();
                        });
                        foreach (var feature in Enum.GetValues<RestrictedFeature>())
                            Flag($"restriction.feature.{feature}", () => RestrictionPolicy.Selected(feature), value =>
                            {
                                RestrictionPolicy.SetSelected(feature, value);
                                RefreshRestrictionLayout();
                            });
                    }
                    break;
                case Page.WorldMap:
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) && !RestrictionPolicy.Blocks(RestrictedFeature.FarmInspectionWarp))
                        Flag("world-map.inspection-cheat", () => c.InspectionWarp, v => c.InspectionWarp = v);
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) && !RestrictionPolicy.Blocks(RestrictedFeature.NativeMapWarp))
                        Flag("world-map.travel", () => c.WorldMapTravel, v => c.WorldMapTravel = v);
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking))
                    {
                        Flag("world-map.markers", () => c.WorldMapMarkers, v => c.WorldMapMarkers = v);
                        Flag("world-map.debris", () => c.WorldMapDebris, v => c.WorldMapDebris = v);
                    }
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.WorldMapRegions))
                        Flag("world-map.regions", () => c.WorldMapRegions, v => c.WorldMapRegions = v);
                    break;
                case Page.ToolMotion:
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.MouseFacing))
                        Flag("tool-motion.cursor", () => c.CursorFacing, v => c.CursorFacing = v);
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.ToolMovement))
                    {
                        Flag("tool-motion.tools", () => c.ToolDrift, v => c.ToolDrift = v);
                        Flag("tool-motion.weapons", () => c.WeaponDrift, v => c.WeaponDrift = v);
                        Flag("tool-motion.keys", () => c.DriftFacing, v => c.DriftFacing = v);
                        Number("tool-motion.speed", () => c.DriftSpeed, v => c.DriftSpeed = v, 15, 60, format: v => $"{v}%");
                        Number("tool-motion.limit", () => c.DriftLimit, v => c.DriftLimit = v, 16, 64);
                    }
                    break;
                case Page.Fishing when !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing):
                    Flag("fish.auto.enabled", () => c.AutoFish, v => c.AutoFish = v);
                    Flag("fish.auto.hook", () => c.AutoFishHook, v => c.AutoFishHook = v);
                    Choice("fish.auto.game", () => (int)c.AutoFishMinigame, v => c.AutoFishMinigame = (FishingAutomationMode)v,
                        new[] { Text("fish.auto.manual"), Text("fish.auto.assist"), Text("fish.auto.skip") });
                    Flag("fish.auto.aim-treasure", () => c.AutoFishAimTreasure, v => c.AutoFishAimTreasure = v);
                    Flag("fish.auto.collect", () => c.AutoFishCollect, v => c.AutoFishCollect = v);
                    Flag("fish.auto.treasure", () => c.AutoFishTreasure, v => c.AutoFishTreasure = v);
                    Flag("fish.auto.recast", () => c.AutoFishRecast, v => c.AutoFishRecast = v);
                    Number("fish.auto.bite", () => c.AutoFishBiteSpeed / 25, v => c.AutoFishBiteSpeed = v * 25,
                        4, 16, format: v => $"{v * 25}%");
                    Number("fish.auto.delay", () => c.AutoFishDelay, v => c.AutoFishDelay = v, 1, 12);
                    Number("fish.auto.stamina", () => c.AutoFishMinStamina, v => c.AutoFishMinStamina = v, 2, 100);
                    Number("fish.auto.stop-time", () => c.AutoFishStopTime / 100 * 2 + (c.AutoFishStopTime % 100 >= 30 ? 1 : 0),
                        v => c.AutoFishStopTime = v / 2 * 100 + v % 2 * 30, 12, 52,
                        format: v => $"{v / 2:00}:{v % 2 * 30:00}");
                    break;
                case Page.Saving:
                    Flag("tools.save.manual", () => c.QuickSave, v => c.QuickSave = v);
                    if (!RestrictionPolicy.Blocks(RestrictedFeature.AutoCheckpointSave))
                        Flag("tools.save.auto", () => c.AutoQuickSave, v => c.AutoQuickSave = v);
                    Number("tools.save.minutes", () => c.AutoSaveMinutes, v => c.AutoSaveMinutes = v, 2, 60, slider: true);
                    break;
                case Page.Passage:
                    Flag("tools.passage.enabled", () => c.FarmPassage, v => c.FarmPassage = v);
                    Flag("tools.passage.sprinkler", () => c.PassSprinklers, v => c.PassSprinklers = v);
                    Flag("tools.passage.scarecrow", () => c.PassScarecrows, v => c.PassScarecrows = v);
                    Flag("tools.passage.trellis", () => c.PassTrellises, v => c.PassTrellises = v);
                    break;
                case Page.SmartTools:
                    Flag("smart-tools.master", () => c.SmartTools, v => c.SmartTools = v);
                    Flag("smart-tools.combat", () => c.SmartCombat, v => c.SmartCombat = v);
                    Flag("smart-tools.axe", () => c.SmartAxe, v => c.SmartAxe = v);
                    Flag("smart-tools.pickaxe", () => c.SmartPickaxe, v => c.SmartPickaxe = v);
                    Flag("smart-tools.scythe", () => c.SmartScythe, v => c.SmartScythe = v);
                    Flag("smart-tools.water", () => c.SmartWater, v => c.SmartWater = v);
                    Flag("smart-tools.hoe", () => c.SmartHoe, v => c.SmartHoe = v);
                    Flag("smart-tools.young", () => c.SmartYoungTrees, v => c.SmartYoungTrees = v);
                    Number("smart.slot", () => c.PreferredSlot, v => c.PreferredSlot = v, 0, 12, format: v => v == 0 ? Text("smart.auto") : v.ToString());
                    Flag("smart-tools.bare-soil", () => c.SmartBareSoil, v => c.SmartBareSoil = v);
                    break;
                case Page.Chains:
                    Flag("tools.chain.enabled", () => c.ChainEnabled, v => c.ChainEnabled = v);
                    Choice("tools.chain.shape", () => (int)c.ChainShape, v => c.ChainShape = (ChainMode)v,
                        new[] { Text("tools.chain.line"), Text("tools.chain.area"), Text("tools.chain.connected") });
                    Flag("chain.same", () => c.ChainSameKind, v => c.ChainSameKind = v);
                    if (c.ChainShape == ChainMode.Area)
                    {
                        Number("chain.width", () => c.ChainWidth, v => c.ChainWidth = v, 1, 11);
                        Number("chain.depth", () => c.ChainDepth, v => c.ChainDepth = v, 1, 12);
                    }
                    else
                    {
                        if (c.ChainShape == ChainMode.Line)
                        {
                            Number("tools.chain.gap", () => c.ChainGap, v => c.ChainGap = v, 0, 4);
                            Number("tools.chain.radius", () => c.ChainRadius, v => c.ChainRadius = v, 1, 12);
                        }
                        if (c.ChainShape == ChainMode.Connected)
                        {
                            Number("chain.connected-gap", () => c.ChainConnectedGap, v => c.ChainConnectedGap = v, 0, 2);
                            Number("chain.connected-limit", () => c.ChainConnectedLimit, v => c.ChainConnectedLimit = v, 0, 256);
                        }
                        else
                            Number("tools.chain.limit", () => c.ChainMaxTargets, v => c.ChainMaxTargets = v, 1, 128);
                    }

                    Choice("tools.chain.tree-stage", () => c.ChainTreeStage + 2, v => c.ChainTreeStage = v - 2, Stages(5));
                    Choice("tools.chain.crop-stage", () => c.ChainCropStage + 2, v => c.ChainCropStage = v - 2, Stages(10));
                    Flag("tools.chain.axe", () => c.ChainAxe, v => c.ChainAxe = v);
                    Flag("chain.stumps", () => c.ChainStumps, v => c.ChainStumps = v);
                    Flag("chain.debris", () => c.ChainDebris, v => c.ChainDebris = v);
                    Flag("chain.grass", () => c.ChainGrass, v => c.ChainGrass = v);
                    Flag("tools.chain.water", () => c.ChainWater, v => c.ChainWater = v);
                    Flag("tools.chain.harvest", () => c.ChainHarvest, v => c.ChainHarvest = v);
                    Flag("tools.chain.fertilize", () => c.ChainFertilize, v => c.ChainFertilize = v);
                    Flag("tools.chain.hoe", () => c.ChainHoe, v => c.ChainHoe = v);
                    Flag("tools.chain.mine", () => c.ChainMine, v => c.ChainMine = v);
                    Flag("chain.rocks", () => c.ChainBoulders, v => c.ChainBoulders = v);
                    Flag("chain.reduce-break-fragments", () => c.ChainReduceBreakFragments, v => c.ChainReduceBreakFragments = v);
                    Flag("chain.cost", () => c.ChainShowCost, v => c.ChainShowCost = v);
                    Number("chain.cap", () => c.ChainCap, v => c.ChainCap = v, 0, 256, slider: true);
                    Number("chain.keep-energy", () => c.ChainStaminaReserve, v => c.ChainStaminaReserve = v, 0, 200, slider: true);
                    Number("chain.keep-water", () => c.ChainWaterReserve, v => c.ChainWaterReserve = v, 0, 100, slider: true);
                    Flag("chain.young", () => c.ProtectYoungTrees, v => c.ProtectYoungTrees = v);
                    Flag("chain.fruit", () => c.ProtectFruitTrees, v => c.ProtectFruitTrees = v);
                    Flag("chain.ripe", () => c.ProtectFruitingTrees, v => c.ProtectFruitingTrees = v);
                    Flag("chain.tapper", () => c.ProtectTappers, v => c.ProtectTappers = v);
                    Flag("chain.cross", () => c.ChainCrossGroups, v => c.ChainCrossGroups = v);
                    Flag("chain.tool.axe", () => c.ChainToolAxe, v => c.ChainToolAxe = v);
                    Flag("chain.tool.pickaxe", () => c.ChainToolPickaxe, v => c.ChainToolPickaxe = v);
                    Flag("chain.tool.hoe", () => c.ChainToolHoe, v => c.ChainToolHoe = v);
                    Flag("chain.tool.water", () => c.ChainToolCan, v => c.ChainToolCan = v);
                    Flag("chain.tool.scythe", () => c.ChainToolScythe, v => c.ChainToolScythe = v);
                    break;
            }
            return rows;
        }

        private bool IsSettingsPage => _page is Page.Saving or Page.Passage or Page.Chains or Page.SmartTools or Page.Restriction
            or Page.Recycle or Page.Backpack or Page.Storage or Page.WorldMap or Page.ToolMotion or Page.Reminders or Page.BlackHole or Page.Coverage or Page.Preferences
            || _page == Page.Fishing && !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing)
                && (_fishAutomation || RestrictionPolicy.Blocks(RestrictedFeature.FishingRewards));

        private void ChangeLootPacking(bool pack)
        {
            if(pack){ModEntry.Config.BlackHolePack=true;return;}
            StardewValley.Menus.ConfirmationDialog dialog=null;
            Game1.activeClickableMenu=dialog=new StardewValley.Menus.ConfirmationDialog(Text("bh.discard-confirm"),_=>{
                if(Game1.activeClickableMenu!=dialog)return;
                Game1.exitActiveMenu();
                Game1.activeClickableMenu=this;
                ModEntry.Config.BlackHolePack=false;
                SaveConfig();
            },_=>{
                if(Game1.activeClickableMenu!=dialog)return;
                Game1.exitActiveMenu();
                Game1.activeClickableMenu=this;
            });
        }

        private void RefreshRestrictionLayout()
        {
            RevealPage();
            _mapLocations.Clear();
            _entries.Clear();
            FieldGuide.Invalidate();
            LayoutHelp(_helpBody);
        }

        private const int RecycleTabHeight=46;
        private Rectangle SettingsListBody => _page is Page.Recycle or Page.Storage
            ? new Rectangle(_settingsBody.X,_settingsBody.Y+RecycleTabHeight,_settingsBody.Width,Math.Max(0,_settingsBody.Height-RecycleTabHeight))
            : _settingsBody;
        private Rectangle RecycleTab(bool blacklist)
        {
            const int gap=10;
            int half=(_settingsBody.Width-gap)/2;
            return new Rectangle(blacklist?_settingsBody.X+half+gap:_settingsBody.X,_settingsBody.Y,
                blacklist?_settingsBody.Width-half-gap:half,37);
        }
        private void DrawRecycleTabs(SpriteBatch b)
        {
            foreach(bool blocked in new[]{false,true})
            {
                var hit=RecycleTab(blocked);
                bool selected=blocked==_recycleBlacklist;
                DrawSettingCard(b,hit,selected);
                if(selected)Panel(b,new Rectangle(hit.X+3,hit.Bottom-4,Math.Max(1,hit.Width-6),2),new Color(165,83,31));
                int n=blocked?InventoryAid.Blacklist.Count():InventoryAid.Recoverable.Count(i=>i!=null);
                Label(b,hit,Text(blocked?"bin.tab.blacklist":"bin.tab.recovery")+$"  ({n})",Game1.textColor);
            }
        }
        private bool ClickRecycleTab(int x,int y)
        {
            if(_page!=Page.Recycle)return false;
            bool blocked=RecycleTab(true).Contains(x,y);
            if(!blocked && !RecycleTab(false).Contains(x,y))return false;
            if(blocked!=_recycleBlacklist)
            {
                _recycleBlacklist=blocked;
                _settingsFirst=0;
                _drop=null;
                _slider=null;
                Game1.playSound("smallSelect");
            }
            return true;
        }

        private Rectangle StorageTab(int index)
        {
            const int gap=8;
            int width=Math.Max(1,(_settingsBody.Width-2*gap)/3);
            return new Rectangle(_settingsBody.X+index*(width+gap),_settingsBody.Y,width,37);
        }

        private void ScanStorage()
        {
            _catalog=InventoryAid.Catalog();
            _settingsFirst=0;
        }

        private void SwitchStorageTab(int index)
        {
            if(index==_storageTab)return;
            _storageTab=index;
            _settingsFirst=0;
            _drop=null;
            _slider=null;
        }

        private void DrawStorageTabs(SpriteBatch b)
        {
            for(int i=0;i<3;i++)
            {
                var hit=StorageTab(i);
                bool selected=i==_storageTab;
                DrawSettingCard(b,hit,selected);
                if(selected)Panel(b,new Rectangle(hit.X+3,hit.Bottom-4,Math.Max(1,hit.Width-6),2),new Color(165,83,31));
                string label=Text(i==0?"box.tab.settings":i==1?"box.tab.marks":"box.tab.results");
                if(i==1)label+=$"  ({InventoryAid.AutoDepositKinds.Count()})";
                if(i==2 && _catalog!=null)label+=$"  ({_catalog.Length})";
                Label(b,hit,label,Game1.textColor);
            }
        }

        private bool ClickStorageTab(int x,int y)
        {
            if(_page!=Page.Storage)return false;
            for(int i=0;i<3;i++)
            {
                if(!StorageTab(i).Contains(x,y))continue;
                if(i==2 && ModEntry.Config.BoxFind)ScanStorage();
                SwitchStorageTab(i);
                Game1.playSound("smallSelect");
                return true;
            }
            return false;
        }

        private int SettingsCapacity => Math.Max(1, SettingsListBody.Height / SettingHeight);

        private Rectangle SettingsRow(int index) => new(SettingsListBody.X, SettingsListBody.Y + index * SettingHeight,
            _settingsBody.Width, SettingHeight - 8);

        private const int CompactGap = 12;
        private const int MinimumCompactCard = 244;
        private const int CheckLabelReserve = 92;
        private sealed record SettingLine(Setting First, Setting Second = null);

        private static bool CanPair(string group, string nextGroup, int width, float firstLabel, float secondLabel)
        {
            int cell = (width-CompactGap)/2;
            return group!=null && group==nextGroup && cell>=MinimumCompactCard
                && Math.Max(firstLabel,secondLabel)+CheckLabelReserve<=cell;
        }

        private List<SettingLine> SettingLines()
        {
            var settings=Settings();
            var lines=new List<SettingLine>(settings.Count);
            for(int i=0;i<settings.Count;i++)
            {
                var a=settings[i];
                var b=i+1<settings.Count?settings[i+1]:null;
                if(a.Check && a.CompactGroup!=null && b?.Check==true && a.CompactGroup==b.CompactGroup
                    && CanPair(a.CompactGroup,b.CompactGroup,_settingsBody.Width,
                        Game1.smallFont.MeasureString(a.Title).X,Game1.smallFont.MeasureString(b.Title).X))
                {
                    lines.Add(new(a,b));i++;
                }
                else lines.Add(new(a));
            }
            return lines;
        }

        private static Rectangle SettingCell(Rectangle row, bool paired, bool trailing)
        {
            if(!paired)return row;
            int width=(row.Width-CompactGap)/2;
            return trailing? new Rectangle(row.X+width+CompactGap,row.Y,row.Width-width-CompactGap,row.Height)
                :new Rectangle(row.X,row.Y,width,row.Height);
        }

        private Rectangle SettingControl(Rectangle row)
        {
            int width = Math.Min(240, row.Width / 2);
            return new Rectangle(row.Right - width - 20, row.Center.Y - 17, width, 34);
        }

        private static Rectangle CheckBox(Rectangle control) => new(control.Right - 32, control.Center.Y - 15, 30, 30);
        private static Rectangle SliderTrack(Rectangle control, Setting setting) => new(control.X + 6, control.Center.Y - 7,
            Math.Max(20, control.Width - (setting.Format==null?66:120)), 14);

        private void DrawSettings(SpriteBatch b)
        {
            if (_picking != null) { DrawPicker(b); return; }
            if (_page==Page.Recycle)DrawRecycleTabs(b);
            if (_page==Page.Storage)DrawStorageTabs(b);
            var rows = SettingLines();
            if (_page==Page.Storage && _storageTab!=0 && rows.Count==0)
                Label(b,SettingsRow(0),Text(_storageTab==1?"box.no-marks":ModEntry.Config.BoxFind?"box.no-results":"box.scan-disabled"),Game1.textColor);
            if(_page==Page.Recycle && !_recycleBlacklist && rows.Count==0)Label(b,SettingsRow(0),Text("bin.recovery-empty"),Game1.textColor);
            int bound = Math.Max(0, rows.Count - SettingsCapacity);
            _settingsFirst = Math.Clamp(_settingsFirst, 0, bound);
            for (int i = 0; i < SettingsCapacity && _settingsFirst + i < rows.Count; i++)
            {
                var line=rows[_settingsFirst+i];
                var row=SettingsRow(i);
                bool paired=line.Second!=null;
                DrawSetting(b,line.First,SettingCell(row,paired,false),paired);
                if(paired)DrawSetting(b,line.Second,SettingCell(row,true,true),true);
            }
            if (bound > 0)
            {
                DrawButton(b, _settingsPrevious, "<", _settingsFirst > 0);
                DrawButton(b, _settingsNext, ">", _settingsFirst < bound);
            }
            if (_drop != null) DrawDrop(b);
        }

        private void DrawSetting(SpriteBatch b, Setting setting, Rectangle row, bool paired)
        {
            Rectangle control=SettingControl(row);
            DrawSettingCard(b,row,paired && row.Contains(Game1.getMouseX(),Game1.getMouseY()));
            int value=setting.Get();
            if(setting.Check)
            {
                var check=CheckBox(control);
                LabelLeft(b,new Rectangle(row.X,row.Y,check.X-row.X-6,row.Height),setting.Title,
                    Game1.textColor,paired?14:20);
                DrawCheck(b,check,value!=0,"",0,null);
                return;
            }
            LabelLeft(b,new Rectangle(row.X,row.Y,control.X-row.X-6,row.Height),setting.Title,Game1.textColor,20);
            if (setting.Run != null) DrawButton(b,control,setting.Caption);
            else if (setting.Slider) DrawNumberSlider(b, control, setting, value);
            else if (setting.Choices != null) DrawButton(b, control, setting.Choices[value] + "  v");
            else
            {
                DrawButton(b, new Rectangle(control.X, control.Y, 35, control.Height), "-", value > setting.Minimum);
                DrawButton(b, new Rectangle(control.Right - 35, control.Y, 35, control.Height), "+", value < setting.Maximum);
                Label(b, new Rectangle(control.X + 36, control.Y, control.Width - 72, control.Height),
                    setting.Format?.Invoke(value) ?? value.ToString(), Game1.textColor);
            }
        }

        private void DrawNumberSlider(SpriteBatch b, Rectangle control, Setting setting, int value)
        {
            Rectangle track = SliderTrack(control, setting);
            Panel(b, track, new Color(226, 155, 64));
            int position = track.X + (value - setting.Minimum) * track.Width / (setting.Maximum - setting.Minimum);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(track.X + 2, track.Y + 3, Math.Max(0, position - track.X - 2), 8),
                new Color(255, 207, 103));
            var knob = new Rectangle(position - 7, track.Center.Y - 11, 14, 22);
            Panel(b, knob, new Color(146, 75, 36));
            var label = new Rectangle(track.Right + 14, control.Y + 1, control.Right - track.Right - 14, control.Height - 2);
            Panel(b, label, new Color(255, 233, 171));
            Label(b, label, setting.Format?.Invoke(value) ?? value.ToString(), Game1.textColor);
        }

        private int DropCapacity => Math.Max(1, (_dropBounds.Height - 4) / ChoiceHeight);

        private void DrawDrop(SpriteBatch b)
        {
            Panel(b, _dropBounds, new Color(250, 230, 193));
            for (int i = 0; i < DropCapacity && _dropFirst + i < _drop.Choices.Length; i++)
            {
                var row = new Rectangle(_dropBounds.X + 3, _dropBounds.Y + 2 + i * ChoiceHeight, _dropBounds.Width - 6, ChoiceHeight);
                bool selected = _dropFirst + i == _drop.Get();
                if (selected || row.Contains(Game1.getMouseX(), Game1.getMouseY()))
                    b.Draw(Game1.fadeToBlackRect, row, FillActive);
                LabelLeft(b, row, _drop.Choices[_dropFirst + i], Game1.textColor, 8);
            }
        }

        private bool ClickDrop(int x, int y)
        {
            if (_drop == null)
                return false;
            var setting = _drop;
            _drop = null;
            if (_dropBounds.Contains(x, y))
            {
                int index = _dropFirst + Math.Max(0, y - _dropBounds.Y - 2) / ChoiceHeight;
                if (index < setting.Choices.Length && index < _dropFirst + DropCapacity)
                {
                    setting.Set(index);
                    if(!setting.DeferSave)SaveConfig();
                    Game1.playSound("smallSelect");
                }
            }
            return true;
        }

        private void ClickSettings(int x, int y)
        {
            if (_picking != null) { ClickPicker(x, y); return; }
            if(ClickRecycleTab(x,y) || ClickStorageTab(x,y))return;
            var rows = SettingLines();
            _settingsFirst = Math.Clamp(_settingsFirst,0,Math.Max(0,rows.Count-SettingsCapacity));
            if (_settingsPrevious.Contains(x, y) || _settingsNext.Contains(x, y))
            {
                MoveSettings(_settingsPrevious.Contains(x, y) ? -1 : 1);
                return;
            }
            if (!SettingsListBody.Contains(x, y))
                return;

            int i = (y - SettingsListBody.Y) / SettingHeight;
            if (i >= SettingsCapacity || _settingsFirst + i >= rows.Count)
                return;
            var line=rows[_settingsFirst+i];
            var full=SettingsRow(i);
            var row=SettingCell(full,line.Second!=null,false);
            Setting setting=line.First;
            if(!row.Contains(x,y))
            {
                if(line.Second==null)return;
                row=SettingCell(full,true,true);
                if(!row.Contains(x,y))return;
                setting=line.Second;
            }
            if(setting.ReadOnly)return;
            Rectangle control=SettingControl(row);
            if(setting.Run!=null){ if(control.Contains(x,y))setting.Run();return; }
            if (setting.Check)
            {
                setting.Set(1 - setting.Get());
                SaveConfig();
                Game1.playSound("smallSelect");
                return;
            }
            if (!control.Contains(x, y))
                return;

            if (setting.Slider)
            {
                _slider = setting;
                _sliderTrack = SliderTrack(control, setting);
                SlideSetting(x);
                return;
            }

            if (setting.Choices != null)
            {
                _drop = setting;
                int available = Math.Max(ChoiceHeight + 4, _settingsBody.Height);
                int maxChoices = Math.Min(setting.Choices.Length, (available - 4) / ChoiceHeight);
                int height = maxChoices * ChoiceHeight + 4;
                int top = Math.Clamp(control.Bottom, _settingsBody.Top, Math.Max(_settingsBody.Top, _settingsBody.Bottom - height));
                _dropBounds = new Rectangle(control.X, top, control.Width, height);
                _dropFirst = Math.Clamp(setting.Get() - maxChoices / 2, 0, setting.Choices.Length - maxChoices);
                return;
            }

            int delta = x < control.X + 35 ? -1 : x >= control.Right - 35 ? 1 : 0;
            if (delta != 0)
            {
                setting.Set(Math.Clamp(setting.Get() + delta, setting.Minimum, setting.Maximum));
                SaveConfig();
                Game1.playSound("smallSelect");
            }
        }

        private void SlideSetting(int x)
        {
            float fraction = Math.Clamp((x - _sliderTrack.X) / (float)_sliderTrack.Width, 0f, 1f);
            _slider.Set(_slider.Minimum + (int)Math.Round(fraction * (_slider.Maximum - _slider.Minimum)));
        }

        public override void leftClickHeld(int x, int y)
        {
            base.leftClickHeld(x, y);
            if (_slider != null)
                SlideSetting(x);
        }

        public override void releaseLeftClick(int x, int y)
        {
            base.releaseLeftClick(x, y);
            if (_slider == null)
                return;
            SlideSetting(x);
            _slider = null;
            SaveConfig();
        }

        private void MoveSettings(int delta)
        {
            if (_picking != null) { ScrollPicker(delta); return; }
            if (_drop != null)
                _dropFirst = Math.Clamp(_dropFirst + delta, 0, Math.Max(0, _drop.Choices.Length - DropCapacity));
            else
                _settingsFirst = Math.Clamp(_settingsFirst + delta, 0, Math.Max(0, SettingLines().Count - SettingsCapacity));
        }

        private Binding[] Bindings()
        {
            ModConfig c = ModEntry.Config;
            var bindings = new List<Binding>
            {
                new Binding(Text("keys.menu"), () => c.MenuKey, value => c.MenuKey = value, SButton.F9),
            };
            bool Allows(RestrictedFeature feature) => !RestrictionPolicy.Blocks(feature);
            if (Allows(RestrictedFeature.InPlaceSave))
                bindings.Add(new Binding(Text("keys.save"), () => c.QuickSaveKey, value => c.QuickSaveKey = value, SButton.None));
            if (Allows(RestrictedFeature.Chains))
                bindings.Add(new Binding(Text("tools.chain.key"), () => c.ChainModifier, value => c.ChainModifier = value, SButton.None));
            if (Allows(RestrictedFeature.SmartTools))
                bindings.Add(new Binding(Text("smart-tools.title"), () => c.SmartToolsKey, value => c.SmartToolsKey = value, SButton.None));
            if (!RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing))
                bindings.Add(new Binding(Text("fish.auto.stop-key"), () => c.AutoFishStopKey, value => c.AutoFishStopKey = value, SButton.F7));
            if (Allows(RestrictedFeature.SmartTools) || Allows(RestrictedFeature.Chains) || Allows(RestrictedFeature.ToolMovement))
                bindings.Add(new Binding(Text("keys.pause"), () => c.PauseKey, value => c.PauseKey = value, SButton.None));
            if (Allows(RestrictedFeature.Chains) || Allows(RestrictedFeature.AutoFishing) || Allows(RestrictedFeature.ToolMovement))
                bindings.Add(new Binding(Text("keys.stop"), () => c.StopActionsKey, value => c.StopActionsKey = value, SButton.None));
            if (Allows(RestrictedFeature.Backpack))
            {
                bindings.Add(new Binding(Text("bag.sort"), () => c.BagSortKey, v => c.BagSortKey = v, SButton.None));
                bindings.Add(new Binding(Text("bag.guard"), () => c.BagGuardKey, v => c.BagGuardKey = v, SButton.None));
            }
            if (Allows(RestrictedFeature.Storage))
            {
                bindings.Add(new Binding(Text("box.deposit"), () => c.BoxDepositKey, v => c.BoxDepositKey = v, SButton.None));
                bindings.Add(new Binding(Text("box.find"), () => c.BoxFindKey, v => c.BoxFindKey = v, SButton.None));
                bindings.Add(new Binding(Text("box.auto.key"), () => c.BoxMarkKey, v => c.BoxMarkKey = v, SButton.None));
            }
            if (Allows(RestrictedFeature.Recycle))
                bindings.Add(new Binding(Text("bin.toggle"), () => c.BinKey, v => c.BinKey = v, SButton.None));
            bindings.Add(new Binding(Text("bh.unpack"),()=>c.ParcelKey,v=>c.ParcelKey=v,SButton.None));
            if(IsVisible(Page.BlackHole))
                bindings.Add(new Binding(Text("page.BlackHole"),()=>c.BlackHoleKey,v=>c.BlackHoleKey=v,SButton.None));
            return bindings.ToArray();
        }

        private void DrawBindings(SpriteBatch b)
        {
            var bindings = Bindings();
            _settingsFirst = Math.Clamp(_settingsFirst, 0, Math.Max(0, bindings.Length - SettingsCapacity));
            for (int i = 0; i < SettingsCapacity && i + _settingsFirst < bindings.Length; i++)
            {
                var binding = bindings[i + _settingsFirst];
                Rectangle row = SettingsRow(i);
                Rectangle control = SettingControl(row);
                DrawSettingCard(b, row);
                LabelLeft(b, row, binding.Title, Game1.textColor, 20);
                DrawButton(b, control, binding.Title == _capture?.Title ? Text("keys.capture")
                    : DisplayKey(binding.Get().ToString()));
            }

            LabelLeft(b, new Rectangle(_settingsBody.X,_settingsBody.Bottom+4,_settingsBody.Width,34),
                _bindingNotice ?? Text("keys.help"), Game1.textColor, 4);
        }

        private void ClickBinding(int x, int y)
        {
            var bindings = Bindings();
            _settingsFirst = Math.Clamp(_settingsFirst, 0, Math.Max(0, bindings.Length - SettingsCapacity));
            for (int i = 0; i < SettingsCapacity && i + _settingsFirst < bindings.Length; i++)
                if (SettingControl(SettingsRow(i)).Contains(x, y))
                {
                    _capture = bindings[i + _settingsFirst];
                    _singleModifier = SButton.None;
                    _bindingNotice = null;
                    Game1.playSound("smallSelect");
                    return;
                }
        }

        internal bool CaptureBinding(SButton button)
        {
            if (_capture == null)
                return false;
            if (button == SButton.Escape)
                _capture = null;
            else if (button is SButton.Back or SButton.Delete)
                FinishBinding(_capture.Reset == SButton.None ? new KeybindList() : new KeybindList(_capture.Reset));
            else if (Modifiers.Contains(button))
                _singleModifier = button;
            else
            {
                var input = ModEntry.Instance.Helper.Input;
                SButton[] keys = Modifiers.Where(input.IsDown).Append(button).ToArray();
                FinishBinding(new KeybindList(new Keybind(keys)));
            }
            return true;
        }

        internal void FinishModifierBinding(SButton button)
        {
            if (_capture != null && _singleModifier == button)
                FinishBinding(new KeybindList(button));
        }

        private void FinishBinding(KeybindList value)
        {
            string key = value.ToString();
            if (value.IsBound && Bindings().Any(b => b.Title != _capture.Title && b.Get().IsBound &&
                b.Get().ToString().Split(',').Any(k => string.Equals(k.Trim(),key,StringComparison.OrdinalIgnoreCase))))
            {
                _bindingNotice = Text("keys.conflict");
                return;
            }
            _capture.Set(value);
            _capture = null;
            _singleModifier = SButton.None;
            _bindingNotice = null;
            SaveConfig();
            LayoutHelp(_helpBody);
            Game1.playSound("smallSelect");
        }

        private static string DisplayKey(string key) => key switch
        {
            "MouseX1" => Text("help.key.mouse-x1"),
            "MouseX2" => Text("help.key.mouse-x2"),
            "LeftAlt" => Text("help.key.left-alt"),
            "None" or "" => Text("keys.unbound"),
            _ => key.Replace("LeftControl", "Ctrl").Replace("LeftShift", "Shift")
        };
    }
}

