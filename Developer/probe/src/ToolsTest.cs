using System;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Tools;

public sealed partial class Probe
{
    int useIndex, useTick;
    private static bool fakeHeld;
    private static void ForceHold(ref bool __result) { if (fakeHeld) __result = true; }
    float startStamina;
    Item original;
    private void ToolsTest()
    {
        var p=Game1.player;
        var map=p.currentLocation;
        bool edge=suite!="toolNormal";
        int test=suite switch { "toolInterrupted"=>1,"toolHold"=>2,_=>useIndex };
        var smart=Feature("SmartToolSelection");
        int dt=tick-useTick;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Set("SmartTools",true);Set("SmartPickaxe",true);Set("SmartAxe",true);
            Set("ToolDrift",true);Set("WeaponDrift",true);Set("DriftFacing",test%4>=2);
            var at=p.TilePoint+new Point(1,0);
            Clear(map,at);
            bool hoe=edge && test is 2 or 3;
            if(edge && test==3) {
                new Harmony("local.SimulateHold").Patch(AccessTools.Method(Feature("ToolMotion"),"Held"),postfix:new HarmonyMethod(typeof(Probe),nameof(ForceHold)));
                fakeHeld=true;
            }
            startStamina=p.Stamina;
            bool axe=!hoe && test%2==0;
            original=test%3==0?new FishingRod():Make("388",5);
            p.Items[0]=original;
            p.Items[1]=hoe?new Hoe(){UpgradeLevel=2}:axe?new Axe():new Pickaxe();
            p.CurrentToolIndex=0;
            p.faceDirection(1);
            p.lastClick=at.ToVector2()*64+new Vector2(32);
            Place(map,at,hoe?"(O)590":axe?"(O)294":"(O)343");
            if(edge && test==4)
            {
                Set("SmartTools",false);Set("DriftFacing",true);
                p.CurrentToolIndex=1;
                original=p.CurrentItem;
            }
            else
            {
                var selection=Call(smart,"SelectForUse",p,p.lastClick);
                Require(selection!=null && p.CurrentToolIndex==1,"auto selects tool "+test);
            }
            p.BeginUsingTool();
            Require(p.UsingTool && !p.CanMove,"native tool lock begins "+test);
            if(!hoe && p.canReleaseTool)p.EndUsingTool();
            if(edge && test==1)
            {
                // Simulate an interrupted animation that never reaches its final callback.
                // Stop the playback clock before removing its frames. Otherwise the game
                // dereferences a missing timeline and the test creates an unrelated error.
                p.FarmerSprite.PauseForSingleAnimation=false;
                p.FarmerSprite.StopAnimation();
                p.FarmerSprite.CurrentAnimation=null;
                Set("SmartTools",false); Set("ToolDrift",false);
            }
            useTick=tick;state=2;
            return;
        }
        if(dt%30==0 || dt==1)
            Log($"case={test} +{dt} using={p.UsingTool} move={p.CanMove} release={p.canReleaseTool} slot={p.CurrentToolIndex} frame={p.FarmerSprite.CurrentFrame} anim={p.FarmerSprite.CurrentAnimation?.Count}");
        if(edge && test==3 && dt==120)
        {
            Require(p.UsingTool && !p.CanMove && p.canReleaseTool,"held charge was not cut short");
            fakeHeld=false;
            p.EndUsingTool();
        }
        if(edge && test==6 && dt<12)
        {
            // Recreate a direction change from outside this mod while a tool is in flight.
            p.faceDirection(dt%2==0?2:1);
            Set("SmartTools",false);
        }
        if(edge && test==5 && dt==4){Set("ToolDrift",false);Set("SmartTools",false);}
        if(p.UsingTool && dt<12 && (test%4!=0 || edge) && !(edge&&test==1)){
            var per=AccessTools.Field(Feature("ToolMotion"),"activeUse").GetValue(null);
            var action=AccessTools.Property(per.GetType(),"Value").GetValue(per);
            if(action!=null)Call(Feature("ToolMotion"),"Move",action,dt%2==0?Vector2.UnitY:Vector2.UnitX);
        }
        if(dt<175 && (p.UsingTool || !p.CanMove || p.CurrentItem!=original))return;
        Log($"RESULT test={test} dt={dt} stamina={p.Stamina} using={p.UsingTool} slot={p.CurrentToolIndex}");
        Require(!p.UsingTool && p.CanMove && p.CurrentItem==original,"movement and original slot restored "+test+" in "+dt);
        if(edge && test==6)Require(dt>=90 && p.Stamina==startStamina,"stalled single frame recovered without replaying hit");
        if(edge && test is 2 or 3)Require(p.Stamina<startStamina && (test!=3 || dt>130),"charged swing actually completed "+test);
        if(!edge || test is 0 or 4 or 5)Require(dt<70 && p.Stamina<startStamina,"native hit and completion without timeout "+test);
        if(suite is "toolInterrupted" or "toolHold" || ++useIndex >= (edge?7:8)){Done();return;}
        state=1;
    }
    private void Features123()
    {
        var p=Game1.player;
        if(!Context.IsPlayerFree)return;
        var map=Game1.currentLocation;
        var m=AuditMenu("Recycle");
        void Click(Rectangle r)=>m.receiveLeftClick(r.Center.X,r.Center.Y);
        void Control(string name)=>Click((Rectangle)AccessTools.Property(m.GetType(),name).GetValue(m));
        string[] Items()=>((Array)Field(m,"_picking")).Cast<object>().Select(e=>(string)AccessTools.Property(e.GetType(),"Id").GetValue(e)).ToArray();
        void Search(string text)
        {
            Control("PickSearch");
            ((StardewValley.Menus.TextBox)Field(m,"_input")).Text=text;
            Call(m,"UpdateText");
            m.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Enter);
        }
        Call(m,"BeginPicker");
        var ids=Items();
        Log("catalog="+ids.Length+" types="+string.Join(",",ids.Select(s=>s.Split(')')[0]+")").Distinct()));
        Require(ids.Length>1000 && ids.Contains("(O)390") && ids.Any(id=>id.StartsWith("(H)")),"catalog covers inventory and non-inventory items");
        Capture(m,"catalog");
        Control("PickGroup");
        Capture(m,"catalog-groups");
        Click((Rectangle)Call(m,"GroupCell",5));
        Require(Items().Length>20 && Items().Length<ids.Length,"fish category narrows results");
        Search("(O)128");
        Require(Items().Single()=="(O)128","ID within category");
        Click((Rectangle)Call(m,"PickCell",0));
        Control("PickClear");Control("PickGroup");Click((Rectangle)Call(m,"GroupCell",0));
        Search("石头");
        Require(Items().Contains("(O)390"),"Chinese search");
        Search("wood");
        Require(Items().Contains("(O)388"),"English internal name");
        Search("(O)168");
        Click((Rectangle)Call(m,"PickCell",0));
        Control("PickClear");Control("PickGroup");Click((Rectangle)Call(m,"GroupCell",2));
        Require(Items().Length==2,"cross-filter selection retained");
        Capture(m,"catalog-selected");Control("ApplyPick");
        Require(((System.Collections.Generic.IEnumerable<string>)AccessTools.Property(aid,"Blacklist").GetValue(null)).Contains("(O)128"),"blacklisting does not require carrying the item");
        Game1.exitActiveMenu();
        m=AuditMenu("Forage");
        Require(!((Array)Call(m,"Navigation")).Cast<object>().Any(x=>x.ToString()=="Routes"),"no duplicate navigation entry");
        Capture(m,"route-link");Control("RoutesButton");
        Require(Field(m,"_page").ToString()=="Routes","route search inside map");
        Capture(m,"route-list");Click((Rectangle)Field(m,"_refreshRect"));
        Require(Field(m,"_page").ToString()=="Forage","back to map");
        Game1.exitActiveMenu();
        Set("BlackHoleEnabled",true);Set("BlackHoleAll",true);Set("BlackHoleClumps",false);
        Set("BlackHoleRequireCore",false);Set("BlackHoleCheats",false);
        Set("BlackHoleProtect",Array.Empty<string>());
        for(int i=0;i<p.Items.Count;i++)p.Items[i]=null;
        ResourceTest(map);
        Done();
    }
    private void ResourceTest(GameLocation map)
    {
        var p=Game1.player;
        var stump=new StardewValley.TerrainFeatures.ResourceClump(600,2,2,new Vector2(32,22));
        var rock=new StardewValley.TerrainFeatures.ResourceClump(672,2,2,new Vector2(36,22));
        for(int x=32;x<39;x++)for(int y=22;y<24;y++)Clear(map,new Point(x,y));
        map.resourceClumps.Add(stump);map.resourceClumps.Add(rock);
        var plan=BHPlan(false,"Current");
        bool Allowed(StardewValley.TerrainFeatures.ResourceClump c)=>(bool)Call(plan,"CanBreak",map,c.Tile,c);
        Require(!Allowed(stump)&&!Allowed(rock),"normal all checks required tools");
        p.Items[1]=new Axe(){UpgradeLevel=1};p.Items[2]=new Pickaxe(){UpgradeLevel=2};
        Require(Allowed(stump)&&Allowed(rock),"normal with upgraded tools");
        p.Items[1]=p.Items[2]=null;
        Call(black,"Preview",null,false,0,null);
        Require(Game1.activeClickableMenu is StardewValley.Menus.ConfirmationDialog,"normal mode preview");
        Set("BlackHoleCheats",true);Call(Game1.activeClickableMenu,"confirm");
        Require(Session==null,"changing mode invalidates preview");
        plan=BHPlan(false,"Current");
        Require(Allowed(stump)&&Allowed(rock),"cheat all allows both without tools");
        var forest=Game1.getLocationFromName("Forest");
        var gate=new StardewValley.TerrainFeatures.ResourceClump(602,2,2,new Vector2(7,6));
        forest.resourceClumps.Add(gate);
        var whole=BHPlan(true);
        Require(!(bool)Call(whole,"CanBreak",forest,gate.Tile,gate),"cheat mode keeps forest progression barrier");
        Set("BlackHoleProtect",new[]{"Clump:600"});
        plan=BHPlan(false,"Current");
        Require(!Allowed(stump) && Allowed(rock),"cheat respects custom exclusion list");
        Set("BlackHoleProtect",Array.Empty<string>());plan=BHPlan(false,"Current");
        stump.modData["fixture"]="1";Require(!Allowed(stump),"custom protected clump retained");stump.modData.Remove("fixture");
        var resources=Activator.CreateInstance(Feature("SingularityResources"),System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,new[]{plan},null);
        Require((bool)Call(resources,"Destroy",map,stump.Tile,stump)&&!map.resourceClumps.Contains(stump),"large stump removed");
        Require((bool)Call(resources,"Destroy",map,rock.Tile,rock)&&!map.resourceClumps.Contains(rock),"large boulder removed");
    }
}
