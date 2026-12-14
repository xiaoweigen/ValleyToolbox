using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Inventories;

namespace FishCatchCount;

public partial class ModConfig
{
    public bool BinAuto { get; set; }
    public KeybindList BinKey { get; set; } = KeybindList.Parse("LeftControl + U");
}

internal static partial class InventoryAid
{
    private const string ListKey = "local.FishCatchCount/Blacklist";
    internal const int BinLimit = 36;
    private static readonly HashSet<string> blacklist = new(StringComparer.Ordinal);
    private static readonly Dictionary<Item, int> pickups = new(ReferenceEqualityComparer.Instance);
    private static readonly Dictionary<Item, int> returned = new(ReferenceEqualityComparer.Instance);
    private static int grace;
    private static bool RecycleAllowed => !RestrictionPolicy.Blocks(RestrictedFeature.Recycle);
    private static string BinId => "local.FishCatchCount/Recycle/" + Player.UniqueMultiplayerID;
    // Native save-owned inventory retains the actual objects, including price, quality and preserve data.
    private static Inventory Bin => Player.team.GetOrCreateGlobalInventory(BinId);
    internal static IEnumerable<string> Blacklist => SessionAccess.Solo && RecycleAllowed ? blacklist : Array.Empty<string>();
    internal static IEnumerable<Item> Recoverable => SessionAccess.Solo && RecycleAllowed
        && Player.team.globalInventories.ContainsKey(BinId) ? Bin : Array.Empty<Item>();

    private static void ResetRecycle()
    {
        blacklist.Clear();
        pickups.Clear();
        returned.Clear();
        grace = 0;
    }

    private static void LoadBlacklist()
    {
        if (SessionAccess.Solo && Player.modData.TryGetValue(ListKey, out string raw))
            blacklist.UnionWith(raw.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    internal static void ToggleBlacklist(string remove = null)
    {
        if (Game1.activeClickableMenu is PainPointMenu) Game1.exitActiveMenu();
        if (!Ready || !RecycleAllowed) { Notify(SessionAccess.Solo ? "bag.busy" : "bag.solo"); return; }
        var item = Player.CurrentItem;
        if (remove == null && (item == null || ItemRegistry.GetData(item.QualifiedItemId) is not { IsErrorItem: false })) { Notify("bin.unsupported"); return; }
        string id = remove ?? item.QualifiedItemId;
        bool added = false;
        if (!blacklist.Remove(id))
        {
            if (remove != null) return;
            if (C.BagGuard && Marked(item)) { Notify("bin.guarded"); return; }
            added = blacklist.Add(id);
        }
        SaveList();
        Notify(added ? "bin.added" : "bin.removed", ItemRegistry.GetDataOrErrorItem(id).DisplayName);
    }

    internal static void ConfirmChoices(ISet<string> selected)
    {
        if (Game1.activeClickableMenu is not PainPointMenu || !SessionAccess.Solo || !RecycleAllowed
            || SaveGame.IsProcessing || CheckpointSave.Writing || Singularity.Active) return;
        // Only store identifiers. Choosing a type never creates or removes an inventory item.
        blacklist.RemoveWhere(id => !selected.Contains(id));
        foreach (var id in selected)
            if (ItemRegistry.GetData(id) is { IsErrorItem: false }) blacklist.Add(id);
        SaveList();
    }

    private static void SaveList()
    {
        if (blacklist.Count == 0) Player.modData.Remove(ListKey);
        else Player.modData[ListKey] = string.Join("\n", blacklist.OrderBy(k => k, StringComparer.Ordinal));
    }

    private static bool Eligible(Item item) => item != null && !SingularityPacks.Special(item) && blacklist.Contains(item.QualifiedItemId)
        && !(C.BagGuard && Marked(item)) && !item.modData.Any() && !item.specialItem && item.canBeTrashed()
        && ItemRegistry.GetData(item.QualifiedItemId) is { IsErrorItem: false }
        && item is not StardewValley.Objects.Chest
        && item is not StardewValley.Objects.StorageFurniture
        && (item is not StardewValley.Object obj || (!obj.questItem.Value && obj.heldObject.Value == null
            && obj.lastInputItem.Value == null && !obj.readyForHarvest.Value && obj.MinutesUntilReady <= 0))
        && (item is not Tool || item is StardewValley.Tools.MeleeWeapon weapon && !weapon.isScythe())
        && (item is not Tool || item != Player.CurrentItem);

    private static void ObservePickups(InventoryChangedEventArgs e)
    {
        if (!C.BinAuto || blacklist.Count == 0 || !RecycleAllowed || Preferences.Paused) return;
        foreach (var item in e.Added) Observe(item, 0);
        foreach (var change in e.QuantityChanged)
            if (change.NewSize > change.OldSize) Observe(change.Item, change.OldSize);
    }

    private static void Observe(Item item, int before)
    {
        if (!Eligible(item)) return;
        // Reclaiming also fires InventoryChanged. Preserve exactly the returned quantity.
        if (returned.Remove(item, out int restored)) before = Math.Max(before, restored);
        if (item.Stack > before) pickups.TryAdd(item, before);
    }

    private static void TickRecycle()
    {
        if (grace > 0 && --grace == 0) returned.Clear();
        if (pickups.Count == 0) return;
        if (!SessionAccess.Solo || !C.BinAuto || !RecycleAllowed || Preferences.Paused) { pickups.Clear(); return; }
        if (!Ready) return;
        int total = 0;
        bool full = false;
        foreach (var (item, before) in pickups)
        {
            if (!Eligible(item) || item.Stack <= before) continue;
            int index = Player.Items.IndexOf(item);
            if (index < 0 || !ReferenceEquals(Player.Items[index], item)) continue;
            var bin = Bin;
            int amount = item.Stack - before;
            var target = bin.FirstOrDefault(x => x != null && x.canStackWith(item) && x.maximumStackSize() - x.Stack >= amount);
            if (target == null && bin.Count >= BinLimit) { full = true; continue; }
            if (target != null) target.Stack += amount;
            else if (before == 0) bin.Add(item);
            else
            {
                var extra = item.getOne();
                extra.Stack = amount;
                bin.Add(extra);
            }
            if (before == 0) Player.Items[index] = null;
            else item.Stack = before;
            total += amount;
        }
        pickups.Clear();
        if (total > 0) Notify("bin.sent", total);
        if (full) Notify("bin.full");
    }

    internal static void Recover(Item item)
    {
        if (Game1.activeClickableMenu is PainPointMenu) Game1.exitActiveMenu();
        if (!Ready || !RecycleAllowed) { Notify(SessionAccess.Solo ? "bag.busy" : "bag.solo"); return; }
        if (item == null || !Recoverable.Any(x => ReferenceEquals(x, item))) return;
        var bag = Player.Items;
        int empty = bag.IndexOf(null);
        var targets = bag.Where(x => x != null && x.canStackWith(item) && x.Stack < x.maximumStackSize()).ToArray();
        if ((empty < 0 || empty >= Player.MaxItems) && targets.Sum(x => x.maximumStackSize() - x.Stack) < item.Stack)
        {
            Notify("bin.space");
            return;
        }
        int amount = item.Stack;
        if (!Bin.Remove(item)) return;
        grace = 5;
        int left = amount;
        foreach (var target in targets)
        {
            int n = Math.Min(left, target.maximumStackSize() - target.Stack);
            target.Stack += n;
            returned[target] = target.Stack;
            left -= n;
            if (left == 0) break;
        }
        if (left > 0)
        {
            item.Stack = left;
            returned[item] = left;
            bag[empty] = item;
        }
        Notify("bin.restored", amount);
    }
}
