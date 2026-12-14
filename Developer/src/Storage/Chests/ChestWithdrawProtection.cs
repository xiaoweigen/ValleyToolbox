using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

namespace FishCatchCount;

internal static partial class InventoryAid
{
    private const string WithdrawnKey="local.FishCatchCount/WithdrawnChestKinds1";
    private readonly record struct WithdrawnKind(string Id,int Quality);
    private sealed record ChestClick(Chest Box,Farmer Owner,GameLocation Map,
        Dictionary<WithdrawnKind,long> BoxBefore,Dictionary<WithdrawnKind,long> PlayerBefore);
    private static readonly HashSet<WithdrawnKind> withdrawnKinds=new();

    internal static IEnumerable<(string Id,int Quality)> WithdrawnKinds =>
        SessionAccess.Solo && BoxAllowed && C.BoxWithdrawProtection
            ? withdrawnKinds.Select(k=>(k.Id,k.Quality)) : Enumerable.Empty<(string,int)>();

    private static bool WithdrawnItemKind(Item item,out WithdrawnKind key)
    {
        key=default;
        if(!Ordinary(item) || item.specialItem || item is StardewValley.Object o &&
            (o.lastInputItem.Value!=null || o.readyForHarvest.Value || o.MinutesUntilReady>0))
            return false;
        key=new WithdrawnKind(item.QualifiedItemId,item.Quality);
        return true;
    }

    private static void LoadChestWithdrawals()
    {
        withdrawnKinds.Clear();
        if(!SessionAccess.Solo || !Player.modData.TryGetValue(WithdrawnKey,out var raw))return;
        foreach(string line in raw.Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            var pair=line.Split('\t');
            if(pair.Length==2 && pair[0].StartsWith("(O)",StringComparison.Ordinal)
                && int.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out int quality))
                withdrawnKinds.Add(new(pair[0],quality));
        }
    }

    private static void SaveChestWithdrawals()
    {
        if(withdrawnKinds.Count==0)Player.modData.Remove(WithdrawnKey);
        else Player.modData[WithdrawnKey]=string.Join("\n",withdrawnKinds.OrderBy(k=>k.Id,StringComparer.Ordinal)
            .ThenBy(k=>k.Quality).Select(k=>k.Id+"\t"+k.Quality.ToString(CultureInfo.InvariantCulture)));
    }

    private static void RegisterChestWithdrawals(Harmony harmony)
    {
        // Observe native transfers; never change how the menu moves, splits, or stacks an item.
        HarmonyMethod Hook(string name)=>new(typeof(InventoryAid),name);
        foreach(string name in new[]{nameof(ItemGrabMenu.receiveLeftClick),nameof(ItemGrabMenu.receiveRightClick)})
        {
            var method=AccessTools.DeclaredMethod(typeof(ItemGrabMenu),name,new[]{typeof(int),typeof(int),typeof(bool)});
            if(method==null)continue;
            harmony.Patch(method,prefix:Hook(nameof(BeforeChestClick)),postfix:Hook(nameof(AfterChestClick)));
        }
    }

    private static bool IsNativeOpenedChest(ItemGrabMenu menu,out Chest chest)
    {
        chest=null;
        if(menu?.GetType()!=typeof(ItemGrabMenu) || menu.GetChildMenu()!=null
            || menu.shippingBin || !menu.showReceivingMenu || menu.source!=ItemGrabMenu.source_chest
            || menu.context is not Chest box || !NormalChest(box,requireUnlocked:false)
            || !box.GetMutex().IsLockHeld() || !ReferenceEquals(menu.sourceItem,box)
            || !ReferenceEquals(menu.ItemsToGrabMenu?.actualInventory,box.GetItemsForPlayer())
            || Game1.currentLocation==null
            || !Game1.currentLocation.objects.TryGetValue(box.TileLocation,out var placed) || !ReferenceEquals(placed,box))
            return false;
        chest=box;
        return true;
    }

    private static void BeforeChestClick(ItemGrabMenu __instance,out ChestClick __state)
    {
        __state=null;
        if(!CanMarkDeposit || (!C.BoxWithdrawProtection && withdrawnKinds.Count==0)
            || !ReferenceEquals(Game1.activeClickableMenu,__instance)
            || !IsNativeOpenedChest(__instance,out var box)) return;
        __state=new ChestClick(box,Player,Game1.currentLocation,Counts(box.GetItemsForPlayer()),OwnedCounts(__instance));
    }

    private static Dictionary<WithdrawnKind,long> OwnedCounts(ItemGrabMenu menu) =>
        Counts(Player.Items.Append(Player.CursorSlotItem).Append(menu?.heldItem).Distinct<Item>(ReferenceEqualityComparer.Instance));

    private static Dictionary<WithdrawnKind,long> Counts(IEnumerable<Item> items)
    {
        var result=new Dictionary<WithdrawnKind,long>();
        foreach(var item in items)
            if(WithdrawnItemKind(item,out var key) && item.Stack>0)
                result[key]=result.GetValueOrDefault(key)+item.Stack;
        return result;
    }

    private static void AfterChestClick(ChestClick __state)
    {
        if(__state==null || !CanMarkDeposit || !ReferenceEquals(Player,__state.Owner)
            || !ReferenceEquals(Game1.currentLocation,__state.Map))return;
        var opened=Game1.activeClickableMenu as ItemGrabMenu;
        var box=__state.Box;
        if(!IsNativeOpenedChest(opened,out var latest) || !ReferenceEquals(box,latest))return;
        var boxAfter=Counts(box.GetItemsForPlayer());
        var playerAfter=OwnedCounts(opened);
        bool changed=false;
        foreach(var key in __state.BoxBefore.Keys.Union(boxAfter.Keys))
        {
            long boxChange=boxAfter.GetValueOrDefault(key)-__state.BoxBefore.GetValueOrDefault(key);
            long playerCount=playerAfter.GetValueOrDefault(key);
            long playerChange=playerCount-__state.PlayerBefore.GetValueOrDefault(key);
            if(boxChange<0 && playerChange>0 && C.BoxWithdrawProtection)
                changed|=withdrawnKinds.Add(key);
            // Partial manual returns clear the deposited stack, not the carried remainder.
            else if(boxChange>0 && playerChange<0 && playerCount==0)
                changed|=withdrawnKinds.Remove(key);
        }
        if(changed)SaveChestWithdrawals();
    }

    private static bool ProtectedFromAutoDeposit(Item item)
        => C.BoxWithdrawProtection && WithdrawnItemKind(item,out var key) && withdrawnKinds.Contains(key);

    private static void ReleaseFullyDeposited(HashSet<WithdrawnKind> moved)
    {
        if(moved.Count==0)return;
        var after=OwnedCounts(null);
        bool changed=false;
        foreach(var key in moved)
            if(after.GetValueOrDefault(key)==0)changed|=withdrawnKinds.Remove(key);
        if(changed)SaveChestWithdrawals();
    }
}
