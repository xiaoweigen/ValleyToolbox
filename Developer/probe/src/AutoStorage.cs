using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

public sealed partial class Probe
{
    private Chest autoDepositMatched,autoDepositEmpty,autoDepositFar,markFixture;
    private bool markChecksDone;
    private void AutoStorage()
    {
        var farmer=Game1.player;var map=Game1.currentLocation;
        if(state==3)
        {
            if(Game1.activeClickableMenu is not ItemGrabMenu chestMenu)return;
            var inv=markFixture.GetItemsForPlayer();
            var chestItem=inv[0];
            var chestSlot=chestMenu.ItemsToGrabMenu.inventory[0].bounds.Center;
            var bagSlot=chestMenu.inventory.inventory[5].bounds.Center;
            const string key="local.FishCatchCount/AutoDepositKinds";
            Require(PressStorageMark(chestSlot)&&farmer.modData[key]=="(O)390","shortcut marks the hovered stack in the native locked chest top grid");
            Require(PressStorageMark(chestSlot)&&!farmer.modData.ContainsKey(key),"repeating the shortcut removes the mark");
            Require(PressStorageMark(bagSlot)&&farmer.modData[key]=="(O)388","shortcut also marks a backpack stack in the open chest menu");
            Require(PressStorageMark(bagSlot)&&!farmer.modData.ContainsKey(key),"open chest backpack unmark clears the rule");
            Require(ReferenceEquals(inv[0],chestItem)&&inv[0].Stack==8&&farmer.Items[5].Stack==6&&chestMenu.heldItem==null,
                "marking does not transfer, split, consume or pick up a stack");
            Game1.exitActiveMenu();
            Clear(map,new Point(37,25));
            markChecksDone=true;
            state=1;
            return;
        }
        if(state==1 && !markChecksDone)
        {
            if(!Context.IsPlayerFree)return;
            Set("AutoQuickSave",false);
            Set("BoxFind",true);
            Set("BoxRadius",6);
            farmer.MaxItems=24;
            farmer.Items.OverwriteWith(Enumerable.Repeat<Item>(null,24).ToList());
            farmer.Items[0]=ItemRegistry.Create("(O)24",2);
            farmer.Items[5]=ItemRegistry.Create("(O)388",6);
            farmer.CurrentToolIndex=0;
            var native=new GameMenu(GameMenu.inventoryTab,-1,false);
            Game1.activeClickableMenu=native;
            var page=(InventoryPage)native.GetCurrentPage();
            var position=page.inventory.inventory[5].bounds.Center;
            const string key="local.FishCatchCount/AutoDepositKinds";
            Require(PressStorageMark(position)&&farmer.modData[key]=="(O)388","shortcut marks hovered backpack slot, not selected hotbar item");
            Require(!PressStorageMark(page.inventory.inventory[6].bounds.Center)&&farmer.modData[key]=="(O)388","an empty backpack slot never changes the marks");
            Require(farmer.Items[5].Stack==6&&farmer.CurrentToolIndex==0&&farmer.CursorSlotItem==null,"inventory stays unchanged while marking");
            Game1.exitActiveMenu();

            var at=new Point(37,25);
            Clear(map,at);
            markFixture=new Chest(true,at.ToVector2(),"130");
            map.objects[at.ToVector2()]=markFixture;
            markFixture.Items.Add(ItemRegistry.Create("(O)390",8));
            foreach(var id in DataLoader.Objects(Game1.content).Keys.Where(i=>i!="390").Take(23))
                markFixture.Items.Add(ItemRegistry.Create("(O)"+id,1));
            var tabMenu=AuditMenu("Storage");
            IList Rows()=>(IList)Call(tabMenu,"Settings");
            void Tab(int index)
            {
                var bounds=(Rectangle)Call(tabMenu,"StorageTab",index);
                tabMenu.receiveLeftClick(bounds.Center.X,bounds.Center.Y,false);
            }
            int settingsCount=Rows().Count;
            Tab(2);
            Require((int)Field(tabMenu,"_storageTab")==2 && Rows().Count>=24,"real Scan Results tab scans a long inventory list separately");
            Call(tabMenu,"MoveSettings",999);
            Require((int)Field(tabMenu,"_settingsFirst")>0,"long scan results scroll");
            Tab(1);
            Require((int)Field(tabMenu,"_storageTab")==1 && (int)Field(tabMenu,"_settingsFirst")==0 && Rows().Count==2,
                "marks tab remains directly reachable; scan entries do not mix in");
            Tab(0);
            Require((int)Field(tabMenu,"_storageTab")==0 && (int)Field(tabMenu,"_settingsFirst")==0 && Rows().Count==settingsCount,
                "settings stay separate and reachable after the scan");
            Game1.exitActiveMenu();
            Game1.activeClickableMenu=native;
            Require(PressStorageMark(position)&&!farmer.modData.ContainsKey(key),"pressing again in the backpack unmarks");
            Game1.exitActiveMenu();
            var rightClick=AccessTools.Method(typeof(Game1),"didPlayerJustRightClick",new[]{typeof(bool)});
            var harmony=new Harmony("local.RiftIsolated.AutoStorageChest");
            harmony.Patch(rightClick,postfix:new HarmonyMethod(typeof(Probe),nameof(SimulateChestRightClick)));
            try
            {
                scopedChestRightClick=true;
                Require(markFixture.checkForAction(farmer),"native chest interaction opens the fixture");
            }
            finally
            {
                scopedChestRightClick=false;
                harmony.Unpatch(rightClick,HarmonyPatchType.Postfix,"local.RiftIsolated.AutoStorageChest");
            }
            state=3;return;
        }
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            var aid=Feature("InventoryAid");
            const string key="local.FishCatchCount/AutoDepositKinds";
            Require(!(bool)Cfg("BoxAutoDeposit"),"automatic deposit defaults off");
            foreach(var k in new[]{"BoxDeposit","AutoQuickSave","BinAuto","BagAuto","BagGuard"})Set(k,false);
            Set("BoxKeepBar",true);
            farmer.MaxItems=24;farmer.Items.OverwriteWith(Enumerable.Repeat<Item>(null,24).ToList());
            farmer.CurrentToolIndex=0;farmer.Items[0]=ItemRegistry.Create("(O)388",4);
            var menu=AuditMenu("Storage");
            Call(aid,"ToggleDepositMark",(object)null);
            Require(farmer.modData.TryGetValue(key,out var marked)&&marked=="(O)388","marking held type records it in the current save");
            Game1.exitActiveMenu();
            Chest At(Point at)
            {
                Clear(map,at);
                var box=new Chest(true,at.ToVector2(),"130");
                map.objects[at.ToVector2()]=box;
                return box;
            }
            autoDepositMatched=At(new Point(43,25));
            autoDepositMatched.Items.Add(ItemRegistry.Create("(O)388",995));
            autoDepositMatched.Items.Add(ItemRegistry.Create("(O)390",5));
            autoDepositEmpty=At(new Point(42,24));
            autoDepositFar=At(new Point(37,25));
            autoDepositFar.Items.Add(ItemRegistry.Create("(O)388",1));
            farmer.Items[12]=ItemRegistry.Create("(O)388",12);
            farmer.Items[13]=ItemRegistry.Create("(O)390",7);
            farmer.Items[14]=ItemRegistry.Create("(O)388",9,1);
            Require((int)Call(aid,"AutoDeposit")==0,"turning off automatic deposit leaves matching cases alone");
            Set("BoxAutoDeposit",true);
            farmer.Position=new Vector2(39*64,23*64);
            Require((int)Call(aid,"AutoDeposit")==0,"standing more than two tiles away does not move marked items");
            farmer.Position=new Vector2(42*64,25*64);
            state=2;wait=0;return;
        }
        if(farmer.Items[12]!=null){if(wait>240)throw new TimeoutException("automatic deposit scheduler");return;}
        Require(autoDepositMatched.Items.CountId("(O)388")==1007 && autoDepositMatched.Items.Count(i=>i?.QualifiedItemId=="(O)388")==2,
            "real scheduler fills compatible stack and places the remainder once");
        Require(autoDepositEmpty.Items.Count==0 && autoDepositFar.Items.CountId("(O)388")==1,"empty and distant chests are not used");
        Require(farmer.Items[13]?.Stack==7 && autoDepositMatched.Items.CountId("(O)390")==5,"unmarked type remains even if chest has a matching stack");
        Require(farmer.Items[14]?.Stack==9 && farmer.Items[0]?.Stack==4,"different quality and protected hotbar remain in backpack");
        var menu2=AuditMenu("Storage");
        Call(Feature("InventoryAid"),"ToggleDepositMark","(O)388");
        Game1.exitActiveMenu();
        farmer.Items[12]=ItemRegistry.Create("(O)388",6);
        Require(!farmer.modData.ContainsKey("local.FishCatchCount/AutoDepositKinds")&&(int)Call(Feature("InventoryAid"),"AutoDeposit")==0&&farmer.Items[12].Stack==6,
            "unmarking cancels the stored rule and stops further deposits");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
    private bool PressStorageMark(Point position)
    {
        forcedKey=(StardewModdingAPI.Utilities.KeybindList)Cfg("BoxMarkKey");
        try{return (bool)Call(Feature("InventoryAid"),"DepositMarkInput",position.ToVector2());}
        finally{forcedKey=null;}
    }
}
