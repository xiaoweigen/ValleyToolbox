using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Tools;
using StardewValley.TerrainFeatures;
using Obj=StardewValley.Object;

public sealed partial class Probe
{
    GameLocation area1,area2;
    Debris outside;
    Vector2 pos1=new(32,60),pos2=new(40,18);
    int phase,frames;
    object BHPlan(bool world,params string[] areas)=>Activator.CreateInstance(Feature("SingularityWorld"),BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{config,world,areas},null);
    List<GameLocation> BHMaps(object plan)=>(List<GameLocation>)Field(plan,"Maps");
    void MoreBH()
    {
        var p=Game1.player;
        GameLocation origin=Game1.currentLocation;
        var farm=Game1.getFarm();var town=Game1.getLocationFromName("Town");
        if(suite=="bhSave"||suite=="bhLoad")
        {
            var a=new Vector2(31,22);var c=new Vector2(32,22);
            if(suite=="bhLoad")
            {
                Require(p.Items.CountId(regionKey)==2,"reusable cores survived process restart");
                Require(p.modData.ContainsKey("local.FishCatchCount/ParcelQueue"),"reserve survived restart");
                p.Items[1]=null;
                Call(Feature("SingularityPacks"),"Claim");
                Require(p.Items[1]?.QualifiedItemId==parcel,"persistent parcel claim");
                p.CurrentToolIndex=1;for(int i=2;i<6;i++)p.Items[i]=null;
                Call(Feature("SingularityPacks"),"Open");
                Require(p.Items[1]?.QualifiedItemId!=parcel,"persisted parcel unsealed");
                Require(ItemRegistry.GetData(key).GetTexture().Width==16,"core texture still resolves");
                Require(!farm.objects.ContainsKey(a),"destroyed stone not restored on reload");
                Require(farm.objects[c] is StardewValley.Objects.Chest box && box.Items[0].Stack==17,"protected chest and exact stack survived reload");
                Require(Game1.timeOfDay>=1450 && Game1.timeOfDay<1500,"checkpoint time restored");
                Done();return;
            }
            if(state==1)
            {
                string path=(string)AccessTools.Method(AccessTools.TypeByName("StardewValley.Program"),"GetSavesFolder").Invoke(null,null);
                Require(System.IO.Path.GetFullPath(path)==System.IO.Path.GetFullPath(System.IO.Path.Combine(root,"Saves")),"save redirected to test copy before mutation");
                Set("QuickSave",true);Set("BlackHoleGround",false);Set("BlackHoleTrees",false);Set("BlackHoleClumps",false);Set("BlackHoleBrush",false);
                Set("BlackHoleRequireCore",true);
                p.Items[0]=ItemRegistry.Create(regionKey,2);p.CurrentToolIndex=0;
                for(int i=1;i<p.Items.Count;i++)p.Items[i]=ItemRegistry.Create("(O)152",999);
                PutLoot(farm,a.ToPoint(),"(O)72");
                Place(farm,a.ToPoint(),"(O)343");
                var box=new StardewValley.Objects.Chest(true);box.Items.Add(ItemRegistry.Create("(O)388",17));farm.objects[c]=box;
                BHKey();Call(Game1.activeClickableMenu,"confirm");Require(Session!=null,"cast prior to persistence test");
                state=2;return;
            }
            if(state==2)
            {
                if(Session!=null)return;
                Require(!farm.objects.ContainsKey(a) && p.Items.CountId(regionKey)==2,"reusable cores retained and stone gone before save");
                Game1.timeOfDay=1450;
                Require((bool)Call(checkpoint,"Begin"),"save enabled again after cast");
                state=3;wait=0;return;
            }
            if(AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null || wait<40)return;
            Require(System.IO.File.ReadAllText(SaveFile()).Contains("local.FishCatchCount_Singularity"),"core persisted in test copy");
            Done();return;
        }
        if(state==1)
        {
            Set("BlackHoleRequireCore",false);
            Set("BlackHoleTrees",false);
            Set("BlackHoleBrush",false);
            Set("BlackHoleClumps",false);
            Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",950);Set("BlackHoleAbsorbMs",1600);
            var beach=Game1.getLocationFromName("Beach") as Beach;
            if(suite=="bhControls")
            {
                Set("BlackHoleRequireCore",true);
                p.Items.ReduceId(regionKey,p.Items.CountId(regionKey));
                BHKey();Require(Session==null&&Game1.activeClickableMenu==null,"require-core disables free shortcut");
                Set("BlackHoleRequireCore",false);
                p.Items[0]=ItemRegistry.Create(regionKey,2);p.CurrentToolIndex=0;
                var evt=typeof(ButtonPressedEventArgs).GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Single();
                bool handled=(bool)Call(black,"Input",evt.Invoke(new object[]{SButton.MouseRight,null,null}));
                Require(handled && Game1.activeClickableMenu is ConfirmationDialog,"right click held core opens confirmation");
                Call(Game1.activeClickableMenu,"confirm");
                Require(Session!=null && p.Items[0].Stack==2,"permanent area core is not consumed");
                var first=Session;
                Call(black,"Preview",null,false,null,null);
                Require(first==Session && Game1.activeClickableMenu==null,"duplicate cast ignored");
                Require(!(bool)Call(checkpoint,"Available"),"saving blocked during cast");
                BHKey();Require(Session==null,"same key aborts");
                var menu=AuditMenu("BlackHole");Call(black,"Preview",menu,false,null,null);
                Call(Game1.activeClickableMenu,"cancel");Require(Game1.activeClickableMenu==menu,"cancel returns to original settings");
                Call(black,"Preview",menu,false,null,null);Call(Game1.activeClickableMenu,"confirm");
                Require(Session!=null && Game1.activeClickableMenu==null,"accepted settings preview starts");
                Game1.activeClickableMenu=new GameMenu();
                state=2;return;
            }
            if(suite=="bhMine"||suite=="bhSkull")
            {
                bool skull=suite=="bhSkull";
                Require(origin is MineShaft ms && ms.mineLevel==(skull?125:55),"real mine floor "+origin.Name);
                if(skull)
                {
                    Game1.MasterPlayer.mailReceived.Remove("HasSkullKey");
                    Require(BHMaps(BHPlan(false,"Skull")).Count==0,"skull lock checked even on current floor");
                    Game1.MasterPlayer.mailReceived.Add("HasSkullKey");
                }
                Require(!BHMaps(BHPlan(true)).Any(x=>x is MineShaft or VolcanoDungeon),"world excludes even occupied mine");
                Require(BHMaps(BHPlan(false,skull?"Mine":"Skull")).Count==0,"other mine family cannot select this floor");
                Require(BHMaps(BHPlan(false,skull?"Skull":"Mine")).SequenceEqual(new[]{origin}),"only current mine instance in plan");
                Require(BHMaps(BHPlan(false,"Current")).SequenceEqual(new[]{origin}),"current never expands to other floors");
                area1=origin; area2=town;pos1=new(12,10);pos2=new(32,60);
            }
            else
            {
                var greenhouse=Game1.getLocationFromName("Greenhouse");
                farm.greenhouseUnlocked.Value=false;
                Game1.MasterPlayer.mailReceived.Remove("willyBoatFixed");
                Game1.MasterPlayer.mailReceived.Remove("ccVault");
                beach.bridgeFixed.Value=false;
                var test=BHPlan(true);var eligible=BHMaps(test);
                Log("WORLD "+string.Join(",",eligible.Select(l=>l.Name)));
                Require(eligible.Contains(farm)&&eligible.Contains(town)&&eligible.Contains(beach),"world includes farm, town and beach");
                Require(!eligible.Contains(greenhouse)&&!eligible.Any(x=>x is IslandLocation or Desert),"island desert greenhouse blocked");
                Require(!(bool)Call(test,"Tile",beach,new Vector2(75,13)),"unrepaired shore blocked");
                Require(!BHMaps(BHPlan(false,"Mine","Skull","Unknown")).Any(),"absent floors and unknown not selected");
                Require(BHMaps(BHPlan(false,"Town","Town","Beach")).Count==2,"explicit duplicate scope deduplicated");
                Require(BHMaps(BHPlan(false,"Current","Farm")).Count==1,"current plus Farm deduplicated");
                area1=town; area2=beach;
                outside=PutLoot(greenhouse,new Point(4,4),"(O)390");
                var clump=new ResourceClump(ResourceClump.hollowLogIndex,2,2,new Vector2(1,6));
                var forest=Game1.getLocationFromName("Forest");forest.resourceClumps.Add(clump);
                Require(!(bool)Call(test,"CanBreak",forest,clump.Tile,clump),"forest access log never targeted");
                var cfg=Feature("SingularityResources");
                var rr=Activator.CreateInstance(cfg,BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{test},null);
                var item=(Obj)ItemRegistry.Create("(O)388");item.questItem.Value=true;
                Require(Call(rr,"Loose",new Debris(item,new Vector2(200)))==null,"quest-marked loose item excluded");
                Require(Call(rr,"Loose",new Debris(ItemRegistry.Create("(BC)12"),new Vector2(200)))==null,"loose machine excluded");
                Require(Call(rr,"Loose",new Debris(ItemRegistry.Create("(O)599"),new Vector2(200)))==null,"loose sprinkler excluded");
                if(suite=="bhWorld")
                {
                    Set("BlackHoleBrush",true);Set("BlackHoleTrees",true);Set("BlackHoleGrass",true);
                    Set("BlackHoleClumps",true);Set("BlackHoleLowFX",true);Set("BlackHoleBatch",100);
                    foreach(int i in Enumerable.Range(0,450))PutLoot(town,new Point(32+i%4,60),"(O)390");
                }
            }
            Place(area1,pos1.ToPoint(),"(O)751");Place(area2,pos2.ToPoint(),"(O)343");
            old=PutLoot(area1,pos1.ToPoint(),"(O)390");
            remote=PutLoot(area2,pos2.ToPoint(),"(O)388");
            Set("BlackHoleAreas",suite=="bhSkull"?new[]{"Skull"}:suite=="bhMine"?new[]{"Mine"}:new[]{"Town","Beach"});
            Set("BlackHoleScope",suite=="bhWorld"?2:1);
            BHKey();Require(Game1.activeClickableMenu is ConfirmationDialog,"area preview");
            Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"action running");
            state=2;return;
        }
        if(suite=="bhControls")
        {
            Require(Session==null,"opening game menu aborts cast");
            Game1.exitActiveMenu();
            Call(Feature("RestrictionPolicy"),"SetForSession",true);
            Require(Blocked("BlackHole"),"restriction selected by default");
            BHKey();
            Require(Game1.activeClickableMenu==null&&!(bool)Call(Feature("SingularityCore"),"Craft",true),"restricted shortcut and claim disabled");
            Call(Feature("RestrictionPolicy"),"SetForSession",false);
            Done();return;
        }
        if(Session!=null)
        {
            frames++;
            if(!(bool)Field(Session,"absorbing") && (float)Field(Session,"quiet")>100 && phase==0)
            {
                Require(area1.debris.Contains(old)&&area2.debris.Contains(remote),"old loot survives during destruction");
                Require(!area1.objects.ContainsKey(pos1),"selected ore removed before absorption");
                phase++;
            }
            if((bool)Field(Session,"absorbing") && phase==1)phase=2;
            return;
        }
        Require(phase==2,"absorption followed destruction");
        Require(!area1.objects.ContainsKey(pos1)&&!area1.debris.Contains(old),"target resources and loose loot cleared");
        if(suite=="bhMine"||suite=="bhSkull")Require(area2.objects.ContainsKey(pos2)&&area2.debris.Contains(remote),"town untouched by mine action");
        else
        {
            Require(!area2.objects.ContainsKey(pos2)&&!area2.debris.Contains(remote),"selected second map cleaned");
            Require(Game1.getLocationFromName("Greenhouse").debris.Contains(outside),"locked greenhouse retained loot");
        }
        Log("frames "+frames);
        Done();
    }
}
