using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

public sealed partial class Probe
{
    private const string WithdrawalKey="local.FishCatchCount/WithdrawnChestKinds1";
    private const string Pumpkin="(O)276";
    private readonly Point withdrawalChestTile=new(37,25);
    private readonly Point withdrawalDepositTile=new(36,26);
    private Chest withdrawalChest,withdrawalDeposit;
    private static int Amount(System.Collections.Generic.IEnumerable<Item> items,int quality)=>
        items.Where(i=>i?.QualifiedItemId==Pumpkin && i.Quality==quality).Sum(i=>i.Stack);
    private bool Withdrawn(int quality)=>Game1.player.modData.TryGetValue(WithdrawalKey,out var raw)
        && raw.Split('\n').Contains(Pumpkin+"\t"+quality);
    private void OpenWithdrawalChest(Chest box)
    {
        var method=AccessTools.Method(typeof(Game1),"didPlayerJustRightClick",new[]{typeof(bool)});
        var harmony=new Harmony("local.RiftIsolated.WithdrawalChest");
        harmony.Patch(method,postfix:new HarmonyMethod(typeof(Probe),nameof(SimulateChestRightClick)));
        try
        {
            scopedChestRightClick=true;
            Require(box.checkForAction(Game1.player),"opened a native chest with the player interaction");
        }
        finally
        {
            scopedChestRightClick=false;
            harmony.Unpatch(method,HarmonyPatchType.Postfix,"local.RiftIsolated.WithdrawalChest");
        }
    }
    private static void ChestClick(bool top,int index,bool right=false)
    {
        var menu=(ItemGrabMenu)Game1.activeClickableMenu;
        var grid=top?menu.ItemsToGrabMenu:menu.inventory;
        var point=grid.inventory[index].bounds.Center;
        if(right)menu.receiveRightClick(point.X,point.Y,false);
        else menu.receiveLeftClick(point.X,point.Y,false);
    }

    private void WithdrawalProtection()
    {
        var farmer=Game1.player;
        var map=Game1.currentLocation;
        var aid=Feature("InventoryAid");
        bool reload=suite=="chestWithdrawReload";
        bool full=suite=="chestWithdrawFull";
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Require(!(bool)Cfg("BoxWithdrawProtection"),"withdrawal protection defaults off");
            foreach(var setting in new[]{"AutoQuickSave","BoxAutoDeposit","BoxDeposit","BagAuto","BinAuto","BoxKeepBar"})
                Set(setting,false);
            if(reload)
            {
                farmer.CurrentToolIndex=11;
                Require(Withdrawn(2) && !Withdrawn(0),"the real save loaded only the gold withdrawal flag");
                Set("BoxWithdrawProtection",true); Set("BoxAutoDeposit",true);
                var box=(Chest)map.objects[withdrawalDepositTile.ToVector2()];
                Require(Amount(farmer.Items,2)==0 && Amount(box.Items,2)==9,"persisted a gold flag even after the carried stack was used up");
                farmer.addItemToInventoryBool(ItemRegistry.Create(Pumpkin,3,2));
                Require((int)Call(aid,"AutoDeposit")==0&&Amount(farmer.Items,2)==3,"a new matching acquisition remains protected after restart");
                Set("BoxDeposit",true);
                Call(aid,"Run","deposit",null);
                Record("manual deposit",$"remaining={Amount(farmer.Items,2)} mark={Withdrawn(2)}");
                Require(Amount(farmer.Items,2)==0 && !Withdrawn(2),"explicit nearby deposit returns the final stack and clears the saved flag");
                state=-1;Log("PASS");GameRunner.instance.Exit();return;
            }
            farmer.MaxItems=24;
            farmer.Items.OverwriteWith(Enumerable.Repeat<Item>(null,24).ToList());
            farmer.Items[0]=ItemRegistry.Create(Pumpkin,1);
            farmer.CurrentToolIndex=0;
            var setup=AuditMenu("Storage");
            Call(aid,"ToggleDepositMark",(object)null);
            Game1.exitActiveMenu();
            farmer.Items[0]=null;
            farmer.CurrentToolIndex=11;
            Clear(map,withdrawalChestTile,withdrawalDepositTile);
            withdrawalChest=new Chest(true,withdrawalChestTile.ToVector2(),full?"130":"BigChest");
            withdrawalDeposit=new Chest(true,withdrawalDepositTile.ToVector2(),"130");
            map.objects[withdrawalChestTile.ToVector2()]=withdrawalChest;
            map.objects[withdrawalDepositTile.ToVector2()]=withdrawalDeposit;
            withdrawalChest.Items.Add(ItemRegistry.Create(Pumpkin,4,2));
            withdrawalChest.Items.Add(ItemRegistry.Create(Pumpkin,3,0));
            withdrawalDeposit.Items.Add(ItemRegistry.Create(Pumpkin,9,2));
            withdrawalDeposit.Items.Add(ItemRegistry.Create(Pumpkin,7,0));
            OpenWithdrawalChest(withdrawalChest);
            state=2;wait=0;return;
        }
        if(state==2)
        {
            if(Game1.activeClickableMenu is not ItemGrabMenu)return;
            ChestClick(true,1);
            Require(Amount(farmer.Items,0)==3 && !Withdrawn(0),"native withdrawal while disabled does not mark anything");
            Set("BoxWithdrawProtection",true);
            ChestClick(true,0,true);
            Require(Amount(farmer.Items,2)==1 && Withdrawn(2) && !Withdrawn(0),"right-click split from the native chest marks the exact item and quality");
            ChestClick(true,0);
            Require(Amount(farmer.Items,2)==4 && Withdrawn(2),"left-click withdrawal stacks with the same gold item without splitting by mark");
            Require(!(bool)Call(aid,"ProtectedFromAutoDeposit",ItemRegistry.Create(Pumpkin,1,1)) &&
                    !(bool)Call(aid,"ProtectedFromAutoDeposit",ItemRegistry.Create(Pumpkin,1,4)),
                "a gold mark does not apply to silver or iridium of the same item");
            if(full)
            {
                Game1.exitActiveMenu();
                var inventory=withdrawalDeposit.GetItemsForPlayer();
                inventory.Clear();
                for(int i=0;i<withdrawalDeposit.GetActualCapacity();i++)inventory.Add(ItemRegistry.Create("(O)390",999));
                OpenWithdrawalChest(withdrawalDeposit);
                state=6;wait=0;return;
            }
            Game1.exitActiveMenu();
            farmer.addItemToInventoryBool(ItemRegistry.Create(Pumpkin,2,2));
            var lootPack=ItemRegistry.Create(parcel);
            lootPack.modData[Raw]=Payload(new[]{("276",4,2)});
            farmer.Items[6]=lootPack;
            var bag=new GameMenu(GameMenu.inventoryTab,-1,false);
            Game1.activeClickableMenu=bag;
            var lootCell=((InventoryPage)bag.GetCurrentPage()).inventory.inventory[6].bounds.Center;
            bag.receiveRightClick(lootCell.X,lootCell.Y,false);
            Require(!farmer.Items.Contains(lootPack) && Amount(farmer.Items,2)==10,"native resource parcel unpack merged gold loot into the protected stack");
            Game1.exitActiveMenu();
            farmer.addItemToInventoryBool(ItemRegistry.Create(Pumpkin,2,0));
            Require(Amount(farmer.Items,2)==10 && farmer.Items.Count(i=>i?.QualifiedItemId==Pumpkin&&i.Quality==2)==1,
                "new gold acquisition merges naturally into the protected stack");
            Set("BoxAutoDeposit",true);
            Require((int)Call(aid,"AutoDeposit")==5 && Amount(farmer.Items,0)==0 && Amount(farmer.Items,2)==10,
                "only normal quality auto-deposits; gold stock stays even after merging");
            Require(Amount(withdrawalDeposit.Items,0)==12 && Amount(withdrawalDeposit.Items,2)==9,"no gold returned and no normal items lost");
            Set("BoxAutoDeposit",false);
            OpenWithdrawalChest(withdrawalDeposit);
            state=3;wait=0;return;
        }
        if(state==3)
        {
            if(Game1.activeClickableMenu is not ItemGrabMenu)return;
            int index=Enumerable.Range(0,farmer.Items.Count).First(i=>farmer.Items[i]?.QualifiedItemId==Pumpkin);
            ChestClick(false,index,true);
            Require(Amount(withdrawalDeposit.Items,2)==10 && Amount(farmer.Items,2)==9 && Withdrawn(2),
                "native one-item hand return to the chest preserves the carried remainder");
            ChestClick(false,index);
            Require(Amount(withdrawalDeposit.Items,2)==19 && Amount(farmer.Items,2)==0 && !Withdrawn(2),
                "manual return of last gold item clears only that quality flag after successful transfer");
            Game1.exitActiveMenu();
            state=8;wait=0;return;
        }
        if(state==8)
        {
            if(!Context.IsPlayerFree || withdrawalDeposit.GetMutex().IsLocked())return;
            farmer.addItemToInventoryBool(ItemRegistry.Create(Pumpkin,3,2));
            Set("BoxAutoDeposit",true);
            Require((int)Call(aid,"AutoDeposit")==3 && Amount(farmer.Items,2)==0,
                "new gold acquisition auto-deposits again after full manual return");
            Set("BoxAutoDeposit",false);
            OpenWithdrawalChest(withdrawalDeposit);
            state=4;wait=0;return;
        }
        if(state==4)
        {
            if(Game1.activeClickableMenu is not ItemGrabMenu menu)return;
            int index=Enumerable.Range(0,withdrawalDeposit.Items.Count).First(i=>withdrawalDeposit.Items[i]?.QualifiedItemId==Pumpkin && withdrawalDeposit.Items[i].Quality==2);
            ChestClick(true,index,true);
            Require(Amount(farmer.Items,2)==1 && Withdrawn(2),"second withdrawal establishes fresh protection");
            Game1.exitActiveMenu();
            state=9;wait=0;return;
        }
        if(state==9)
        {
            if(!Context.IsPlayerFree || withdrawalDeposit.GetMutex().IsLocked())return;
            int gold=Enumerable.Range(0,farmer.Items.Count).First(i=>farmer.Items[i]?.QualifiedItemId==Pumpkin&&farmer.Items[i].Quality==2);
            var machine=(StardewValley.Object)ItemRegistry.Create("(BC)12");
            var machineTile=new Point(35,25);
            Clear(map,machineTile);
            machine.TileLocation=machineTile.ToVector2();
            map.objects[machineTile.ToVector2()]=machine;
            bool started=machine.performObjectDropInAction(farmer.Items[gold],false,farmer);
            Require(started && machine.heldObject.Value!=null,"native keg accepts and processes the protected gold pumpkin");
            Require(Amount(farmer.Items,2)==0,"native keg consumed the last protected pumpkin");
            Require(Withdrawn(2),"consuming the final protected item outside a chest never unmarks it");
            Set("BoxAutoDeposit",true);
            farmer.addItemToInventoryBool(ItemRegistry.Create(Pumpkin,2,2));
            Require((int)Call(aid,"AutoDeposit")==0 && Amount(farmer.Items,2)==2,"reacquisition after consumption stays protected");
            Set("BoxWithdrawProtection",false);
            Require((int)Call(aid,"AutoDeposit")==2 && Amount(farmer.Items,2)==0 && Withdrawn(2),
                "disabling ignores the saved flag without removing it; auto transfer is not a manual return");
            Set("BoxWithdrawProtection",true);
            // Leave an independent gold anchor and no carried gold in the persisted fixture.
            withdrawalDeposit.Items.First(i=>i?.QualifiedItemId==Pumpkin&&i.Quality==2).Stack=9;
            Set("BoxAutoDeposit",false);
            Set("QuickSave",true);
            Game1.timeOfDay=1450;
            Require((bool)Call(checkpoint,"Begin"),"writes the isolated save with the gold flag and an empty backpack");
            state=5;wait=0;return;
        }
        if(state==6)
        {
            if(Game1.activeClickableMenu is not ItemGrabMenu)return;
            int index=Enumerable.Range(0,farmer.Items.Count).First(i=>farmer.Items[i]?.QualifiedItemId==Pumpkin);
            ChestClick(false,index);
            var open=(ItemGrabMenu)Game1.activeClickableMenu;
            int onCursor=open.heldItem?.QualifiedItemId==Pumpkin?open.heldItem.Stack:
                farmer.CursorSlotItem?.QualifiedItemId==Pumpkin?farmer.CursorSlotItem.Stack:0;
            Require(Amount(withdrawalDeposit.Items,2)==0 && Amount(farmer.Items,2)+onCursor==4 && Withdrawn(2),
                "a full normal chest does not clear the flag or lose the carried items");
            if(onCursor>0)ChestClick(false,index);
            Require(Amount(farmer.Items,2)==4,"player can put the rejected stack back in its backpack slot");
            Game1.exitActiveMenu();
            state=-1;Log("PASS");GameRunner.instance.Exit();return;
        }
        if(state==5)
        {
            if(AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null || wait<45)return;
            Require(File.ReadAllText(SaveFile()).Contains(WithdrawalKey),"withdrawal state was written with the native save");
            state=-1;Log("PASS");GameRunner.instance.Exit();
        }
    }
}
