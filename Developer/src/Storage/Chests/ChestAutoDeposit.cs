using System;
using System.Linq;
using StardewModdingAPI;
using Microsoft.Xna.Framework;
using StardewValley.Menus;
using StardewValley.Objects;
using StardewValley;

namespace FishCatchCount;

internal static partial class InventoryAid
{
    private const string AutoDepositKey="local.FishCatchCount/AutoDepositKinds";
    private const int AutoDepositDistance=2;
    private static readonly System.Collections.Generic.HashSet<string> autoDepositKinds=new(StringComparer.Ordinal);
    internal static System.Collections.Generic.IEnumerable<string> AutoDepositKinds
        => SessionAccess.Solo && BoxAllowed?autoDepositKinds:Array.Empty<string>();

    private static void LoadDepositMarks()
    {
        if(SessionAccess.Solo && Player.modData.TryGetValue(AutoDepositKey,out var raw))
            autoDepositKinds.UnionWith(raw.Split('\n',StringSplitOptions.RemoveEmptyEntries));
    }

    private static bool CanMarkDeposit => Context.IsWorldReady && SessionAccess.Solo && BoxAllowed
        && !CheckpointSave.Writing && !Singularity.Active && !SaveGame.IsProcessing && !Game1.game1.IsSaving
        && !Game1.newDay && !Game1.eventUp && !Preferences.Paused;

    internal static void ToggleDepositMark(string remove=null)
    {
        if(!CanMarkDeposit)return;
        if(remove==null)ToggleDepositItem(Player.CurrentItem);
        else if(autoDepositKinds.Remove(remove))WriteDepositMarks(remove,false);
    }

    private static void ToggleDepositItem(Item item)
    {
        if(!Ordinary(item) || item.specialItem || item is StardewValley.Object obj &&
            (obj.lastInputItem.Value!=null || obj.readyForHarvest.Value || obj.MinutesUntilReady>0))
        {
            Notify("box.auto.unsupported");
            return;
        }
        string id=item.QualifiedItemId;
        bool added=autoDepositKinds.Add(id);
        if(!added)autoDepositKinds.Remove(id);
        WriteDepositMarks(id,added);
    }

    private static void WriteDepositMarks(string id,bool added)
    {
        if(autoDepositKinds.Count==0)Player.modData.Remove(AutoDepositKey);
        else Player.modData[AutoDepositKey]=string.Join("\n",autoDepositKinds.OrderBy(i=>i,StringComparer.Ordinal));
        Notify(added?"box.auto.marked":"box.auto.unmarked",ItemRegistry.GetDataOrErrorItem(id).DisplayName);
    }

    internal static bool DepositMarkInput(Vector2 cursor)
    {
        if(!CanMarkDeposit || Game1.activeClickableMenu==null || !C.BoxMarkKey.JustPressed())return false;
        return ToggleDepositAt(Game1.activeClickableMenu,(int)cursor.X,(int)cursor.Y);
    }

    private static bool ToggleDepositAt(IClickableMenu menu,int x,int y)
    {
        if(!CanMarkDeposit || menu==null || !ReferenceEquals(menu,Game1.activeClickableMenu)
            || menu.GetChildMenu()!=null || Player.CursorSlotItem!=null)return false;
        Item At(InventoryMenu grid,int capacity)
        {
            if(grid?.actualInventory==null)return null;
            int slot=grid.getInventoryPositionOfClick(x,y);
            return slot>=0 && slot<Math.Min(capacity,grid.actualInventory.Count)?grid.actualInventory[slot]:null;
        }
        Item item=null;
        if(menu is GameMenu bag && menu.GetType()==typeof(GameMenu)
            && bag.GetCurrentPage() is InventoryPage page && page.GetType()==typeof(InventoryPage)
            && page.GetChildMenu()==null && ReferenceEquals(page.inventory.actualInventory,Player.Items))
            item=At(page.inventory,Player.MaxItems);
        else if(menu is ItemGrabMenu grab && menu.GetType()==typeof(ItemGrabMenu)
            && grab.heldItem==null && !grab.shippingBin && grab.showReceivingMenu
            && grab.source==ItemGrabMenu.source_chest && grab.context is Chest chest
            && NormalChest(chest,requireUnlocked:false) && chest.GetMutex().IsLockHeld()
            && ReferenceEquals(grab.sourceItem,chest) && ReferenceEquals(grab.ItemsToGrabMenu?.actualInventory,chest.GetItemsForPlayer())
            && Game1.currentLocation.objects.TryGetValue(chest.TileLocation,out var placed) && ReferenceEquals(placed,chest))
        {
            item=At(grab.ItemsToGrabMenu,chest.GetActualCapacity());
            if(item==null && ReferenceEquals(grab.inventory?.actualInventory,Player.Items))
                item=At(grab.inventory,Player.MaxItems);
        }
        if(item==null)return false;
        ToggleDepositItem(item);
        return true;
    }


    private static int AutoDeposit()
    {
        if(!Context.IsWorldReady || !C.BoxAutoDeposit || !BoxAllowed
            || !SessionAccess.Solo || autoDepositKinds.Count==0 || !Ready)return 0;
        return DepositMatching(automatic:true);
    }
}
