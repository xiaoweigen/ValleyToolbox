using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Monsters;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;

namespace FishCatchCount
{
    internal static class SmartToolSelection
    {
        private enum Target { None, Wood, Stone, Grass, DrySoil, DigSite, Monster }
        private sealed record ToolUse(Farmer Player, int OriginalSlot, Item OriginalItem, int ToolSlot, Item Tool);
        private sealed record Click(Monster Enemy, ToolUse Switch)
        {
            public bool Started;
        }

        private static readonly PerScreen<ToolUse> selections = new();
        private static readonly PerScreen<Click> clicks = new();
        private static ToolUse active { get => selections.Value; set => selections.Value = value; }
        private static Click click { get => clicks.Value; set => clicks.Value = value; }

        internal static bool Switching => active != null || click != null;
        internal const string OtherToolModId = "yousv.BetterMovementAndCombat";

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(Farmer), "performBeginUsingTool"),
                prefix: new HarmonyMethod(typeof(SmartToolSelection), nameof(BeforeToolStart)));
            harmony.Patch(AccessTools.Method(typeof(Game1), nameof(Game1.pressUseToolButton)),
                prefix: new HarmonyMethod(typeof(SmartToolSelection), nameof(BeforeUse)),
                finalizer: new HarmonyMethod(typeof(SmartToolSelection), nameof(AfterUse)));
        }

        private static void BeforeUse(out Click __state)
        {
            __state = null;
            if (!Context.IsPlayerFree || !Game1.wasMouseVisibleThisFrame || Game1.fadeToBlack || Game1.eventUp || Game1.isFestival())
                return;

            var mouse = new Vector2(Game1.getOldMouseX() + Game1.viewport.X, Game1.getOldMouseY() + Game1.viewport.Y);
            __state = SelectForUse(Game1.player, mouse);
            if (__state != null)
                click = __state;
        }

        private static Click SelectForUse(Farmer player, Vector2 mouse)
        {
            if (!player.CanMove || player.UsingTool || player.toolPower.Value > 0
                || player.CurrentTool is FishingRod rod && (rod.isFishing || rod.isTimingCast || rod.isCasting || rod.castedButBobberStillInAir))
                return null;

            Update();
            int slot = FindSlot(player, mouse, out Monster enemy);
            if (slot < 0)
                return null;

            ToolUse next = null;
            if (slot != player.CurrentToolIndex)
            {
                Item previous = player.CurrentItem;
                next = new ToolUse(player, active?.OriginalSlot ?? player.CurrentToolIndex,
                    active != null ? active.OriginalItem : previous, slot, player.Items[slot]);
                player.CurrentToolIndex = slot;
                FarmChains.OnToolSelected(player, previous);
                active = next;
            }
            return new Click(enemy, next);
        }

        private static void BeforeToolStart(Farmer __instance)
        {
            if (click == null || __instance != Game1.player)
                return;
            click.Started = true;
            if (click.Enemy != null)
                __instance.faceDirection(__instance.getGeneralDirectionTowards(click.Enemy.GetBoundingBox().Center.ToVector2(), 0, false, true));
        }

        private static void AfterUse(Click __state)
        {
            if (__state == null)
                return;
            click = null;
            if (!__state.Started && __state.Switch != null && ReferenceEquals(active, __state.Switch) && !active.Player.UsingTool)
                Restore();
        }

        internal static void Update()
        {
            if (active == null)
                return;
            Farmer player = active.Player;
            if (!Context.IsWorldReady || player != Game1.player || player.CurrentToolIndex != active.ToolSlot
                || !ReferenceEquals(player.CurrentItem, active.Tool))
            {
                active = null;
                return;
            }
            if (player.CanMove && !player.UsingTool && !FarmChains.IsWorkingWith(player, active.Tool))
                Restore();
        }

        private static void Restore()
        {
            var previous = active;
            active = null;
            if (previous == null || previous.Player.CurrentToolIndex != previous.ToolSlot
                || !ReferenceEquals(previous.Player.CurrentItem, previous.Tool))
                return;

            Farmer player = previous.Player;
            if (previous.OriginalSlot >= 0 && previous.OriginalSlot < player.Items.Count
                && ReferenceEquals(player.Items[previous.OriginalSlot], previous.OriginalItem))
            {
                player.CurrentToolIndex = previous.OriginalSlot;
                FarmChains.OnToolSelected(player, previous.Tool);
                return;
            }
            if (previous.OriginalItem == null)
                return;
            for (int slot = 0; slot < Math.Min(12, player.Items.Count); slot++)
                if (ReferenceEquals(player.Items[slot], previous.OriginalItem))
                {
                    player.CurrentToolIndex = slot;
                    FarmChains.OnToolSelected(player, previous.Tool);
                    break;
                }
        }

        internal static void Reset()
        {
            active = null;
            click = null;
        }

        internal static Tool PreviewTool(Farmer player, Vector2 cursor)
        {
            int slot = Game1.wasMouseVisibleThisFrame ? FindSlot(player, cursor, out _) : -1;
            return slot < 0 ? player.CurrentTool : (Tool)player.Items[slot];
        }

        private static int FindSlot(Farmer player, Vector2 cursor, out Monster enemy)
        {
            enemy = null;
            if (Preferences.Paused || !ModEntry.Config.SmartTools || RestrictionPolicy.Blocks(RestrictedFeature.SmartTools) || player.currentLocation == null)
                return -1;

            if (cursor.X < 0 || cursor.Y < 0)
                return -1;

            enemy = FindEnemy(player, cursor.ToPoint(), out bool danger);
            if (danger && (enemy == null || !ModEntry.Config.SmartCombat))
                return -1;
            if (enemy == null && !Utility.withinRadiusOfPlayer((int)cursor.X, (int)cursor.Y, 1, player))
                return -1;

            Point tile = (cursor / Game1.tileSize).ToPoint();
            Target target = enemy != null ? Target.Monster : Classify(player.currentLocation, tile, ModEntry.Config);
            if (player.ActiveObject != null && (target == Target.DrySoil
                || target == Target.DigSite && !player.currentLocation.objects.ContainsKey(tile.ToVector2())))
                return -1;
            if (target == Target.None)
                return -1;
            if (Fits(player.CurrentTool, target))
                return player.CurrentToolIndex;

            int preferred = ModEntry.Config.PreferredSlot - 1;
            if (preferred >= 0 && preferred < Math.Min(12, player.Items.Count)
                && player.Items[preferred] is Tool pick && Fits(pick, target)
                && (target == Target.Monster || tile != player.TilePoint || pick.CanUseOnStandingTile()))
                return preferred;
            for (int slot = 0; slot < Math.Min(12, player.Items.Count); slot++)
                if (player.Items[slot] is Tool tool && Fits(tool, target)
                    && (target == Target.Monster || tile != player.TilePoint || tool.CanUseOnStandingTile()))
                    return slot;
            return -1;
        }

        private static Monster FindEnemy(Farmer player, Point cursor, out bool danger)
        {
            danger = false;
            Monster nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (var character in player.currentLocation.characters)
            {
                if (character is not Monster monster || monster.Health <= 0 || monster.IsInvisible)
                    continue;
                Rectangle hitbox = monster.GetBoundingBox();
                Point center = hitbox.Center;
                Point playerCenter = player.GetBoundingBox().Center;
                var nearEdge = new Point(Math.Clamp(playerCenter.X, hitbox.Left, Math.Max(hitbox.Left, hitbox.Right - 1)),
                    Math.Clamp(playerCenter.Y, hitbox.Top, Math.Max(hitbox.Top, hitbox.Bottom - 1)));
                if (!Utility.withinRadiusOfPlayer(nearEdge.X, nearEdge.Y, 1, player))
                    continue;

                danger = true;
                int visibleHeight = Math.Max(hitbox.Height, (monster.Sprite?.SpriteHeight ?? 16) * 4);
                int visibleWidth = Math.Max(hitbox.Width, (monster.Sprite?.SpriteWidth ?? 16) * 4);
                var hoverBounds = new Rectangle(center.X - visibleWidth / 2 - 4, hitbox.Bottom - visibleHeight - 4,
                    visibleWidth + 8, visibleHeight + 8);
                float distance = Vector2.DistanceSquared(cursor.ToVector2(), center.ToVector2());
                if (hoverBounds.Contains(cursor) && distance < nearestDistance)
                {
                    nearest = monster;
                    nearestDistance = distance;
                }
            }
            return nearest;
        }

        private static bool Fits(Tool tool, Target target) => target switch
        {
            Target.Wood => tool is Axe,
            Target.Stone => tool is Pickaxe,
            Target.Grass => tool is MeleeWeapon weapon && weapon.isScythe(),
            Target.DrySoil => tool is WateringCan can && (can.WaterLeft > 0 || can.IsBottomless),
            Target.DigSite => tool is Hoe,
            Target.Monster => tool is MeleeWeapon weapon && !weapon.isScythe(),
            _ => false
        };

        private static Target Classify(GameLocation map, Point tile, ModConfig config)
        {
            Vector2 position = tile.ToVector2();
            if (!map.isTileOnMap(position))
                return Target.None;

            if (map.objects.TryGetValue(position, out var obj))
            {
                if (SingularityPacks.Special(obj))
                    return config.SmartPickaxe ? Target.Stone : config.SmartAxe ? Target.Wood : Target.None;
                if (config.SmartAxe && obj.IsTwig())
                    return Target.Wood;
                if (config.SmartPickaxe && obj.IsBreakableStone())
                    return Target.Stone;
                if (config.SmartScythe && obj.IsWeeds())
                    return Target.Grass;
                if (config.SmartHoe && obj.QualifiedItemId is "(O)590" or "(O)SeedSpot")
                    return Target.DigSite;
                return Target.None;
            }

            foreach (ResourceClump clump in map.resourceClumps)
            {
                if (!clump.occupiesTile(tile.X, tile.Y))
                    continue;
                return FarmChains.ResourceClumpId(clump) switch
                {
                    ResourceClump.stumpIndex or ResourceClump.hollowLogIndex when config.SmartAxe => Target.Wood,
                    ResourceClump.boulderIndex or ResourceClump.meteoriteIndex or ResourceClump.quarryBoulderIndex
                        when config.SmartPickaxe => Target.Stone,
                    _ => Target.None
                };
            }

            if (map.terrainFeatures.TryGetValue(position, out var feature))
            {
                return feature switch
                {
                    Tree tree when config.SmartAxe && tree.health.Value > 0 && !tree.falling.Value
                        && (tree.stump.Value || tree.growthStage.Value >= 5 || config.SmartYoungTrees) => Target.Wood,
                    FruitTree tree when config.SmartAxe && tree.health.Value > 0 && !tree.falling.Value
                        && (tree.stump.Value || tree.growthStage.Value >= 4 || config.SmartYoungTrees) => Target.Wood,
                    Grass when config.SmartScythe => Target.Grass,
                    HoeDirt dirt when config.SmartWater && dirt.state.Value == 0 && dirt.crop is { dead.Value: false }
                        && !dirt.readyForHarvest() => Target.DrySoil,
                    _ => Target.None
                };
            }

            return config.SmartHoe && config.SmartBareSoil && FarmChains.CanTill(map, tile)
                ? Target.DigSite : Target.None;
        }
    }
}
