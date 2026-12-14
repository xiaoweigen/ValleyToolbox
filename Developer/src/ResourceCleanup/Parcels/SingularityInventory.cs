using System;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace FishCatchCount;

internal sealed partial class SingularityPacks
{
    private static WeakReference<IClickableMenu> lastBackpackMenu;
    private static int lastBackpackSlot=-1;
    private static long lastBackpackTime;
    private static bool backpackTransaction;

    private static void RegisterInventory(Harmony harmony)
    {
        RegisterParcelCursor(harmony);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(InventoryPage),nameof(InventoryPage.receiveRightClick)),
            prefix:new HarmonyMethod(typeof(SingularityPacks),nameof(InventoryRightClick)));
    }

    private static bool InventoryRightClick(InventoryPage __instance,int x,int y)
    {
        // Only the active native inventory page, never crafting, shops or an arbitrary InventoryMenu.
        if(Game1.activeClickableMenu is not GameMenu menu || menu.GetType()!=typeof(GameMenu)
            || __instance.GetType()!=typeof(InventoryPage) || !ReferenceEquals(menu.GetCurrentPage(),__instance)
            || menu.GetChildMenu()!=null || __instance.GetChildMenu()!=null)return true;
        return TryBackpackRightClick(menu,__instance.inventory,x,y);
    }

    // Return false only when suppressing the native right-click. A chest caller must
    // first validate the chest/lock and check its own menu.heldItem separately.
    private static bool TryBackpackRightClick(IClickableMenu menu,InventoryMenu grid,int x,int y)
    {
        if(!Context.IsWorldReady || !SessionAccess.Solo || !ReferenceEquals(menu,Game1.activeClickableMenu)
            || grid==null || grid.GetType()!=typeof(InventoryMenu) || !grid.playerInventory)return true;
        var p=Game1.player;
        var bag=p.Items;
        if(p.CursorSlotItem!=null || !ReferenceEquals(grid.actualInventory,bag))return true;
        int index=grid.getInventoryPositionOfClick(x,y);
        int capacity=Math.Min(p.MaxItems,bag.Count);
        if(index<0 || index>=capacity)return true;
        if(lastBackpackSlot==index && lastBackpackMenu?.TryGetTarget(out var previous)==true
            && ReferenceEquals(previous,menu) && (Stopwatch.GetTimestamp()-lastBackpackTime)*1000d/Stopwatch.Frequency<320)
            return false;
        var item=bag[index];
        if(!IsPack(item))return true;
        if(!Safe || p.UsingTool || backpackTransaction || grid.highlightMethod?.Invoke(item)==false)
            return Singularity.Reject("busy");
        backpackTransaction=true;
        try
        {
            var original=bag.ToArray();
            var stacks=original.Select(i=>i?.Stack??0).ToArray();
            var result=PlanTransfer(p,item,index,out var slots,out var counts);
            if(result.Error!=null)return ReportTransfer(result);
            if(!Safe || !ReferenceEquals(p,Game1.player) || !ReferenceEquals(menu,Game1.activeClickableMenu)
                || !ReferenceEquals(p.Items,bag) || !ReferenceEquals(grid.actualInventory,bag)
                || bag.Count!=original.Length || Math.Min(p.MaxItems,bag.Count)!=capacity)
                return Singularity.Reject("busy");
            for(int i=0;i<capacity;i++)
                if(!ReferenceEquals(bag[i],original[i]) || (bag[i]?.Stack??0)!=stacks[i])
                    return Singularity.Reject("busy");
            try
            {
                // Keep the live list and all unchanged object references in place.
                for(int i=0;i<capacity;i++)
                {
                    var next=slots[i];
                    if(next!=null && next.Stack!=counts[i])next.Stack=counts[i];
                    if(!ReferenceEquals(bag[i],next))bag[i]=next;
                }
            }
            catch(Exception ex)
            {
                for(int i=0;i<capacity;i++)
                    if(original[i]!=null && original[i].Stack!=stacks[i])original[i].Stack=stacks[i];
                bag.OverwriteWith(original.ToList());
                ModEntry.Instance.Monitor.Log($"Backpack parcel transfer rolled back ({ex.GetType().Name})",LogLevel.Warn);
                return Singularity.Reject("busy");
            }
            lastBackpackMenu=new WeakReference<IClickableMenu>(menu);
            lastBackpackSlot=index;
            lastBackpackTime=Stopwatch.GetTimestamp();
            Game1.playSound("coin");
            Singularity.Notify("opened");
            return false;
        }
        finally {backpackTransaction=false;}
    }
}
