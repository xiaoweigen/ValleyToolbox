using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using Obj=StardewValley.Object;

public sealed partial class Probe
{
    private void ParcelSpace()
    {
        if(state!=1 || !Context.IsPlayerFree)return;
        Set("AutoQuickSave",false);Set("BlackHoleEnabled",true);
        var p=Game1.player;p.CurrentToolIndex=0;
        Item NewPack(params (string id,int qty,int q)[] content)
        {
            var item=ItemRegistry.Create(parcel);item.modData[Raw]=Payload(content);return item;
        }
        int Need(Item item,int slot)
        {
            var res=Call(Packs,"PlanTransfer",p,item,slot,null,null);
            return (int)HarmonyLib.AccessTools.Property(res.GetType(),"Missing").GetValue(res);
        }
        FillBag();
        var pack=NewPack(("388",8,0),("390",2,0),("378",1,0),("382",1,0));
        p.Items[0]=pack;
        Require(Need(pack,0)==3,"four types with a full backpack need three extra slots, counting the parcel slot");
        p.Items[1]=ItemRegistry.Create("(O)388",996);
        p.Items[2]=ItemRegistry.Create("(O)390",997,1);
        Require(Need(pack,0)==3,"a partial same-quality stack does not fit all wood, and higher quality stone cannot merge");
        p.Items[1].Stack=991;
        Require(Need(pack,0)==2,"complete compatible wood merge saves one empty slot");
        Game1.hudMessages.Clear();
        Require(!(bool)Call(Packs,"Open") && ReferenceEquals(p.Items[0],pack) && p.Items[1].Stack==991,
            "failed open leaves sealed parcel and compatible stack unchanged");
        var latest=Game1.hudMessages.LastOrDefault();
        Require(latest!=null && latest.message.Contains("2"),"right-click HUD reports two missing slots");
        p.Items[3]=null;Require(Need(pack,0)==1,"one freed slot changes the shortage to one");
        p.Items[4]=null;
        Require(Need(pack,0)==0 && (bool)Call(Packs,"Open"),"with exactly enough space the real open succeeds");
        Require(p.Items[1].Stack==999 && p.Items.CountId("(O)390")==999 && p.Items.CountId("(O)382")==1 && p.Items.CountId(parcel)==0,
            "successful opening transfers exact quantities once");
        FillBag();
        var outside=NewPack(("388",8,0),("390",2,0));
        Require(Need(outside,-1)==2,"ground or reserve parcel cannot reclaim a backpack slot");
        var detach=0;Func<bool> take=()=>{detach++;return true;};
        var failed=Call(Packs,"Transfer",p,outside,-1,take);
        Require((string)HarmonyLib.AccessTools.Property(failed.GetType(),"Error").GetValue(failed)=="nospace" && detach==0,
            "not enough room does not detach ground parcel");
        var same=NewPack(("388",4,0),("388",3,0),("390",2,0));
        p.Items[0]=same;
        Require(Need(same,0)==1,"same-type entries share a virtual newly created stack");
        Game1.hudMessages.Clear();
        Call(Packs,"UnpackAll");
        Require(ReferenceEquals(p.Items[0],same) && Game1.hudMessages.Any(h=>h.message.Contains("1")),
            "bulk open retains blocked parcel and displays minimum additional slots");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
