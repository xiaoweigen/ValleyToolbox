using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.TerrainFeatures;

public sealed partial class Probe
{
    private object timingCast;
    private Debris timingDrop;
    private int timingRound;
    private bool swingHadTarget, timingSawHold, timingSawPull;
    private float timingStart;
    private readonly Point timingRock=new(40,25);
    private const string timingItem="(O)72";
    private static IEnumerable<object> TimingRows(object menu)=>
        ((IEnumerable)Call(menu,"SettingLines")).Cast<object>();
    private static string TimingTitle(string key)=>(string)Call(Feature("PainPointMenu"),"Text",key);
    private static object TimingFirst(object row)=>AccessTools.Property(row.GetType(),"First").GetValue(row);
    private static string TimingRowTitle(object row)
    {
        var first=TimingFirst(row);
        return (string)AccessTools.Property(first.GetType(),"Title").GetValue(first);
    }
    private void TimingControl(IClickableMenu menu,string key,int slot,bool slider)
    {
        var title=TimingTitle(key);
        int i=Array.FindIndex(TimingRows(menu).ToArray(),row=>TimingRowTitle(row)==title);
        Require(i>=0,"option visible: "+key);
        Call(menu,"MoveSettings",i-(int)Field(menu,"_settingsFirst"));
        var rowRect=(Rectangle)Call(menu,"SettingsRow",i-(int)Field(menu,"_settingsFirst"));
        var hit=(Rectangle)Call(menu,"SettingControl",rowRect);
        int x=slider?hit.X+6+(int)((hit.Width-120)*slot/2f):hit.Right-17;
        menu.receiveLeftClick(x,hit.Center.Y,false);
        menu.releaseLeftClick(x,hit.Center.Y);
        Game1.exitActiveMenu();
    }
    private int TimingStored(string id,int quality)
    {
        if(!Game1.player.modData.TryGetValue(QueueId,out var json))return 0;
        using var queue=JsonDocument.Parse(json);
        int n=0;
        foreach(var field in queue.RootElement.EnumerateArray())
        {
            using var p=JsonDocument.Parse(field.GetString());
            foreach(var row in p.RootElement.EnumerateArray())
            {
                var kind=row.GetProperty("Kind");
                if(kind.GetProperty("Id").GetString()==id && kind.GetProperty("Quality").GetInt32()==quality)
                    n+=row.GetProperty("Count").GetInt32();
            }
        }
        return n;
    }
    private void TimingOptions()
    {
        foreach(var flag in new[]{"AutoQuickSave","BlackHoleGround","BlackHoleAutoClaim","BlackHoleConfirmEveryUse","BlackHoleAudio","BlackHoleMuteMusic","BlackHolePickForage","BlackHoleHarvestCrops"})Set(flag,false);
        foreach(var flag in new[]{"BlackHoleEnabled","BlackHoleDestroy","BlackHoleCollectDrops","BlackHoleShowEffects","BlackHolePack","BlackHoleTrees","BlackHoleStones"})Set(flag,true);
        Set("BlackHoleAll",false);Set("BlackHoleLiveFX",false);
        Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",600);Set("BlackHoleAbsorbMs",2200);
    }
    private void TimingUse()
    {
        var p=Game1.player;p.CurrentToolIndex=0;p.Items[0]=ItemRegistry.Create(regionKey);
        Send(SButton.MouseRight);
        if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
        timingCast=Session;Require(timingCast!=null,"real regional item starts cast");
    }
    private void PullTiming()
    {
        var f=Game1.currentLocation;var p=Game1.player;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            TimingOptions();
            if(timingRound==0)
            {
                Require((int)Cfg("BlackHolePullTiming")==0,"original timing is the default");
                Set("BlackHoleAnimation",3);
                var whaleMenu=AuditMenu("BlackHole");
                Require(TimingRows(whaleMenu).All(row=>TimingRowTitle(row)!=TimingTitle("bh.pull-timing")),"Whale remains unchanged");
                Game1.exitActiveMenu();
            }
            Set("BlackHoleAnimation",timingRound);
            TimingControl(AuditMenu("BlackHole"),"bh.pull-timing",timingRound,true);
            Require((int)Cfg("BlackHolePullTiming")==timingRound,"real slider snaps to selected timing");
            Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",600);Set("BlackHoleAbsorbMs",2200);
            p.modData.Remove(QueueId);FillBag();
            Clear(f,timingRock);
            Place(f,timingRock,"(O)343");
            timingDrop=PutLoot(f,new Point(38,25),timingItem);
            timingDrop.item.Stack=7;timingDrop.item.Quality=2;
            swingHadTarget=timingSawHold=timingSawPull=false;
            TimingUse();
            state=2;return;
        }
        if(Session!=null)
        {
            float lead=(float)Field(timingCast,"pullLead");
            float phase=(float)Field(timingCast,"pullPhase");
            bool pulling=(bool)Field(timingCast,"absorbing");
            swingHadTarget|=!f.objects.ContainsKey(timingRock.ToVector2()) && !pulling;
            if(!pulling && lead>80)
            {
                TimingAssertStillHeld(f,phase);
                timingSawHold=true;
            }
            if(pulling && !timingSawPull)
            {
                timingStart=(float)Field(timingCast,"age");
                float expected=timingRound==0?0:timingRound==1?.68f:1f;
                Require(Math.Abs(phase-expected)<.001f && (expected==0 || lead>=expected*(int)Cfg("BlackHoleAbsorbMs")),
                    "pull starts only at selected phase");
                timingSawPull=true;
            }
            return;
        }
        Require(swingHadTarget && timingSawPull && (timingRound==0 || timingSawHold),"break precedes pull; delayed cast visibly held ground loot");
        Require(TimingStored(timingItem,2)==7,"exact seven gold items delivered with full backpack");
        Record("pull",FormattableString.Invariant($"mode={timingRound} ageMs={timingStart:F0}"));
        if(++timingRound<3){state=1;return;}
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
    private void TimingAssertStillHeld(GameLocation map,float phase)
    {
        if(!map.debris.Contains(timingDrop) || TimingStored(timingItem,2)!=0)
            throw new InvalidOperationException("Drop moved before timing gate: "+phase);
    }
    private readonly List<double> nearFrameGaps=new();
    private long nearLastFrame;
    private void NearFrames(object sender,RenderedEventArgs args)
    {
        if(timingCast==null || Session==null || (bool)Field(timingCast,"absorbing"))return;
        var stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        if(nearLastFrame!=0 && (float)Field(timingCast,"age")>=450)
            nearFrameGaps.Add((stamp-nearLastFrame)*1000d/System.Diagnostics.Stopwatch.Frequency);
        nearLastFrame=stamp;
    }
    private void NearParticles()
    {
        var f=Game1.currentLocation;var p=Game1.player;
        bool off=Environment.GetEnvironmentVariable("VT_TEST_NEAR")=="off";
        int style=Environment.GetEnvironmentVariable("VT_TEST_STYLE")=="rift"?0:3;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            TimingOptions();Set("BlackHoleAnimation",style);
            // Leave the built-in animation quality on Native, so this isolates one toggle.
            Set("BlackHoleLowFX",false);Set("BlackHoleClumps",false);Set("BlackHoleGrass",false);Set("BlackHoleBrush",false);
            Require((bool)Cfg("BlackHoleKeepNativeNearFX"),"fresh config retains nearby cosmetic debris");
            if(off)TimingControl(AuditMenu("BlackHole"),"bh.performance.near",0,false);
            Require((bool)Cfg("BlackHoleKeepNativeNearFX")==!off,"real checkbox independently changes the native fragments");
            Set("BlackHoleFormationMs",450);Set("BlackHoleBreakMs",600);Set("BlackHoleAbsorbMs",2200);
            p.modData.Remove(QueueId);FillBag();
            for(int i=0;i<156;i++)
            {
                var at=new Point(22+i%13,19+i/13);
                if(at==p.TilePoint)continue;
                Clear(f,at);
                if(i%3==0)f.terrainFeatures[at.ToVector2()]=new Tree("1",5);
                else Place(f,at,"(O)343");
            }
            timingDrop=PutLoot(f,new Point(36,27),timingItem);
            timingDrop.item.Stack=7;timingDrop.item.Quality=2;
            TimingUse();
            Helper.Events.Display.Rendered+=NearFrames;
            state=2;return;
        }
        if(Session!=null)return;
        Helper.Events.Display.Rendered-=NearFrames;
        Require(TimingStored(timingItem,2)==7,"cosmetic setting preserves the exact marked loot");
        int trims=(int)Field(timingCast,"NativeNearTrimmed");
        Require(off?trims>0:trims==0,"only trimmed while nearby cosmetics switched off");
        var sorted=nearFrameGaps.OrderBy(v=>v).ToArray();
        Require(sorted.Length>0,"sampled landing/clear render intervals");
        Record("particles",FormattableString.Invariant($"style={style} keep={!off} broken={Field(timingCast,"broken")} nearKept={Field(timingCast,"NativeNearKept")} nearTrim={trims} peakFrameMs={sorted[^1]:F1} p95Ms={sorted[(int)((sorted.Length-1)*.95)]:F1}"));
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}