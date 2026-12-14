using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using ItemObject = StardewValley.Object;

public sealed partial class Probe
{
    private static GameLocation chainProbeMap;
    private static Axe chainProbeAxe;
    private static readonly List<Debris> chainImmediateCosmetic = new();
    private static readonly List<Debris> chainControlLoot = new();
    private static readonly Point chainSeed = new(37,25);
    private Tree[] chainProbeTrees;
    private bool chainSeedFell, chainNeighborsFell, chainChecksDone;
    private float chainStartAge;
    private readonly List<Debris> chainDebrisAdded = new();

    // Inject comparable markers only into expanded native Axe.DoFunction calls.
    // Natural tree states and wood are checked separately from these markers.
    private static void ChainMarkersPostfix(Axe __instance, GameLocation location, int x, int y)
    {
        if(!ReferenceEquals(location,chainProbeMap) || !ReferenceEquals(__instance,chainProbeAxe))return;
        if(!(bool)AccessTools.Field(Feature("FarmChains"),"expanding").GetValue(null))return;
        if(x/64 != chainSeed.X+1 || y/64 != chainSeed.Y || chainImmediateCosmetic.Count!=0)return;
        Vector2 source=new(x,y);
        var cosmetic=new Debris("(O)390",2,source,source,1f);
        cosmetic.debrisType.Value=Debris.DebrisType.CHUNKS;
        var loot=new Debris(ItemRegistry.Create("(O)390",3,2),source,source);
        chainImmediateCosmetic.Add(cosmetic);
        chainControlLoot.Add(loot);
        location.debris.Add(cosmetic);
        location.debris.Add(loot);
    }

    private void ProbeChainFragments()
    {
        if(!Context.IsPlayerFree)return;
        var p=Game1.player;
        var f=Game1.currentLocation;
        if(state==1)
        {
            Require(!(bool)Cfg("ChainReduceBreakFragments"),"chain particles are kept by default");
            Set("AutoQuickSave",false);
            Set("ChainEnabled",true);
            Set("ChainAxe",true);
            Set("ChainToolAxe",true);
            Set("ChainStumps",false);
            Set("ChainSameKind",true);
            Set("ChainTreeStage",-1);
            Set("ChainCap",8);
            Set("ChainShape",Enum.Parse(Feature("ChainMode"),"Connected"));
            Set("ChainConnectedGap",0);
            Set("ChainConnectedLimit",8);
            Set("BlackHoleKeepNativeNearFX",false);
            var h=new Harmony("local.RiftIsolated.ChainFragments");
            h.Patch(AccessTools.Method(typeof(Axe),nameof(Axe.DoFunction)),
                postfix:new HarmonyMethod(typeof(Probe),nameof(ChainMarkersPostfix)));
        }
        if(state is 1 or 3)
        {
            bool reduce=state==3;
            if(reduce)
            {
                var menu=AuditMenu("Chains");
                MeasureIntensityClick(menu,"chain.reduce-break-fragments",0,false);
                Game1.exitActiveMenu();
                Require((bool)Cfg("ChainReduceBreakFragments"),"actual chain menu toggle enables particle reduction");
                Require(!(bool)Cfg("BlackHoleKeepNativeNearFX"),"chain toggle leaves black-hole/whale preference unchanged");
            }
            chainProbeMap=f;
            chainProbeAxe=new Axe{UpgradeLevel=4};
            FillBag();
            Equip(chainProbeAxe);
            chainProbeTrees=Enumerable.Range(0,3).Select(i=>{
                Point at=chainSeed+new Point(i,0);
                Clear(f,at);
                var tree=new Tree("1",5);
                tree.health.Value=1;
                f.terrainFeatures[at.ToVector2()]=tree;
                return tree;
            }).ToArray();
            chainImmediateCosmetic.Clear();
            chainControlLoot.Clear();
            chainDebrisAdded.Clear();
            chainSeedFell=chainNeighborsFell=chainChecksDone=false;
            f.debris.OnValueAdded+=chainDebrisAdded.Add;
            AccessTools.Field(Feature("FarmChains"),"armed").SetValue(null,((Item)chainProbeAxe,f,240));
            chainProbeAxe.DoFunction(f,chainSeed.X*64+32,chainSeed.Y*64+32,0,p);
            chainSeedFell=chainProbeTrees[0].falling.Value;
            chainStartAge=tick;
            state++;
            return;
        }
        var trim=state==4;
        chainNeighborsFell|=chainProbeTrees.Skip(1).All(t=>t.falling.Value);
        if(!chainChecksDone && chainImmediateCosmetic.Count==1)
        {
            Require(f.debris.Contains(chainImmediateCosmetic[0])!=trim,"scoped cosmetic marker is only removed with reduction enabled");
            var loot=chainControlLoot.Single();
            Require(f.debris.Contains(loot) && loot.item?.Stack==3 && loot.item.Quality==2,"controlled collectible debris keeps identity, exact stack and gold quality");
            chainChecksDone=true;
        }
        if(tick-chainStartAge<300)return;
        f.debris.OnValueAdded-=chainDebrisAdded.Add;
        Require(chainChecksDone && chainSeedFell && chainNeighborsFell,"native initial and expanded oaks all enter the falling state");
        Require(chainProbeTrees.All(t=>t.stump.Value&&!t.falling.Value),"all three native falls settle as stumps");
        int nativeWood=chainDebrisAdded.Where(d=>d.item?.QualifiedItemId=="(O)388" || d.itemId.Value is "388" or "(O)388")
            .Sum(d=>d.item?.Stack??d.Chunks.Count);
        Require(nativeWood>0,"native falling trees emit collectible wood");
        Record("chain particles",FormattableString.Invariant($"reduced={trim} native wood emitted={nativeWood}; synthetic markers separately checked; actual Axe.DoFunction with simulated arming"));
        foreach(var d in chainDebrisAdded)f.debris.Remove(d);
        if(state==2){state=3;return;}
        chainProbeMap=null;
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}