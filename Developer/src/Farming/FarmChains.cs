using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Characters;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using Obj = StardewValley.Object;

namespace FishCatchCount
{
    public enum ChainMode { Line, Area, Connected }

    internal static class FarmChains
    {
        private enum Kind { Axe, Mine, Water, Hoe, Grass, Harvest, Fertilize }

        private sealed record Target(Point Tile, object Instance, string Type, int Stage, float State);
        private sealed record Action(Kind Kind, Farmer Player, GameLocation Map, Point Foot, int Facing, Tool Tool, Obj Fertilizer)
        {
            public Target Seed;
            public List<Target> Before;
            public bool Scythe;
            public string FertilizerId;
            public List<Target> Worked;
            public Point? Aim;
            public IEnumerator<Target> Search;
            public readonly List<Target> Planned = new();
            private List<Debris> breakFragments;
            public void TrackFragment(Debris debris)
            {
                if (NativeBreakFragments.IsCosmetic(debris))
                    (breakFragments ??= new()).Add(debris);
            }
            public void TrimFragments()
            {
                if (breakFragments == null) return;
                foreach (var debris in breakFragments)
                    Map.debris.Remove(debris);
                breakFragments.Clear();
            }
        }

        private static readonly Point[] Directions = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };
        private static readonly AccessTools.FieldRef<ResourceClump, Netcode.NetInt> ClumpIndex =
            AccessTools.FieldRefAccess<ResourceClump, Netcode.NetInt>("parentSheetIndex");
        private static readonly AccessTools.FieldRef<Grass, Netcode.NetInt> GrassCount =
            AccessTools.FieldRefAccess<Grass, Netcode.NetInt>("numberOfWeeds");
        private static readonly AccessTools.FieldRef<Grass, Netcode.NetByte> GrassType =
            AccessTools.FieldRefAccess<Grass, Netcode.NetByte>("grassType");
        private static readonly AccessTools.FieldRef<MeleeWeapon, Farmer> LastUser =
            AccessTools.FieldRefAccess<MeleeWeapon, Farmer>("lastUser");
        private static readonly Func<Tool, Vector2, int, Farmer, List<Vector2>> Affected =
            AccessTools.MethodDelegate<Func<Tool, Vector2, int, Farmer, List<Vector2>>>(
                AccessTools.Method(typeof(Tool), "tilesAffected"));
        private const int TargetsPerTick = 64;
        private static Action pending;
        private static (Action Action, Queue<Target> Remaining) work;
        private static bool expanding;
        internal static bool Busy => expanding || pending != null || work.Remaining?.Count > 0;
        private static (GameLocation Map, Point Foot, int Direction, Item Item)? locked;
        private static bool cancelled;
        private static Action preview;
        private static int previewAt;

        internal static void LockAim(Farmer farmer)
        {
            if (!Context.IsMainPlayer) return;
            locked = armed.Ticks > 0 || IsModifierDown()
                ? (farmer.currentLocation, farmer.TilePoint, farmer.FacingDirection, farmer.CurrentItem) : null;
        }

        internal static void Cancel()
        {
            if (!Context.IsMainPlayer) return;
            Reset();
            cancelled = true;
        }
        private static (Item Item, GameLocation Map, int Ticks) armed;

        internal static void Register(Harmony harmony)
        {
            foreach (Type tool in new[] { typeof(Axe), typeof(WateringCan), typeof(Hoe), typeof(Pickaxe) })
                Patch(tool, nameof(Tool.DoFunction), nameof(BeforeTool), nameof(AfterTool));

            Patch(typeof(MeleeWeapon), nameof(MeleeWeapon.DoDamage), nameof(BeforeScythe), nameof(AfterTool));
            Patch(typeof(Crop), nameof(Crop.harvest), nameof(BeforeHarvest), nameof(AfterHarvest));
            Patch(typeof(HoeDirt), nameof(HoeDirt.plant), nameof(BeforePlant), nameof(AfterPlant));

            void Patch(Type type, string original, string prefix, string postfix)
                => harmony.Patch(AccessTools.Method(type, original),
                    prefix: new HarmonyMethod(typeof(FarmChains), prefix),
                    postfix: new HarmonyMethod(typeof(FarmChains), postfix));
        }

        internal static void ObserveInput(ButtonPressedEventArgs e)
        {
            if (!Context.IsMainPlayer) return;
            bool use = e.Button.IsUseToolButton();
            bool action = e.Button.IsActionButton();
            if (!use && !action && e.Button != SButton.MouseLeft)
                return;
            if (Context.IsPlayerFree)
                Reset();
            if (!IsModifierDown())
            {
                armed = default;
                return;
            }
            if (!Context.IsPlayerFree)
                return;

            armed = (Game1.player.CurrentItem, Game1.currentLocation, 240);
            if (!use && !action && e.Button == SButton.MouseLeft
                && (ToolKind(Game1.player.CurrentTool) != null || ModEntry.Config.SmartTools))
            {
                ModEntry.Instance.Helper.Input.Suppress(e.Button);
                Game1.pressUseToolButton();
            }
        }

        private static bool IsModifierDown() => !Preferences.Paused && !RestrictionPolicy.Blocks(RestrictedFeature.Chains) && ModEntry.Config.ChainEnabled && ModEntry.Config.ChainModifier.IsDown();

        internal static void OnToolSelected(Farmer player, Item previous)
        {
            if (armed.Ticks > 0 && armed.Map == player.currentLocation && ReferenceEquals(armed.Item, previous))
                armed.Item = player.CurrentTool;
        }

        internal static bool IsWorkingWith(Farmer player, Item tool)
            => (work.Action is Action running && running.Player == player && ReferenceEquals(running.Tool, tool))
                || (pending is Action queued && queued.Player == player && ReferenceEquals(queued.Tool, tool));

        private static bool ToolAllowed(Tool tool) => tool switch
        {
            Axe => ModEntry.Config.ChainToolAxe,
            Pickaxe => ModEntry.Config.ChainToolPickaxe,
            Hoe => ModEntry.Config.ChainToolHoe,
            WateringCan => ModEntry.Config.ChainToolCan,
            MeleeWeapon weapon when weapon.isScythe() => ModEntry.Config.ChainToolScythe,
            _ => true
        };

        private static Kind? ToolKind(Tool tool) => tool switch
        {
            Axe => Kind.Axe,
            Pickaxe => Kind.Mine,
            WateringCan => Kind.Water,
            Hoe => Kind.Hoe,
            MeleeWeapon weapon when weapon.isScythe() => Kind.Grass,
            _ => null
        };

        private static bool Active(Kind kind)
        {
            ModConfig c = ModEntry.Config;
            return !RestrictionPolicy.Blocks(RestrictedFeature.Chains) && c.ChainEnabled && (kind switch
            {
                Kind.Axe => c.ChainAxe || c.ChainStumps || c.ChainDebris,
                Kind.Mine => c.ChainMine || c.ChainDebris || c.ChainBoulders,
                Kind.Water => c.ChainWater,
                Kind.Hoe => c.ChainHoe,
                Kind.Harvest => c.ChainHarvest,
                Kind.Fertilize => c.ChainFertilize,
                Kind.Grass => c.ChainGrass,
                _ => false
            });
        }

        private static Action Start(Kind kind, Farmer who, GameLocation map, Tool tool = null, Obj fertilizer = null)
        {
            if (cancelled || Preferences.Paused || expanding || !Context.IsWorldReady || !Context.IsMainPlayer || !Active(kind) || !ToolAllowed(tool)
                || who == null || who != Game1.player || map == null || map != who.currentLocation
                || Game1.eventUp || Game1.isFestival() || Game1.activeClickableMenu != null)
                return null;

            // A tool switch can arrive before the next update cancels work for the previous tool.
            if (work.Action != null && !StillApplies(work.Action))
                work = default;
            if (pending != null || work.Action != null)
                return null;

            if (!IsModifierDown() && (armed.Ticks <= 0 || armed.Map != map
                || !ReferenceEquals(armed.Item, who.CurrentItem)))
                return null;

            if (locked is { } aim && aim.Map == map && ReferenceEquals(aim.Item, who.CurrentItem))
                return new Action(kind, who, map, aim.Foot, aim.Direction, tool, fertilizer);
            return new Action(kind, who, map, who.TilePoint, who.FacingDirection, tool, fertilizer);
        }

        private static void BeforeTool(Tool __instance, GameLocation location, int x, int y, int power, Farmer who, out Action __state)
        {
            __state = null;
            var kind = ToolKind(__instance);
            if (kind == null)
                return;
            Action action = Start(kind.Value, who, location, __instance);
            if (action == null)
                return;

            Point origin = new(x / 64, y / 64);
            action.Aim = origin;
            IEnumerable<Point> tiles = kind is Kind.Water or Kind.Hoe && who.toolPower.Value > 0
                ? Affected(__instance, origin.ToVector2(), who.toolPower.Value, who).Select(p => p.ToPoint())
                : new[] { origin };
            action.Before = tiles.Select(tile => Read(action, tile)).Where(t => t != null).ToList();
            if (action.Before.Count > 0)
                __state = action;
        }

        private static void BeforeScythe(MeleeWeapon __instance, GameLocation location, int x, int y, int facingDirection,
            Farmer who, out Action __state)
        {
            __state = null;
            if (!__instance.isScythe())
                return;
            Action action = Start(Kind.Grass, who, location, __instance);
            if (action == null)
                return;

            Vector2 first = Vector2.Zero;
            Vector2 second = Vector2.Zero;
            Rectangle hitbox = __instance.getAreaOfEffect(x, y, facingDirection, ref first, ref second,
                who.GetBoundingBox(), who.FarmerSprite.currentAnimationIndex);
            action.Before = Utility.getListOfTileLocationsForBordersOfNonTileRectangle(hitbox)
                .Distinct()
                .Select(tile => Read(action, tile.ToPoint()))
                .Where(target => target != null)
                .ToList();

            if (action.Before.Count > 0)
                __state = action;
        }

        private static void AfterTool(Action __state)
        {
            if (__state == null || pending != null)
                return;

            __state.Worked = new List<Target>();
            foreach (var before in __state.Before)
            {
                if (__state.Kind == Kind.Hoe && !TryDirt(__state.Map, before.Tile, out _))
                    continue;
                var after = Read(__state, before.Tile);
                if (__state.Kind == Kind.Hoe || after == null || !ReferenceEquals(after.Instance, before.Instance)
                    || after.State != before.State)
                    __state.Worked.Add(before);
            }

            if (__state.Worked.Count > 0)
                Queue(__state, __state.Worked[0]);
        }

        private static void BeforeHarvest(Crop __instance, int xTile, int yTile, HoeDirt soil,
            JunimoHarvester junimoHarvester, bool isForcedScytheHarvest, out Action __state)
        {
            __state = null;
            if (junimoHarvester != null || soil?.Location == null)
                return;
            var scythe = Game1.player.CurrentTool as MeleeWeapon;
            if (scythe?.isScythe() != true || !isForcedScytheHarvest && !Game1.player.UsingTool)
                scythe = null;
            Action action = Start(Kind.Harvest, Game1.player, soil.Location, scythe);
            if (action == null)
                return;

            action.Seed = Read(action, new Point(xTile, yTile));
            action.Scythe = isForcedScytheHarvest || scythe != null;
            if (ReferenceEquals(action.Seed?.Instance, __instance))
                __state = action;
        }

        private static void AfterHarvest(bool __result, Action __state)
        {
            if (__state != null && (__result || ((Crop)__state.Seed.Instance).dayOfCurrentPhase.Value != __state.Seed.State))
                Queue(__state, __state.Seed);
        }

        private static void BeforePlant(HoeDirt __instance, string itemId, Farmer who, bool isFertilizer, out Action __state)
        {
            __state = null;
            if (!isFertilizer || who?.ActiveObject is not Obj item || (item.ItemId != itemId && item.QualifiedItemId != itemId))
                return;
            Action action = Start(Kind.Fertilize, who, __instance.Location, fertilizer: item);
            if (action == null)
                return;

            action.Seed = Read(action, __instance.Tile.ToPoint());
            action.FertilizerId = itemId;
            if (ReferenceEquals(action.Seed?.Instance, __instance))
                __state = action;
        }

        private static void AfterPlant(bool __result, Action __state)
        {
            if (__result && __state != null)
                Queue(__state, __state.Seed);
        }

        private static void Queue(Action action, Target seed)
        {
            if (pending != null)
                return;
            action.Seed = seed;
            pending = action;
            armed = default;
        }

        internal static void Reset()
        {
            pending = null;
            locked = null;
            cancelled = false;
            preview = null;
            work = default;
            armed = default;
        }

        internal static void Update()
        {
            if (!Context.IsMainPlayer) return;
            if (armed.Ticks > 0)
                armed.Ticks--;
            if (Context.IsWorldReady && !Game1.player.UsingTool && armed.Ticks == 0)
            {
                locked = null;
                if (!Preferences.Paused) cancelled = false;
            }

            Action action = work.Action ?? pending;
            pending = null;
            if (action == null)
                return;
            if (!StillApplies(action))
            {
                work = default;
                return;
            }

            expanding = true;
            bool trackingFragments = false;
            try
            {
                if (work.Action == null)
                {
                    if (!AdvancePlan(action))
                    {
                        pending = action;
                        return;
                    }
                    var targets = FinishNativeHits(action).Concat(action.Planned);
                    if (ModEntry.Config.ChainCap > 0)
                        targets = targets.Take(ModEntry.Config.ChainCap);
                    work = (action, new Queue<Target>(targets));
                }

                // Track only the expanded tool calls in this tick. The vanilla
                // initiating swing and later falling-tree updates are left alone.
                if (ModEntry.Config.ChainReduceBreakFragments && action.Kind is (Kind.Axe or Kind.Mine or Kind.Grass))
                {
                    action.Map.debris.OnValueAdded += action.TrackFragment;
                    trackingFragments = true;
                }

                for (int i = 0; i < TargetsPerTick && work.Remaining.Count > 0; i++)
                {
                    if (Game1.activeClickableMenu != null || Game1.currentLocation != action.Map || !CanContinue(action))
                    {
                        work.Remaining.Clear();
                        break;
                    }

                    Target target = work.Remaining.Dequeue();
                    Target current = Read(action, target.Tile);
                    if (current != null && ReferenceEquals(current.Instance, target.Instance) && Matches(action, current))
                        Apply(action, current);
                }

                if (work.Remaining.Count == 0)
                    work = default;
            }
            catch (Exception ex)
            {
                work = default;
                ModEntry.Instance.Monitor.Log($"连锁操作中止：{ex}", LogLevel.Warn);
            }
            finally
            {
                expanding = false;
                if (trackingFragments)
                {
                    action.Map.debris.OnValueAdded -= action.TrackFragment;
                    action.TrimFragments();
                }
            }
        }

        private static bool StillApplies(Action action)
            => Context.IsWorldReady && Context.IsMainPlayer && Active(action.Kind) && ToolAllowed(action.Tool)
                && Game1.player == action.Player && Game1.currentLocation == action.Map
                && Game1.activeClickableMenu == null && !Game1.eventUp && !Game1.newDay
                && (action.Tool == null || action.Player.CurrentTool == action.Tool);

        private static IEnumerable<Target> FinishNativeHits(Action action)
        {
            if (action.Kind is not (Kind.Axe or Kind.Mine or Kind.Grass) || action.Worked == null)
                yield break;

            ModConfig config = ModEntry.Config;
            HashSet<Point> rectangle = config.ChainShape == ChainMode.Area
                ? ForwardArea(action.Foot, action.Facing, config.ChainWidth, config.ChainDepth).ToHashSet() : null;
            foreach (Target seed in action.Worked.DistinctBy(hit => hit.Tile))
            {
                if (rectangle != null && !rectangle.Contains(seed.Tile))
                    continue;
                var current = Read(action, seed.Tile);
                if (current != null && ReferenceEquals(current.Instance, seed.Instance)
                    && current.Type == seed.Type && Matches(action, current))
                    yield return current;
            }
        }

        private static bool AdvancePlan(Action action)
        {
            action.Search ??= EnumerateTargets(action).GetEnumerator();
            // Keep large fields responsive, including when previewing an unlimited connected chain.
            for (int i = 0; i < 192; i++)
            {
                if (!action.Search.MoveNext())
                {
                    action.Search.Dispose();
                    return true;
                }
                action.Planned.Add(action.Search.Current);
            }
            return false;
        }

        private static List<Target> Plan(Action action) => EnumerateTargets(action).ToList();

        private static IEnumerable<Target> EnumerateTargets(Action action)
        {
            ModConfig cfg = ModEntry.Config;
            if (!Matches(action, action.Seed)) yield break;
            Point origin = action.Aim is Point aim && action.Seed.Instance is ResourceClump clump && clump.occupiesTile(aim.X, aim.Y)
                ? aim : action.Seed.Tile;
            int limit = cfg.ChainShape == ChainMode.Connected ? cfg.ChainConnectedLimit : cfg.ChainMaxTargets;
            int gap = cfg.ChainShape == ChainMode.Connected ? cfg.ChainConnectedGap : cfg.ChainGap;
            int cap = cfg.ChainCap;
            foreach (Point tile in Walk(action.Foot, origin, action.Facing, cfg.ChainShape, gap,
                cfg.ChainRadius, cfg.ChainWidth, cfg.ChainDepth, limit,
                tile => Candidate(tile) is Target target && Matches(action, target),
                tile => IsGap(action.Map, tile),
                tile => Candidate(tile)?.Tile ?? tile))
            {
                Target target = Read(action, tile);
                if (target != null && action.Worked?.Any(done => done.Tile == target.Tile) != true)
                {
                    yield return target;
                    if (cap > 0 && --cap == 0) yield break;
                }
            }

            Target Candidate(Point tile)
            {
                Target actual = Read(action, tile);
                if (actual != null || cfg.ChainShape == ChainMode.Area)
                    return actual;
                return action.Worked?.FirstOrDefault(done => done.Tile == tile
                    || done.Instance is ResourceClump clump && clump.occupiesTile(tile.X, tile.Y));
            }
        }

        internal static IEnumerable<Point> ForwardArea(Point foot, int facing, int width, int depth)
        {
            Point f = Directions[Math.Clamp(facing, 0, 3)];
            Point side = new(-f.Y, f.X);
            for (int row = 1; row <= depth; row++)
                for (int column = -width / 2; column < width - width / 2; column++)
                    yield return foot + new Point(f.X * row + side.X * column, f.Y * row + side.Y * column);
        }

        internal static List<Point> FindTargets(Point foot, Point origin, int facing, ChainMode mode, int gap, int radius,
            int width, int depth, int limit, Func<Point, bool> matches, Func<Point, bool> traversable, Func<Point, Point> canonical)
            => Walk(foot, origin, facing, mode, gap, radius, width, depth, limit, matches, traversable, canonical).ToList();

        private static IEnumerable<Point> Walk(Point foot, Point origin, int facing, ChainMode mode, int gap, int radius,
            int width, int depth, int limit, Func<Point, bool> matches, Func<Point, bool> traversable, Func<Point, Point> canonical)
        {
            int count = 0;
            var targets = new HashSet<Point> { canonical(origin) };
            bool Add(Point p)
            {
                if (!targets.Add(canonical(p))) return false;
                count++;
                return true;
            }

            if (mode == ChainMode.Area)
            {
                foreach (Point cell in ForwardArea(foot, facing, width, depth))
                    if (matches(cell))
                        if (Add(cell)) yield return cell;
                yield break;
            }

            if (mode == ChainMode.Line)
            {
                Point delta = Directions[Math.Clamp(facing, 0, 3)];
                Point cell = origin;
                int empty = 0;
                for (int distance = 1; distance <= radius && count < limit; distance++)
                {
                    cell += delta;
                    if (matches(cell))
                    {
                        if (Add(cell)) yield return cell;
                        empty = 0;
                    }
                    else if (!traversable(cell) || ++empty > gap)
                        break;
                }
                yield break;
            }

            if (limit <= 0)
                limit = int.MaxValue;

            var seen = new HashSet<Point> { origin };
            var queue = new Queue<Point>();
            queue.Enqueue(origin);
            while (queue.Count > 0 && count < limit)
            {
                Point from = queue.Dequeue();
                foreach (Point delta in Directions)
                {
                    Point cell = from;
                    for (int empty = 0; empty <= gap; empty++)
                    {
                        cell += delta;
                        if (matches(cell))
                        {
                            if (seen.Add(cell))
                            {
                                if (Add(cell)) yield return cell;
                                queue.Enqueue(cell);
                            }
                            break;
                        }
                        if (!traversable(cell))
                            break;
                    }
                    if (count >= limit)
                        break;
                }
            }
            yield break;
        }

        private static bool Matches(Action action, Target target)
        {
            ModConfig c = ModEntry.Config;
            if (c.ChainSameKind && (target.Type != action.Seed.Type || action.Kind == Kind.Axe && target.Stage != action.Seed.Stage))
                return false;
            if (action.Kind != Kind.Axe)
                return true;
            if (!c.ChainCrossGroups && target.Type.Split('/')[0] != action.Seed.Type.Split('/')[0])
                return false;
            if (target.Instance is FruitTree fruit && !fruit.stump.Value)
            {
                if (c.ProtectFruitTrees && (target.Type != action.Seed.Type || target.Stage != action.Seed.Stage))
                    return false;
                if (c.ProtectYoungTrees && target.Stage < 4 || c.ProtectFruitingTrees && fruit.fruit.Count > 0)
                    return false;
            }
            if (target.Instance is Tree tree && !tree.stump.Value
                && (c.ProtectYoungTrees && target.Stage < 5 || c.ProtectTappers && tree.tapped.Value))
                return false;
            return true;
        }

        private static Target Read(Action action, Point point)
        {
            GameLocation location = action.Map;
            Vector2 tile = point.ToVector2();
            if (!location.isTileOnMap(tile))
                return null;

            location.objects.TryGetValue(tile, out Obj obj);
            location.terrainFeatures.TryGetValue(tile, out var feature);
            ModConfig cfg = ModEntry.Config;
            switch (action.Kind)
            {
                case Kind.Axe:
                    if (cfg.ChainDebris && obj?.IsTwig() == true)
                        return new Target(point, obj, "Twig/" + obj.QualifiedItemId, -1, obj.MinutesUntilReady);
                    if (feature is Tree tree && !tree.falling.Value && tree.health.Value > 0
                        && (tree.stump.Value ? cfg.ChainStumps : cfg.ChainAxe && TreeStage(tree.growthStage.Value, 5)))
                        return new Target(point, tree, (tree.stump.Value ? "Stump/" : "Tree/") + tree.treeType.Value,
                            tree.growthStage.Value, tree.health.Value);
                    if (feature is FruitTree fruit && !fruit.falling.Value && fruit.health.Value > 0
                        && (fruit.stump.Value ? cfg.ChainStumps : cfg.ChainAxe && TreeStage(fruit.growthStage.Value, 4)))
                        return new Target(point, fruit, (fruit.stump.Value ? "FruitStump/" : "FruitTree/") + fruit.treeId.Value,
                            fruit.growthStage.Value, fruit.health.Value);
                    return cfg.ChainStumps ? FindClump(location, point, true) : null;

                case Kind.Mine:
                    if (obj?.IsBreakableStone() == true && (obj.ItemId is "343" or "450" ? cfg.ChainDebris : cfg.ChainMine))
                        return new Target(point, obj, obj.QualifiedItemId, -1, obj.MinutesUntilReady);
                    return cfg.ChainBoulders ? FindClump(location, point, false) : null;

                case Kind.Grass:
                    if (feature is Grass grass && GrassCount(grass).Value > 0)
                        return new Target(point, grass, "Grass/" + GrassType(grass).Value, -1, GrassCount(grass).Value);
                    if (obj?.IsWeeds() == true)
                        return new Target(point, obj, obj.QualifiedItemId, -1, 1);
                    return null;

                case Kind.Hoe:
                    return CanTill(location, point) ? new Target(point, null, "Soil", -1, 0) : null;
            }

            if (feature is not HoeDirt dirt || !MatchesCropStage(dirt))
                return null;

            string cropKind = dirt.crop == null ? "Soil" : dirt.crop.netSeedIndex.Value + "/" + dirt.crop.indexOfHarvest.Value;
            return action.Kind switch
            {
                Kind.Water when dirt.state.Value == 0 => new Target(point, dirt, cropKind, -1, 0),
                Kind.Fertilize when string.IsNullOrEmpty(dirt.fertilizer.Value) => new Target(point, dirt, cropKind, -1, 0),
                Kind.Harvest when dirt.crop is Crop crop && !crop.forageCrop.Value && dirt.readyForHarvest() =>
                    new Target(point, crop, cropKind, crop.currentPhase.Value, crop.dayOfCurrentPhase.Value),
                _ => null
            };
        }

        private static Target FindClump(GameLocation map, Point tile, bool wood)
        {
            foreach (ResourceClump clump in map.resourceClumps)
            {
                int id = ResourceClumpId(clump);
                bool supported = wood
                    ? id == ResourceClump.stumpIndex || id == ResourceClump.hollowLogIndex
                    : id == ResourceClump.boulderIndex || id == ResourceClump.meteoriteIndex || id == ResourceClump.quarryBoulderIndex;
                if (supported && clump.health.Value > 0 && clump.occupiesTile(tile.X, tile.Y))
                    return new Target(clump.Tile.ToPoint(), clump, "Clump/" + id, -1, clump.health.Value);
            }
            return null;
        }

        private static bool TreeStage(int stage, int mature)
        {
            int filter = ModEntry.Config.ChainTreeStage;
            return filter == -2 || (filter == -1 ? stage >= mature : stage == filter);
        }

        private static bool MatchesCropStage(HoeDirt dirt)
        {
            int stage = ModEntry.Config.ChainCropStage;
            return stage == -2 || (stage == -1 ? dirt.readyForHarvest() : dirt.crop?.currentPhase.Value == stage);
        }

        private static bool TryDirt(GameLocation location, Point tile, out HoeDirt dirt)
        {
            location.terrainFeatures.TryGetValue(tile.ToVector2(), out var feature);
            dirt = feature as HoeDirt;
            return dirt != null;
        }

        private static bool IsGap(GameLocation map, Point point)
        {
            Vector2 tile = point.ToVector2();
            return map.isTileOnMap(tile) && map.isTilePassable(tile) && !map.isWaterTile(point.X, point.Y)
                && !map.objects.ContainsKey(tile)
                && !map.resourceClumps.Any(clump => clump.occupiesTile(point.X, point.Y))
                && (!map.terrainFeatures.TryGetValue(tile, out var feature)
                    || feature is HoeDirt or Flooring || feature.isPassable(null))
                && map.isCollidingWithWarpOrDoor(new Rectangle(point.X * 64 + 8, point.Y * 64 + 8, 48, 48), Game1.player) == null
                && map.doesTileHaveProperty(point.X, point.Y, "TouchAction", "Back") == null;
        }

        internal static int ResourceClumpId(ResourceClump clump) => ClumpIndex(clump).Value;

        internal static bool CanTill(GameLocation map, Point point)
        {
            Vector2 tile = point.ToVector2();
            return map.isTileOnMap(tile) && map.isTilePassable(tile)
                && map.doesTileHaveProperty(point.X, point.Y, "Diggable", "Back") != null
                && !map.terrainFeatures.ContainsKey(tile)
                && !map.IsTileOccupiedBy(tile, CollisionMask.All, CollisionMask.None, false)
                && !map.isWaterTile(point.X, point.Y);
        }

        private static bool CanContinue(Action action)
        {
            Farmer player = action.Player;
            if (player.health <= 0)
                return false;
            if (action.Kind == Kind.Fertilize)
                return ReferenceEquals(player.ActiveObject, action.Fertilizer) && action.Fertilizer.Stack > 0;
            if (action.Tool is WateringCan can && can.WaterLeft <= ModEntry.Config.ChainWaterReserve && !can.IsBottomless)
                return false;
            if (action.Tool == null || action.Tool is MeleeWeapon || action.Tool.IsEfficient)
                return true;

            int skill = action.Kind == Kind.Axe ? player.ForagingLevel
                : action.Kind == Kind.Mine ? player.MiningLevel : player.FarmingLevel;
            return player.Stamina > ModEntry.Config.ChainStaminaReserve + Math.Max(0f, 2f - skill * .1f);
        }

        private static void Apply(Action action, Target target)
        {
            Point tile = target.Tile;
            Vector2 vector = tile.ToVector2();
            if (action.Kind == Kind.Fertilize)
            {
                if (TryDirt(action.Map, tile, out var soil) && soil.plant(action.FertilizerId, action.Player, true))
                    action.Player.reduceActiveItemByOne();
                return;
            }

            if (action.Kind == Kind.Harvest)
            {
                if (TryDirt(action.Map, tile, out var soil))
                {
                    if (action.Scythe)
                    {
                        if (soil.crop.harvest(tile.X, tile.Y, soil, null, true))
                            soil.destroyCrop(false);
                    }
                    else
                        soil.performUseAction(vector);
                }
                return;
            }

            if (action.Kind == Kind.Grass)
            {
                var scythe = (MeleeWeapon)action.Tool;
                LastUser(scythe) = action.Player;
                if (target.Instance is Grass grass)
                {
                    for (int i = 0; i < 4 && GrassCount(grass).Value > 0; i++)
                        if (grass.performToolAction(scythe, 0, vector))
                        {
                            action.Map.terrainFeatures.Remove(vector);
                            break;
                        }
                }
                else if (((Obj)target.Instance).performToolAction(scythe))
                    action.Map.objects.Remove(vector);
                return;
            }

            int oldPower = action.Player.toolPower.Value;
            action.Player.toolPower.Value = 0;
            try
            {
                int power = action.Kind is Kind.Axe or Kind.Hoe ? 1 : 0;
                int swings = action.Kind is Kind.Axe or Kind.Mine ? 20 : 1;
                Target current = target;
                for (int i = 0; i < swings && CanContinue(action); i++)
                {
                    action.Tool.DoFunction(action.Map, tile.X * 64 + 32, tile.Y * 64 + 32, power, action.Player);
                    Target after = Read(action, tile);
                    if (after == null || current.Type != after.Type || !ReferenceEquals(current.Instance, after.Instance))
                        break;
                    if (after.State == current.State)
                        break;
                    current = after;
                }
            }
            finally
            {
                action.Player.toolPower.Value = oldPower;
            }
        }

        internal static void DrawPreview(RenderedWorldEventArgs e)
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer || !IsModifierDown()
                || Game1.activeClickableMenu != null || Game1.eventUp || Game1.fadeToBlack || Game1.isFestival())
                return;
            Farmer player = Game1.player;
            GameLocation map = player.currentLocation;
            var pointer = ModEntry.Instance.Helper.Input.GetCursorPosition();
            Point cursor = pointer.GrabTile.ToPoint();
            Point foot = player.TilePoint;
            if (locked is { } lockedAim && player.UsingTool && lockedAim.Map == map)
                foot = lockedAim.Foot;
            Point front = foot + Directions[ToolMotion.PreviewFacing(player, pointer.AbsolutePixels)];
            if (Math.Max(Math.Abs(cursor.X - foot.X), Math.Abs(cursor.Y - foot.Y)) > 2)
                cursor = front;
            Action action = PreviewAction(player, map, foot, cursor, front, pointer.AbsolutePixels);
            if (action == null)
                return;

            if (ModEntry.Config.ChainShape == ChainMode.Area)
                foreach (var tile in ForwardArea(foot, action.Facing, ModEntry.Config.ChainWidth, ModEntry.Config.ChainDepth))
                    if (map.isTileOnMap(tile.ToVector2()))
                        DrawTile(e.SpriteBatch, tile, new Color(240, 220, 158) * .55f);

            if (ModEntry.Config.ChainShape == ChainMode.Line)
                foreach (var tile in ForwardArea(action.Seed?.Tile ?? cursor, action.Facing, 1, ModEntry.Config.ChainRadius))
                    if (map.isTileOnMap(tile.ToVector2()))
                        DrawTile(e.SpriteBatch, tile, new Color(240, 220, 158) * .55f);

            if (action.Seed == null)
                return;
            Color green = new(51, 233, 65);
            DrawTile(e.SpriteBatch, action.Seed.Tile, action.Kind == Kind.Harvest ? green : new Color(252, 185, 46), true);
            if (preview == null || preview.Kind != action.Kind || preview.Map != map || preview.Facing != action.Facing
                || preview.Foot != foot || preview.Tool != action.Tool || preview.Seed != action.Seed || preview.Aim != action.Aim
                || preview.Search == null && Game1.ticks - previewAt > 12)
                preview = action;
            if (preview.Search != null || preview == action)
            {
                if (AdvancePlan(preview))
                {
                    preview.Search = null;
                    previewAt = Game1.ticks;
                }
            }
            var cfg = ModEntry.Config;
            bool risk = false;
            foreach (Target tile in preview.Planned)
            {
                bool tree = tile.Instance is FruitTree || tile.Instance is Tree t && !t.stump.Value;
                risk |= tree;
                DrawTile(e.SpriteBatch, tile.Tile, tree ? Color.OrangeRed : green, true);
            }
            if (!cfg.ChainShowCost) return;
            string T(string key) => ModEntry.Instance.Helper.Translation.Get("chain." + key);
            int n = preview.Planned.Count;
            string text = $"{T("extra")} {n}{(preview.Search != null ? "+" : "")}";
            if (action.Tool is WateringCan water && !water.IsBottomless)
                text += $"   {T("water-left")} {water.WaterLeft} (-{n}, ≥{cfg.ChainWaterReserve})";
            if (action.Kind == Kind.Fertilize)
                text += $"   {T("stock")} {action.Fertilizer.Stack} (-{n})";
            if (action.Tool != null && action.Tool is not MeleeWeapon && !action.Tool.IsEfficient)
            {
                int skill = action.Kind == Kind.Axe ? player.ForagingLevel : action.Kind == Kind.Mine ? player.MiningLevel : player.FarmingLevel;
                text += $"   {T("energy")} ~{n * Math.Max(0, 2f - skill * .1f):0.#}{(action.Kind is Kind.Mine or Kind.Axe ? "+" : "")}";
            }
            if (risk || !Matches(action, action.Seed)) text += "   " + T(risk ? "risk" : "protected");
            FieldGuide.Caption(e.SpriteBatch, text, 54);
        }

        private static Action PreviewAction(Farmer player, GameLocation map, Point foot, Point cursor, Point front, Vector2 pixel)
        {
            int facing = locked is { } aim && aim.Map == map && player.UsingTool ? aim.Direction : ToolMotion.PreviewFacing(player, pixel);
            front = foot + Directions[Math.Clamp(facing, 0, 3)];
            if (Active(Kind.Harvest))
            {
                var harvest = new Action(Kind.Harvest, player, map, foot, facing, null, null);
                harvest.Seed = Read(harvest, cursor);
                if (harvest.Seed != null)
                    return harvest;
            }

            Tool tool = SmartToolSelection.PreviewTool(player, pixel);
            Kind kind = ToolKind(tool) ?? (player.ActiveObject?.Category == Obj.fertilizerCategory ? Kind.Fertilize : Kind.Harvest);
            if (!Active(kind) || !ToolAllowed(tool))
                return null;
            var action = new Action(kind, player, map, foot, facing, tool, player.ActiveObject);
            action.Aim = cursor;
            action.Seed = Read(action, cursor) ?? Read(action, front);
            return action;
        }

        private static void DrawTile(SpriteBatch b, Point point, Color color, bool target = false)
        {
            int x = point.X * 64 - Game1.viewport.X;
            int y = point.Y * 64 - Game1.viewport.Y;
            if (x < -64 || y < -64 || x >= Game1.viewport.Width || y >= Game1.viewport.Height)
                return;
            int border = target ? 4 : 2;
            b.Draw(Game1.fadeToBlackRect, new Rectangle(x + 3, y + 3, 58, 58), color * (target ? .54f : .16f));
            b.Draw(Game1.fadeToBlackRect, new Rectangle(x + 3, y + 3, 58, border), color);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(x + 3, y + 61 - border, 58, border), color);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(x + 3, y + 3 + border, border, 58 - 2 * border), color);
            b.Draw(Game1.fadeToBlackRect, new Rectangle(x + 61 - border, y + 3 + border, border, 58 - 2 * border), color);
        }
    }
}


