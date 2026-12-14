using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Tools;
using Obj=StardewValley.Object;

namespace FishCatchCount;

internal sealed partial class SingularityPacks
{
    private const string Ground="local.FishCatchCount/GroundOwner";
    private static bool Safe=>SessionAccess.Solo && !Singularity.Active && !CheckpointSave.Writing
        && !Game1.newDay && !Game1.fadeToBlack && Game1.locationRequest==null && !Game1.eventUp
        && !Game1.game1.IsSaving && !SaveGame.IsProcessing && Game1.player.CursorSlotItem==null;
    internal static bool Special(Item item)=>item?.QualifiedItemId is Key or SingularityCore.Key;
    private static void RegisterGround(IModHelper h,Harmony harmony)
    {
        RegisterReserveHud(h);
        void Hook(string method,string hook)=>harmony.Patch(AccessTools.Method(typeof(Obj),method),
            prefix:new HarmonyMethod(typeof(SingularityPacks),hook));
        Hook(nameof(Obj.placementAction),nameof(Prevent));
        Hook(nameof(Obj.canBePlacedHere),nameof(Prevent));
        Hook(nameof(Obj.onExplosion),nameof(Prevent));
        Hook(nameof(Obj.performToolAction),nameof(Dig));
        Hook(nameof(Obj.isPassable),nameof(Passable));
        h.Events.Player.Warped+=(_,e)=>
        {
            if(e.IsLocalPlayer && e.OldLocation!=null && e.OldLocation!=e.NewLocation && e.OldLocation is not Farm)
                Recall(e.OldLocation,e.Player);
        };
        h.Events.GameLoop.DayEnding+=(_,_)=>
        {
            if(Game1.currentLocation is {} map && map is not Farm)Recall(map,Game1.player);
        };
        h.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>
        {
            if(!Context.IsWorldReady || !ModEntry.Config.BlackHoleAutoClaim || !HasPending || !Safe || !Context.IsPlayerFree
                || Game1.activeClickableMenu!=null || Game1.player.UsingTool || Preferences.Paused || SmartToolSelection.Switching
                || FarmChains.Busy || !Game1.player.Items.Take(Game1.player.MaxItems).Any(i=>i==null))return;
            if(CanStore(Game1.player))Claim();
        };
    }
    private static bool Prevent(Obj __instance,ref bool __result)
    {
        if(!Special(__instance))return true;
        __result=false;
        return false;
    }
    private static bool Passable(Obj __instance,ref bool __result)
    {
        if(!Special(__instance))return true;
        __result=true;
        return false;
    }
    private static bool Own(Obj o,Farmer p)=>!o.modData.TryGetValue(Ground,out var owner) || owner==p.UniqueMultiplayerID.ToString();
    private static bool Remove(GameLocation map,Vector2 tile,Obj original)
        =>map.objects.TryGetValue(tile,out var obj) && ReferenceEquals(obj,original) && map.objects.Remove(tile);

    // Both vanilla tools interpret true as permission to create another drop.
    // Keep that path suppressed even on a full bag or a repeated hit.
    private static bool Dig(Obj __instance,Tool __0,ref bool __result)
    {
        if(!Special(__instance))return true;
        __result=false;
        if(__0 is not (Axe or Pickaxe) || !Safe || Game1.activeClickableMenu!=null)return false;
        var p=Game1.player;
        var map=p.currentLocation;
        var tile=__instance.TileLocation;
        if(!Own(__instance,p) || __0.getLastFarmerToUse() is Farmer who && who!=p
            || map==null || !map.objects.TryGetValue(tile,out var target) || target!=__instance)return false;
        bool Take()=>Remove(map,tile,target);
        var copy=ItemRegistry.Create<Obj>(target.QualifiedItemId,target.Stack,target.Quality);
        foreach(var kv in target.modData.Pairs)if(kv.Key!=Ground)copy.modData[kv.Key]=kv.Value;
        int empty=-1;
        for(int i=0;i<Math.Min(p.MaxItems,p.Items.Count);i++)
        {
            var slot=p.Items[i];
            if(slot==null){if(empty<0)empty=i;continue;}
            if(!IsPack(copy) && slot.canStackWith(copy) && slot.maximumStackSize()-slot.Stack>=copy.Stack)
            {
                if(Take()){slot.Stack+=copy.Stack;Game1.playSound("coin");}
                return false;
            }
        }
        if(empty>=0)
        {
            if(Take()){p.Items[empty]=copy;Game1.playSound("coin");}
            return false;
        }
        var result=IsPack(copy)?Transfer(p,copy,-1,Take):new TransferResult("ground-full");
        if(result.Error!=null)ReportTransfer(result);
        else {Game1.playSound("coin");Singularity.Notify("opened");}
        return false;
    }

    private static IEnumerable<Vector2> Around(Farmer p,int max)
    {
        var center=p.Tile;
        for(int r=1;r<=max;r++)
            for(int y=-r;y<=r;y++)for(int x=-r;x<=r;x++)
                if(Math.Max(Math.Abs(x),Math.Abs(y))==r)yield return center+new Vector2(x,y);
    }
    private static IEnumerable<(Vector2,Obj)> Nearby(Farmer p)
    {
        foreach(var tile in Around(p,5).Prepend(p.Tile))
            if(p.currentLocation.objects.TryGetValue(tile,out var obj) && IsPack(obj) && Own(obj,p))
                yield return (tile,obj);
    }

    // Move one sealed payload at a time. Only the queue OR the map owns it.
    private static int Spill(Farmer p,List<string> queue,int count)
    {
        var map=p.currentLocation;
        if(count==0 || map?.Map==null || (!map.IsOutdoors && map is not MineShaft) || Game1.isFestival())return 0;
        int placed=0;
        try
        {
            foreach(var tile in Around(p,3))
            {
                int x=(int)tile.X,y=(int)tile.Y;
                if(!map.isTileOnMap(tile) || map.Objects.ContainsKey(tile) || map.terrainFeatures.ContainsKey(tile)
                    || !map.isTilePassable(tile) || map.isWaterTile(x,y) || !map.CanItemBePlacedHere(tile)
                    || map.isCollidingWithWarpOrDoor(new Rectangle(x*64,y*64,64,64),p)!=null
                    || map.doesTileHaveProperty(x,y,"Action","Buildings")!=null
                    || map.doesTileHaveProperty(x,y,"TouchAction","Back")!=null)continue;
                var obj=Sealed(queue[^1]);
                obj.TileLocation=tile;
                obj.modData[Ground]=p.UniqueMultiplayerID.ToString();
                map.objects.Add(tile,obj);
                queue.RemoveAt(queue.Count-1);
                if(++placed==count)break;
            }
        }
        catch(Exception ex){ModEntry.Instance.Monitor.Log($"Parcel placement stopped: {ex.Message}",LogLevel.Warn);}
        finally{Store(p,queue);}
        return placed;
    }

    // A mine floor can disappear on warp. Return its physical parcels to
    // the same farmer before the old location is discarded.
    private static void Recall(GameLocation map,Farmer p)
    {
        if(!SessionAccess.Solo || p!=Game1.player)return;
        var parcels=map.objects.Pairs.Where(kv=>IsPack(kv.Value) && kv.Value.modData.ContainsKey(Ground)).ToArray();
        if(parcels.Length==0 || !CanStore(p))return;
        var queue=Waiting(p);
        int before=queue.Count;
        foreach(var pair in parcels)
        {
            var obj=pair.Value;
            if(Own(obj,p) && obj.modData.TryGetValue(Contents,out var raw) && Remove(map,pair.Key,obj))queue.Add(raw);
        }
        if(queue.Count==before)return;
        Store(p,queue);
        Singularity.Notify("returned",new{n=queue.Count-before});
    }
}
