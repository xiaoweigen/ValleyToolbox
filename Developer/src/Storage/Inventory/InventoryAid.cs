using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using Obj = StardewValley.Object;

namespace FishCatchCount;

public partial class ModConfig
{
    public bool BagAuto { get; set; }
    public bool BagGuard { get; set; }
    public bool BagKeepBar { get; set; } = true;
    public bool BoxKeepBar { get; set; } = true;
    public bool BoxDeposit { get; set; }
    public bool BoxAutoDeposit { get; set; }
    public bool BoxWithdrawProtection { get; set; }
    public bool BoxFind { get; set; }
    public int BoxRadius { get; set; } = 6;
    public KeybindList BagSortKey { get; set; } = KeybindList.Parse("LeftControl + O");
    public KeybindList BagGuardKey { get; set; } = KeybindList.Parse("LeftControl + L");
    public KeybindList BoxDepositKey { get; set; } = KeybindList.Parse("LeftControl + K");
    public KeybindList BoxMarkKey { get; set; } = KeybindList.Parse("LeftControl + Y");
    public KeybindList BoxFindKey { get; set; } = KeybindList.Parse("LeftControl + J");
}

internal static partial class InventoryAid
{
    private static ModConfig C => ModEntry.Config;
    private static Farmer Player => Game1.player;
    private const string GuardKey = "local.FishCatchCount/ProtectedKinds";
    private static readonly HashSet<string> protectedKinds = new(StringComparer.Ordinal);
    private static int delay;
    private static bool BagAllowed => !RestrictionPolicy.Blocks(RestrictedFeature.Backpack);
    private static bool BoxAllowed => !RestrictionPolicy.Blocks(RestrictedFeature.Storage);
    internal static void Normalize(ModConfig c)
    {
        c.BoxRadius = Math.Clamp(c.BoxRadius, 1, 16);
        c.BinKey ??= new();
        c.BagSortKey ??= new();
        c.BagGuardKey ??= new();
        c.BoxDepositKey ??= new();
        c.BoxFindKey ??= new();
        c.BoxMarkKey ??= new();
    }

    internal static void Register(IModHelper helper, Harmony harmony)
    {
        RegisterChestWithdrawals(harmony);
        helper.Events.GameLoop.SaveLoaded += (_, _) => LoadGuards();
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => Reset();
        helper.Events.Player.Warped += (_, e) => { if (e.IsLocalPlayer) ClearMarkers(); };
        helper.Events.Player.InventoryChanged += (_, e) =>
        {
            if (!e.IsLocalPlayer || !SessionAccess.Solo) return;
            ObservePickups(e);
            if (C.BagAuto && e.Added.Any() && BagAllowed && !Preferences.Paused)
                Schedule();
        };
        helper.Events.GameLoop.UpdateTicked += (_, _) => Tick();
        helper.Events.GameLoop.OneSecondUpdateTicked += (_, _) => AutoDeposit();
        helper.Events.Display.RenderedWorld += (_, e) => Draw(e.SpriteBatch);
        // Only veto trash requests. Don't change the item's price, metadata or stack rules.
        foreach (var type in new[] { typeof(Item), typeof(Obj) })
        {
            var method = AccessTools.DeclaredMethod(type, nameof(Item.canBeTrashed));
            if (method != null)
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(InventoryAid), nameof(GuardTrash)));
        }
    }

    private static void Reset()
    {
        ResetRecycle();
        protectedKinds.Clear();
        autoDepositKinds.Clear();
        withdrawnKinds.Clear();
        delay = 0;
        ClearMarkers();
    }

    private static void LoadGuards()
    {
        Reset();
        LoadBlacklist();
        LoadDepositMarks();
        LoadChestWithdrawals();
        if (SessionAccess.Solo && Player.modData.TryGetValue(GuardKey, out string raw))
            protectedKinds.UnionWith(raw.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    private static void GuardTrash(Item __instance, ref bool __result)
    {
        if (__result && C?.BagGuard == true && SessionAccess.Solo && BagAllowed && Marked(__instance))
            __result = false;
    }

    internal static IEnumerable<string> Protected => SessionAccess.Solo && BagAllowed ? protectedKinds : Array.Empty<string>();
    internal static bool Marked(Item item) => item != null && protectedKinds.Contains(item.QualifiedItemId);

    private static bool Ready => SessionAccess.Solo && Context.IsPlayerFree && Game1.activeClickableMenu == null
        && !Game1.newDay && !Game1.fadeToBlack && Game1.locationRequest == null && Game1.currentMinigame == null
        && !Game1.eventUp && !Game1.game1.IsSaving && !SaveGame.IsProcessing
        && !CheckpointSave.Writing && !Singularity.Active && !SmartToolSelection.Switching && !FarmChains.Busy
        && !Player.UsingTool && Player.CanMove && Player.CursorSlotItem == null && !Preferences.Paused;

    internal static bool Input()
    {
        if (Game1.activeClickableMenu != null || !Context.IsPlayerFree) return false;
        if (RecycleAllowed && C.BinAuto && C.BinKey.JustPressed()) { ToggleBlacklist(); return true; }
        string op = BagAllowed && C.BagSortKey.JustPressed() ? "sort"
            : BagAllowed && C.BagGuard && C.BagGuardKey.JustPressed() ? "guard"
            : BoxAllowed && C.BoxDeposit && C.BoxDepositKey.JustPressed() ? "deposit"
            : BoxAllowed && C.BoxFind && C.BoxFindKey.JustPressed() ? "find" : null;
        if (op == null) return false;
        Run(op);
        return true;
    }

    internal static void Run(string op, string id = null)
    {
        if (Game1.activeClickableMenu is PainPointMenu) Game1.exitActiveMenu();
        if (!Ready) { Notify(SessionAccess.Solo ? "bag.busy" : "bag.solo"); return; }
        var item = Player.CurrentItem;
        switch (op)
        {
            case "guard" when BagAllowed && C.BagGuard:
                if (id == null && item == null) { Notify("bag.empty"); return; }
                bool added = id == null && protectedKinds.Add(item.QualifiedItemId);
                id ??= item.QualifiedItemId;
                if (!added) protectedKinds.Remove(id);
                if (protectedKinds.Count == 0) Player.modData.Remove(GuardKey);
                else Player.modData[GuardKey] = string.Join("\n", protectedKinds.OrderBy(k => k, StringComparer.Ordinal));
                Notify(added ? "bag.locked" : "bag.unlocked", ItemRegistry.GetDataOrErrorItem(id).DisplayName);
                break;
            case "sort" when BagAllowed:
                Notify(SortBag() ? "bag.sorted" : "bag.unchanged");
                break;
            case "deposit" when BoxAllowed && C.BoxDeposit:
                int moved = Deposit();
                Notify(moved > 0 ? "box.moved" : "box.none", moved);
                break;
            case "find" when BoxAllowed && C.BoxFind:
                id ??= item?.QualifiedItemId;
                ClearMarkers();
                if (id == null) { Notify("bag.empty"); return; }
                int count = Find(id);
                Notify(count > 0 ? "box.found" : "box.missing", count);
                break;
        }
    }

    private static void Notify(string key, object value = null) =>
        Game1.addHUDMessage(new HUDMessage(ModEntry.Instance.Helper.Translation.Get(key, new { value })));

    private static void Schedule() => delay = 36;
    private static void Tick()
    {
        if (markedMap != null && (--life <= 0 || markedMap != Game1.currentLocation || !SessionAccess.Solo || !BoxAllowed || !C.BoxFind))
            ClearMarkers();
        TickRecycle();
        if (delay <= 0) return;
        if (!C.BagAuto || !SessionAccess.Solo || !BagAllowed) { delay = 0; return; }
        // Let the last pickup settle and never rearrange a menu, chained action or borrowed tool.
        if (Ready && --delay == 0) SortBag();
    }

    private static bool Ordinary(Item item) => item?.GetType() == typeof(Obj) && item is Obj o
        && !o.bigCraftable.Value && !o.questItem.Value && o.heldObject.Value == null
        // An unresolved numeric ID can still be a stackable Object with an error sprite.
        && !o.modData.Any() && o.ItemId != null && Game1.objectData.ContainsKey(o.ItemId)
        && o.Stack > 0 && o.maximumStackSize() > 1;

    private static bool Movable(int i, bool keepBar) =>
        i != Player.CurrentToolIndex && (!keepBar || i >= 12)
        && (Player.Items[i] == null || (Ordinary(Player.Items[i]) && !(C.BagGuard && Marked(Player.Items[i]))));

    private static bool SortBag()
    {
        if (!Ready || !BagAllowed) return false;
        var bag = Player.Items;
        var slots = Enumerable.Range(0, Math.Min(Player.MaxItems, bag.Count)).Where(i => Movable(i, C.BagKeepBar)).ToArray();
        var ordered = slots.Select(i => bag[i]).Where(i => i != null).OrderBy(i => i.Category)
            .ThenBy(i => i.DisplayName, StringComparer.CurrentCulture).ThenByDescending(i => i.Quality).ToArray();
        // Move references only. Never clone stacks or clear locked positions.
        if (slots.Take(ordered.Length).Select(i => bag[i]).SequenceEqual(ordered)) return false;
        foreach (int i in slots) if (bag[i] != null) bag[i] = null;
        for (int n = 0; n < ordered.Length; n++) bag[slots[n]] = ordered[n];
        return true;
    }

    private static bool NormalChest(Chest chest,bool requireUnlocked=true) => chest.GetType() == typeof(Chest) && chest.playerChest.Value
        && chest.QualifiedItemId is "(BC)130" or "(BC)232" or "(BC)BigChest" or "(BC)BigStoneChest"
        && !chest.fridge.Value && string.IsNullOrEmpty(chest.globalInventoryId.Value)
        && chest.specialChestType.Value is Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest
        && (!requireUnlocked || !chest.GetMutex().IsLocked());

    private static IEnumerable<(Vector2 Tile, Chest Box)> Nearby(bool automatic=false)
    {
        var center = Player.Tile;
        int radius = automatic ? Math.Min(C.BoxRadius,AutoDepositDistance) : C.BoxRadius;
        // Bounded tile lookup, even on farms containing thousands of objects.
        for (int y = -radius; y <= radius; y++)
            for (int x = -radius; x <= radius; x++)
            {
                if(automatic && Math.Abs(x)+Math.Abs(y)>radius)continue;
                var tile = center + new Vector2(x, y);
                if (Game1.currentLocation.objects.TryGetValue(tile, out Obj obj) && obj is Chest box && NormalChest(box))
                    yield return (tile, box);
            }
    }

    private static int Deposit()
    {
        if (!Ready || !BoxAllowed || !C.BoxDeposit) return 0;
        return DepositMatching(automatic:false);
    }

    private static int DepositMatching(bool automatic)
    {
        int moved = 0;
        var bag = Player.Items;
        var manualReturns = new HashSet<WithdrawnKind>();
        foreach (var (_, box) in Nearby(automatic).OrderBy(pair => Vector2.DistanceSquared(Player.Tile, pair.Tile)))
        {
            var items = box.GetItemsForPlayer();
            for (int i = 0; i < Math.Min(Player.MaxItems, bag.Count); i++)
            {
                var src = bag[i];
                if (src == null || !Movable(i, C.BoxKeepBar)) continue;
                if(automatic && (!autoDepositKinds.Contains(src.QualifiedItemId) || ProtectedFromAutoDeposit(src) || src.specialItem
                    || src is Obj obj && (obj.lastInputItem.Value!=null || obj.readyForHarvest.Value || obj.MinutesUntilReady>0)
                    || C.BinAuto && blacklist.Contains(src.QualifiedItemId)))continue;
                WithdrawnKind returnKey=default;
                bool noteReturn = !automatic && withdrawnKinds.Count>0 && WithdrawnItemKind(src,out returnKey) && withdrawnKinds.Contains(returnKey);
                bool matched = false;
                foreach (var dst in items)
                {
                    if (!Ordinary(dst) || ReferenceEquals(dst, src) || !dst.canStackWith(src)) continue;
                    matched = true;
                    int n = Math.Min(src.Stack, dst.maximumStackSize() - dst.Stack);
                    if (n <= 0) continue;
                    dst.Stack += n;
                    moved += n;
                    if(noteReturn)manualReturns.Add(returnKey);
                    if (n == src.Stack) { bag[i] = null; break; }
                    src.Stack -= n;
                }
                // Only use an empty slot after an exact vanilla stack match in this chest.
                if (!matched || bag[i] == null || items.CountItemStacks() >= box.GetActualCapacity()) continue;
                int empty = items.IndexOf(null);
                if (empty >= 0) items[empty] = src;
                else items.Add(src);
                bag[i] = null;
                moved += src.Stack;
                if(noteReturn)manualReturns.Add(returnKey);
            }
        }
        ReleaseFullyDeposited(manualReturns);
        return moved;
    }

    internal static (string Id, string Label)[] Catalog()
    {
        if (!SessionAccess.Solo || !BoxAllowed || !C.BoxFind) return Array.Empty<(string,string)>();
        return Nearby().SelectMany(pair => pair.Box.GetItemsForPlayer()).Where(item => item != null)
            .GroupBy(item => item.QualifiedItemId)
            .Select(g => (Id:g.Key, Label:$"{g.First().DisplayName} × {g.Sum(item => (long)item.Stack)}"))
            .OrderBy(p => p.Label, StringComparer.CurrentCulture).ToArray();
    }

    private static readonly Dictionary<Vector2, Chest> markers = new();
    private static GameLocation markedMap;
    private static int life;
    private static void ClearMarkers() { markers.Clear(); markedMap = null; life = 0; }

    private static int Find(string id)
    {
        if (!Ready || !BoxAllowed || !C.BoxFind) return 0;
        markedMap = Game1.currentLocation;
        life = 480;
        foreach (var (tile, box) in Nearby())
            if (box.GetItemsForPlayer().Any(item => item?.QualifiedItemId == id)) markers[tile] = box;
        return markers.Count;
    }

    private static void Draw(SpriteBatch batch)
    {
        if (markedMap == null || markedMap != Game1.currentLocation || !SessionAccess.Solo || !C.BoxFind || !BoxAllowed) return;
        foreach (var (tile, box) in markers)
        {
            if (!markedMap.objects.TryGetValue(tile, out Obj obj) || !ReferenceEquals(obj, box)) continue;
            var pos = Game1.GlobalToLocal(Game1.viewport, tile * 64);
            var color = Color.Gold;
            int x = (int)pos.X, y = (int)pos.Y;
            batch.Draw(Game1.staminaRect, new Rectangle(x, y, 64, 64), color * 0.25f);
            for (int i = 0; i < 5; i++)
                batch.Draw(Game1.staminaRect, new Rectangle(x + 18 + i*3, y - 26 + i*3, 28 - i*6, 3), color);
        }
    }
}
