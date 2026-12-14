using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using StardewValley.Objects;
using Obj=StardewValley.Object;
public sealed partial class Probe
{
    Type black=>Feature("Singularity");
    object Session=>AccessTools.Field(black,"run").GetValue(null);
    const string key="(O)local.FishCatchCount_Singularity";
    const string regionKey=key+"_Region", trialRegionKey=key+"_TrialRegion", trialWorldKey=key+"_TrialWorld";
    Debris old,remote,quest,wood;
    Chest chest;
    Obj machine;
    ResourceClump large;
    Tree tapped;
    string captureBH;
    int startTime;
    bool sawDrops;
    Point bp;
    void Shot(object s,RenderedEventArgs e)
    {
        if(captureBH==null)return;
        try{
            var gd=Game1.graphics.GraphicsDevice;
            int w=gd.PresentationParameters.BackBufferWidth,h=gd.PresentationParameters.BackBufferHeight;
            var data=new Color[w*h];gd.GetBackBufferData(data);
            for(int y=0;y<h/2;y++)for(int x=0;x<w;x++) (data[y*w+x],data[(h-y-1)*w+x])=(data[(h-y-1)*w+x],data[y*w+x]);
            using var im=new Texture2D(gd,w,h);im.SetData(data);
            using var st=File.Create(Path.Combine(root,captureBH+".png"));im.SaveAsPng(st,w,h);
        }catch(Exception ex){Log("SHOT "+ex);}
        captureBH=null;
    }
    void BHKey()
    {
        object instance=AccessTools.Field(Feature("ModEntry"),"Instance").GetValue(null);
        var pressed=typeof(ButtonPressedEventArgs).GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single();
        forcedKey=(KeybindList)Cfg("BlackHoleKey");
        Call(instance,"OnButtonPressed", null, pressed.Invoke(new object[]{SButton.B,null,null}));
        forcedKey=null;
    }
    Debris PutLoot(GameLocation l,Point v,string id)
    {
        var drop=new Debris(ItemRegistry.Create(id),v.ToVector2()*64,v.ToVector2()*64);
        l.debris.Add(drop);return drop;
    }
    void BlackTest()
    {
        if(suite=="bhBench"){Bench();return;}
        if(suite=="bhAll"){AllTest();return;}
        if(suite=="bhFX" || suite=="bhFilm"){DemoTest();return;}
        GameLocation f=Game1.currentLocation;
        GameLocation town=Game1.getLocationFromName("Town");
        var p=Game1.player;
        Point A(int x,int y=0)=>bp+new Point(x,y);
        Vector2 V(int x,int y=0)=>A(x,y).ToVector2();
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Helper.Events.Display.Rendered+=Shot;
            Set("BlackHoleAll",false); Set("BlackHoleCheats",false); Set("BlackHoleClumps",true);
            Set("BlackHoleEnabled",false);
            Call(black,"Preview",null,false,null,null);
            Require(Game1.activeClickableMenu==null && Session==null,"disabled by master switch");
            Set("BlackHoleEnabled",true);
            Set("AutoQuickSave",false);
            Set("BlackHoleScope",0);
            if(suite!="bhBase"){MoreBH();return;}
            var m=AuditMenu("BlackHole");
            Capture(m,"settings");
            Require(Field(m,"_page").ToString()=="BlackHole","own settings page opens");
            var core=Feature("SingularityCore");
            p.Items.Clear();p.Items.OverwriteWith(Enumerable.Repeat<Item>(null,p.MaxItems).ToList());
            Require(!(bool)Call(core,"Craft",true),"missing ingredients rejected");
            foreach(var pair in new[]{("335",3),("382",5),("769",3),("768",1)})p.addItemToInventoryBool(ItemRegistry.Create("(O)"+pair.Item1,pair.Item2));
            Require((bool)Call(core,"Craft",true) && p.Items.CountId(key)==1 && p.Items.CountId("(O)335")==0,"one crafted core for exact recipe");
            var o=p.Items.First(i=>i?.QualifiedItemId==key);
            Require(o.DisplayName.Length>0 && ItemRegistry.GetData(key).GetTexture().Width==16,"custom item data and 16 px icon");
            p.Items[5]=ItemRegistry.Create(regionKey,1);
            Game1.exitActiveMenu();
            Set("BlackHoleRequireCore",true);
            BHKey();
            Require(Game1.activeClickableMenu is ConfirmationDialog,"configured shortcut opens confirmation");
            Capture(Game1.activeClickableMenu,"confirm");
            Call(Game1.activeClickableMenu,"cancel");
            Require(Session==null && p.Items.CountId(key)==1,"cancel is free");
            Equip(new Axe{UpgradeLevel=4});
            int count=p.Items.CountId(key);
            bp=new Point(31,22);
            for(int i=0;i<12;i++) for(int j=0;j<5;j++)Clear(f,A(i,j));
            Place(f,A(0),"(O)343");Place(f,A(1),"(O)751");Place(f,A(2),"(O)294");Place(f,A(3),"(O)674");
            f.terrainFeatures[V(4)]=new Tree("1",5);
            f.terrainFeatures[V(5)]=new Tree("1",5){stump={Value=true}};
            f.terrainFeatures[V(6)]=tapped=new Tree("1",5){tapped={Value=true}};
            f.terrainFeatures[V(7)]=new Tree("1",2);
            f.terrainFeatures[V(8)]=new FruitTree("628");
            f.terrainFeatures[V(9)]=new HoeDirt(1,new Crop("472",40,22,f));
            f.terrainFeatures[V(10)]=new Grass(1,3);
            f.resourceClumps.Add(large=new ResourceClump(ResourceClump.stumpIndex,2,2,V(0,1)));
            f.objects[V(2,1)]=chest=new Chest(true);chest.Items.Add(ItemRegistry.Create("(O)390",9));
            Place(f,A(3,1),"(BC)12");machine=f.objects[V(3,1)];machine.heldObject.Value=(Obj)ItemRegistry.Create("(O)388",4);
            Place(f,A(4,1),"(BC)8");Place(f,A(5,1),"(O)599");
            Place(f,A(6,1),"(O)343");f.objects[V(6,1)].modData["test/preserve"]="1";
            Place(f,A(7,1),"(O)450");Set("BlackHoleProtect",new[]{"(O)450"});
            old=PutLoot(f,A(1,3),"(O)390");
            quest=PutLoot(f,A(9,3),"(O)73");
            remote=PutLoot(town,new Point(32,60),"(O)388");
            BHKey();Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null && p.Items.CountId(key)==count,"confirm keeps permanent core");
            startTime=tick;state=2;return;
        }
        if(suite!="bhBase"){MoreBH();return;}
        if(Session!=null)
        {
            bool absorb=(bool)Field(Session,"absorbing");
            float ms=(float)Field(Session,"elapsed");
            if(!absorb && (float)Field(Session,"quiet")>150 && !sawDrops)
            {
                Log("broken="+Field(Session,"broken")+" remain="+string.Join(",",Enumerable.Range(0,11).Where(i=>f.objects.ContainsKey(V(i))||f.terrainFeatures.ContainsKey(V(i))))+" drops="+f.debris.Count);
                Require(f.debris.Contains(old) && (int)Field(Session,"removed")==0,"no absorption first phase, old loot remains");
                wood=f.debris.FirstOrDefault(x=>x!=remote && (x.item?.ItemId=="388"||x.itemId.Value=="(O)388"));
                Require(wood!=null,"tree produced native wood on ground before absorption");
                sawDrops=true;captureBH="formed";
            }
            if(absorb && ms>260 && state==2){captureBH="absorbing";state=3;}
            if(absorb && ms>1620 && state==3){captureBH="collapse";state=4;}
            return;
        }
        Require(sawDrops && tick-startTime>80,"both phases ran and finished");
        Require(!f.objects.ContainsKey(V(0))&&!f.objects.ContainsKey(V(1)),"stone and ore gone");
        Require(!f.objects.ContainsKey(V(2))&&!f.objects.ContainsKey(V(3)),"branch and weed gone");
        Require(!f.terrainFeatures.ContainsKey(V(4))&&!f.terrainFeatures.ContainsKey(V(5)),"tree and stump gone");
        Require(!f.resourceClumps.Contains(large),"large stump gone");
        Require(f.terrainFeatures[V(6)]==tapped && f.terrainFeatures[V(7)] is Tree && f.terrainFeatures[V(8)] is FruitTree && ((HoeDirt)f.terrainFeatures[V(9)]).crop!=null && f.terrainFeatures[V(10)] is Grass,"tapped and young trees, fruit tree, crop, grass protected");
        Require(f.objects[V(2,1)]==chest && chest.Items[0].Stack==9 && f.objects[V(3,1)]==machine && machine.heldObject.Value.Stack==4,"chest and machine retain contents");
        Require(f.objects[V(4,1)].IsScarecrow() && f.objects[V(5,1)].IsSprinkler(),"scarecrow and sprinkler intact");
        Require(f.objects.ContainsKey(V(6,1)) && f.objects.ContainsKey(V(7,1)),"mod data and user-listed ID protected");
        Require(!f.debris.Contains(old)&&!f.debris.Contains(wood),"old and newly produced loot both absorbed");
        Log($"status quest={f.debris.Contains(quest)} other={town.debris.Contains(remote)} free={Context.IsPlayerFree} menu={Game1.activeClickableMenu?.GetType()}");
        Log("remaining "+string.Join(" ",f.objects.Values.Where(x=>x.IsWeeds()||x.IsTwig()||x.IsBreakableStone()).GroupBy(x=>x.ItemId).Select(x=>x.Key+"="+x.Count())));
        Require(town.debris.Contains(remote),"non-target loot retained");
        Require(f.debris.Contains(quest),"essential drop preserved");
        Require(state==4,"shrink finishes before exit");
        Done();
    }

}
