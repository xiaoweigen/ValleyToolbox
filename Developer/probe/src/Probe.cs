using StardewValley.WorldMaps;

using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using Obj = StardewValley.Object;

public sealed partial class Probe : Mod
{
    private static string root;

    private static KeybindList forcedKey;
    private static object config;
    private static Type checkpoint;
    private static string SaveName,suite;
    private int state,tick,wait;
    private static Type Feature(string name)=>AccessTools.TypeByName("FishCatchCount."+name);
    private static string Report=>Path.Combine(root,suite+".txt");

    // This fixture changes the test farm. Refuse to run from a player's Mods directory.
    public override void Entry(IModHelper helper)
    {
        root=Path.GetFullPath(Path.Combine(helper.DirectoryPath,"..",".."));
        suite=Environment.GetEnvironmentVariable("PAIN112_TEST");
        if(!string.Equals(root,Path.Combine(Path.GetTempPath(),"Blackhole-121"),StringComparison.OrdinalIgnoreCase)
            || suite is not ("bhChainFragments" or "bhPullTiming" or "bhNearParticles" or "bhFruitHarvest" or "bhFruitBaseline" or "chestWithdraw" or "chestWithdrawReload" or "chestWithdrawFull" or "mineEntranceWarp" or "navigationFrequency" or "autoChestDeposit" or "recycleTabs" or "parcelCursorClose" or "mapProgressWarp" or "mapNearestWarp" or "bhAnimationAudio" or "bhCoreGlow" or "inspectionWarp" or "bhDesertTerrain" or "saveCornerAuto" or "saveCornerManual" or "bhDirectWhale" or "bhFoldVisual" or "abortMenu" or "abortNoCollect" or "inventoryParcel" or "chestParcel" or "chestParcelBig" or "chestParcelReload" or "bhQuickFold" or "bhLandingRing" or "bhLootCatalog" or "bhWorldDense" or "bhWorldPack" or "bhCropBaseline" or "bhCropNew" or "bhCropOld" or "bhFxMenu" or "bhFxMenuBaseline" or "nativeCraftUi" or "bhNoFx" or "resolutionUi" or "bhWorldForage" or "bhActions" or "uiCompact" or "parcelSpace" or "bhDualCore" or "bhDualCoreReload" or "bhWhaleQuality" or "bhLiveBreak" or "bhThemes" or "parcelSwing" or "parcelIndoor" or "parcelBag" or "parcelBagLoad" or "parcelBagReset" or "parcelBagFinal" or "parcelSave" or "parcelLoad" or "parcelEdge" or "parcelMine" or "toolNormal" or "toolEdge" or "toolInterrupted" or "toolHold" or "features123" or "bhBench" or "bhStorageLoad" or "bhStorage" or "bhRender" or "bhSplit" or "bhBase" or "bhAll" or "bhFX" or "bhFilm" or "bhMine" or "bhSkull" or "bhControls" or "bhArea" or "bhWorld" or "bhSave" or "bhLoad")) return;
        string copy=Directory.GetDirectories(Path.Combine(root,"Saves")).Single();
        if(new[]{root,Path.Combine(root,"Saves"),copy}.Any(d=>(new DirectoryInfo(d).Attributes&FileAttributes.ReparsePoint)!=0))throw new Exception("Linked save");
        SaveName=Path.GetFileName(copy);
        var harmony=new Harmony("local.RiftIsolated");
        var getPath=AccessTools.Method(AccessTools.TypeByName("StardewValley.Program"),"GetSavesFolder");
        harmony.Patch(getPath,prefix:new HarmonyMethod(typeof(Probe),nameof(Saves)));
        if(!string.Equals((string)getPath.Invoke(null,null),Path.Combine(root,"Saves")))throw new Exception("Save isolation");
        harmony.Patch(AccessTools.Method(typeof(KeybindList),"JustPressed"),postfix:new HarmonyMethod(typeof(Probe),nameof(ForceJustPressed)));
        if(suite=="bhSplit")LimitToLocal(harmony);
        if(suite=="nativeCraftUi")RegisterNativeCraftFixture(helper);
        helper.Events.GameLoop.UpdateTicked+=Update;
    }
    private void Update(object sender,UpdateTickedEventArgs args)
    {
        try{
            if(suite=="bhSplit" && Context.ScreenId!=0){ Guest();return; }
            if(++tick==100){Game1.activeClickableMenu=null;SaveGame.Load(SaveName);}
            if(tick>3600)throw new TimeoutException(suite);
            if(!Context.IsWorldReady||Game1.fadeToBlack||Game1.locationRequest!=null||++wait<22)return;
            if(state==0 && Context.IsPlayerFree){
                config=AccessTools.Field(Feature("ModEntry"),"Config").GetValue(null);
                if(!suite.StartsWith("bhDualCore")){
                    Game1.player.modData["local.FishCatchCount_Singularity/WelcomeTrials1"]="3";
                    foreach(var id in new[]{"(O)local.FishCatchCount_Singularity_TrialRegion","(O)local.FishCatchCount_Singularity_TrialWorld"})
                        Game1.player.Items.ReduceId(id,Game1.player.Items.CountId(id));
                }
                checkpoint=Feature("CheckpointSave");
                if(suite=="bhSkull"){
                    Game1.MasterPlayer.mailReceived.Add("HasSkullKey");
                    Game1.MasterPlayer.mailReceived.Add("ccVault");
                    Game1.warpFarmer("UndergroundMine125",12,9,2);
                }
                else if(suite=="bhMine")Game1.warpFarmer("UndergroundMine55",12,9,2);
                else Game1.warpFarmer("Farm",36,25,1);
                state=1;wait=0;return;
            }
            if(state>0){
                if(suite=="bhSplit")Host();
                else if(suite is "bhStorage" or "bhStorageLoad")StorageTest();
                else if(suite is "chestParcel" or "chestParcelBig" or "chestParcelReload")ChestParcels();
                else if(suite is "saveCornerAuto" or "saveCornerManual")SaveCornerTest();
                else if(suite=="bhDesertTerrain")DesertTerrain();
                else if(suite=="mineEntranceWarp")MineEntranceWarp();
                else if(suite=="mapProgressWarp")MapProgressWarp();
                else if(suite=="mapNearestWarp")MapNearestWarp();
                else if(suite=="bhAnimationAudio")AnimationAudio();
                else if(suite=="bhCoreGlow")CoreGlowTest();
                else if(suite=="inspectionWarp")InspectionWarpTest();
                else if(suite=="bhDirectWhale")DirectWhale();
                else if(suite=="bhFoldVisual")VoidFoldVisual();
                else if(suite is "abortMenu" or "abortNoCollect")AbortSettlement();
                else if(suite=="inventoryParcel")InventoryParcels();
                else if(suite=="parcelSpace")ParcelSpace();
                else if(suite is "chestWithdraw" or "chestWithdrawReload" or "chestWithdrawFull")WithdrawalProtection();
                else if(suite=="autoChestDeposit")AutoStorage();
                else if(suite=="navigationFrequency")NavigationFrequency();
                else if(suite=="recycleTabs")RecycleTabs();
                else if(suite=="parcelCursorClose")ParcelCursorClose();
                else if(suite.StartsWith("parcel"))ParcelTest();
                else if(suite=="bhRender")Compat();
                else if(suite.StartsWith("tool"))ToolsTest();
                else if(suite=="uiCompact")UiCompact();
                else if(suite is "chestParcel" or "chestParcelBig" or "chestParcelReload" or "bhQuickFold" or "bhLandingRing")ShortEffects();
                else if(suite=="bhLootCatalog")LootCatalog();
                else if(suite is "bhWorldDense" or "bhWorldPack")WorldDense();
                else if(suite=="bhWorldForage")WorldForage();
                else if(suite=="bhPullTiming")PullTiming();
                else if(suite=="bhNearParticles")NearParticles();
                else if(suite=="bhChainFragments")ProbeChainFragments();
                else if(suite is "bhFruitHarvest" or "bhFruitBaseline")FruitHarvest();
                else if(suite.StartsWith("bhCrop"))CropMatrix(); else if(suite.StartsWith("bhFxMenu"))EffectPreset(); else if(suite=="nativeCraftUi")NativeCraftUi(); else if(suite=="bhNoFx")NoCleanupFx(); else if(suite=="resolutionUi")ResolutionUi(); else if(suite=="bhActions")RunCleanupActions();
                else if(suite=="features123")Features123();
                else if(suite.StartsWith("bhDualCore"))DualCore(); else if(suite=="bhWhaleQuality")WhaleQuality(); else if(suite=="bhLiveBreak")LiveBreakTest(); else if(suite=="bhThemes")ThemesTest(); else BlackTest();
            }
        }catch(Exception ex){Log("FAIL "+ex);Environment.Exit(1);}
    }
    private static bool Saves(ref string __result) { __result = Path.Combine(root, "Saves"); return false; }
    private static string SaveFile() => Path.Combine(root, "Saves", SaveName, SaveName);
    private static void ForceJustPressed(KeybindList __instance, ref bool __result)
    {
        if (ReferenceEquals(__instance, forcedKey))
            __result = true;
    }
    private static void Clear(GameLocation farm,params Point[] tiles)
    {foreach(var t in tiles){farm.objects.Remove(t.ToVector2());farm.terrainFeatures.Remove(t.ToVector2());}}
    private static void Equip(Tool tool)
    {
        Game1.player.Items[0]=tool; Game1.player.CurrentToolIndex=0; Game1.player.Stamina=Game1.player.MaxStamina;
        Game1.player.toolPower.Value=0;
    }
    private static object Cfg(string key)=>AccessTools.Property(config.GetType(),key).GetValue(config);
    private static void Set(string key,object value)=>AccessTools.Property(config.GetType(),key).SetValue(config,value);
    private static IClickableMenu AuditMenu(string name)
    {
        var m=(IClickableMenu)Activator.CreateInstance(Feature("PainPointMenu"));
        Game1.activeClickableMenu=m;
        Call(m,"SelectPage",Enum.Parse(Field(m,"_page").GetType(), name));
        return m;
    }
    private static void Record(string topic, string evidence) => Log($"MEASURE {topic} | {evidence}");
    private static void Place(GameLocation location, Point tile, string id)
    {
        var item=(Obj)ItemRegistry.Create(id);
        item.TileLocation=tile.ToVector2(); item.IsSpawnedObject=id=="(O)16";
        location.objects[tile.ToVector2()]=item;
    }
    private static object Category(string item) => Enum.Parse(Feature("RestrictedFeature"),item);
    private static bool Blocked(string item)
        => (bool)Call(Feature("RestrictionPolicy"),"Blocks",Category(item));
    private static void Capture(IClickableMenu menu,string file)
    {
        var device=Game1.graphics.GraphicsDevice;var prior=device.GetRenderTargets();
        var original=Game1.spriteBatch;int w=Game1.uiViewport.Width,h=Game1.uiViewport.Height;
        using var target=new RenderTarget2D(device,w,h); using var batch=new SpriteBatch(device);
        try { device.SetRenderTarget(target);device.Clear(new Color(49,42,31));Game1.spriteBatch=batch;
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);menu.draw(batch);batch.End(); }
        finally {Game1.spriteBatch=original;device.SetRenderTargets(prior);}
        using var output=File.Create(Path.Combine(root,file+".png"));target.SaveAsPng(output,w,h);
    }

    private static object Field(object obj,string name)=>AccessTools.Field(obj.GetType(),name).GetValue(obj);
    private static object Call(Type type,string name,params object[] args)=>AccessTools.Method(type,name).Invoke(null,args);
    private static object Call(object obj,string name,params object[] args)=>AccessTools.Method(obj.GetType(),name).Invoke(obj,args);
    private static void Require(bool ok,string text){if(!ok)throw new Exception(text);Log("OK "+text);}
    private static void Log(string text)=>File.AppendAllText(Report,text+Environment.NewLine);
    private static void Done(){Log("PASS");Environment.Exit(0);}
}

