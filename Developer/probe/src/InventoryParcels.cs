using System;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private void InventoryParcels()
    {
        if(state!=1 || !Context.IsPlayerFree)return;
        Set("AutoQuickSave",false);Set("BagAuto",false);Set("BlackHoleAutoClaim",false);
        var player=Game1.player;
        Item Pack(params (string id,int qty,int q)[] entries)
        {
            var pkg=ItemRegistry.Create(parcel);
            pkg.modData[Raw]=Payload(entries);
            return pkg;
        }
        foreach(var capacity in new[]{12,24,36})
        {
            player.MaxItems=capacity;
            FillBag();
            int index=capacity-1;
            var selected=player.CurrentItem;
            var parcelItem=Pack(("388",8,0),("390",2,0),("378",1,0));
            player.Items[index]=parcelItem;
            player.Items[1]=ItemRegistry.Create("(O)388",991);
            player.Items[2]=ItemRegistry.Create("(O)390",997,1);
            var rootMenu=new GameMenu(GameMenu.inventoryTab,-1,false);
            Game1.activeClickableMenu=rootMenu;
            var page=(InventoryPage)rootMenu.GetCurrentPage();
            void Click(int cell){
                var point=page.inventory.inventory[cell].bounds.Center;
                rootMenu.receiveRightClick(point.X,point.Y,false);
            }
            Require(ReferenceEquals(page.inventory.actualInventory,player.Items) && player.CursorSlotItem==null,"native backpack grid at "+capacity+" slots");
            var carried=ItemRegistry.Create("(O)24",3);
            player.CursorSlotItem=carried;
            Click(index);
            Require(ReferenceEquals(player.CursorSlotItem,carried)&&ReferenceEquals(player.Items[index],parcelItem)&&player.Items[1].Stack==991,"cursor carrying an item cannot open or pay parcel");
            player.CursorSlotItem=null;
            Game1.hudMessages.Clear();
            Click(index);
            Require(ReferenceEquals(player.Items[index],parcelItem)&&player.Items[1].Stack==991&&player.CursorSlotItem==null,"blocked right-click keeps package and stacks unchanged");
            Require(Game1.hudMessages.Any(h=>h.message.Contains("1")),"reports one missing backpack slot, not locked grey cells");
            player.Items[3]=null;
            Click(index);
            Require(player.Items.CountId(parcel)==0 && player.Items.CountId("(O)388")==999 && player.Items.CountId("(O)378")==1 && player.Items.CountId("(O)390")==999,"right-click fills compatible stacks and reuses freed parcel slot exactly once");
            Require(player.Items[2].Stack==997 && player.Items[2].Quality==1 && player.Items[3].Stack==2 && player.Items[3].Quality==0,"different qualities stay separate");
            Require(ReferenceEquals(player.CurrentItem,selected) && player.CurrentToolIndex==0 && player.CursorSlotItem==null && ReferenceEquals(Game1.activeClickableMenu,rootMenu),"non-hotbar parcel does not select the clicked slot or close menu");
            var before=Totals(player.Items);Click(index);Click(index);
            Require(Totals(player.Items)==before && player.CursorSlotItem==null,"same-slot rapid repeat cannot grab output or duplicate items");
            var invalid=ItemRegistry.Create(parcel);invalid.modData[Raw]="[]";player.Items[5]=invalid;Click(5);
            Require(ReferenceEquals(player.Items[5],invalid) && player.CursorSlotItem==null,"invalid parcel stays sealed");
            var second=Pack(("388",2,0));player.Items[6]=second;Click(6);
            Require(player.Items[6]?.QualifiedItemId=="(O)388" && player.Items[6].Stack==2 && player.CursorSlotItem==null,"different parcel immediately opens using only its own slot");
            Click(4);
            Require(player.CursorSlotItem?.QualifiedItemId=="(O)152" && player.Items[4].Stack+player.CursorSlotItem.Stack==999,"ordinary native right-click still splits stack");
            player.CursorSlotItem=null;
            Game1.exitActiveMenu();
        }
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
