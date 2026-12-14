using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using HarmonyLib;
using System.IO;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private const string DualWelcome="local.FishCatchCount_Singularity/WelcomeTrials1";
    private void DualCore()
    {
        if(!Context.IsPlayerFree)return;
        var p=Game1.player;
        var type=Feature("SingularityCore");
        var town=Game1.getLocationFromName("Town");
        var farm=Game1.currentLocation;
        void Use(Item core){p.Items[0]=core;p.CurrentToolIndex=0;Send(SButton.MouseRight);}
        void Confirm()=>Call(Game1.activeClickableMenu,"confirm");
        if(suite=="bhDualCoreReload")
        {
            Require(p.modData.TryGetValue(DualWelcome,out var gift) && gift=="3","persisted welcome marker loaded in a new game process");
            foreach(var i in Enumerable.Range(0,p.MaxItems))p.Items[i]=null;
            Call(type,"GrantTrials");
            Require(p.Items.CountId(trialRegionKey)==0 && p.Items.CountId(trialWorldKey)==0,"empty backpack after restart does not receive trials again");
            state=-1;Log("PASS");GameRunner.instance.Exit();return;
        }
        if(state==2)
        {
            if(AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null || wait<45)return;
            Require(File.ReadAllText(SaveFile()).Contains(DualWelcome),"gift marker written to isolated fixture save");
            state=-1;Log("PASS");GameRunner.instance.Exit();return;
        }
        if(state!=1)return;
        Set("AutoQuickSave",false);
        Set("QuickSave",true);
        Set("BlackHoleEnabled",true);
        Set("BlackHolePack",true);
        Set("BlackHoleAll",false);
        Set("BlackHoleScope",2);
        p.modData.Remove(DualWelcome);
        FillBag();
        Call(type,"GrantTrials");
        Require(!p.modData.ContainsKey(DualWelcome),"full backpack leaves welcome gift pending, not deleted");
        p.Items[2]=null;Call(type,"GrantTrials");
        Require(p.modData[DualWelcome]=="1" && p.Items.CountId(trialRegionKey)==1 && p.Items.CountId(trialWorldKey)==0,"first free slot gets only the area trial");
        p.Items[3]=null;Call(type,"GrantTrials");Call(type,"GrantTrials");
        Require(p.modData[DualWelcome]=="3" && p.Items.CountId(trialRegionKey)==1 && p.Items.CountId(trialWorldKey)==1,"second gift delivered once, including repeat calls");
        foreach(var item in new[]{key,regionKey,trialRegionKey,trialWorldKey})
            Require(ItemRegistry.GetData(item).GetTexture().Width==16,"independent item and icon registered "+item);
        Require(Game1.content.Load<Dictionary<string,string>>("Data/CraftingRecipes").Keys.Count(x=>x.StartsWith("local.FishCatchCount.Cleanup.",StringComparison.Ordinal))==2,
            "exactly two independently keyed cleanup recipes in the vanilla crafting dictionary");
        foreach(var i in Enumerable.Range(0,p.MaxItems))p.Items[i]=null;
        p.Items[1]=ItemRegistry.Create("(O)335",3);p.Items[6]=ItemRegistry.Create("(O)334",1);p.Items[2]=ItemRegistry.Create("(O)388",2);
        p.Items[3]=ItemRegistry.Create("(O)382",5);p.Items[4]=ItemRegistry.Create("(O)769",3);p.Items[5]=ItemRegistry.Create("(O)768",1);
        Require((bool)Call(type,"Craft",false)&& p.Items.CountId(regionKey)==1 && p.Items.CountId("(O)334")==0 && p.Items.CountId("(O)335")==3 && p.Items.CountId("(O)388")==0,"area recipe consumes exactly one copper bar and two wood");
        Require((bool)Call(type,"Craft",true)&& p.Items.CountId(key)==1 && new[]{"335","382","769","768"}.All(id=>p.Items.CountId("(O)"+id)==0),
            "legacy world recipe cost unchanged");
        Call(black,"ResetReminder");
        Use(ItemRegistry.Create(regionKey));
        Require(Game1.activeClickableMenu is ConfirmationDialog && Session==null,"first right-click waits for consent");
        Confirm();
        Require(Session!=null && BHMaps(Field(Session,"world")).SequenceEqual(new[]{farm}) && p.Items[0]?.QualifiedItemId==regionKey,
            "area core is reusable and only selects current map, independent of menu world scope");
        Call(black,"Stop",false);
        Use(ItemRegistry.Create(key));
        Require(Game1.activeClickableMenu is ConfirmationDialog && Session==null,"first world use still asks after the area core was used");
        Call(Game1.activeClickableMenu,"cancel");
        Require(Session==null && p.Items[0]?.QualifiedItemId==key,"cancel preserves the core and does not start a cast");
        Send(SButton.MouseRight);Confirm();
        Require(Session!=null && BHMaps(Field(Session,"world")).Contains(town) && p.Items[0]?.QualifiedItemId==key,
            "legacy item ID becomes reusable world core, with eligible remote maps");
        Call(black,"Stop",false);
        Send(SButton.MouseRight);
        Require(Session!=null && Game1.activeClickableMenu==null,"seen world core does not repeat the prompt by default");
        Call(black,"Stop",false);
        Set("BlackHoleConfirmEveryUse",true);
        Send(SButton.MouseRight);
        Require(Game1.activeClickableMenu is ConfirmationDialog && Session==null,"repeat confirmation option restores the prompt");
        Call(Game1.activeClickableMenu,"cancel");
        Set("BlackHoleConfirmEveryUse",false);
        Call(black,"ResetReminder");
        Use(ItemRegistry.Create(trialRegionKey));
        Call(Game1.activeClickableMenu,"cancel");
        Require(p.Items[0]?.QualifiedItemId==trialRegionKey && Session==null,"canceled trial does not spend it");
        Send(SButton.MouseRight);Confirm();
        Require(Session!=null && p.Items[0]==null,"accepted trial consumes exactly one");
        Call(black,"Stop",false);
        Call(type,"GrantTrials");
        Require(p.Items.CountId(trialRegionKey)==0 && p.Items.CountId(trialWorldKey)==0,"spent or discarded trials are not granted again");
        Require((bool)Call(checkpoint,"Begin"),"gift marker checkpoint started on isolated save");
        state=2;wait=0;
    }
}
