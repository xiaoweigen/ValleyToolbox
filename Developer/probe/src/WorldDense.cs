using System;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using StardewValley.Objects;
using Obj=StardewValley.Object;

public sealed partial class Probe
{
    object worldCast;
    Debris localDevice, remoteMoss, coloredTulip, protectedLoot;
    double worldStarted, lastSample, peakWorldRender;
    float prevMotion=-1, prevAge=-1;
    int motionFrames, changedFrames;
    ResourceClump localBrush, remoteBrush;
    Tree mossTree, eventTree, townProtectedTree;
    Vector2 townProtectedTile;
    Point W(int n)=>new(30+n,23);
    Point R(int n)=>new(30+n,40);
    void WorldDense(){
        var f=Game1.currentLocation;var p=Game1.player;
        var town=Game1.getLocationFromName("Town");
        bool packing=suite=="bhWorldPack";
        if(state==1){
            if(!Context.IsPlayerFree)return;
            Require((int)Cfg("BlackHoleAnimation")==3 && (int)Cfg("BlackHoleWhaleScale")==50,"fresh config defaults to Whale at 50 percent");
            Set("BlackHoleShowEffects",true);Set("BlackHoleAnimation",0);Set("BlackHoleWhaleScale",123);
            var before=Activator.CreateInstance(config.GetType());
            var keys=new[]{"BlackHoleAudioVolume","BlackHoleShake","BlackHoleScale","BlackHoleSpeed"};
            foreach(var k in keys)Set(k,80);
            var m=AuditMenu("BlackHole");
            MeasureIntensityClick(m,"bh.visual.defaults",0,false);
            Require(keys.All(k=>Equals(Cfg(k),before.GetType().GetProperty(k).GetValue(before))),"actual reset restores four shipped values");
            Require((int)Cfg("BlackHoleAnimation")==0 && (int)Cfg("BlackHoleWhaleScale")==123,"reset leaves animation choice and Whale size alone");
            Game1.exitActiveMenu();
            foreach(var k in new[]{"BlackHoleGround","BlackHoleAutoClaim","AutoQuickSave","BlackHoleConfirmEveryUse"})Set(k,false);
            foreach(var k in new[]{"BlackHoleEnabled","BlackHoleDestroy","BlackHoleCollectDrops","BlackHolePickForage","BlackHoleLiveFX","BlackHoleAll"})Set(k,true);
            Set("BlackHoleHarvestCrops",packing);Set("BlackHolePack",packing);Set("BlackHoleLowFX",packing);Set("BlackHoleParticles",0);Set("BlackHoleDistortion",0);
            Set("BlackHoleProtect",new[]{"(O)336"});
            p.MaxItems=36;p.Items.OverwriteWith(Enumerable.Repeat<Item>(null,p.MaxItems).ToList());p.modData.Remove(QueueId);
            for(int i=0;i<19;i++){Clear(f,W(i));Clear(town,R(i));}
            Place(f,W(0),"(BC)12");Place(f,W(1),"(BC)12");
            Place(f,W(15),"(BC)8");Place(town,R(15),"(BC)110");Place(town,R(16),"(O)GreenRainWeeds0");
            f.objects[W(1).ToVector2()].heldObject.Value=(Obj)ItemRegistry.Create("(O)388",9);
            f.objects[W(2).ToVector2()]=new Chest(true);((Chest)f.objects[W(2).ToVector2()]).Items.Add(ItemRegistry.Create("(O)386",8));
            var crop=new Crop("BroccoliSeeds",W(3).X,W(3).Y,f);crop.growCompletely();
            f.terrainFeatures[W(3).ToVector2()]=new HoeDirt(1,crop);
            var remoteCrop=new Crop("472",R(3).X,R(3).Y,town);remoteCrop.growCompletely();
            town.terrainFeatures[R(3).ToVector2()]=new HoeDirt(1,remoteCrop);
            localDevice=PutLoot(f,W(4),"(O)599"); localDevice.item.Stack=7;
            remoteMoss=PutLoot(town,R(4),"(O)Moss");remoteMoss.item.Stack=31;
            coloredTulip=new Debris(new ColoredObject("591",11,Color.Blue){Quality=2},W(5).ToVector2()*64+new Vector2(32));
            f.debris.Add(coloredTulip);
            protectedLoot=PutLoot(f,W(6),"(O)336");
            Place(town,R(7),"(O)16");
            localBrush=new ResourceClump(ResourceClump.greenRainBush1Index,2,2,W(9).ToVector2(),4,"TileSheets\\Objects_2");
            remoteBrush=new ResourceClump(ResourceClump.greenRainBush2Index,2,2,R(9).ToVector2(),4,"TileSheets\\Objects_2");
            foreach(var v in new[]{new Point(0,1),new Point(1,1)}){
                Clear(f,W(9)+v);Clear(town,R(9)+v);
            }
            f.resourceClumps.Add(localBrush);town.resourceClumps.Add(remoteBrush);
            mossTree=new Tree("1",5);mossTree.hasMoss.Value=true;
            eventTree=new Tree(Tree.greenRainTreeFern,5,true);
            f.terrainFeatures[W(12).ToVector2()]=mossTree;town.terrainFeatures[R(12).ToVector2()]=eventTree;
            var natural=town.terrainFeatures.Pairs.FirstOrDefault(x=>x.Value is Tree tr && !tr.isTemporaryGreenRainTree.Value && x.Key.X<100
                && town.getTileIndexAt((int)x.Key.X,(int)x.Key.Y,"Paths") is 9 or 10 or 11);
            Require(natural.Value is Tree,"old town has a vanilla-protected map tree");
            townProtectedTile=natural.Key;townProtectedTree=(Tree)natural.Value;
            p.Items[0]=ItemRegistry.Create(key);p.CurrentToolIndex=0;
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            worldCast=Session;Require(worldCast!=null,"actual world item right-click starts cast");
            worldStarted=perfClock.Elapsed.TotalMilliseconds;
            Helper.Events.Display.Rendered+=SampleWorld;
            state=2;return;
        }
        if(Session!=null)return;
        if(Game1.activeClickableMenu is DialogueBox prompt)Record("interruption",string.Join("|",((System.Collections.IEnumerable)Field(prompt,"dialogues")).Cast<object>()));
        if(state==2){
            Helper.Events.Display.Rendered-=SampleWorld;
            Record("world scene",FormattableString.Invariant($"wall={perfClock.Elapsed.TotalMilliseconds-worldStarted:F1} worst render gap={peakWorldRender:F1} broken={Field(worldCast,"broken")} loot={Field(worldCast,"removed")} moving={changedFrames}/{motionFrames}"));
            Require(motionFrames>10 && changedFrames>=motionFrames-3,"effect motion keeps advancing while absorption works");
            Require(!f.objects.ContainsKey(W(0).ToVector2()),"empty machine dismantles");
            Require(f.objects[W(1).ToVector2()].heldObject.Value.Stack==9 && ((Chest)f.objects[W(2).ToVector2()]).Items[0].Stack==8,"loaded machine and chest preserved");
            var localSoil=(HoeDirt)f.terrainFeatures[W(3).ToVector2()];
            Require(packing?!localSoil.readyForHarvest():localSoil.crop==null,"local broccoli harvested (may regrow) or destroyed as selected");
            Require((((HoeDirt)town.terrainFeatures[R(3).ToVector2()]).crop==null)==!packing,"remote crop destroyed in expanded mode, retained in mature local-only harvest mode");
            Require(!town.objects.ContainsKey(R(7).ToVector2()),"remote forage gathered");
            Require(!f.resourceClumps.Contains(localBrush) && !town.resourceClumps.Contains(remoteBrush),"local and remote green rain brush cleared");
            Require(town.terrainFeatures[townProtectedTile]==townProtectedTree,"permanent vanilla Town tree stays protected");
            Require(!f.terrainFeatures.ContainsKey(W(12).ToVector2()) && !town.terrainFeatures.ContainsKey(R(12).ToVector2()),"mossy oak and event fern trees cleared");
            Require(!town.debris.Contains(remoteMoss) && f.debris.Contains(protectedLoot),"remote Moss collected but protected item left alone");
            Require(!f.objects.ContainsKey(W(15).ToVector2()) && !town.objects.ContainsKey(R(15).ToVector2()),"local scarecrow and remote rarecrow dismantled");
            Require(!town.objects.ContainsKey(R(16).ToVector2()),"single green rain weed cleared");
            int Stored(string id,int? q=null){
                if(!p.modData.TryGetValue(QueueId,out string json))json="[]";
                using var queue=JsonDocument.Parse(json);
                int n=0;
                foreach(var row in queue.RootElement.EnumerateArray().Select(v=>v.GetString()).Concat(p.Items.Where(i=>i!=null && i.modData.ContainsKey("local.FishCatchCount/Contents")).Select(i=>i.modData["local.FishCatchCount/Contents"]))){
                    using var parcel=JsonDocument.Parse(row);
                    foreach(var en in parcel.RootElement.EnumerateArray()){
                        var kind=en.GetProperty("Kind");
                        if(kind.GetProperty("Id").GetString()==id && (q==null || kind.GetProperty("Quality").GetInt32()==q))
                            n+=en.GetProperty("Count").GetInt32();
                    }
                }
                return n;
            }
            Require(Stored("(O)Moss")>=33,"remote Moss stack preserved plus native brush yields");
            Require(Stored("(BC)110")>=1,"dismantled remote rarecrow reaches resource parcel");
            if(packing){
                Require(Stored("(BC)8")>=1,"dismantled local scarecrow reaches resource parcel");
                Require(Stored("(O)599")>=7 && Stored("(O)591",2)==11 && Stored("(O)Broccoli")>=1,"pack contains equipment stack, exact colored tulip stack and ripe broccoli");
                Require(!f.debris.Contains(localDevice)&&!f.debris.Contains(coloredTulip),"packed items removed exactly once");
            }else{
                int Count(string id)=>p.Items.Where(i=>i?.QualifiedItemId==id).Sum(i=>i.Stack)
                    +f.debris.Where(d=>d.item?.QualifiedItemId==id).Sum(d=>d.item.Stack);
                Require(Count("(BC)8")>=1,"dismantled local scarecrow returns to player without packing");
                Require(Count("(O)599")>=7 && Count("(O)591")==11,"loot pulled to feet without deletion even with effects on and packing off");
            }
            state=-1;Log("PASS");GameRunner.instance.Exit();
        }
    }
    void SampleWorld(object s,StardewModdingAPI.Events.RenderedEventArgs e){
        if(Session==null)return;
        double now=perfClock.Elapsed.TotalMilliseconds;
        if(lastSample>0)peakWorldRender=Math.Max(peakWorldRender,now-lastSample);
        lastSample=now;
        float motion=(float)Field(Session,"MotionSeconds"),a=(float)Field(Session,"age");
        if((bool)Field(Session,"absorbing") && a>prevAge){
            if(prevMotion>=0){motionFrames++;if(motion>prevMotion+.00001)changedFrames++;}
            prevMotion=motion;prevAge=a;
        }
    }
}
