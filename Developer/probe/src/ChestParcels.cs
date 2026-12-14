using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
public sealed partial class Probe
{
    private Chest parcelFixtureChest;
    private bool bigParcelFixture;
    private static bool scopedChestRightClick;
    private static void SimulateChestRightClick(ref bool __result)
    {
        if(scopedChestRightClick)__result=true;
    }
    private readonly Point parcelChestTile=new(37,25);
    void ChestParcels()
    {
        var p=Game1.player;var loc=Game1.currentLocation;
        if(state==3){
            if(HarmonyLib.AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null || wait<45)return;
            Require(System.IO.File.ReadAllText(SaveFile()).Contains("local.FishCatchCount/ChestParcelVerification"),"native save wrote post-open fixture");
            state=-1;Log("PASS");GameRunner.instance.Exit();return;
        }
        if(state==1 && suite=="chestParcelReload"){
            if(!Context.IsPlayerFree)return;
            Require(p.modData.ContainsKey("local.FishCatchCount/ChestParcelVerification"),"fresh process loads post-open save");
            var stored=((Chest)loc.objects[parcelChestTile.ToVector2()]).GetItemsForPlayer();
            Require(stored.CountId(parcel)==0 && stored.CountId("(O)378")==1 && stored.CountId("(O)390")==999 && stored.CountId("(O)388")==999,
                "reloaded chest has exact payout and no resurrected pack");
            state=-1;Log("PASS");GameRunner.instance.Exit();return;
        }
        if(state==1){
            if(!Context.IsPlayerFree)return;
            Set("AutoQuickSave",false);
            bigParcelFixture=suite=="chestParcelBig";
            Clear(loc,parcelChestTile);
            parcelFixtureChest=new Chest(true,parcelChestTile.ToVector2(),bigParcelFixture?"BigChest":"130");
            loc.objects[parcelChestTile.ToVector2()]=parcelFixtureChest;
            int cap=parcelFixtureChest.GetActualCapacity();
            Require(cap==(bigParcelFixture?70:36),"actual chest capacity");
            var items=parcelFixtureChest.GetItemsForPlayer();
            for(int i=0;i<cap;i++)items.Add(ItemRegistry.Create("(O)152",999));
            var bag=ItemRegistry.Create(parcel);bag.modData[Raw]=Payload(new[]{("388",8,0),("390",2,0),("378",1,0)});
            items[0]=bag;
            items[1]=ItemRegistry.Create("(O)388",991);
            items[2]=ItemRegistry.Create("(O)390",997,1);
            p.Items[0]=ItemRegistry.Create("(O)24",4);
            var rightClick=HarmonyLib.AccessTools.Method(typeof(Game1),"didPlayerJustRightClick",new[]{typeof(bool)});
            var harmony=new HarmonyLib.Harmony("local.RiftIsolated.ChestRightClick");
            harmony.Patch(rightClick,postfix:new HarmonyLib.HarmonyMethod(typeof(Probe),nameof(SimulateChestRightClick)));
            try
            {
                scopedChestRightClick=true;
                Require(parcelFixtureChest.checkForAction(p),"actual chest interaction accepts the simulated right-click");
            }
            finally
            {
                scopedChestRightClick=false;
                harmony.Unpatch(rightClick,HarmonyLib.HarmonyPatchType.Postfix,"local.RiftIsolated.ChestRightClick");
            }
            state=2;return;
        }
        if(state==2){
            if(Game1.activeClickableMenu is not ItemGrabMenu menu)return;
            var inv=parcelFixtureChest.GetItemsForPlayer();
            var pick=inv[0];var before=p.Items.ToArray();var beforeStacks=before.Select(i=>i?.Stack??0).ToArray();
            var hit=menu.ItemsToGrabMenu.inventory[0].bounds.Center;
            Game1.hudMessages.Clear();
            menu.receiveRightClick(hit.X,hit.Y,false);
            Require(ReferenceEquals(inv[0],pick)&&inv[1].Stack==991,"not enough room leaves original pack and partial stack intact");
            Require(Game1.hudMessages.Any(h=>h.message.Contains("1")),"reports one extra slot, counting the freed pack cell");
            Require(p.Items.SequenceEqual(before)&&p.Items.Select(i=>i?.Stack??0).SequenceEqual(beforeStacks)&&menu.heldItem==null,"failure also suppresses native chest transfer");
            inv[inv.Count-1]=null;
            menu.receiveRightClick(hit.X,hit.Y,false);
            Require(!inv.Contains(pick)&&inv[1].Stack==999&&inv[2].Stack==997&&inv[2].Quality==1,"pack consumed and only compatible stack filled");
            Require(inv.CountId("(O)378")==1&&inv.CountId("(O)390")==999,"all expected quantity settles in this chest");
            menu.receiveRightClick(hit.X,hit.Y,false);
            Require(p.Items.SequenceEqual(before)&&p.Items.Select(i=>i?.Stack??0).SequenceEqual(beforeStacks)&&menu.heldItem==null,"quick repeat cannot grab the new output or pay the parcel again");
            if(bigParcelFixture){
            var other=menu.ItemsToGrabMenu.inventory[3].bounds.Center;
            menu.receiveRightClick(other.X,other.Y,false);
            Require(menu.heldItem!=null || !p.Items.SequenceEqual(before) || p.Items.Select(i=>i?.Stack??0).SequenceEqual(beforeStacks)==false || inv[3].Stack<999,"normal native right-click remains available");
            }
            if(!bigParcelFixture){
                Game1.exitActiveMenu();
                Set("QuickSave",true);
                p.modData["local.FishCatchCount/ChestParcelVerification"]="opened";
                Game1.timeOfDay=1450;
                Require((bool)Call(checkpoint,"Begin"),"native checkpoint starts in the isolated save");
                state=3;wait=0;return;
            }
            state=-1;Log("PASS");GameRunner.instance.Exit();
        }
    }
}
