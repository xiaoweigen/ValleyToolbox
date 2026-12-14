using System;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private GameLocation abortFarm,abortTown;
    private Debris abortUnrelated,abortProtected;
    private readonly Point abortLocal=new(36,23), abortRemote=new(36,40), abortRetained=new(40,40);
    private bool abortCollect;
    private static readonly string abortMachine="(BC)158",abortRemoteMachine="(BC)156";

    private void AbortSettlement()
    {
        var player=Game1.player;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            abortCollect=suite!="abortNoCollect";
            foreach(var k in new[]{"BlackHoleGround","BlackHoleAutoClaim","AutoQuickSave","BlackHoleConfirmEveryUse","BlackHoleHarvestCrops","BlackHolePickForage"})Set(k,false);
            foreach(var k in new[]{"BlackHoleEnabled","BlackHoleDestroy","BlackHoleAll","BlackHoleShowEffects"})Set(k,true);
            Set("BlackHoleCollectDrops",abortCollect);Set("BlackHolePack",false);Set("BlackHoleAnimation",0);Set("BlackHoleFormationMs",100);Set("BlackHoleBreakMs",12000);
            Set("BlackHoleProtect",new[]{"(BC)114","(O)336"});
            abortFarm=Game1.currentLocation;abortTown=Game1.getLocationFromName("Town");
            Clear(abortFarm,abortLocal);Clear(abortTown,abortRemote);Clear(abortTown,abortRetained);
            Place(abortFarm,abortLocal,abortMachine);Place(abortTown,abortRemote,abortRemoteMachine);Place(abortTown,abortRetained,"(BC)114");
            abortUnrelated=PutLoot(abortFarm,new Point(40,26),"(O)390");abortUnrelated.item.Stack=3;
            abortProtected=PutLoot(abortTown,new Point(37,40),"(O)336");abortProtected.item.Stack=7;
            player.MaxItems=12;FillBag();player.modData.Remove(QueueId);
            player.Items[0]=ItemRegistry.Create(key);player.CurrentToolIndex=0;
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"actual world item starts the cast");
            state=2;return;
        }
        if(state==2)
        {
            if(abortFarm.objects.ContainsKey(abortLocal.ToVector2()) || abortTown.objects.ContainsKey(abortRemote.ToVector2()))return;
            Require(Session!=null && !(bool)Field(Session,"absorbing"),"local and remote equipment already broken before the absorption phase");
            Require(abortFarm.debris.Any(d=>d.item?.QualifiedItemId==abortMachine) && abortTown.debris.Any(d=>d.item?.QualifiedItemId==abortRemoteMachine),"native equipment drops are still on the ground");
            Game1.activeClickableMenu=new GameMenu(GameMenu.inventoryTab,-1,false);
            state=3;return;
        }
        if(Session!=null)return;
        Require(Game1.activeClickableMenu is GameMenu,"opening the native backpack actually interrupts cleanup");
        if(abortCollect)
        {
            Require(!abortFarm.debris.Any(d=>d.item?.QualifiedItemId==abortMachine) && !abortTown.debris.Any(d=>d.item?.QualifiedItemId==abortRemoteMachine),"the interruption settles the current cast's local and remote drops");
            Require(ReserveCount(player,abortMachine)==1 && ReserveCount(player,abortRemoteMachine)==1,"exact quantities commit once to reserve with full bag and normal packing off");
        }
        else
        {
            Require(abortFarm.debris.Any(d=>d.item?.QualifiedItemId==abortMachine) && abortTown.debris.Any(d=>d.item?.QualifiedItemId==abortRemoteMachine),"disabled collection leaves the drops for original game");
            Require(ReserveCount(player,abortMachine)==0 && ReserveCount(player,abortRemoteMachine)==0,"disabled collection does not create reserve credit");
        }
        Require(abortFarm.debris.Contains(abortUnrelated) && abortTown.debris.Contains(abortProtected) && abortTown.objects.ContainsKey(abortRetained.ToVector2()),"unrelated drop, protected drop and protected machine remain");
        Call(Feature("Singularity"),"Stop",false);
        Require(ReserveCount(player,abortMachine)==(abortCollect?1:0) && ReserveCount(player,abortRemoteMachine)==(abortCollect?1:0),"repeat stop cannot duplicate credit");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }

    private static int ReserveCount(Farmer p,string id)
    {
        if(!p.modData.TryGetValue(QueueId,out var raw))return 0;
        using var root=JsonDocument.Parse(raw);
        int total=0;
        foreach(var row in root.RootElement.EnumerateArray()){
            using var pack=JsonDocument.Parse(row.GetString());
            foreach(var entry in pack.RootElement.EnumerateArray())
                if(entry.GetProperty("Kind").GetProperty("Id").GetString()==id)total+=entry.GetProperty("Count").GetInt32();
        }
        return total;
    }
}
