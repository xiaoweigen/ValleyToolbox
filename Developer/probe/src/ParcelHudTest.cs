using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
public sealed partial class Probe
{
    const string Marker="local.FishCatchCount/ReserveHudTest";
    int BagHudCount()=>(int)Call(Packs,"ReserveHudCount");
    bool BagHudClick()=>(bool)Call(Packs,"TryReserveHudClick",((Rectangle)Call(Packs,"ReserveHudBounds")).Center);
    void ParcelHudTest()
    {
        var p=Game1.player;
        string one=Payload(("388",29,2)),two=Payload(("390",17,0));
        int PacksInBag()=>p.Items.Count(i=>i?.QualifiedItemId==parcel);
        if(state==2)
        {
            if(AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null || wait<45)return;
            string xml=File.ReadAllText(SaveFile());
            Require(xml.Contains(Marker) && xml.Contains(suite=="parcelBag"?"before-real-restart":"after-final-claim"),"checkpoint stores the verified balance in the isolated save");
            Done();return;
        }
        if(state!=1 || !Context.IsPlayerFree)return;
        Set("QuickSave",true);Set("AutoQuickSave",false);Set("BlackHoleAutoClaim",false);
        if(suite=="parcelBag"){
            FillBag();
            p.modData[QueueId]=JsonSerializer.Serialize(new[]{one,two});
            Require(BagHudCount()==2 && !((bool)Call(Packs,"TryReserveHudClick",new Point(0,0))),"badge shows two packs; outside clicks do not claim");
            Require(BagHudClick() && BagHudClick() && BagHudCount()==2 && PacksInBag()==0,"full bag and rapid clicks do not consume or duplicate parcels");
            p.Items[4]=null;
            Require(BagHudClick() && BagHudClick() && BagHudCount()==1 && PacksInBag()==1 && p.Items[4].modData[Raw]==two,"one free slot yields exactly one pack even with repeat click");
            p.modData[Marker]="before-real-restart";
        }
        else if(suite=="parcelBagLoad" || suite=="parcelBagReset"){
            Require(p.modData[Marker]=="before-real-restart" && BagHudCount()==1 && PacksInBag()==1 && p.Items[4].modData[Raw]==two,
                "restarted process reloaded same pending badge and no duplicate of previously claimed pack");
            p.Items[5]=null;
            Require(BagHudClick() && !BagHudClick() && BagHudCount()==0 && PacksInBag()==2 && p.Items[5].modData[Raw]==one,
                "last claim hides the badge and a repeated click creates nothing");
            if(suite=="parcelBagLoad"){Done();return;}
            p.modData[Marker]="after-final-claim";
        }
        else {
            Require(p.modData[Marker]=="after-final-claim" && BagHudCount()==0 && !BagHudClick() && PacksInBag()==2
                && p.Items[4].modData[Raw]==two && p.Items[5].modData[Raw]==one,
                "saved drained balance stays hidden after restart; both parcels exist exactly once");
            Done();return;
        }
        Game1.timeOfDay=1450;
        Require((bool)Call(checkpoint,"Begin"),"native checkpoint starts");
        state=2;wait=0;
    }
}
