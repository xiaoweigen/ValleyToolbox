using System;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;

public sealed partial class Probe
{
    private FruitTree fruitLocal,fruitRemote,fruitYoung;
    private string fruitAfterWorld;
    private void FruitHarvest()
    {
        if(!Context.IsPlayerFree || Session!=null)return;
        var p=Game1.player;var farm=Game1.currentLocation;
        var town=Game1.getLocationFromName("Town");
        var localAt=new Point(37,25);var youngAt=new Point(39,25);var remoteAt=new Point(30,40);
        void Use(string id)
        {
            p.CurrentToolIndex=0;p.Items[0]=ItemRegistry.Create(id);
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"actual equipped core starts cast");
        }
        FruitTree Put(GameLocation map,Point at,int stage)
        {
            Clear(map,at);
            var tree=new FruitTree("628",stage);
            map.terrainFeatures[at.ToVector2()]=tree;
            return tree;
        }
        void Add(FruitTree tree,int quality,bool protect=false)
        {
            var item=(StardewValley.Object)ItemRegistry.Create("(O)634",1,quality);
            if(protect)item.modData["local.RiftIsolated/protected"]="1";
            tree.fruit.Add(item);
        }
        int Count(int quality)
        {
            if(!p.modData.TryGetValue(QueueId,out var json))return 0;
            using var queue=JsonDocument.Parse(json);
            int total=0;
            foreach(var packet in queue.RootElement.EnumerateArray())
            {
                using var parcel=JsonDocument.Parse(packet.GetString());
                foreach(var entry in parcel.RootElement.EnumerateArray())
                {
                    var kind=entry.GetProperty("Kind");
                    if(kind.GetProperty("Id").GetString()=="(O)634" && kind.GetProperty("Quality").GetInt32()==quality)
                        total+=entry.GetProperty("Count").GetInt32();
                }
            }
            return total;
        }
        if(state==1)
        {
            foreach(var flag in new[]{"AutoQuickSave","BlackHoleShowEffects","BlackHoleDestroy","BlackHolePack","BlackHoleGround","BlackHoleAutoClaim","BlackHoleConfirmEveryUse","BlackHolePickForage","BlackHoleAll"})Set(flag,false);
            Set("BlackHoleEnabled",true);Set("BlackHoleCollectDrops",true);Set("BlackHoleHarvestCrops",false);
            Set("BlackHoleProtect",Array.Empty<string>());
            p.modData.Remove(QueueId);FillBag();
            fruitLocal=Put(farm,localAt,4);
            fruitRemote=Put(town,remoteAt,4);
            fruitYoung=Put(farm,youngAt,2);
            Add(fruitLocal,2);Add(fruitLocal,2);Add(fruitLocal,0,true);
            Add(fruitRemote,4);Add(fruitYoung,1);
            Use(regionKey);state=2;return;
        }
        if(state==2)
        {
            Require(fruitLocal.fruit.Count==3 && Count(2)==0,"absorb-only with harvest off leaves fruit on tree");
            Set("BlackHoleHarvestCrops",true);Set("BlackHoleCollectDrops",false);
            Use(regionKey);state=3;return;
        }
        if(state==3)
        {
            if(suite=="bhFruitBaseline")
            {
                Require(fruitLocal.fruit.Count==3 && Count(2)==0,"published 1.24.2 reproduces fruit omission");
                state=-1;Log("PASS");GameRunner.instance.Exit();return;
            }
            Require(farm.terrainFeatures[localAt.ToVector2()]==fruitLocal && fruitLocal.fruit.Count==1
                && fruitLocal.fruit[0].modData.ContainsKey("local.RiftIsolated/protected"),"ripe fruit removed, tree and protected fruit preserved");
            Require(fruitYoung.fruit.Count==1 && farm.terrainFeatures[youngAt.ToVector2()]==fruitYoung,"immature tree left intact");
            Require(fruitRemote.fruit.Count==1 && Count(2)==2 && Count(0)==0 && Count(4)==0,"regional cast preserves remote fruit; two gold fruit in reserve despite full bag");
            Use(key);state=4;return;
        }
        if(state==4)
        {
            Require(town.terrainFeatures[remoteAt.ToVector2()]==fruitRemote && fruitRemote.fruit.Count==0 && Count(4)==1,"world core harvests eligible remote fruit without cutting tree");
            Require(Count(2)==2 && Count(0)==0 && Count(1)==0,"quality, count and exclusions preserved");
            fruitAfterWorld=p.modData[QueueId];Use(key);state=5;return;
        }
        Require(p.modData[QueueId]==fruitAfterWorld,"repeated core does not duplicate fruit");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}