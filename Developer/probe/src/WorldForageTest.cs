using System;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;

public sealed partial class Probe
{
    private Point remoteTile=new(30,40), remoteQuest=new(31,40), remoteCrop=new(32,40), offLimits=new(10,10);
    private string afterRemote;
    private void WorldForage()
    {
        if(!Context.IsPlayerFree || Session!=null)return;
        var p=Game1.player;
        var town=Game1.getLocationFromName("Town");
        var shop=Game1.getLocationFromName("SeedShop");
        void Use(string id)
        {
            p.Items[0]=ItemRegistry.Create(id);p.CurrentToolIndex=0;
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"cast from actual held core");
        }
        if(state==1)
        {
            Set("AutoQuickSave",false);Set("BlackHoleEnabled",true);
            Set("BlackHoleDestroy",false);Set("BlackHoleCollectDrops",false);
            Set("BlackHolePickForage",true);Set("BlackHoleHarvestCrops",false);
            Set("BlackHolePack",false);Set("BlackHoleGround",false);Set("BlackHoleAutoClaim",false);
            Set("BlackHoleAnimation",0);Set("BlackHoleConfirmEveryUse",false);
            Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",600);Set("BlackHoleAbsorbMs",1200);
            p.modData.Remove(QueueId);
            FillBag();
            p.professions.Add(16); p.professions.Remove(13);
            Clear(town,remoteTile,remoteQuest,remoteCrop);
            Clear(shop,offLimits);
            Place(town,remoteTile,"(O)16");Place(town,remoteQuest,"(O)16");
            town.objects[remoteQuest.ToVector2()].questItem.Value=true;
            Place(shop,offLimits,"(O)16");
            var crop=new Crop("472",remoteCrop.X,remoteCrop.Y,town);
            crop.growCompletely();
            town.terrainFeatures[remoteCrop.ToVector2()]=new HoeDirt(1,crop);
            Use(regionKey);state=2;return;
        }
        if(state==2)
        {
            Require(town.objects.ContainsKey(remoteTile.ToVector2()) && !p.modData.ContainsKey(QueueId),"region core leaves remote forage in place");
            Set("BlackHoleHarvestCrops",true);Use(key);state=3;return;
        }
        if(state==3)
        {
            Require(!town.objects.ContainsKey(remoteTile.ToVector2()),"world core gathers forage on eligible remote map even with full bag");
            Require(town.objects.ContainsKey(remoteQuest.ToVector2()) && shop.objects.ContainsKey(offLimits.ToVector2()),"quest forage and excluded maps remain protected");
            Require(town.terrainFeatures[remoteCrop.ToVector2()] is HoeDirt dirt && dirt.readyForHarvest(),"world forage does not harvest remote crops");
            Require(p.modData.TryGetValue(QueueId,out afterRemote),"explicit forage reaches reserve even with ordinary loot packing off");
            using var queue=JsonDocument.Parse(afterRemote);
            bool iridium=false;
            foreach(var row in queue.RootElement.EnumerateArray())
            {
                using var parcelData=JsonDocument.Parse(row.GetString());
                foreach(var entry in parcelData.RootElement.EnumerateArray())
                {
                    var kind=entry.GetProperty("Kind");
                    if(kind.GetProperty("Id").GetString()=="(O)16" && kind.GetProperty("Quality").GetInt32()==4
                        && entry.GetProperty("Count").GetInt32()>=1) iridium=true;
                }
            }
            Require(iridium,"reserve contains actual forage and native Botanist quality");
            Use(key);state=4;return;
        }
        if(state==4)
        {
            Require(p.modData[QueueId]==afterRemote,"repeated casts do not duplicate already collected forage");
            state=-1;Log("PASS");GameRunner.instance.Exit();
        }
    }
}
