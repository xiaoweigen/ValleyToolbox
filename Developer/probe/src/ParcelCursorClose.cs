using System;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private void ParcelCursorClose()
    {
        if(state!=1||!Context.IsPlayerFree)return;
        var p=Game1.player;
        Set("AutoQuickSave",false);Set("BlackHoleAutoClaim",false);
        p.MaxItems=24;
        var boundKey=Game1.options.menuButton.First(k=>!k.mouseLeft&&!k.mouseRight).key;
        void Reset(){FillBag();p.CursorSlotItem=null;p.modData.Remove(QueueId);}
        Item NewPacket(){
            var item=ItemRegistry.Create(parcel);
            item.modData[Raw]=Payload(new[]{("388",39,0),("390",2,0)});
            return item;
        }
        GameMenu Pick(int idx,Item item){
            p.Items[idx]=item;
            var menu=new GameMenu(GameMenu.inventoryTab,-1,false);
            Game1.activeClickableMenu=menu;
            var page=(InventoryPage)menu.GetCurrentPage();
            var at=page.inventory.inventory[idx].bounds.Center;
            menu.receiveLeftClick(at.X,at.Y,false);
            Require(ReferenceEquals(p.CursorSlotItem,item)&&p.Items[idx]==null,"native inventory click picks up exact item");
            return menu;
        }
        void KeyClose(GameMenu menu){menu.receiveKeyPress(boundKey);}
        Reset();var bag=NewPacket();var m=Pick(14,bag);
        Require(m.readyToClose()&&ReferenceEquals(p.CursorSlotItem,bag)&&p.Items[14]==null,"readiness can be queried without moving the package");
        KeyClose(m);
        Require(Game1.activeClickableMenu==null&&p.CursorSlotItem==null&&ReferenceEquals(p.Items[14],bag)
            && !p.modData.ContainsKey(QueueId),"menu key closes and returns the same sealed package to its original cell");
        Require(p.Items.Count(i=>ReferenceEquals(i,bag))==1,"keyboard close does not duplicate the package");

        Reset();bag=NewPacket();m=Pick(9,bag);
        var corner=m.upperRightCloseButton?.bounds.Center;
        Require(corner.HasValue,"vanilla menu has a close button");
        m.receiveLeftClick(corner.Value.X,corner.Value.Y,false);
        Require(Game1.activeClickableMenu==null&&p.CursorSlotItem==null&&ReferenceEquals(p.Items[9],bag),"mouse close returns to the original hotbar cell");

        Reset();bag=NewPacket();m=Pick(10,bag);
        var occupant=ItemRegistry.Create("(O)390",34);
        p.Items[10]=occupant;p.Items[16]=null;
        KeyClose(m);
        Require(Game1.activeClickableMenu==null&&ReferenceEquals(p.Items[10],occupant)&&ReferenceEquals(p.Items[16],bag)&&p.CursorSlotItem==null,
            "occupied original cell remains untouched; package goes to an available cell");

        Reset();bag=NewPacket();m=Pick(14,bag);
        p.Items[14]=ItemRegistry.Create("(O)390",3);
        string original=bag.modData[Raw];
        KeyClose(m);
        Require(Game1.activeClickableMenu==null&&p.CursorSlotItem==null&&!p.Items.Contains(bag)&&p.modData.TryGetValue(QueueId,out string _),"full bag returns one unopened package to reserve");
        using(var reserve=JsonDocument.Parse(p.modData[QueueId]))
            Require(reserve.RootElement.GetArrayLength()==1&&reserve.RootElement[0].GetString()==original,"reserve payload is exactly the original unopened content");
        Game1.exitActiveMenu();
        using(var reserve=JsonDocument.Parse(p.modData[QueueId]))
            Require(reserve.RootElement.GetArrayLength()==1,"repeated close does not credit reserve twice");

        Reset();
        var normal=ItemRegistry.Create("(O)390",3);
        m=Pick(5,normal);
        KeyClose(m);
        Require(ReferenceEquals(Game1.activeClickableMenu,m)&&ReferenceEquals(p.CursorSlotItem,normal),"normal vanilla held items keep their native behavior");
        p.Items[5]=normal;p.CursorSlotItem=null;Game1.exitActiveMenu();
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
