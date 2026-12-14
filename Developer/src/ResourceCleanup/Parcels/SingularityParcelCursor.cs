using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace FishCatchCount;

internal sealed partial class SingularityPacks
{
    private sealed record Pickup(Farmer Owner,Item Item,int Index);
    private static readonly ConditionalWeakTable<InventoryPage,Pickup> parcelPickup=new();
    private static bool returningCursorParcel;

    private static void RegisterParcelCursor(Harmony harmony)
    {
        HarmonyMethod Hook(string name)=>new(typeof(SingularityPacks),name);
        harmony.Patch(AccessTools.DeclaredMethod(typeof(InventoryPage),nameof(InventoryPage.receiveLeftClick)),
            prefix:Hook(nameof(BeforeParcelPickup)),postfix:Hook(nameof(AfterParcelPickup)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GameMenu),nameof(GameMenu.readyToClose)),
            postfix:Hook(nameof(ParcelMenuReady)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Game1),nameof(Game1.exitActiveMenu)),
            prefix:Hook(nameof(ReturnParcelBeforeMenuExit)));
    }

    private static bool OpenInventory(out GameMenu menu,out InventoryPage page)
    {
        menu=Game1.activeClickableMenu as GameMenu;
        page=menu?.GetCurrentPage() as InventoryPage;
        return Context.IsWorldReady && SessionAccess.Solo && menu?.GetType()==typeof(GameMenu)
            && page?.GetType()==typeof(InventoryPage) && menu.GetChildMenu()==null && page.GetChildMenu()==null
            && !Game1.game1.IsSaving && !SaveGame.IsProcessing && !Game1.newDay && !Game1.eventUp
            && Game1.player is {} p && ReferenceEquals(page.inventory.actualInventory,p.Items);
    }

    private static void BeforeParcelPickup(InventoryPage __instance,int x,int y,out Pickup __state)
    {
        __state=null;
        if(!OpenInventory(out _,out var page) || !ReferenceEquals(page,__instance))return;
        var p=Game1.player;
        int index=page.inventory.getInventoryPositionOfClick(x,y);
        if(index>=0&&index<Math.Min(p.Items.Count,p.MaxItems)&&IsPack(p.Items[index]))
            __state=new Pickup(p,p.Items[index],index);
    }

    private static void AfterParcelPickup(InventoryPage __instance,Pickup __state)
    {
        if(!OpenInventory(out _,out var page) || !ReferenceEquals(page,__instance))return;
        var p=Game1.player;
        if(__state!=null && ReferenceEquals(p,__state.Owner) && ReferenceEquals(p.CursorSlotItem,__state.Item)
            && !ReferenceEquals(p.Items[__state.Index],__state.Item))
        {
            parcelPickup.Remove(page);
            parcelPickup.Add(page,__state);
        }
        else if(parcelPickup.TryGetValue(page,out var old) && !ReferenceEquals(p.CursorSlotItem,old.Item))
            parcelPickup.Remove(page);
    }

    private static void ParcelMenuReady(GameMenu __instance,ref bool __result)
    {
        if(__result || GameMenu.forcePreventClose || !OpenInventory(out var menu,out var page)
            || !ReferenceEquals(menu,__instance) || !IsPack(Game1.player.CursorSlotItem))return;
        var p=Game1.player;
        // This check is deliberately read-only: vanilla queries menu readiness for more than closing.
        __result=ReturnSlot(p,page,p.CursorSlotItem)>=0 || CanReserveCursorParcel(p,p.CursorSlotItem);
    }

    private static int ReturnSlot(Farmer p,InventoryPage page,Item parcel)
    {
        int cap=Math.Min(p.Items.Count,p.MaxItems);
        if(parcelPickup.TryGetValue(page,out var source) && ReferenceEquals(source.Owner,p)
            && ReferenceEquals(source.Item,parcel) && source.Index>=0 && source.Index<cap && p.Items[source.Index]==null)
            return source.Index;
        for(int i=0;i<cap;i++)
            if(p.Items[i]==null)return i;
        return -1;
    }

    private static bool CanReserveCursorParcel(Farmer p,Item parcel)
    {
        // The reserve stores a sealed payload, not arbitrary item metadata.
        if(!IsPack(parcel) || parcel.modData.Count()!=1 || !CanStore(p))return false;
        try{return Read(parcel)!=null;}
        catch(Newtonsoft.Json.JsonException){return false;}
    }

    private static bool ReturnParcelBeforeMenuExit()
    {
        if(returningCursorParcel || !OpenInventory(out _,out var page))return true;
        var p=Game1.player;
        var parcel=p.CursorSlotItem;
        if(!IsPack(parcel))return true;
        returningCursorParcel=true;
        try
        {
            int slot=ReturnSlot(p,page,parcel);
            if(slot>=0)
                p.Items[slot]=parcel;
            else if(CanReserveCursorParcel(p,parcel))
            {
                var queue=Waiting(p);
                queue.Add(parcel.modData[Contents]);
                Store(p,queue);
                p.CursorSlotItem=null;
                parcelPickup.Remove(page);
                Singularity.Notify("cursor-reserve");
                return true;
            }
            else return Singularity.Reject("damaged");
            p.CursorSlotItem=null;
            parcelPickup.Remove(page);
            return true;
        }
        finally{returningCursorParcel=false;}
    }
}
