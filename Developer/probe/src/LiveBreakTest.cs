using System;
using System.Collections;
using System.Linq;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;
using StardewModdingAPI;
using StardewModdingAPI.Events;
public sealed partial class Probe
{
    FileStream recording;
    Color[] sourceFrame;
    byte[] encodedFrame=new byte[1280*720*3];
    int slots,countFrames;
    float wall,doneAt,firstInhaleAt=-1,restObservedAt=-1;
    bool emptyInhaleSeen, blankSeen;
    bool destroyed,drops,flightsSeen,swallowed,jumped;
    Debris native;
    Vector2[] stones;
    Vector2 treeTile;
    StardewValley.Objects.Chest kept;
    Vector2 keepTile;
    readonly System.Collections.Generic.List<string> perf=new();
    readonly System.Diagnostics.Stopwatch perfClock=System.Diagnostics.Stopwatch.StartNew();
    double lastRender;
    int brokenCount,removedCount;
    int priorDebris,mergeGroups,mergeUnits,trimmed,demoPhase,nearKept,nearTrimmed,farTrimmed;
    object lastCast;
    void CheckExactStacks(GameLocation map)
    {
        var list=(System.Collections.Generic.List<Debris>)Field(lastCast,"freshBreakDrops");
        var existing=map.debris.ToHashSet();
        var here=new Vector2(60*64+16,20*64+16);
        var far=here+new Vector2(256,0);
        var one=new Debris("(O)388",4,here,here,1f);
        var two=new Debris("(O)388",6,here+new Vector2(6,6),here,1f);
        var quality=new Debris("(O)388",2,here,here,1f);quality.itemQuality=1;
        var distant=new Debris("(O)388",3,far,far,1f);
        var untouched=new Debris("(O)388",9,here,here,1f);
        var rare=new Debris("(O)74",1,here,here,1f);
        foreach(var d in new[]{one,two,quality,distant,untouched,rare})map.debris.Add(d);
        list.AddRange(new[]{one,two,quality,distant,rare});
        HarmonyLib.AccessTools.Field(lastCast.GetType(),"denseOrigin").SetValue(lastCast,true);
        Call(lastCast,"FlushBreakDrops",map);
        var ten=map.debris.Single(d=>d.item is StardewValley.Object o && o.QualifiedItemId=="(O)388" && o.Quality==0 && o.Stack==10);
        Require(map.debris.Any(d=>d.item is StardewValley.Object o && o.QualifiedItemId=="(O)388" && o.Quality==1 && o.Stack==2)
            && map.debris.Any(d=>d.item is StardewValley.Object o && o.QualifiedItemId=="(O)388" && o.Quality==0 && o.Stack==3)
            && map.debris.Contains(rare) && map.debris.Contains(untouched) && untouched.Chunks.Count==9,
            "compaction separates qualities and distant drops, ignores protected and already-existing debris");
        int Wood()=>Game1.player.Items.Where(i=>i?.QualifiedItemId=="(O)388" && (i is not StardewValley.Object obj || obj.Quality==0)).Sum(i=>i.Stack);
        // The copied playthrough may have a full backpack. Reserve empty slots only in this fixture.
        for(int i=0;i<Math.Min(10,Game1.player.Items.Count);i++)Game1.player.Items[i]=null;
        int before=Wood();
        bool collected=ten.collect(Game1.player,ten.Chunks[0]);
        Log($"Native pickup before={before} after={Wood()} accepted={collected}");
        Require(collected && Wood()==before+10,"one native ground icon delivers all ten wood on ordinary collection");
        foreach(var d in map.debris.Where(d=>!existing.Contains(d)).ToArray())map.debris.Remove(d);
    }
    void LiveCinema(object s,RenderedEventArgs e)
    {
        double ms=perfClock.Elapsed.TotalMilliseconds;
        var current=Session;
        if(current!=null && lastRender!=0){
            var map=Game1.currentLocation;
            int rawFx=0,realLoot=0,chunkCount=0;
            foreach(var d in map.debris){
                var type=d.debrisType.Value;
                if(type is Debris.DebrisType.CHUNKS or Debris.DebrisType.SPRITECHUNKS)rawFx+=d.Chunks.Count;
                else if(type is Debris.DebrisType.OBJECT or Debris.DebrisType.RESOURCE)realLoot+=d.Chunks.Count;
                chunkCount+=d.Chunks.Count;
            }
            perf.Add(FormattableString.Invariant($"{(float)Field(current,"age"):F3},{ms-lastRender:F3},{(double)Field(current,"PerfUpdate"):F3},{(double)Field(current,"PerfDraw"):F3},{(bool)Field(current,"absorbing")},{(int)Field(current,"broken")},{(int)Field(current,"removed")},{map.debris.Count},{chunkCount},{rawFx},{realLoot},{map.temporarySprites.Count}"));
        }
        lastRender=ms;
        countFrames++;
    }
    void OldLiveCinema(object s,RenderedEventArgs e)
    {
        if(recording==null)return;
        int target=(int)(wall*.03f);
        if(slots>target || slots>=420)return;
        var gd=Game1.graphics.GraphicsDevice;
        var rt=gd.GetRenderTargets().FirstOrDefault().RenderTarget as RenderTarget2D;
        int w=rt?.Width??gd.PresentationParameters.BackBufferWidth;
        int h=rt?.Height??gd.PresentationParameters.BackBufferHeight;
        if(sourceFrame==null || sourceFrame.Length!=w*h)sourceFrame=new Color[w*h];
        if(rt!=null)rt.GetData(sourceFrame);else gd.GetBackBufferData(sourceFrame);
        int n=0;
        for(int y=0;y<720;y++){
            int row=(rt!=null?y*h/720:h-1-y*h/720)*w;
            for(int x=0;x<1280;x++){
                var q=sourceFrame[row+x*w/1280];encodedFrame[n++]=q.R;encodedFrame[n++]=q.G;encodedFrame[n++]=q.B;
            }
        }
        countFrames++;
        while(slots<=target && slots<420){recording.Write(encodedFrame);slots++;}
    }
    void LiveBreakTest()
    {
        var map=Game1.currentLocation;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Set("BlackHoleEnabled",true);Set("BlackHoleScope",0);Set("BlackHoleAll",false);
            Set("BlackHoleRequireCore",false);Set("BlackHoleCheats",false);Set("BlackHolePack",true);
            Set("BlackHoleTrees",true);Set("BlackHoleStones",true);Set("BlackHoleBrush",true);
            Set("BlackHoleAudio",true);Set("AutoQuickSave",false);
            Set("BlackHoleAnimation",3);Set("BlackHoleLocalFX",false);
            Game1.player.Items[0]=null;Game1.player.CurrentToolIndex=0;
            bool enabled=Environment.GetEnvironmentVariable("FCC_NEAR_MODE")!="off";
            Set("BlackHoleLowFX",false);
            Require(!(bool)Cfg("BlackHoleLowFX"),"native intensity is the default");
            var cfgMenu=AuditMenu("BlackHole");
            MeasureIntensityClick(cfgMenu,"bh.intensity",enabled?0:1,true);
            Require((bool)Cfg("BlackHoleLowFX")==!enabled,"native/reduced choice updates next cast intensity");
            Game1.exitActiveMenu();
            if(Environment.GetEnvironmentVariable("FCC_RIFT_STRESS")!="1"){
                foreach(var t in map.objects.Keys.ToArray())map.objects.Remove(t);
                foreach(var t in map.terrainFeatures.Keys.ToArray())map.terrainFeatures.Remove(t);
                map.resourceClumps.Clear();
            }
            var where=new[]{new Point(29,22),new Point(34,21),new Point(40,22),new Point(42,26),new Point(33,30),new Point(28,27),new Point(37,23),new Point(44,23)};
            if(Environment.GetEnvironmentVariable("FCC_RIFT_STRESS")=="1"){
                where=(from y in Enumerable.Range(17,19)
                       from x in Enumerable.Range(24,25)
                       where (x+y)%2==0 && (x!=36 || y!=25) && (x!=39 || y!=25) && (x!=32 || y!=25)
                       select new Point(x,y)).ToArray();
            }
            stones=where.Select(x=>x.ToVector2()).ToArray();
            for(int i=0;i<where.Length;i++){Clear(map,where[i]);Place(map,where[i],new[]{"(O)343","(O)751","(O)294","(O)674"}[i%4]);}
            treeTile=new Vector2(32,25);Clear(map,new Point(32,25));map.terrainFeatures[treeTile]=new Tree("1",5);
            keepTile=new Vector2(39,25);Clear(map,new Point(39,25));kept=new StardewValley.Objects.Chest(true);
            kept.Items.Add(ItemRegistry.Create("(O)390",7));map.objects[keepTile]=kept;
            Require(stones.All(x=>map.objects.ContainsKey(x)) && map.terrainFeatures.ContainsKey(treeTile),"disposable farm has actual breakable objects before use");
            Game1.graphics.PreferredBackBufferWidth=1280;
            Game1.graphics.PreferredBackBufferHeight=720;
            Game1.graphics.IsFullScreen=false;
            Game1.graphics.ApplyChanges();
            priorDebris=map.debris.Count;
            Helper.Events.Display.Rendered+=LiveCinema;
            state=2;return;
        }
        wall+=Math.Clamp((float)Game1.currentGameTime.ElapsedGameTime.TotalMilliseconds,1,55);
        if(state==2)
        {
            if(wall<830 || countFrames<8)return;
            Game1.player.Items[0]=ItemRegistry.Create(regionKey);
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null && !(bool)Field(Session,"demo"),"real in-game destruction was used, not animation demo");
            state=3;return;
        }
        if(state==3 && Session!=null){
            lastCast=Session;
            brokenCount=(int)Field(Session,"broken");removedCount=(int)Field(Session,"removed");
            mergeGroups=(int)Field(Session,"MergeGroups");mergeUnits=(int)Field(Session,"MergeUnits");trimmed=(int)Field(Session,"TrimmedChunks");
            nearKept=(int)Field(Session,"NativeNearKept");nearTrimmed=(int)Field(Session,"NativeNearTrimmed");farTrimmed=(int)Field(Session,"NativeFarTrimmed");
            bool phase=(bool)Field(Session,"absorbing");
            var studyVfx=Field(Field(Session,"renderer"),"study");
            float now=(float)Field(Session,"age");
            float rest=(float)Field(studyVfx,"RestAge");
            if(phase && firstInhaleAt<0)firstInhaleAt=now;
            if(rest>=0 && restObservedAt<0){
                restObservedAt=rest;
                Require(((ICollection)Field(Session,"flights")).Count==0,"blank pause begins after final real drop flight");
                Require(firstInhaleAt>=0 && rest-firstInhaleAt<9000,"absorption no longer waits out the old 5.22 s timer");
                Log($"Observed collection phase: {rest-firstInhaleAt:F0} ms");
            }
            if(rest>=0 && now-rest>120 && now-rest<445 && (bool)Field(studyVfx,"MouthOpen"))emptyInhaleSeen=true;
            if(rest>=0 && now-rest>625 && now-rest<1410 && !(bool)Field(studyVfx,"MouthOpen"))blankSeen=true;
            if((bool)Field(studyVfx,"Jumped") && !jumped){
                Require(emptyInhaleSeen && blankSeen,"observed empty inhale after last real item followed by still neutral pose");
                Require(restObservedAt>=0 && now-restObservedAt>=1500 && now-restObservedAt<1750,"half-second empty inhale and one-second blank beat before takeoff");
                Require(!((bool)Field(studyVfx,"MouthOpen")), "jump only after the mouth closes");
                jumped=true;
            }
            if(!phase && !destroyed && stones.All(x=>!map.objects.ContainsKey(x)) && !map.terrainFeatures.ContainsKey(treeTile)){
                native=map.debris.FirstOrDefault(x=>x.item?.ItemId=="388" || x.itemId.Value=="(O)388");
                Require(native!=null && (int)Field(Session,"removed")==0,"real wood already dropped; no loot absorbed during destruction");
                var render=Field(Session,"renderer");var vfx=Field(render,"study");
                Require((int)Field(vfx,"Events")>=stones.Length+1,"break feedback received actual successful destruction events");
                Require(!(bool)Field(vfx,"MouthOpen"),"mouth remains closed while ground drops are still waiting");
                destroyed=true;
            }
            if(phase && native!=null && !map.debris.Contains(native))drops=true;
            if(phase && ((ICollection)Field(Session,"flights")).Count>0)
            {
                flightsSeen=true;
                var study=Field(Field(Session,"renderer"),"study");
                if((bool)Field(study,"MouthOpen"))swallowed=true;
            }
            return;
        }
        if(state==3){
            Require(jumped,"jump played after absorption");
            Require(destroyed && drops && flightsSeen && swallowed,"mouth pose shown while actual newly produced ground drops were flying");
            Require(map.objects[keepTile]==kept && kept.Items[0].Stack==7,"protected chest and contents remain");
            bool dense=Environment.GetEnvironmentVariable("FCC_RIFT_STRESS")=="1";
            bool keepNear=Environment.GetEnvironmentVariable("FCC_NEAR_MODE")!="off";
            if(dense)Require(mergeGroups>100 && mergeUnits>mergeGroups && farTrimmed>0,"dense cast consolidated native loot and trimmed only offscreen chips when near mode is enabled");
            else Require(mergeGroups==0,"sparse cast keeps the original loot groups");
            if(keepNear)
                Require(nearTrimmed==0 && (!dense || nearKept>0),"enabled retains the original near wood, grass and stone cosmetic chunks without a cap");
            else Require(nearTrimmed>0 && nearKept==0,"disabled removes newly created nearby cosmetic chunks only");
            Log($"Near particles kept {nearKept}, near trimmed {nearTrimmed}, far trimmed {farTrimmed}");
            doneAt=wall;state=4;
        }
        if(state==5 && Session!=null){
            var v=Field(Field(Session,"renderer"),"study");
            if((bool)Field(v,"Jumped"))demoPhase=2;
            else if((bool)Field(v,"MouthOpen") && demoPhase<1)demoPhase=1;
        }
        if(state==5 && Session==null){
            Require(demoPhase==2 && initialObjects==map.objects.Count() && map.debris.Count<=initialDrops,"whale demo reaches jump without breaking objects or adding map loot");
            state=-1;Log("PASS");GameRunner.instance.Exit();
            return;
        }
        if(state==4 && wall>doneAt+470){
            Helper.Events.Display.Rendered-=LiveCinema;
            File.WriteAllLines(Path.Combine(root,"perf.csv"),new[]{"age,wall,update,draw,absorbing,broken,removed,debris,chunks,native_cosmetic_chunks,loot_chunks,temp_sprites"}.Concat(perf));
            Require(perf.Count>=60 && brokenCount>=stones.Length && removedCount>0,"real game ticks profiled with native destruction and collection");
            Log($"Fixtures {stones.Length} initialDebris {priorDebris} destroyed {brokenCount} removed {removedCount}");
            Log($"Consolidated {mergeGroups} groups, {mergeUnits} material units; skipped {trimmed} decorative chips");
            Log($"VIDEO {slots} slots {countFrames} observed frames");
            if(Environment.GetEnvironmentVariable("FCC_RIFT_STRESS")=="1"){
                int traced=(int)Field(lastCast,"WaveCount");
                int violations=(int)Field(lastCast,"WaveOrderViolations");
                int peak=(int)Field(lastCast,"WavePeakPerRender");
                Require(violations==0 && traced>=stones.Length,"real target order proceeds outward from the impact without backtracking");
                Log($"Wave targets {traced}, ordering violations {violations}, peak attempts between renders {peak}");
            }
            foreach(var k in new[]{"PeakScanMs","PeakDropMs","PeakPackingMs"}){
                var field=HarmonyLib.AccessTools.Field(lastCast.GetType(),k);
                if(field!=null)Record(k,FormattableString.Invariant($"{(double)field.GetValue(lastCast):F3} ms"));
            }
            CheckExactStacks(map);
            initialObjects=map.objects.Count();initialDrops=map.debris.Count;
            var menu=AuditMenu("BlackHole");
            var rows=((IEnumerable)Call(menu,"Settings")).Cast<object>().ToArray();
            var animation=rows.Single(x=>(HarmonyLib.AccessTools.Property(x.GetType(),"Choices").GetValue(x) as string[])?.Any(a=>a is "Whale Girl" or "鲸鱼娘")==true);
            ((System.Action<int>)HarmonyLib.AccessTools.Property(animation.GetType(),"Set").GetValue(animation))(3);
            Call(black,"Demo",menu);
            Require(Session!=null && (bool)Field(Session,"demo") && (bool)HarmonyLib.AccessTools.Property(Field(Session,"renderer").GetType(),"IsWhale").GetValue(Field(Session,"renderer")),"whale appears as fourth menu option and starts safe demo");
            state=5;
        }
    }
}
