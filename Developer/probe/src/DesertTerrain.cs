using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;

public sealed partial class Probe
{
    private readonly Point desertTestStone=new(37,34), oasisTestStone=new(4,5);
    private Desert desertTest;
    private GameLocation oasisTest;
    private KeyValuePair<Vector2,Tree> desertNativePalm;
    private readonly List<(GameLocation Map,Point Tile)> crossMapBreaks=new();
    private object desertCast;
    private readonly List<(GameLocation Map,Debris Drop)> desertDrops=new();

    private void DesertTerrain()
    {
        if(!Context.IsPlayerFree || Session!=null)return;
        var player=Game1.player;
        if(state==1)
        {
            foreach(var flag in new[]{"AutoQuickSave","BlackHoleShowEffects","BlackHoleGround","BlackHoleAutoClaim","BlackHoleConfirmEveryUse","BlackHoleHarvestCrops","BlackHolePickForage"})Set(flag,false);
            foreach(var flag in new[]{"BlackHoleEnabled","BlackHoleDestroy","BlackHoleCollectDrops","BlackHoleTrees","BlackHoleStones","BlackHolePack","BlackHoleAll"})Set(flag,true);
            player.modData.Remove(QueueId);
            desertTest=(Desert)Game1.getLocationFromName("Desert");
            oasisTest=Game1.getLocationFromName("SandyHouse");
            Require(desertTest!=null && oasisTest!=null,"native Desert and Oasis exist");
            Game1.MasterPlayer.mailReceived.Remove("ccVault");
            player.locationsVisited.Remove("Desert");
            Clear(desertTest,desertTestStone);Place(desertTest,desertTestStone,"(O)343");
            Clear(oasisTest,oasisTestStone);Place(oasisTest,oasisTestStone,"(O)343");
            var palms=desertTest.terrainFeatures.Pairs.Where(p=>p.Value is Tree tr && tr.treeType.Value==Tree.palmTree)
                .Select(p=>new KeyValuePair<Vector2,Tree>(p.Key,(Tree)p.Value)).ToArray();
            Require(palms.Length>0,"native desert terrain fixture includes actual palm tree records");
            desertNativePalm=palms[0];
            var plan=BHPlan(true);
            Require(!BHMaps(plan).Contains(desertTest),"locked bus blocks desert even if its tile data already exists");
            Require(!BHMaps(plan).Contains(oasisTest),"Oasis shop interior isn't a world cleanup map");
            UseDesertCore(key);state=2;return;
        }
        if(state==2)
        {
            Require(desertTest.terrainFeatures.TryGetValue(desertNativePalm.Key,out var palm)&&ReferenceEquals(palm,desertNativePalm.Value)
                && desertTest.objects.ContainsKey(desertTestStone.ToVector2()),"actual world core preserves locked desert palm and rock");
            Game1.MasterPlayer.mailReceived.Add("ccVault");
            Require(!player.locationsVisited.Contains("Desert"),"desert not yet visited in test progress");
            var plan=BHPlan(true);
            Require(BHMaps(plan).Contains(desertTest),"bus repair unlocks remote desert before first visit");
            Require((bool)Call(plan,"CanBreak",desertTest,desertNativePalm.Key,desertNativePalm.Value),"native Desert palm type enters actual destruction policy");
            Require(!BHMaps(plan).Contains(oasisTest),"bus repair doesn't expose Oasis shop to world cleanup");
            foreach(var (name,wanted) in new[]{("Farm",new Point(35,23)),("Town",new Point(43,50)),("Forest",new Point(35,39)),("Backwoods",new Point(18,14)),("Beach",new Point(19,17))})
            {
                var map=Game1.getLocationFromName(name);
                Require(map!=null && (bool)Call(plan,"Eligible",map),"public map eligible: "+name);
                Point tile=(from dy in Enumerable.Range(-10,21) from dx in Enumerable.Range(-10,21)
                    let at=wanted+new Point(dx,dy)
                    where map.isTileOnMap(at.ToVector2()) && !map.isWaterTile(at.X,at.Y)
                    && (bool)Call(plan,"Tile",map,at.ToVector2())
                    orderby Math.Abs(dx)+Math.Abs(dy)
                    select at).First();
                Clear(map,tile);Place(map,tile,"(O)343");crossMapBreaks.Add((map,tile));
            }
            var beach=(Beach)Game1.getLocationFromName("Beach");
            beach.bridgeFixed.Value=false;
            Require(!(bool)Call(plan,"Tile",beach,new Vector2(75,13)),"locked tide pools remain protected");
            Require(!BHMaps(plan).Any(m=>m is MineShaft or VolcanoDungeon),"world scope still excludes generated mine floors");
            desertTest.debris.OnValueAdded+=DesertDropAdded;
            UseDesertCore(key);state=3;return;
        }
        if(state==3)
        {
            desertTest.debris.OnValueAdded-=DesertDropAdded;
            Require(!desertTest.terrainFeatures.ContainsKey(desertNativePalm.Key) && !desertTest.objects.ContainsKey(desertTestStone.ToVector2()),
                "world core from farm removes native desert palm and rock without a prior visit");
            var material=desertDrops.Where(p=>p.Drop.debrisType.Value is Debris.DebrisType.OBJECT or Debris.DebrisType.RESOURCE).ToArray();
            Require(material.Length>0 && material.All(x=>!x.Map.debris.Contains(x.Drop)), "native desert material drops were collected from the source map");
            Require((int)Field(desertCast,"removed")>=material.Length,"world accounting includes absorbed desert material");
            foreach(var (map,tile) in crossMapBreaks)
                Require(!map.objects.ContainsKey(tile.ToVector2()),"actual world destruction remains available on "+map.Name);
            Require(oasisTest.objects.ContainsKey(oasisTestStone.ToVector2()),"Oasis shop fixture unchanged");
            Game1.warpFarmer("Desert",35,43,2);state=4;wait=0;return;
        }
        if(state==4)
        {
            Require(ReferenceEquals(Game1.currentLocation,desertTest) && player.locationsVisited.Contains("Desert"),"native area scenario runs in visited Desert");
            var tile=desertTestStone.ToVector2();
            Clear(desertTest,desertTestStone);desertTest.terrainFeatures[tile]=new Tree(Tree.palmTree,5);
            Require(BHMaps(BHPlan(false,"Current")).SequenceEqual(new[]{desertTest}),"regional scope is only current Desert");
            UseDesertCore(regionKey);state=5;return;
        }
        Require(!desertTest.terrainFeatures.ContainsKey(desertTestStone.ToVector2()),"real region core removes native palm on current Desert");
        Require(oasisTest.objects.ContainsKey(oasisTestStone.ToVector2()),"regional scope does not reach adjacent Oasis shop");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }

    private void DesertDropAdded(Debris d)=>desertDrops.Add((desertTest,d));
    private void UseDesertCore(string item)
    {
        Game1.player.Items[0]=ItemRegistry.Create(item);Game1.player.CurrentToolIndex=0;
        Send(SButton.MouseRight);
        if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
        desertCast=Session;
        Require(desertCast!=null && !(bool)Field(desertCast,"demo"),"real equipped cleanup starter begins");
    }
}
