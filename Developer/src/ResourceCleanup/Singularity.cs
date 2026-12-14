using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace FishCatchCount;

internal sealed class Singularity
{
    private static Singularity run;
    private static ModConfig C=>ModEntry.Config;
    internal static bool Active=>run!=null;
    internal static bool Available=>SessionAccess.Solo && C.BlackHoleEnabled && !RestrictionPolicy.Blocks(RestrictedFeature.BlackHole);
    private static bool Ready=>Available && !Game1.eventUp && !Game1.isFestival() && !Game1.fadeToBlack && Game1.locationRequest==null
        && !Game1.newDay && !SaveGame.IsProcessing && !Game1.game1.IsSaving && !Game1.player.UsingTool && !Game1.player.swimming.Value
        && !Game1.player.isRidingHorse() && !Preferences.Paused && Game1.timeOfDay<2550;
    internal static string T(string key,object tokens=null)=>ModEntry.Instance.Helper.Translation.Get("bh."+key,tokens);
    internal static void Notify(string key,object tokens=null)
    {
        string text=T(key,tokens);
        if(Context.IsWorldReady) Game1.addHUDMessage(new HUDMessage(text));
        ModEntry.Instance.Monitor.Log(text,LogLevel.Info);
    }
    internal static bool Reject(string key){Notify(key);return false;}

    internal static void Register(IModHelper h,Harmony harmony)
    {
        RiftMusic.Register(harmony,h);
        SingularityCore.Register(h,harmony);
        var heldDraw=AccessTools.Method(typeof(StardewValley.Object),"drawWhenHeld",new[]{typeof(SpriteBatch),typeof(Vector2),typeof(Farmer)});
        if(heldDraw!=null)harmony.Patch(heldDraw,postfix:new HarmonyMethod(typeof(Singularity),nameof(GlowHeldCore)));
        SingularityPacks.Register(h,harmony);
        h.ConsoleCommands.Add("blackhole","blackhole current | world | area Farm,Town | stop",(_,args)=>
        {
            if(args.Length==1 && args[0]=="stop"){Stop();return;}
            if(Game1.activeClickableMenu!=null || !Context.IsPlayerFree){Reject("busy");return;}
            if(args.Length==1 && args[0] is "current" or "world") Preview(null,false,args[0]=="world"?2:0,null);
            else if(args.Length==2 && args[0]=="area")
                Preview(null,false,1,args[1].Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries));
            else Reject("syntax");
        });
        h.Events.GameLoop.UpdateTicked+=(_,_)=>Update();
        h.Events.GameLoop.ReturnedToTitle+=(_,_)=>{EndRun(false,false);CleanupCoreGlow.Release();};
        h.Events.GameLoop.DayEnding+=(_,_)=>Stop(false);
        h.Events.GameLoop.Saving+=(_,_)=>Stop(false);
        h.Events.Player.Warped+=(_,e)=>{if(e.IsLocalPlayer)Stop();};
        h.Events.Display.RenderedWorld+=(_,e)=>
        {
            if(run?.renderer==null || !SessionAccess.Solo) return;
            try {
                long sw=Stopwatch.GetTimestamp();
                run.Draw(e.SpriteBatch);
                run.PerfDraw=(Stopwatch.GetTimestamp()-sw)*1000d/Stopwatch.Frequency;
            }
            catch(Exception ex){Fault(ex);}
        };
        harmony.Patch(AccessTools.Method(typeof(Debris),"updateChunks"),prefix:new HarmonyMethod(typeof(Singularity),nameof(KeepGround)));
        harmony.Patch(AccessTools.Method(typeof(Debris),"collect"),prefix:new HarmonyMethod(typeof(Singularity),nameof(KeepPickup)));
    }
    private string glowingCore;
    internal int HeldGlowDraws;
    private static void GlowHeldCore(StardewValley.Object __instance,SpriteBatch __0,Vector2 __1,Farmer __2)
    {
        var cast=run;
        if(cast?.glowingCore!=__instance.QualifiedItemId || !ReferenceEquals(__2,Game1.player) || !SessionAccess.Solo ||
            CleanupCoreGlow.Strength(cast.age,C.BlackHoleLowFX)<=0)return;
        if(CleanupCoreGlow.Draw(__0,__1,__2,cast.glowingCore,cast.age,C.BlackHoleLowFX))cast.HeldGlowDraws++;
    }

    // Allow the initial bounce, then hold only eligible loot until its absorption turn.
    private static bool KeepGround(Debris __instance,GameLocation location)
    {
        if(run==null || run.demo || !run.work.Collect || !run.world.Includes(location) || !SessionAccess.Solo) return true;
        if(run.pulled.Contains(__instance))return true;
        try
        {
            if(__instance.debrisType.Value is not (Debris.DebrisType.OBJECT or Debris.DebrisType.RESOURCE)) return true;
            if(run.held.Contains(__instance)) return __instance.timeSinceDoneBouncing<440 && !run.absorbing;
            if(run.delayed.Contains(__instance)) return false;
            if(!run.InBounds(location,__instance)) return true;
            // Essential pickups can fly to the player from across the entire map
            // and interrupt the effect with a forced item event. Delay, never erase.
            if(run.resources.Loose(__instance)==null)
            {
                run.delayed.Add(__instance);
                return false;
            }
            run.held.Add(__instance);
            return __instance.timeSinceDoneBouncing<440 && !run.absorbing;
        }
        catch(Exception ex){Fault(ex);return true;}
    }
    private static bool KeepPickup(Debris __instance)=>run==null || run.demo || !SessionAccess.Solo || (!run.held.Contains(__instance) && !run.delayed.Contains(__instance));
    private readonly HashSet<Debris> held=new();
    private readonly HashSet<Debris> pulled=new();
    private readonly HashSet<Debris> delayed=new();

    private const string Acknowledged="local.FishCatchCount/SingularityConfirmed";
    private static string ConfirmationKey(int mode)=>Acknowledged+(mode==2?"/World":"/Area");
    internal static bool Confirmed=>Seen(0) || Seen(2) || Game1.player.modData.ContainsKey(Acknowledged);
    private static bool Seen(int mode)=>Game1.player.modData.ContainsKey(ConfirmationKey(mode));
    internal static bool NeedsReminder(bool explicitPreview,bool repeat,bool seen)=>explicitPreview || repeat || !seen;
    internal static void ResetReminder()
    {
        Game1.player.modData.Remove(Acknowledged);
        Game1.player.modData.Remove(ConfirmationKey(0));
        Game1.player.modData.Remove(ConfirmationKey(2));
    }

    internal static bool Input(ButtonPressedEventArgs e)
    {
        if(!Context.IsWorldReady || Game1.activeClickableMenu!=null)return false;
        bool action=e.Button.IsActionButton() || e.Button==SButton.MouseRight;
        if(action && SingularityPacks.IsPack(Game1.player.CurrentItem))
        {
            SingularityPacks.Open();
            return true;
        }
        if(Context.IsPlayerFree && C.ParcelKey.JustPressed()){SingularityPacks.UnpackAll();return true;}
        bool core=action && SingularityCore.IsCore(Game1.player.CurrentItem?.QualifiedItemId);
        if(RestrictionPolicy.Blocks(RestrictedFeature.BlackHole))return core;
        bool key=C.BlackHoleEnabled && C.BlackHoleKey.JustPressed();
        if(!key && !core)return false;
        if(Active){if(key)Stop();return true;}
        if(!Context.IsPlayerFree)return core;
        Preview(null,core);
        return true;
    }

    internal static void Preview(IClickableMenu parent,bool byItem,int? scope=null,string[] areas=null)
    {
        if(!Available){Reject("off");return;}
        var work=WorkOptions.Current;
        if(!SingularityWorld.CanUseAnyAction(C)){Reject("nothing-enabled");return;}
        if(Active || !Ready || Game1.activeClickableMenu!=parent){Reject("busy");return;}
        var selectedItem=Game1.player.CurrentItem;
        string coreId=selectedItem?.QualifiedItemId;
        if(byItem && !SingularityCore.IsCore(coreId)){Reject("need");return;}
        int mode=byItem ? (SingularityCore.IsWorld(coreId)?2:0) : scope??C.BlackHoleScope;
        bool needsStorage=work.Collect && (work.Effects && work.Pack || mode!=0) || work.Crops || work.Forage;
        if(needsStorage && !SingularityPacks.CanStore(Game1.player)){Reject("damaged");return;}
        var names=mode==0?new[]{"Current"}:areas??C.BlackHoleAreas;
        if(mode==1 && (names.Length==0 || names.Any(id=>!SingularityWorld.Areas.Contains(id,StringComparer.OrdinalIgnoreCase)
            && C.BlackHoleCustomMaps?.Contains(id,StringComparer.OrdinalIgnoreCase)!=true))){Reject("syntax");return;}
        var plan=new SingularityWorld(C,mode==2,names);
        if(plan.Maps.Count==0){Reject("empty");return;}
        bool cost=byItem && SingularityCore.IsTrial(coreId);
        string credential=SingularityCore.PermanentKey(mode==2);
        bool checkCore=!byItem && C.BlackHoleRequireCore;
        if(checkCore && Game1.player.Items.CountId(credential)<1){Reject(mode==2?"need.world":"need.region");return;}
        string list=mode==2?T("world"):string.Join("、",plan.Maps.Take(4).Select(ForageReport.DisplayName))+(plan.Maps.Count>4?"…":"");
        var origin=Game1.currentLocation;
        var player=Game1.player;
        bool all=C.BlackHoleAll,packing=C.BlackHolePack;
        bool explicitPreview=parent!=null || scope.HasValue;
        void Start()
        {
            // Skipping the prompt never skips validation, spending or progress checks.
            if(!Ready || Active || (needsStorage && !SingularityPacks.CanStore(player)) || plan.Cheats!=Cheats || work!=WorkOptions.Current || C.BlackHoleAll!=all
                || C.BlackHolePack!=packing || Game1.currentLocation!=origin || Game1.player!=player || !plan.Maps.All(plan.Eligible)
                || checkCore && C.BlackHoleRequireCore && player.Items.CountId(credential)<1
                || !byItem && C.BlackHoleRequireCore!=checkCore
                || byItem && (!ReferenceEquals(selectedItem,player.CurrentItem) || selectedItem.QualifiedItemId!=coreId || selectedItem.Stack<1))
                {Reject("busy");return;}
            parent?.exitThisMenu(false);
            try
            {
                var next=new Singularity(plan);
                if(byItem && work.Effects)next.glowingCore=coreId;
                FarmChains.Cancel();
                if(cost)player.reduceActiveItemByOne();
                run=next;
                player.modData[Acknowledged]="1";
                player.modData[ConfirmationKey(mode)]="1";

            }
            catch(Exception ex){Fault(ex);}
        }
        bool seen=Seen(mode);
        if(!NeedsReminder(explicitPreview,C.BlackHoleConfirmEveryUse,seen)){Start();return;}
        var actions=new List<string>();
        if(work.Destroy)actions.Add(T(all?(work.Crops?"operation.all-protect-crops":"allwarn"):"normal"));
        if(work.Forage)actions.Add(T(mode==2?"operation.forage-world":"operation.forage"));
        if(work.Crops)actions.Add(T("operation.crops"));
        if(actions.Count==0)actions.Add(T("operation.collect-only"));
        string message=T(plan.Cheats?"cheat-note":"regular-note")+" "+T("confirm",new{action=string.Join(" ",actions),
            result=T(!work.Collect?"operation.leave":work.Effects && packing?"keep":"operation.nearby"),scope=list,count=plan.Maps.Count,skip=plan.Skipped,
            cost=T(cost?"consume.trial":checkCore?"requires.held":"nocost")});
        if(!seen && !C.BlackHoleConfirmEveryUse)message+=" "+T("first");
        message=Game1.parseText(message,Game1.smallFont,Math.Clamp(Game1.uiViewport.Width-190,350,880));
        ConfirmationDialog dialog=null;
        Game1.activeClickableMenu=dialog=new ConfirmationDialog(message,_=>
        {
            if(Game1.activeClickableMenu!=dialog)return;
            Game1.exitActiveMenu();
            Start();
        },_=>{if(Game1.activeClickableMenu==dialog){Game1.exitActiveMenu();Game1.activeClickableMenu=parent;}});
    }

    internal static void Demo(IClickableMenu parent)
    {
        if(!C.BlackHoleShowEffects || Active || !Ready || Game1.activeClickableMenu!=parent){Reject("off");return;}
        parent.exitThisMenu(false);
        run=new Singularity(null);
    }

    private readonly record struct WorkOptions(bool Destroy,bool Collect,bool Forage,bool Crops,bool Pack,bool Effects)
    {
        internal static WorkOptions Current=>new(C.BlackHoleDestroy,C.BlackHoleCollectDrops,C.BlackHolePickForage,C.BlackHoleHarvestCrops,C.BlackHolePack,C.BlackHoleShowEffects);
    }
    private readonly WorkOptions work=WorkOptions.Current;
    private readonly SingularityPacks packs=new();
    private readonly List<Debris> cropDrops=new();
    private readonly HashSet<Debris> harvestProtected=new();
    private readonly List<(Vector2 Position,Item Item)> harvestVisuals=new();
    private int harvested;
    private readonly bool demo;
    private readonly bool packDrops=C.BlackHolePack;
    private static bool Cheats => C.BlackHoleCheats && !RestrictionPolicy.Blocks(RestrictedFeature.BlackHoleCheats);
    private readonly bool expandTargets=C.BlackHoleAll;
    private readonly GameLocation origin=Game1.currentLocation;
    private readonly SingularityWorld world;
    private readonly SingularityResources resources;
    private readonly SingularityRenderer renderer=C.BlackHoleShowEffects?new(C):null;
    private int mapIndex,broken,removed;
    private bool absorbing;
    private float age,elapsed,quiet,pullLead;
    private readonly float requestedPullPhase=C.BlackHoleAnimation is >=0 and <=2
        ? C.BlackHolePullTiming switch { 1=>.68f,2=>1f,_=>0f } : 0f;
    private float pullPhase;
    private float PullLeadPhase => Math.Min(pullPhase,pullLead/Math.Max(1,C.BlackHoleAbsorbMs));
    private readonly Queue<(Vector2 Tile,object Entity)> targets=new();
    private readonly Queue<Debris> loot=new();
    private GameLocation current, dropMap;
    private int dropCursor;
    private IEnumerator<(Vector2 Tile,object Entity)> scan;
    private readonly List<(Vector2 Tile,object Entity)> stagedTargets=new();
    private readonly PriorityQueue<(Vector2 Tile,object Entity),(float Radius,int Sequence)> spatial=new();
    private Debris[] stagedLoot;
    private int lootCursor, scanRetry;
    private bool scanReady;
    internal double PeakScanMs, PeakDropMs, PeakPackingMs;
    private readonly List<SingularityRenderer.Flight> flights=new();
    private readonly HashSet<Debris> seen=new();
    private readonly Stopwatch budget=new();
    // Dense local casts spread native work over ticks. Sparse casts keep their original cadence.
    private bool demoImpact;
    private readonly bool keepNativeNear=C.BlackHoleShowEffects && (C.BlackHoleAnimation is >=0 and <=3
        ? C.BlackHoleKeepNativeNearFX : !C.BlackHoleLowFX);
    private bool Outward=>renderer?.IsWhale==true && denseOrigin;
    private bool Metered=>Outward;
    private Vector2 impact;
    private float waveFirst,waveLast,waveStart=-1;
    private float lastRadius=-1;
    internal int WaveOrderViolations,WavePeakPerRender,WaveCount;
    private int breaksThisRender;
    private long renderedAt;
    private float Radius(Vector2 tile)
    {
        var q=tile*64+new Vector2(32)-impact;
        q.Y/=.77f;
        return q.Length();
    }
    private bool WaveAccept(Vector2 tile)
    {
        if(!Metered || waveStart<0)return true;
        // Don't let catch-up updates repeat the normal per-tick batch before a frame is shown.
        bool hasDraw=renderedAt!=0 && (Stopwatch.GetTimestamp()-renderedAt)*1000d/Stopwatch.Frequency<120;
        if(hasDraw && breaksThisRender>=9)return false;
        float span=denseOrigin?1200f:470f;
        float readyAt=waveStart+span*Math.Clamp((Radius(tile)-waveFirst)/Math.Max(1,waveLast-waveFirst),0,1);
        return age>=readyAt;
    }
    internal double PerfUpdate,PerfDraw;
    internal float MotionSeconds;
    // Only newly produced local loot participates; unrelated or protected drops keep their original behavior.
    private bool denseOrigin;
    private readonly List<Debris> freshBreakDrops=new(256);
    private readonly Dictionary<(string id,int quality,int x,int y),Debris> compactDrops=new();
    internal int MergeGroups,MergeUnits,TrimmedChunks;
    internal int NativeNearKept,NativeNearTrimmed,NativeFarTrimmed;
    private bool NearNativeDebris(Debris d)
    {
        var v=Game1.viewport;
        const int buffer=128;
        foreach(var chip in d.Chunks){
            var p=chip.position.Value;
            if(p.X>=v.X-buffer && p.X<=v.X+v.Width+buffer && p.Y>=v.Y-buffer && p.Y<=v.Y+v.Height+buffer)
                return true;
        }
        return false;
    }
    private void StageDrop(Debris d)=>freshBreakDrops.Add(d);
    private void FlushBreakDrops(GameLocation map)=>FlushDropSlice(map,int.MaxValue,double.PositiveInfinity);
    private void FlushDropSlice(GameLocation map,int allowance,double deadline)
    {

        while(dropCursor<freshBreakDrops.Count && allowance-->0 && budget.Elapsed.TotalMilliseconds<deadline)
        {
            var d=freshBreakDrops[dropCursor++];
            if(!map.debris.Contains(d))continue;
            if(d.GetType()!=typeof(Debris) || d.Chunks.Count==0)continue;
            if(d.debrisType.Value is Debris.DebrisType.CHUNKS or Debris.DebrisType.SPRITECHUNKS)
            {
                if(NativeBreakFragments.IsCosmetic(d))
                {
                    int n=d.Chunks.Count;
                                        bool near=NearNativeDebris(d);
                    if(map==origin && near && keepNativeNear)NativeNearKept+=n;
                    else if(map.debris.Remove(d)){
                        TrimmedChunks+=n;
                        if(near)NativeNearTrimmed+=n;
                        else NativeFarTrimmed+=n;
                    }
                }
                continue;
            }
            if(map!=origin || !denseOrigin || d.item!=null || d.isFishable || d.DroppedByPlayerID.Value!=0 && d.DroppedByPlayerID.Value!=Game1.player.UniqueMultiplayerID)continue;
            if(d.itemId.Value is not ("(O)388" or "(O)390" or "(O)382" or "(O)92" or "(O)771" or "(O)709" or "(O)330" or "(O)378" or "(O)380" or "(O)384" or "(O)386"))continue;
            if(resources.Loose(d) is not {} sample || !InBounds(map,d)) continue;
            var p=d.Chunks[0].position.Value;
            var tile=Vector2.Floor(p/64f);
            // Keep separately-sinkable drops on the game's original path.
            if(map.isWaterTile((int)tile.X,(int)tile.Y))continue;
            int qty=d.Chunks.Count,quality=d.itemQuality;
            var key=(sample.QualifiedItemId,quality,(int)Math.Floor(p.X/192f),(int)Math.Floor(p.Y/192f));
            if(!compactDrops.TryGetValue(key,out var anchor) || anchor.item is not StardewValley.Object stack
                || stack.Stack+qty>stack.maximumStackSize() || anchor.Chunks.Count!=1 || !map.debris.Contains(anchor) || !InBounds(map,anchor)
                || Vector2.DistanceSquared(anchor.Chunks[0].position.Value,p)>192*192)
            {
                var item=ItemRegistry.Create<StardewValley.Object>(key.Item1,qty,quality);
                var replacement=new Debris(item,p,p);
                replacement.DroppedByPlayerID.Value=d.DroppedByPlayerID.Value;
                if(!map.debris.Remove(d))continue;
                map.debris.Add(replacement);
                if(pendingBreakLoot.Remove(d))TrackBreakLoot(map,replacement);
                compactDrops[key]=replacement;
                MergeGroups++;
                MergeUnits+=qty;
            }
            else if(map.debris.Remove(d)){
                if(pendingBreakLoot.Remove(d))TrackBreakLoot(map,anchor);
                stack.Stack+=qty;
                MergeGroups++;
                MergeUnits+=qty;
            }
        }
        if(dropCursor==freshBreakDrops.Count){freshBreakDrops.Clear();dropCursor=0;dropMap=null;}
    }
    // Track only material spawned by this cast; an abort must not collect unrelated drops.
    private readonly Dictionary<Debris,GameLocation> pendingBreakLoot=new();
    private void TrackBreakLoot(GameLocation map,Debris d)
    {
        if(d!=null && d.Chunks.Count!=0 && d.debrisType.Value is (Debris.DebrisType.OBJECT or Debris.DebrisType.RESOURCE))
            pendingBreakLoot.TryAdd(d,map);
    }

    private void SettleInterruptedDrops()
    {
        if(!work.Collect || !Context.IsWorldReady || !SessionAccess.Solo
            || pendingBreakLoot.Count==0 || !packs.CanStoreOwner())return;
        // Emergency settlement uses the durable reserve, even when normal mode
        // pulls loot to the player's feet. Never resume destruction or scan maps.
        foreach(var (d,map) in pendingBreakLoot)
        {
            if(harvestProtected.Contains(d) || !map.debris.Contains(d)
                || resources.Loose(d) is not {} item || !InBounds(map,d))continue;
            var entry=SingularityPacks.Prepare(d,item);
            if(!map.debris.Remove(d))continue;
            packs.Record(entry);
            if(!pulled.Contains(d))removed++;
        }
        pendingBreakLoot.Clear();
    }

    private Singularity(SingularityWorld plan){demo=plan==null;world=plan;if(!demo)resources=new(plan);}
    internal static void Stop(bool show=true)=>EndRun(show,true);
    private static void EndRun(bool show,bool settlePending)
    {
        var last=run;
        run=null;
        if(last==null) return;
        try { last.renderer?.Dispose(); }
        catch(Exception ex){ ModEntry.Instance.Monitor.Log($"[Rift] Cleanup: {ex}",LogLevel.Warn); }
        if(last.demo)return;
        last.scan?.Dispose();
        if(settlePending)
        {
            try { last.SettleInterruptedDrops(); }
            catch(Exception ex){ ModEntry.Instance.Monitor.Log($"[Rift] Pending drop settlement: {ex.GetType().Name}",LogLevel.Warn); }
        }
        last.packs.Finish();
        FieldGuide.Invalidate();
        NativeWorldMap.Invalidate();
        if(show) Notify("stop",new{n=last.broken,d=last.removed});
        if(last.harvested>0)Notify("operation.harvested",new{n=last.harvested});
    }
    private static void Fault(Exception ex)
    {
        Stop(false);
        ModEntry.Instance.Monitor.Log($"[BlackHole] {ex}",LogLevel.Error);
        Reject("fault");
    }
    private static void Update()
    {
        if(run==null) return;
        try
        {
            if(!Ready || (!run.demo && (run.world.Cheats!=Cheats || run.work!=WorkOptions.Current)) || run.packDrops!=C.BlackHolePack || run.expandTargets!=C.BlackHoleAll || Game1.currentLocation!=run.origin || Game1.activeClickableMenu!=null || !Context.IsPlayerFree)
            {
                ModEntry.Instance.Monitor.Log($"[BlackHole] Interrupted ready={Ready} free={Context.IsPlayerFree} menu={Game1.activeClickableMenu?.GetType().Name}",LogLevel.Trace);
                Stop(); return;
            }
            var active=run;
            long sw=Stopwatch.GetTimestamp();
            active.Tick(Math.Clamp((float)Game1.currentGameTime.ElapsedGameTime.TotalMilliseconds,1,55));
            active.PerfUpdate=(Stopwatch.GetTimestamp()-sw)*1000d/Stopwatch.Frequency;
        }
        catch(Exception ex){Fault(ex);}
    }

    private bool InBounds(GameLocation m,Debris d)
    {
        foreach(var c in d.Chunks)
            if(!world.Tile(m,Vector2.Floor(c.position.Value/64f))) return false;
        return true;
    }
    private const double SliceMs=1.8;
    private bool SnapshotNext()
    {
        long stamp=Stopwatch.GetTimestamp();
        try { return SnapshotSlice(); }
        finally { PeakScanMs=Math.Max(PeakScanMs,(Stopwatch.GetTimestamp()-stamp)*1000d/Stopwatch.Frequency); }
    }
    private bool SnapshotSlice()
    {
        if(!scanReady)
        {
            if(mapIndex>=world.Maps.Count)return false;
            current=world.Maps[mapIndex++];
            if(!world.Eligible(current))return true;
            scanReady=true;
            scanRetry=0;
            if(absorbing)
            {
                if(work.Collect)stagedLoot=current.debris.ToArray();
            }
            else
            {
                scan=world.Snapshot(current).GetEnumerator();
                if(renderer?.IsWhale==true && current==origin)impact=renderer.ImpactWorld;
            }
        }
        if(!world.Eligible(current)) {
            scan?.Dispose();scan=null;stagedTargets.Clear();spatial.Clear();stagedLoot=null;lootCursor=0;scanReady=false;return true;
        }
        if(absorbing)
        {
            if(stagedLoot!=null){
                int n=0;
                while(lootCursor<stagedLoot.Length && n++<48 && budget.Elapsed.TotalMilliseconds<SliceMs){
                    var d=stagedLoot[lootCursor++];
                    if(!harvestProtected.Contains(d) && seen.Add(d))loot.Enqueue(d);
                }
                // Consume already queued loot next tick; do not advance the location.
                if(lootCursor<stagedLoot.Length)return false;
                stagedLoot=null;lootCursor=0;
            }
            scanReady=false;
            return true;
        }
        int count=0;
        while(count++<40 && budget.Elapsed.TotalMilliseconds<SliceMs)
        {
            bool more;
            try { more=scan.MoveNext(); }
            catch(InvalidOperationException) when(scanRetry<2){
                scanRetry++;scan.Dispose();scan=world.Snapshot(current).GetEnumerator();
                stagedTargets.Clear();spatial.Clear();return false;
            }
            catch(InvalidOperationException){
                // An active map can change between ticks; one synchronous read avoids starvation.
                scan.Dispose();stagedTargets.Clear();spatial.Clear();
                foreach(var t in world.Snapshot(current))AddTarget(t);
                CompleteTargets();return true;
            }
            if(!more){scan.Dispose();CompleteTargets();return true;}
            AddTarget(scan.Current);
        }
        return false;
    }
    private readonly xTile.Dimensions.Rectangle foldView=Game1.viewport;
    internal float QuickHitAt(Vector2 tile)
    {
        var pixel=tile*64+new Vector2(32);
        float x=Math.Clamp((pixel.X-foldView.X)/Math.Max(1,foldView.Width),0,1);
        float y=(pixel.Y-foldView.Y)/Math.Max(1,foldView.Height);
        return 218f+530f*x+82f*Math.Clamp(Math.Abs(y-(.935f-.87f*x)),0,1);
    }

    private void AddTarget((Vector2 Tile,object Entity) target)
    {
        int order=stagedTargets.Count;
        stagedTargets.Add(target);
        if(renderer?.IsQuick==true && current==origin)
            spatial.Enqueue(target,(QuickHitAt(target.Tile),order));
        else if(renderer?.IsWhale==true && current==origin){
            float r=Radius(target.Tile);
            if(order==0){waveFirst=waveLast=r;}
            else {waveFirst=Math.Min(waveFirst,r);waveLast=Math.Max(waveLast,r);}
            spatial.Enqueue(target,(r,order));
        }
    }
    private void CompleteTargets()
    {
        scan=null;
        scanReady=false;
        if(renderer?.IsWhale==true && current==origin && stagedTargets.Count>=96){
            denseOrigin=true;
            waveStart=Math.Max(age,C.BlackHoleFormationMs);
        } else if(renderer?.IsQuick!=true || current!=origin) {
            foreach(var t in stagedTargets)targets.Enqueue(t);
            spatial.Clear();
        }
        stagedTargets.Clear();
    }
    private bool PeekTarget(out (Vector2 Tile,object Entity) target)
        => spatial.Count>0 ? spatial.TryPeek(out target,out _) : targets.TryPeek(out target);
    private void PopTarget()
    {
        if(spatial.Count>0)spatial.Dequeue();else targets.Dequeue();
    }
    private bool StillWorking=>scanReady || mapIndex<world.Maps.Count || targets.Count!=0 || spatial.Count!=0 || loot.Count!=0 || dropMap!=null;
    private void TickWhaleDemo(float dt)
    {
        // Synthetic imagery only. The demo never calls native destruction, creates map loot,
        // spends a core, or records any inventory changes.
        var center=renderer.ImpactWorld;
        if(age>=1670 && !demoImpact)
        {
            demoImpact=true;
            for(int i=0;i<12;i++){
                float a=MathF.Tau*i/12;
                renderer.MarkBreak(center+new Vector2(MathF.Cos(a),MathF.Sin(a)*.72f)*(95+i*17),age,null);
            }
        }
        if(age>=4380 && !absorbing)
        {
            absorbing=true;
            renderer.ArmAbsorb();
            for(int i=0;i<20;i++){
                float a=MathF.Tau*i/20;
                var at=center+new Vector2(MathF.Cos(a),MathF.Sin(a)*.75f)*(105+i*18);
                flights.Add(new(at,ItemRegistry.Create(i%3==0?"(O)388":i%3==1?"(O)390":"(O)771"),i));
                flights[^1].Time=-(i/5)*173f;
            }
        }
        for(int i=flights.Count-1;i>=0;i--){
            flights[i].Time+=dt;
            if(flights[i].Time>=flights[i].Duration)flights.RemoveAt(i);
        }
        if(absorbing && flights.Count==0 && renderer.FinishWhale(age,gotLoot:true))EndRun(false,false);
    }
    private void Tick(float dt)
    {
        age+=dt;
        if(demo){if(renderer.IsWhale)TickWhaleDemo(dt);else if(age>=(renderer.IsDirect?1050:renderer.IsQuick?SingularityRenderer.QuickDuration:9600))EndRun(false,false);return;}
        if(work.Effects && !renderer.IsDirect && age<(renderer.IsQuick?SingularityRenderer.QuickImpact:C.BlackHoleFormationMs))
        {
            if(!absorbing && renderer.IsWhale && (mapIndex==0 || scanReady)){
                budget.Restart();
                SnapshotNext();
            }
            return;
        }
        elapsed+=dt;
        for(int i=flights.Count-1;i>=0;i--)
        {
            flights[i].Time+=dt;
            if(flights[i].Time>=flights[i].Duration) flights.RemoveAt(i);
        }
        // Map access is constant within this synchronous batch. Item identity and bounds
        // are still checked at removal time, including when resuming after a frame.
        if(absorbing && loot.Count!=0 && !world.Eligible(current))loot.Clear();
        int count=C.BlackHoleBatch;
        GameLocation collecting=null, trackedMap=null;
        void OnBreakLoot(Debris d)=>TrackBreakLoot(trackedMap,d);
        budget.Restart();
        // Native destruction remains capped tightly; cheap loot gets a higher cap under the same time budget.
        count=Math.Min(count,absorbing?32:12);
        if(dropMap!=null)
        {
            long stamp=Stopwatch.GetTimestamp();
            FlushDropSlice(dropMap,16,SliceMs);
            PeakDropMs=Math.Max(PeakDropMs,(Stopwatch.GetTimestamp()-stamp)*1000d/Stopwatch.Frequency);
            if(dropMap!=null)return;
        }
        try {
        while(count-->0 && budget.Elapsed.TotalMilliseconds<SliceMs)
        {
            if(!absorbing && PeekTarget(out var target))
            {
                bool localWave=Outward && current==origin;
                if(renderer?.IsQuick==true && current==origin && age<QuickHitAt(target.Tile))break;
                if(localWave && !WaveAccept(target.Tile))break;
                PopTarget();
                if(localWave){
                    float radius=Radius(target.Tile);
                    if(radius+.0001f<lastRadius)WaveOrderViolations++;
                    lastRadius=radius;
                    WaveCount++;
                    breaksThisRender++;
                    WavePeakPerRender=Math.Max(WavePeakPerRender,breaksThisRender);
                }
                if(collecting==null && (current!=origin || !work.Effects || !keepNativeNear || renderer.IsWhale && denseOrigin))
                {
                    collecting=current;
                    collecting.debris.OnValueAdded+=StageDrop;
                }
                if(world.CanHarvest(current,target.Tile,target.Entity))
                {
                    cropDrops.Clear();
                    if(resources.Harvest(current,target.Tile,target.Entity,packs,cropDrops.Add,fruit=>{
                        if(work.Effects && !renderer.IsQuick && current==origin && harvestVisuals.Count<(C.BlackHoleLowFX?24:84))
                            harvestVisuals.Add((target.Tile*64+new Vector2(32),fruit));
                    }))harvested++;
                    foreach(var harvestedDrop in cropDrops)
                    {
                        // Harvest is never subject to the destruction discard setting.
                        // If a modded yield cannot be safely sealed, keep its native drop.
                        harvestProtected.Add(harvestedDrop);
                        if(resources.Loose(harvestedDrop,nativeHarvest:true) is not {} cropItem || !InBounds(current,harvestedDrop))continue;
                        var harvestEntry=SingularityPacks.Prepare(harvestedDrop,cropItem);
                        var pos=harvestedDrop.Chunks[0].position.Value;
                        if(!current.debris.Remove(harvestedDrop))continue;
                        packs.Record(harvestEntry);
                        if(work.Effects && !renderer.IsQuick && harvestVisuals.Count<(C.BlackHoleLowFX?24:84))harvestVisuals.Add((pos,cropItem));
                    }
                    cropDrops.Clear();
                    continue;
                }
                if(work.Collect && !ReferenceEquals(trackedMap,current))
                {
                    if(trackedMap!=null)trackedMap.debris.OnValueAdded-=OnBreakLoot;
                    trackedMap=current;
                    trackedMap.debris.OnValueAdded+=OnBreakLoot;
                }
                if(resources.Destroy(current,target.Tile,target.Entity))
                {
                    broken++;
                    if(current==origin)renderer?.MarkBreak(target.Tile*64+new Vector2(32),age,target.Entity);
                }
            }
            else if(absorbing && loot.TryDequeue(out var d))
            {
                if(resources.Loose(d) is not {} item || !InBounds(current,d)) continue;
                if((!work.Effects || !packDrops) && current==origin)
                {
                    var from=d.Chunks[0].position.Value;
                    if(PullToFeet(d)){
                        removed++;
                        if(work.Effects && !renderer.IsQuick && flights.Count<(C.BlackHoleLowFX?24:84))flights.Add(new(from,item,removed));
                    }
                    continue;
                }
                var pos=d.Chunks[0].position.Value;
                if(!current.debris.Contains(d) || !packs.CanStoreOwner())continue;
                var record=SingularityPacks.Prepare(d,item);
                if(!current.debris.Remove(d)) continue;
                pendingBreakLoot.Remove(d);
                packs.Record(record);
                held.Remove(d);
                removed++;
                if(work.Effects && !renderer.IsQuick && current==origin && flights.Count<(C.BlackHoleLowFX?24:84)
                    && pos.X>=Game1.viewport.X-64 && pos.X<=Game1.viewport.X+Game1.viewport.Width+64
                    && pos.Y>=Game1.viewport.Y-64 && pos.Y<=Game1.viewport.Y+Game1.viewport.Height+64)
                    flights.Add(new(pos,item,removed));
            }
            else if(collecting!=null || !SnapshotNext()) break;
        }
        } finally {
            if(collecting!=null)collecting.debris.OnValueAdded-=StageDrop;
            if(trackedMap!=null)trackedMap.debris.OnValueAdded-=OnBreakLoot;
        }
        if(collecting!=null && freshBreakDrops.Count!=0)
        {
            dropMap=collecting;
            long stamp=Stopwatch.GetTimestamp();
            FlushDropSlice(collecting,16,SliceMs);
            PeakDropMs=Math.Max(PeakDropMs,(Stopwatch.GetTimestamp()-stamp)*1000d/Stopwatch.Frequency);
        }
        if(StillWorking)return;
        if(absorbing)
        {
            long stamp=Stopwatch.GetTimestamp();
            bool ready=packs.PrepareSlice(budget,SliceMs);
            PeakPackingMs=Math.Max(PeakPackingMs,(Stopwatch.GetTimestamp()-stamp)*1000d/Stopwatch.Frequency);
            if(!ready)return;
        }
        quiet+=dt;
        if(renderer?.IsDirect==true)
        {
            if(!absorbing){absorbing=true;mapIndex=0;renderer.ArmAbsorb();return;}
            if(age>=510 && flights.Count==0){Notify("done",new{n=broken,d=removed});EndRun(false,false);}
            return;
        }
        if(renderer?.IsQuick==true)
        {
            if(!absorbing){absorbing=true;mapIndex=0;return;}
            if(age>=SingularityRenderer.QuickDuration){Notify("done",new{n=broken,d=removed});EndRun(false,false);}
            return;
        }
        if(!work.Effects)
        {
            if(!absorbing){absorbing=true;mapIndex=0;return;}
            Notify("done",new{n=broken,d=removed});
            EndRun(false,false);
            return;
        }
        if(!absorbing && elapsed>=C.BlackHoleBreakMs && quiet>=700)
        {
            // Let the cinematic advance independently of collecting actual drops.
            pullPhase=work.Collect || harvestVisuals.Count>0 ? requestedPullPhase : 0;
            if(pullPhase>0)
            {
                pullLead+=dt;
                if(PullLeadPhase<pullPhase)return;
            }
            absorbing=true;
            if(work.Collect || harvestVisuals.Count>0)renderer.ArmAbsorb();
            foreach(var (pos,item) in harvestVisuals)
                flights.Add(new(pos,item,flights.Count));
            harvestVisuals.Clear();
            elapsed=quiet=mapIndex=0;
        }
        else if(absorbing && (renderer.IsWhale
            ? quiet>=100 && flights.Count==0 && renderer.FinishWhale(age,gotLoot:removed>0 || harvested>0)
            : elapsed>=C.BlackHoleAbsorbMs*(1-pullPhase) && quiet>=(pullPhase==1f?150:1100) && flights.Count==0))
        {
            Notify("done",new{n=broken,d=removed});
            EndRun(false,false);
        }
    }

    private bool PullToFeet(Debris d)
    {
        if(!origin.debris.Contains(d) || d.isSinking.Value)return false;
        var player=Game1.player;
        var tile=player.Tile;
        if(!origin.isTileOnMap(tile) || origin.isWaterTile((int)tile.X,(int)tile.Y))return false;
        var p=tile*64+new Vector2(32,42);
        // Keep the exact native debris object/quality/count. Vanilla, not the mod,
        // handles inventory compatibility and whether each stack can be picked up.
        pulled.Add(d);
        held.Remove(d);
        d.movingFinalYLevel=false;
        d.chunkFinalYLevel=d.chunkFinalYTarget=(int)p.Y;
        int i=0;
        foreach(var chunk in d.Chunks)
        {
            chunk.position.Value=p+new Vector2(((removed+i++)%5-2)*7,0);
            chunk.xVelocity.Value=0;
            chunk.yVelocity.Value=0;
        }
        return true;
    }

    private void Draw(SpriteBatch b)
    {
        // Finish the pull only after the last visible object can reach the centre.
        float collapse=absorbing?Math.Min(1,pullPhase+Math.Min(elapsed/C.BlackHoleAbsorbMs,0.36f+quiet/1550)):PullLeadPhase;
        if(renderer.Style==2 && flights.Count!=0 && pullPhase<1f)collapse=Math.Min(collapse,.705f);
        float time=demo?age*.001f:absorbing || pullLead>0?4.38f+5.22f*collapse:
            age<C.BlackHoleFormationMs?1.67f*age/C.BlackHoleFormationMs:
            1.67f+2.71f*Math.Min(1,elapsed/C.BlackHoleBreakMs);
        // Long world sweeps can hold the story phase but should not freeze the moving field.
        MotionSeconds=demo || age<C.BlackHoleFormationMs?time:Math.Max(time,1.67f+(age-C.BlackHoleFormationMs)*.001f);
        if(!demo && absorbing && pullPhase==1f)renderer.RenderAfterRift(b,C,flights);
        else renderer.Render(b,C,time,flights,age,MotionSeconds);
        if(Outward){
            breaksThisRender=0;
            renderedAt=Stopwatch.GetTimestamp();
        }
    }
}
