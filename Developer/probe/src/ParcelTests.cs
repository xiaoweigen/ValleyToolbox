using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;
using Obj=StardewValley.Object;

public sealed partial class Probe
{
    const string Raw="local.FishCatchCount/Contents",QueueId="local.FishCatchCount/ParcelQueue";
    const string Ack="local.FishCatchCount/SingularityConfirmed";
    static Type Packs=>Feature("SingularityPacks");
    static readonly (string id,int qty,int quality)[] SeedDrops={
        ("388",801,0),("388",307,0),("388",17,2),("390",37,0),("72",6,2),
        ("60",3,4),("62",19,1),("64",21,0),("386",4,0),("378",2,0),("380",9,0)
    };
    static string Totals(IEnumerable<Item> items)=>string.Join(" ",items.Where(i=>i!=null)
        .GroupBy(i=>(i.QualifiedItemId,i.Quality)).Select(g=>$"{g.Key.QualifiedItemId}q{g.Key.Quality}={g.Sum(i=>i.Stack)}").OrderBy(s=>s));
    static string Stacks(IEnumerable<Item> items)=>Totals(items.Where(i=>i is Obj && i.QualifiedItemId!=parcel));
    bool Send(SButton b)
    {
        var evt=typeof(ButtonPressedEventArgs).GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Single();
        return (bool)Call(black,"Input",evt.Invoke(new object[]{b,null,null}));
    }
    static void Strike(Vector2 tile,Tool tool)
    {
        Equip(tool);
        tool.DoFunction(Game1.currentLocation,(int)tile.X*64+32,(int)tile.Y*64+32,0,Game1.player);
    }
    static void FillBag()
    {
        var p=Game1.player;
        p.Items.OverwriteWith(Enumerable.Range(0,p.MaxItems).Select(_=>ItemRegistry.Create("(O)152",999)).ToList());
        p.CurrentToolIndex=0;
    }
    void ParcelTest()
    {
        var p=Game1.player;var f=Game1.currentLocation;
        if(suite.StartsWith("parcelBag")){ParcelHudTest();return;}
        var boxes=f.objects.Pairs.Where(kv=>kv.Value.QualifiedItemId==parcel).ToArray();
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            foreach(var flag in new[]{"BlackHoleAll","BlackHoleTrees","BlackHoleStones","BlackHoleClumps","BlackHoleGrass","BlackHoleBrush","BlackHoleRequireCore","BlackHoleAutoClaim","AutoQuickSave","BagAuto","BinAuto"})Set(flag,false);
            foreach(var flag in new[]{"BlackHolePack","BlackHoleGround","QuickSave","BlackHoleEnabled"})Set(flag,true);
            Set("BlackHoleProtect",Array.Empty<string>());Set("BlackHoleScope",0);
            Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",950);Set("BlackHoleAbsorbMs",1600);
            if(suite!="parcelLoad"){p.modData.Remove(Ack);p.modData.Remove(QueueId);}
        }
        if(suite=="parcelIndoor"){ParcelIndoor();return;}
        if(suite=="parcelSwing"){ParcelSwing();return;}
        if(suite=="parcelEdge" || suite=="parcelMine"){ParcelEdge();return;}
        if(suite=="parcelSave")
        {
            if(state==1)
            {
                Helper.Events.Display.Rendered+=Shot;
                Require(boxes.Length==0,"clean map");
                FillBag();
                p.Items[0]=ItemRegistry.Create(trialRegionKey,3);
                f.debris.Clear();
                for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++)Clear(f,p.TilePoint+new Point(x,y));
                foreach(var row in SeedDrops)
                {
                    var drop=PutLoot(f,p.TilePoint+new Point(1,1),"(O)"+row.id);
                    drop.item.Stack=row.qty;drop.item.Quality=row.quality;
                }
                Log("INPUT "+Totals(f.debris.Select(d=>d.item)));
                Require(Send(SButton.MouseRight) && Game1.activeClickableMenu is ConfirmationDialog,"first prompt");
                Call(Game1.activeClickableMenu,"cancel");
                Require(!p.modData.ContainsKey(Ack)&&p.Items[0].Stack==3,"cancel preserves prompt and cost");
                Send(SButton.MouseRight);
                Call(Game1.activeClickableMenu,"confirm");
                Require(Session!=null && p.modData.ContainsKey(Ack) && p.Items[0].Stack==2,"first successful use spends one and remembers");
                Send(SButton.MouseRight);
                Require(p.Items[0].Stack==2 && Session!=null,"concurrent input ignored");
                state=2;return;
            }
            if(state==2)
            {
                if(Session!=null)return;
                if(phase==0){captureBH="parcel-ground";phase=1;return;}
                if(captureBH!=null)return;
                Log("ground="+boxes.Length+" reserve="+p.modData.ContainsKey(QueueId));
                Require(boxes.Length>=3 && !p.modData.ContainsKey(QueueId) && !p.Items.Any(i=>i?.QualifiedItemId==parcel),"full bag to real ground only");
                foreach(var kv in boxes)Require(kv.Key==kv.Value.TileLocation && kv.Value.isPassable() && !kv.Value.onExplosion(p),"walkable and explosion protected "+kv.Key);
                Require((bool)Call(checkpoint,"Begin"),"save ground objects and prompt on isolated copy");
                state=3;wait=0;return;
            }
            if(AccessToolsWait() || wait<45)return;
            Done();return;
        }
        Require(boxes.Length>=3 && p.modData.ContainsKey(Ack),"restart kept ground and prompt state");
        Send(SButton.MouseRight);
        Require(Game1.activeClickableMenu==null && Session!=null && p.Items[0].Stack==1,"no second confirmation on item, exact charge after restart");
        BHKey();Require(Session==null,"stop");
        BHKey();Require(Session!=null && Game1.activeClickableMenu==null,"no second prompt on shortcut");BHKey();
        Call(black,"ResetReminder");BHKey();Require(Game1.activeClickableMenu is ConfirmationDialog,"reset restores first prompt");Call(Game1.activeClickableMenu,"cancel");
        Set("BlackHoleEnabled",false);
        Strike(boxes[0].Key,new Pickaxe());
        Require(f.objects.ContainsKey(boxes[0].Key) && p.Items.CountId(parcel)==0,"no room keeps ground item");
        for(int i=1;i<p.Items.Count;i++)p.Items[i]=null;
        var received=new List<Item>();int index=0;
        foreach(var kv in boxes)
        {
            string payload=kv.Value.modData[Raw];
            var t=index++%2==0?(Tool)new Axe():new Pickaxe();
            Strike(kv.Key,t);
            Require(!f.objects.ContainsKey(kv.Key) && p.Items.CountId(parcel)==1 && p.Items[1].modData[Raw]==payload,t.GetType().Name+" retrieves exact sealed bytes once "+kv.Key);
            kv.Value.performToolAction(t);
            Require(p.Items.CountId(parcel)==1,"stale hit does not duplicate");
            p.CurrentToolIndex=1;
            Require((bool)Call(Packs,"Open"),"opens recovered parcel");
            var contents=p.Items.Skip(1).Where(i=>i!=null).ToList();
            using var stored=JsonDocument.Parse(payload);
            var expectedPack=stored.RootElement.EnumerateArray().Select(e=>{
                var k=e.GetProperty("Kind");
                return k.GetProperty("Id").GetString()+"q"+k.GetProperty("Quality").GetInt32()+"="+e.GetProperty("Count").GetInt32();
            });
            Require(Stacks(contents)==string.Join(" ",expectedPack.OrderBy(v=>v)),"UNPACK "+Stacks(contents));
            received.AddRange(contents);
            for(int i=1;i<p.Items.Count;i++)p.Items[i]=null;
        }
        string expected=Totals(SeedDrops.Select(row=>ItemRegistry.Create("(O)"+row.id,row.qty,row.quality)));
        Log("OUTPUT "+Totals(received));
        Require(Totals(received)==expected && !p.modData.ContainsKey(QueueId) && !f.objects.Values.Any(o=>o.QualifiedItemId==parcel),"exact source ID x quality x quantity, no remainder");
        Done();
    }
    bool AccessToolsWait()=>HarmonyLib.AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null;
    static string Payload(params (string id,int qty,int q)[] set)=>JsonSerializer.Serialize(set.Select(row=>new {
        Kind=new {Id="(O)"+row.id,Quality=row.q,Price=((Obj)ItemRegistry.Create("(O)"+row.id)).Price},Count=row.qty}));
    static Obj GroundItem(string id,Vector2 v,string data=null)
    {
        Clear(Game1.currentLocation,v.ToPoint());
        var o=ItemRegistry.Create<Obj>(id);
        o.TileLocation=v;
        if(data!=null)o.modData[Raw]=data;
        Game1.currentLocation.objects.Add(v,o);
        return o;
    }
    private Vector2 swingTile;
    void ParcelSwing()
    {
        var p=Game1.player;
        var map=p.currentLocation;
        bool axe=useIndex%2==1,core=useIndex>=2;
        if(state==1)
        {
            Set("SmartTools",true);Set("SmartPickaxe",!axe);Set("SmartAxe",true);
            Set("ToolDrift",true);Set("DriftFacing",false);
            p.Items.OverwriteWith(Enumerable.Repeat<Item>(null,p.MaxItems).ToList());
            p.Items[0]=original=new FishingRod();
            p.Items[1]=axe?new Axe():new Pickaxe();
            p.CurrentToolIndex=0;
            p.faceDirection(1);
            swingTile=p.Tile+new Vector2(1,0);
            p.lastClick=swingTile*64+new Vector2(32);
            GroundItem(core?key:parcel,swingTile,core?null:Payload(("388",13,0),("390",29,0)));
            var selection=Call(Feature("SmartToolSelection"),"SelectForUse",p,p.lastClick);
            Require(selection!=null && p.CurrentToolIndex==1,"auto selects "+p.CurrentTool?.GetType().Name+" case "+useIndex);
            p.BeginUsingTool();
            Require(p.UsingTool && !p.CanMove,"native swing started");
            if(p.canReleaseTool)p.EndUsingTool();
            state=2;useTick=tick;return;
        }
        if(tick-useTick>200)throw new Exception("swing did not finish "+useIndex);
        if(tick-useTick<45 || !Context.IsPlayerFree || p.UsingTool || !p.CanMove || p.CurrentItem!=original)return;
        Require(!map.objects.ContainsKey(swingTile) && p.Items.CountId(core?key:parcel)==1,"swing retrieved "+(core?"core":"parcel")+" once and returned to rod");
        if(!core)
        {
            Call(Packs,"UnpackAll");
            Require(p.Items.CountId("(O)388")==13 && p.Items.CountId("(O)390")==29 && p.Items.CountId(parcel)==0,"13 wood and 29 stone delivered");
        }
        if(++useIndex==4){Done();return;}
        state=1;
    }

    void ParcelEdge()
    {
        var p=Game1.player;var map=p.currentLocation;var v=p.Tile+new Vector2(1,0);
        string one=Payload(("388",7,0)),two=Payload(("388",3,0),("390",23,0));
        if(suite=="parcelMine")
        {
            if(state==1)
            {
                Game1.warpFarmer("UndergroundMine55",12,9,2);state=2;wait=0;return;
            }
            if(state==2)
            {
                Require(map is StardewValley.Locations.MineShaft,"mine test map");
                FillBag();
                map.debris.Clear();
                PutLoot(map,p.TilePoint,"(O)388").item.Stack=153;
                BHKey();Call(Game1.activeClickableMenu,"confirm");Require(Session!=null,"actual mine cast");state=3;return;
            }
            if(state==3)
            {
                if(Session!=null)return;
                Require(map.objects.Values.Count(o=>o.QualifiedItemId==parcel)==1 && !p.modData.ContainsKey(QueueId),"mine overflow is a single ground parcel");
                Game1.warpFarmer("Farm",36,25,1);state=4;wait=0;return;
            }
            Require(map is Farm && p.modData.ContainsKey(QueueId),"warp recalls mine parcel");
            p.Items[1]=null;Call(Packs,"UnpackAll");
            Require(p.Items[1]?.QualifiedItemId=="(O)388" && p.Items[1].Stack==153 && !p.modData.ContainsKey(QueueId),"mine recall returned 153 wood only");
            Done();return;
        }
        if(state==2)
        {
            if(wait<95)return;
            Require(!p.modData.ContainsKey(QueueId) && p.Items[4]?.QualifiedItemId==parcel && p.Items[4].modData[Raw]==two,"idle auto-claim after slot opens");
            Done();return;
        }
        FillBag();
        foreach(var id in new[]{parcel,key})
        {
            var item=ItemRegistry.Create<Obj>(id);
            Require(!item.isPlaceable() && !item.canBePlacedHere(map,v) && !item.placementAction(map,(int)v.X*64,(int)v.Y*64,p),"reject accidental placement "+id);
        }
        Set("BlackHoleEnabled",false);
        var core=GroundItem(key,v);
        Strike(v,new Axe());Require(map.objects[v]==core,"full bag keeps old core");
        p.Items[1]=ItemRegistry.Create(regionKey,2);
        Strike(v,new Pickaxe());Require(!map.objects.ContainsKey(v) && p.Items[1].Stack==3,"old core stacks when full");
        p.CurrentToolIndex=1;Send(SButton.MouseRight);
        Require(Session==null && Game1.activeClickableMenu==null && p.Items[1].Stack==3,"disabled core not consumed");
        Call(Feature("RestrictionPolicy"),"SetForSession",true);
        Set("BlackHoleEnabled",true);Send(SButton.MouseRight);
        Require(Session==null && Game1.activeClickableMenu==null,"restricted core cannot start");
        var old=GroundItem(parcel,v,two);
        p.Items[1]=ItemRegistry.Create("(O)388",988);
        Strike(v,new Pickaxe());
        Require(map.objects[v]==old && p.Items[1].Stack==988,"no partial merge if stone will not fit");
        p.Items[2]=ItemRegistry.Create("(O)390",976);
        Strike(v,new Axe());
        Require(!map.objects.ContainsKey(v) && p.Items[1].Stack==991 && p.Items[2].Stack==999,"old unmarked parcel to exact full stacks under restriction");
        Call(Feature("RestrictionPolicy"),"SetForSession",false);
        var damaged=GroundItem(parcel,v,"broken");
        p.Items[3]=null;Strike(v,new Pickaxe());
        Require(p.Items[3]?.modData[Raw]=="broken" && !map.objects.ContainsKey(v),"damaged parcel retrieved intact");
        p.Items[3]=null;
        var held=ItemRegistry.Create(parcel);held.modData[Raw]=one;
        p.Items[3]=held;
        p.Items[1]=ItemRegistry.Create("(O)388",970);
        p.modData[QueueId]=JsonSerializer.Serialize(new[]{one,two});
        GroundItem(parcel,v,one);
        forcedKey=(KeybindList)Cfg("ParcelKey");
        Require(Send(SButton.P),"configured bulk key");
        forcedKey=null;
        Require(p.Items[1].Stack==994 && p.Items[3]?.QualifiedItemId=="(O)390" && p.Items[3].Stack==23 && !map.objects.ContainsKey(v) && !p.modData.ContainsKey(QueueId),"bag plus queue plus ground, one reclaimed slot");
        p.modData[QueueId]=JsonSerializer.Serialize(new[]{one,two});
        p.Items[1].Stack=990;p.Items[3].Stack=999;
        Call(Packs,"UnpackAll");Call(Packs,"UnpackAll");
        Require(p.Items[1].Stack==997 && p.modData[QueueId].Length>0 && JsonSerializer.Deserialize<string[]>(p.modData[QueueId]).SequenceEqual(new[]{two}),"skip large parcel, no duplicate on retry");
        p.modData[QueueId]="bad";
        Call(Packs,"UnpackAll");
        Require(p.modData[QueueId]=="bad" && p.Items[1].Stack==997,"malformed reserve retained");
        p.modData[QueueId]=JsonSerializer.Serialize(new[]{two});
        for(int y=-3;y<=3;y++)for(int x=-3;x<=3;x++)
            if(x!=0 || y!=0)GroundItem("(O)390",p.Tile+new Vector2(x,y));
        object packs=Activator.CreateInstance(Packs,true);
        var drop=PutLoot(map,p.TilePoint,"(O)388");drop.item.Stack=29;
        var record=Call(Packs,"Prepare",drop,drop.item);
        map.debris.Remove(drop);
        Call(packs,"Record",record);
        Call(packs,"Finish");
        var after=JsonSerializer.Deserialize<string[]>(p.modData[QueueId]);
        Require(after.Length==2 && after[0]==two && !map.objects.Values.Any(o=>o.QualifiedItemId==parcel),"blocked radius keeps old reserve and new parcel without overwriting rocks");
        p.Items[1].Stack=970;
        Call(Packs,"UnpackAll");
        Require(p.Items[1].Stack==999 && JsonSerializer.Deserialize<string[]>(p.modData[QueueId]).SequenceEqual(new[]{two}),"exact 29 fallback wood recovered, original reserve intact");
        var menu=AuditMenu("BlackHole");Capture(menu,"parcel-menu");Game1.exitActiveMenu();
        Set("BlackHoleAutoClaim",true);
        p.Items[4]=null;state=2;wait=0;
    }
}
