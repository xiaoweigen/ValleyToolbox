using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
public sealed partial class Probe
{
    string[] inboxBefore, tomorrowBefore;
    string sealedBefore;
    void ParcelIndoor()
    {
        var p=Game1.player;
        var map=p.currentLocation;
        if(state==1){
            Game1.warpFarmer("FarmHouse",5,5,2);
            state=2;wait=0;return;
        }
        if(state==2){
            if(!StardewModdingAPI.Context.IsPlayerFree)return;
            Require(map is FarmHouse && !map.IsOutdoors,"actual farmhouse interior forbids placing overflow parcels by policy");
            FillBag();
            Require(p.Items.Take(p.MaxItems).All(i=>i!=null),"full backpack confirmed before casting");
            inboxBefore=p.mailbox.ToArray();
            tomorrowBefore=p.mailForTomorrow.ToArray();
            map.debris.Clear();
            var center=p.TilePoint;
            var d=PutLoot(map,center,"(O)388");
            d.item.Stack=29;d.item.Quality=2;
            d=PutLoot(map,center,"(O)390");d.item.Stack=17;
            Set("BlackHoleAnimation",3);
            BHKey();
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"actual Whale Girl cast ran indoors, not a synthetic packaging call");
            state=3;return;
        }
        if(state==3){
            if(Session!=null)return;
            Require(!map.objects.Values.Any(o=>o.QualifiedItemId==parcel) && p.Items.CountId(parcel)==0,"no indoor ground parcel or backpack overwrite");
            var queued=JsonSerializer.Deserialize<string[]>(p.modData[QueueId]);
            Require(queued.Length==1 && map.debris.Count==0,"one sealed parcel survived in independent reserve, no duplicate ground loot");
            sealedBefore=queued[0];
            Call(Packs,"Claim");
            Require(JsonSerializer.Deserialize<string[]>(p.modData[QueueId]).Single()==sealedBefore,"manual claim with full backpack leaves reserve intact");
            Require(inboxBefore.SequenceEqual(p.mailbox) && tomorrowBefore.SequenceEqual(p.mailForTomorrow),"native inbox and tomorrow mail unchanged");
            Set("BlackHoleAutoClaim",true);
            p.Items[4]=null;
            state=4;wait=0;return;
        }
        if(wait<95)return;
        Require(!p.modData.ContainsKey(QueueId) && p.Items[4]?.QualifiedItemId==parcel && p.Items[4].modData[Raw]==sealedBefore,"one free slot retrieves the sealed parcel automatically without opening any menu");
        p.CurrentToolIndex=4;p.Items[5]=null;
        Call(Packs,"Open");
        Require(p.Items.Any(i=>i?.QualifiedItemId=="(O)388" && i.Quality==2 && i.Stack==29) && p.Items.CountId("(O)390")==17 && p.Items.CountId(parcel)==0,"claimed exact quantities and quality once");
        Require(inboxBefore.SequenceEqual(p.mailbox) && tomorrowBefore.SequenceEqual(p.mailForTomorrow),"auto-claim and unpack did not touch native mail");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
