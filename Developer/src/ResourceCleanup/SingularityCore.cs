using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.Menus;

namespace FishCatchCount;

public partial class ModConfig
{
    public bool BlackHoleCheats {get;set;}
    public bool BlackHoleEnabled {get;set;}
    public KeybindList BlackHoleKey {get;set;}=KeybindList.Parse("LeftControl + LeftShift + B");
    public KeybindList ParcelKey {get;set;}=KeybindList.Parse("LeftControl + LeftShift + P");
    public bool BlackHoleGround {get;set;}=true;
    public bool BlackHoleAutoClaim {get;set;}
    public bool BlackHoleRequireCore {get;set;}
    public bool BlackHoleFreeCore {get;set;}=true;
    public int BlackHoleScope {get;set;}
    public string[] BlackHoleAreas {get;set;}=new[]{"Farm"};
    public string[] BlackHoleProtect {get;set;}=Array.Empty<string>();
    public string[] BlackHoleCustomMaps {get;set;}=Array.Empty<string>();
    public bool BlackHoleDestroy {get;set;}=true;
    public bool BlackHoleCollectDrops {get;set;}=true;
    public bool BlackHolePickForage {get;set;}
    public bool BlackHoleHarvestCrops {get;set;}
    public bool BlackHoleTrees {get;set;}=true;
    public bool BlackHoleStones {get;set;}=true;
    public bool BlackHoleBrush {get;set;}=true;
    public bool BlackHoleGrass {get;set;}
    public bool BlackHoleClumps {get;set;}=true;
    public int BlackHoleScale {get;set;}=100;
    public int BlackHoleSpeed {get;set;}=100;
    public int BlackHoleParticles {get;set;}=32;
    public int BlackHoleDistortion {get;set;}=75;
    public int BlackHoleFormationMs {get;set;}=1670;
    public int BlackHoleBreakMs {get;set;}=2710;
    public int BlackHoleAbsorbMs {get;set;}=5220;
    public int BlackHolePullTiming {get;set;} // 0 after break, 1 as distortion recedes, 2 after the effect
    public int BlackHoleBatch {get;set;}=48;
    public bool BlackHoleShowEffects {get;set;}=true;
    public bool BlackHoleLowFX {get;set;}
    public int BlackHoleAnimation {get;set;}=3; // 0 classic, 1 pressure, 2 void release, 3 whale, 4 fold, 5 direct impact
    public bool BlackHoleConfirmEveryUse {get;set;}
    public int BlackHoleMutedAnimations {get;set;} // opt-out per animation (one bit per style)
    public bool BlackHoleMuteMusic {get;set;}=true;
    public bool BlackHoleWhaleHD {get;set;}
    public int BlackHoleWhaleScale {get;set;}=50;
    public bool BlackHoleLocalFX {get;set;}
    public bool BlackHoleKeepNativeNearFX {get;set;}=true;
}

internal static class SingularityCore
{
    // Preserve the old item ID so existing cores become reusable world cores in place.
    internal const string Id="local.FishCatchCount_Singularity";
    internal const string Key="(O)"+Id;
    internal const string RegionId=Id+"_Region", RegionKey="(O)"+RegionId;
    internal const string TrialRegionId=Id+"_TrialRegion", TrialRegionKey="(O)"+TrialRegionId;
    internal const string TrialWorldId=Id+"_TrialWorld", TrialWorldKey="(O)"+TrialWorldId;
    private const string Image="Mods/local.FishCatchCount/Core";
    private const string Welcome=Id+"/WelcomeTrials1";
    internal static bool IsCore(string id)=>id is Key or RegionKey or TrialRegionKey or TrialWorldKey;
    internal static bool IsTrial(string id)=>id is TrialRegionKey or TrialWorldKey;
    internal static bool IsWorld(string id)=>id is Key or TrialWorldKey;
    internal static string PermanentKey(bool world)=>world?Key:RegionKey;

    internal const string NativeRegionRecipe="local.FishCatchCount.Cleanup.Region";
    internal const string NativeWorldRecipe="local.FishCatchCount.Cleanup.World";

    internal static void Register(IModHelper h,Harmony harmony)
    {
        h.Events.Content.AssetRequested+=(_,e)=>
        {
            for(int i=0;i<4;i++)
            {
                int variant=i;
                if(e.NameWithoutLocale.IsEquivalentTo(Image+variant))
                    e.LoadFrom(()=>CreateIcon(variant),AssetLoadPriority.Exclusive);
            }
            if(e.NameWithoutLocale.IsEquivalentTo("Data/CraftingRecipes")) e.Edit(data=>
            {
                var recipes=data.AsDictionary<string,string>().Data;
                recipes.TryAdd(NativeRegionRecipe,NativeRecipe(RegionRecipe,RegionKey));
                recipes.TryAdd(NativeWorldRecipe,NativeRecipe(WorldRecipe,Key));
            });
            if(e.NameWithoutLocale.IsEquivalentTo("Data/Objects")) e.Edit(data=>
            {
                var objects=data.AsDictionary<string,ObjectData>().Data;
                void Add(string id,string label,string description,int variant)
                {
                    objects[id]=new ObjectData
                    {
                        Name=id, DisplayName=Singularity.T(label), Description=Singularity.T(description),
                        Type="Basic", Category=-8, Price=0, Texture=Image+variant, SpriteIndex=0, Edibility=-300,
                        ContextTags=new(){"not_placeable"}, CanBeGivenAsGift=false, CanBeTrashed=true, ExcludeFromShippingCollection=true,
                        ExcludeFromRandomSale=true
                    };
                }
                Add(Id,"core","description",0);
                Add(RegionId,"core.region","description.region",1);
                Add(TrialWorldId,"core.trial.world","description.trial.world",2);
                Add(TrialRegionId,"core.trial.region","description.trial.region",3);
            });
        };
        h.Events.GameLoop.SaveLoaded+=(_,_)=>LearnNativeRecipes();
        // A farmer gets each trial once. A full backpack leaves the outstanding grant pending.
        h.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>{ LearnNativeRecipes(); GrantTrials(); };
        harmony.Patch(AccessTools.Method(typeof(CraftingPage),"GetRecipesToDisplay"),
            postfix:new HarmonyMethod(typeof(SingularityCore),nameof(FilterNativeRecipes)));
        harmony.Patch(AccessTools.Method(typeof(CraftingPage),"clickCraftingRecipe"),
            prefix:new HarmonyMethod(typeof(SingularityCore),nameof(AllowNativeCraft)));
        // Vanilla otherwise counts every added asset entry toward Master Crafter and Perfection.
        // Substitute a filtered view only in these two readers; never mutate the live asset.
        var progress=new HarmonyMethod(typeof(SingularityCore),nameof(FilterVanillaCraftingProgress));
        harmony.Patch(AccessTools.Method(typeof(Utility),nameof(Utility.getCraftedRecipesPercent)),transpiler:progress);
        harmony.Patch(AccessTools.Method(typeof(Stats),nameof(Stats.checkForCraftingAchievements)),transpiler:progress);
    }

    private static Dictionary<string,string> RecipesForVanillaProgress()
    {
        var recipes=CraftingRecipe.craftingRecipes;
        return recipes.Keys.Any(IsNativeRecipe)
            ? recipes.Where(pair=>!IsNativeRecipe(pair.Key)).ToDictionary(pair=>pair.Key,pair=>pair.Value,recipes.Comparer)
            : recipes;
    }
    private static IEnumerable<CodeInstruction> FilterVanillaCraftingProgress(IEnumerable<CodeInstruction> code)
    {
        var field=AccessTools.Field(typeof(CraftingRecipe),nameof(CraftingRecipe.craftingRecipes));
        var replacement=AccessTools.Method(typeof(SingularityCore),nameof(RecipesForVanillaProgress));
        foreach(var ins in code)
        {
            if(ins.opcode==OpCodes.Ldsfld && Equals(ins.operand,field))
            {
                ins.opcode=OpCodes.Call;
                ins.operand=replacement;
            }
            yield return ins;
        }
    }

    private static bool IsNativeRecipe(string key)=>key is NativeRegionRecipe or NativeWorldRecipe;
    private static bool RecipesAllowed=>SessionAccess.Solo && !RestrictionPolicy.Blocks(RestrictedFeature.BlackHole);
    private static void LearnNativeRecipes()
    {
        if(!RecipesAllowed)return;
        var learned=Game1.player.craftingRecipes;
        if(!learned.ContainsKey(NativeRegionRecipe))learned.Add(NativeRegionRecipe,0);
        if(!learned.ContainsKey(NativeWorldRecipe))learned.Add(NativeWorldRecipe,0);
    }
    private static void FilterNativeRecipes(List<string> __result)
    {
        if(!RecipesAllowed)__result.RemoveAll(IsNativeRecipe);
    }
    private static bool AllowNativeCraft(ClickableTextureComponent __0,
        List<Dictionary<ClickableTextureComponent,CraftingRecipe>> ___pagesOfCraftingRecipes,int ___currentCraftingPage)
    {
        if(___currentCraftingPage<0 || ___currentCraftingPage>=___pagesOfCraftingRecipes.Count
            || !___pagesOfCraftingRecipes[___currentCraftingPage].TryGetValue(__0,out var recipe) || !IsNativeRecipe(recipe.name))return true;
        return Singularity.Available && !Singularity.Active || Singularity.Reject("off");
    }
    private static string NativeRecipe(IEnumerable<(string Id,int Count)> recipe,string output)
        =>string.Join(" ",recipe.Select(row=>row.Id+" "+row.Count))+"/Home/"+output+" 1/false/null";

    internal static void GrantTrials()
    {
        if(!Context.IsWorldReady || !Context.IsPlayerFree || !SessionAccess.Solo || Singularity.Active
            || SaveGame.IsProcessing || Game1.game1.IsSaving || Game1.newDay
            || RestrictionPolicy.Blocks(RestrictedFeature.BlackHole))return;
        var p=Game1.player;
        int saved=p.modData.TryGetValue(Welcome,out var value) && int.TryParse(value,out var bitmask)?bitmask:0;
        int flags=saved;
        void GiveOne(string id,int bit)
        {
            if((flags&bit)!=0)return;
            var item=ItemRegistry.Create(id);
            if(p.Items.CountId(id)>0 || p.couldInventoryAcceptThisItem(item) && p.addItemToInventoryBool(item))
            {
                flags|=bit;
                p.modData[Welcome]=flags.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        GiveOne(TrialRegionKey,1);
        GiveOne(TrialWorldKey,2);
        if(flags!=saved)Singularity.Notify(flags==3?"welcome.complete":"welcome.partial");
    }

    private static Texture2D CreateIcon(int variant)
    {
        var resource=variant switch
        {
            1=>"cleanup-region.png",
            2=>"cleanup-world-trial.png",
            3=>"cleanup-region-trial.png",
            _=>"cleanup-world.png"
        };
        using var stream=RiftPass.Asset(resource);
        return Texture2D.FromStream(Game1.graphics.GraphicsDevice,stream);
    }

    // The standalone panel and the two uniquely keyed native crafting rows share a single cost table.
    private static readonly (string Id,int Count)[] WorldRecipe={("(O)335",3),("(O)382",5),("(O)769",3),("(O)768",1)};
    private static readonly (string Id,int Count)[] RegionRecipe={("(O)334",1),("(O)388",2)};
    internal static bool CanClaimCheat=>Singularity.Available && ModEntry.Config.BlackHoleCheats
        && !RestrictionPolicy.Blocks(RestrictedFeature.BlackHoleCheats);

    internal static bool ClaimCheat(bool world)
    {
        if(!CanClaimCheat || Singularity.Active)return Singularity.Reject("off");
        var p=Game1.player;
        string id=PermanentKey(world);
        if(p.Items.CountId(id)>0)return Singularity.Reject("cheat.owned");
        var core=ItemRegistry.Create(id);
        if(!p.couldInventoryAcceptThisItem(core) || !p.addItemToInventoryBool(core))return Singularity.Reject("full");
        Game1.playSound("coin");
        Singularity.Notify("given");
        return true;
    }

    internal static bool Craft(bool world)
    {
        if(!Singularity.Available || Singularity.Active)return Singularity.Reject("off");
        var p=Game1.player;
        var recipe=world?WorldRecipe:RegionRecipe;
        if(recipe.Any(r=>p.Items.CountId(r.Id)<r.Count))return Singularity.Reject(world?"missing":"missing.region");
        var core=ItemRegistry.Create(PermanentKey(world));
        // A legacy stack can accept another world core. Otherwise require an available slot before payment.
        if(!p.couldInventoryAcceptThisItem(core) || !p.addItemToInventoryBool(core))return Singularity.Reject("full");
        foreach(var r in recipe)p.Items.ReduceId(r.Id,r.Count);
        Game1.playSound("coin");
        Singularity.Notify("given");
        return true;
    }
}
