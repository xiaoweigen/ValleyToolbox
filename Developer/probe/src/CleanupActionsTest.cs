using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using Obj=StardewValley.Object;

public sealed partial class Probe
{
    private Point actionStone,actionForage,actionRipe,actionRegrow,actionImmature,actionLoose;
    private Debris collectTarget,leaveTarget;
    private Crop blueberry;
    private int beforeForage;
    private void RunCleanupActions()
    {
        if(!Context.IsPlayerFree)return;
        var p=Game1.player;var farm=Game1.currentLocation;
        void Options(bool destroy,bool collect,bool forage,bool crops)
        {
            Set("BlackHoleDestroy",destroy);Set("BlackHoleCollectDrops",collect);
            Set("BlackHolePickForage",forage);Set("BlackHoleHarvestCrops",crops);
        }
        void Start()
        {
            p.CurrentToolIndex=0;p.Items[0]=ItemRegistry.Create(regionKey);
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"actual area core activates selected cleanup actions");
        }
        HoeDirt MakeCrop(Point pt,string seed,bool ready)
        {
            var crop=new Crop(seed,pt.X,pt.Y,farm);
            if(ready)crop.growCompletely();
            var soil=new HoeDirt(1,crop);
            soil.fertilizer.Value="368";
            farm.terrainFeatures[pt.ToVector2()]=soil;
            return soil;
        }
        if(state==1)
        {
            Set("AutoQuickSave",false);Set("BlackHoleEnabled",true);Set("BlackHolePack",true);
            Set("BlackHoleAll",false);Set("BlackHoleAnimation",0);Set("BlackHoleStones",true);
            foreach(var key in new[]{"BlackHoleTrees","BlackHoleGrass","BlackHoleClumps","BlackHoleBrush","BlackHoleAutoClaim"})
                Set(key,false);
            Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",600);Set("BlackHoleAbsorbMs",1200);
            Set("BlackHoleGround",false);Set("BlackHoleConfirmEveryUse",false);
            var at=p.TilePoint+new Point(5,0);
            actionStone=at;actionForage=at+new Point(0,1);actionRipe=at+new Point(0,2);
            actionRegrow=at+new Point(1,2);actionImmature=at+new Point(2,2);actionLoose=at+new Point(1,0);
            Clear(farm,actionStone,actionForage,actionRipe,actionRegrow,actionImmature,actionLoose);
            Place(farm,actionStone,"(O)343");Place(farm,actionForage,"(O)16");
            MakeCrop(actionRipe,"472",true);
            blueberry=MakeCrop(actionRegrow,"481",true).crop;
            MakeCrop(actionImmature,"474",false);
            collectTarget=PutLoot(farm,actionLoose,"(O)390");
            Options(false,false,false,false);
            p.CurrentToolIndex=0;p.Items[0]=ItemRegistry.Create(trialRegionKey);
            Send(SButton.MouseRight);
            Require(Session==null && Game1.activeClickableMenu==null && p.Items[0]?.QualifiedItemId==trialRegionKey,
                "all actions disabled leaves the trial untouched");
            Options(false,true,false,false);
            Start();state=2;return;
        }
        if(Session!=null)return;
        if(state==2)
        {
            Require(!farm.debris.Contains(collectTarget) && farm.objects.ContainsKey(actionStone.ToVector2()) &&
                farm.objects.ContainsKey(actionForage.ToVector2()) &&
                ((HoeDirt)farm.terrainFeatures[actionRipe.ToVector2()]).readyForHarvest(),
                "collect-only absorbs existing loose drop and leaves stones, forage, and crops alone");
            Options(true,false,false,false);Set("BlackHolePack",false);
            leaveTarget=PutLoot(farm,actionLoose,"(O)388");
            Start();state=3;return;
        }
        if(state==3)
        {
            Require(farm.debris.Contains(leaveTarget) && !farm.objects.ContainsKey(actionStone.ToVector2()),
                "destruction without absorption preserves ground loot even when packing is disabled");
            Options(false,false,true,true);
            Place(farm,actionStone,"(O)343");
            p.Items[3]=null;p.Items[4]=null;
            beforeForage=p.Items.CountId("(O)16");
            Start();state=4;return;
        }
        if(state==4)
        {
            var ripe=(HoeDirt)farm.terrainFeatures[actionRipe.ToVector2()];
            var regrow=(HoeDirt)farm.terrainFeatures[actionRegrow.ToVector2()];
            var immature=(HoeDirt)farm.terrainFeatures[actionImmature.ToVector2()];
            Require(farm.objects.ContainsKey(actionStone.ToVector2()) && farm.debris.Contains(leaveTarget),
                "harvest-only leaves stones and previously loose items alone");
            Require(!farm.objects.ContainsKey(actionForage.ToVector2()) && p.Items.CountId("(O)16")>beforeForage,
                "native forage pickup yields actual inventory item");
            Require(ripe.crop==null && ripe.fertilizer.Value=="368" && ripe.state.Value==1,
                "mature single-harvest crop leaves watered fertilized soil");
            Require(ReferenceEquals(regrow.crop,blueberry) && !regrow.readyForHarvest(),
                "repeat crop stays planted and is no longer ready");
            Require(immature.crop!=null && !immature.readyForHarvest(),"unripe crop remains in place");
            var sealedCount=p.Items.CountId(parcel);
            Require(sealedCount>0 || p.modData.ContainsKey(QueueId),"native crop yields survive even when destruction drops would be discarded");
            state=-1;Log("PASS");GameRunner.instance.Exit();
        }
    }
}
