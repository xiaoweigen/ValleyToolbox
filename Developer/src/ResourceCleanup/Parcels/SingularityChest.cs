using System;
using System.Collections.Generic;
using System.Diagnostics;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Menus;
using StardewValley.Objects;

namespace FishCatchCount;

internal sealed partial class SingularityPacks
{
    private static WeakReference<ItemGrabMenu> recentlyOpened;
    private static int recentIndex=-1;
    private static long recentAt;
    private static bool chestTransaction;
    private static bool ChestRightClick(ItemGrabMenu __instance,int x,int y)
    {
        var menu=__instance;
        if(!StardewModdingAPI.Context.IsWorldReady || !SessionAccess.Solo ||
            !ReferenceEquals(Game1.activeClickableMenu,menu) || menu.GetType()!=typeof(ItemGrabMenu)
            || menu.heldItem!=null || !menu.allowRightClick || !menu.showReceivingMenu || menu.shippingBin
            || menu.source!=ItemGrabMenu.source_chest || menu.context is not Chest chest
            || chest.GetType()!=typeof(Chest) || !chest.playerChest.Value
            || chest.specialChestType.Value is not (Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest)
            || !string.IsNullOrEmpty(chest.globalInventoryId.Value) || !chest.GetMutex().IsLockHeld()
            || !ReferenceEquals(menu.sourceItem,chest) || Game1.currentLocation==null
            || !Game1.currentLocation.objects.TryGetValue(chest.TileLocation,out var placed) || !ReferenceEquals(chest,placed)
            || menu.ItemsToGrabMenu is not InventoryMenu grid
            || chest.GetItemsForPlayer() is not Inventory inventory || !ReferenceEquals(grid.actualInventory,inventory))
            return true;
        int slot=grid.getInventoryPositionOfClick(x,y);
        int cap=chest.GetActualCapacity();
        if(slot<0 || slot>=cap || slot>=inventory.Count)return true;
        if(recentIndex==slot && recentlyOpened?.TryGetTarget(out var previous)==true && ReferenceEquals(menu,previous)
            && (Stopwatch.GetTimestamp()-recentAt)*1000d/Stopwatch.Frequency<320)
            return false;
        var pack=inventory[slot];
        if(!IsPack(pack))return true;
        if(!Safe || chestTransaction || inventory.Count>cap){Singularity.Reject("busy");return false;}
        chestTransaction=true;
        try
        {
            var result=PlanSlots(inventory,cap,pack,slot,out var slots,out var counts);
            if(result.Error=="nospace")Singularity.Notify("chest-nospace",new{n=result.Missing});
            else if(result.Error!=null)ReportTransfer(result);
            else if(ReferenceEquals(Game1.activeClickableMenu,menu) && chest.GetMutex().IsLockHeld()
                && slot<inventory.Count && ReferenceEquals(inventory[slot],pack))
            {
                var original=new List<Item>(inventory);
                var originalStacks=original.ConvertAll(i=>i?.Stack??0);
                try
                {
                    // Write to the same native list the open chest menu uses.
                    int end=Math.Max(inventory.Count,slots.FindLastIndex(i=>i!=null)+1);
                    for(int i=0;i<end;i++)
                    {
                        var item=slots[i];
                        if(item!=null && item.Stack!=counts[i])item.Stack=counts[i];
                        if(i==inventory.Count)inventory.Add(item);
                        else if(!ReferenceEquals(inventory[i],item))inventory[i]=item;
                    }
                }
                catch(Exception ex)
                {
                    for(int i=0;i<original.Count;i++)
                        if(original[i]!=null)original[i].Stack=originalStacks[i];
                    inventory.OverwriteWith(original);
                    ModEntry.Instance.Monitor.Log($"Chest parcel transfer rolled back ({ex.GetType().Name})",StardewModdingAPI.LogLevel.Warn);
                    Singularity.Reject("busy");
                    return false;
                }
                recentlyOpened=new WeakReference<ItemGrabMenu>(menu);
                recentIndex=slot;
                recentAt=Stopwatch.GetTimestamp();
                Game1.playSound("coin");
                Singularity.Notify("chest-opened");
            }
            else Singularity.Reject("busy");
        }
        finally {chestTransaction=false;}
        // Never also run the native split/transfer click for this parcel.
        return false;
    }
}
