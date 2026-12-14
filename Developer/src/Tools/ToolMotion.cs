using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Tools;

namespace FishCatchCount
{
    internal static class ToolMotion
    {
        private sealed record Use(Farmer Farmer, GameLocation Location, Tool Tool, Vector2 Origin)
        {
            public bool Drift;
            public int Frame = -1, QuietTicks, ReleasedTicks, PendingFacing = -1;
            public bool SentRelease;
        }
        private static readonly PerScreen<Use> activeUse = new();

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(Farmer), "performBeginUsingTool"),
                prefix: new HarmonyMethod(typeof(ToolMotion), nameof(BeforeAnimation)) { priority = Priority.Last });
            harmony.Patch(AccessTools.Method(typeof(Game1), nameof(Game1.pressUseToolButton)),
                prefix: new HarmonyMethod(typeof(ToolMotion), nameof(BeforeClick)));
        }

        private static bool CanFace => ModEntry.Config.CursorFacing && !RestrictionPolicy.Blocks(RestrictedFeature.MouseFacing)
            && Game1.wasMouseVisibleThisFrame && Game1.didPlayerJustLeftClick(true);

        private static void BeforeClick()
        {
            if (!Context.IsPlayerFree || !CanFace || !CanUseHere(Game1.player) || Game1.player.UsingTool
                || Game1.player.CurrentTool is FishingRod rod && rod.inUse())
                return;
            var click = new Vector2(Game1.getOldMouseX() + Game1.viewport.X, Game1.getOldMouseY() + Game1.viewport.Y);
            Face(Game1.player, click);
        }

        private static void BeforeAnimation(Farmer __instance)
        {
            if (!CanUseHere(__instance) || __instance != Game1.player)
                return;

            Tool tool = __instance.CurrentTool;
            if (CanFace && tool is Axe or Pickaxe or Hoe or WateringCan or Pan or MeleeWeapon)
                Face(__instance, __instance.lastClick);
            FarmChains.LockAim(__instance);
            bool drift = AllowsMovement(tool);
            // Track cleanup independently of the two toggles. Disabling a feature mid-use
            // must not lose the final animation callback or the original inventory slot.
            activeUse.Value = drift || SmartToolSelection.Switching && tool is Axe or Pickaxe or Hoe or WateringCan or MeleeWeapon
                ? new Use(__instance, __instance.currentLocation, tool, __instance.Position) { Drift = drift } : null;
        }

        private static bool CanUseHere(Farmer player)
            => Context.IsWorldReady && player != null && player.health > 0
                && Game1.activeClickableMenu == null && !Game1.eventUp && !Game1.isFestival() && !Game1.fadeToBlack
                && !player.isRidingHorse() && !player.swimming.Value && !player.IsSitting();

        private static bool AllowsMovement(Tool tool)
        {
            if (Preferences.Paused || RestrictionPolicy.Blocks(RestrictedFeature.ToolMovement))
                return false;
            return tool switch
            {
                MeleeWeapon weapon when !weapon.isScythe() => ModEntry.Config.WeaponDrift,
                Axe or Pickaxe or Hoe or WateringCan or Pan or MeleeWeapon => ModEntry.Config.ToolDrift,
                _ => false
            };
        }

        internal static int PreviewFacing(Farmer farmer, Vector2 pixel)
        {
            var delta = pixel - farmer.GetBoundingBox().Center.ToVector2();
            return ModEntry.Config.CursorFacing && !RestrictionPolicy.Blocks(RestrictedFeature.MouseFacing)
                && pixel != Vector2.Zero && delta.LengthSquared() >= 36f && CanUseHere(farmer)
                && (!Game1.options.gamepadControls || Game1.wasMouseVisibleThisFrame)
                ? Direction(delta) : farmer.FacingDirection;
        }

        private static void Face(Farmer farmer, Vector2 click)
        {
            if (click == Vector2.Zero)
                return;
            Vector2 delta = click - farmer.GetBoundingBox().Center.ToVector2();
            if (delta.LengthSquared() >= 36f)
                farmer.faceDirection(Direction(delta));
        }

        internal static int Direction(Vector2 delta)
            => Math.Abs(delta.X) > Math.Abs(delta.Y) ? (delta.X > 0 ? 1 : 3) : (delta.Y > 0 ? 2 : 0);

        internal static void Reset() => activeUse.Value = null;

        internal static void StopDrift()
        {
            if (activeUse.Value is Use use) use.Drift = false;
        }

        private static bool Held()
        {
            var input = ModEntry.Instance.Helper.Input;
            if (input.IsDown(SButton.ControllerX)) return true;
            foreach (var key in Game1.options.useToolButton)
                if (key.mouseLeft && input.IsDown(SButton.MouseLeft) || key.mouseRight && input.IsDown(SButton.MouseRight))
                    return true;
            return Game1.isOneOfTheseKeysDown(Game1.input.GetKeyboardState(), Game1.options.useToolButton);
        }

        private static bool RecoverInterrupted(Use use)
        {
            var p = use.Farmer;
            if (use.Tool is not (Axe or Pickaxe or WateringCan or Hoe or MeleeWeapon)
                || p.CanMove || p.isEating || p.usingSlingshot || p.freezePause > 0 || Game1.freezeControls
                || p.controller != null || Game1.currentMinigame != null || Game1.newDay || Game1.locationRequest != null)
                return false;

            int frame = p.FarmerSprite.CurrentFrame;
            use.QuietTicks = use.Frame == frame ? use.QuietTicks + 1 : 0;
            use.Frame = frame;
            bool held = Held();
            use.ReleasedTicks = held ? 0 : use.ReleasedTicks + 1;
            if (p.canReleaseTool && !use.SentRelease)
            {
                // An actual held charge can stay on one frame indefinitely.
                use.QuietTicks = 0; // A long charge isn't time spent stuck in the subsequent swing.
                if (held || use.ReleasedTicks < 6) return false;
                use.SentRelease = true;
                p.EndUsingTool();
                return true;
            }
            // Do not replay DoFunction or clear global freeze flags. Only unwind a stalled
            // native tool animation owned by this exact farmer, map and tool.
            if (use.QuietTicks < (p.FarmerSprite.CurrentAnimation == null ? 18 : 90)) return false;
            if (held && use.Tool is Hoe or WateringCan) return false;
            p.canReleaseTool = false;
            p.toolPower.Value = 0;
            p.toolHold.Value = 0;
            Farmer.canMoveNow(p);
            p.FarmerSprite.CurrentAnimation = null;
            p.FarmerSprite.StopAnimation();
            Reset();
            return true;
        }

        internal static void Update()
        {
            if (activeUse.Value is not Use use)
                return;
            Farmer farmer = use.Farmer;
            if (Context.IsWorldReady && farmer == Game1.player && !farmer.UsingTool && farmer.CanMove
                && farmer.currentLocation == use.Location && use.PendingFacing >= 0 && CanUseHere(farmer)
                && use.Drift && ModEntry.Config.DriftFacing && AllowsMovement(use.Tool))
                farmer.faceDirection(use.PendingFacing);
            if (!Context.IsWorldReady || farmer != Game1.player || !farmer.UsingTool || farmer.currentLocation != use.Location
                || farmer.CurrentTool != use.Tool)
            {
                Reset();
                return;
            }

            if (!CanUseHere(farmer) || Game1.game1.IsSaving || SaveGame.IsProcessing) return;
            if (RecoverInterrupted(use) || !use.Drift || !AllowsMovement(use.Tool) || farmer.CanMove) return;
            // Another movement system may have relocated the farmer. Never snap back to an old origin.
            if (Vector2.DistanceSquared(use.Origin,farmer.Position) > MathF.Pow(ModEntry.Config.DriftLimit + 4, 2))
            {
                StopDrift();
                return;
            }
            var input = ModEntry.Instance.Helper.Input;
            Vector2 direction = new((input.IsDown(SButton.D) ? 1 : 0) - (input.IsDown(SButton.A) ? 1 : 0),
                (input.IsDown(SButton.S) ? 1 : 0) - (input.IsDown(SButton.W) ? 1 : 0));
            Move(use, direction);
        }

        private static void Move(Use use, Vector2 direction)
        {
            if (direction == Vector2.Zero)
                return;
            var farmer = use.Farmer;
            // A mid-swing facing change can replace the five-frame swing with a single
            // idle frame. Keep the native hit and completion callbacks, then turn once.
            if (ModEntry.Config.DriftFacing)
                use.PendingFacing = Direction(direction);

            Vector2 delta = Vector2.Normalize(direction) * (4f * ModEntry.Config.DriftSpeed / 100f);
            Vector2 from = farmer.Position;
            Vector2 to = LimitPosition(use.Origin, from + delta, ModEntry.Config.DriftLimit);
            if (CanStep(farmer, use.Location, from, to))
                farmer.Position = to;
        }

        internal static Vector2 LimitPosition(Vector2 origin, Vector2 candidate, float limit)
        {
            Vector2 offset = candidate - origin;
            return offset.LengthSquared() <= limit * limit ? candidate : origin + Vector2.Normalize(offset) * limit;
        }

        private static bool CanStep(Farmer player, GameLocation location, Vector2 from, Vector2 to)
        {
            Rectangle bounds = player.GetBoundingBox();
            bounds.Offset(to.ToPoint() - from.ToPoint());
            Point tile = new(bounds.Center.X / Game1.tileSize, bounds.Center.Y / Game1.tileSize);
            return location.isTileOnMap(tile.ToVector2()) && !location.isWaterTile(tile.X, tile.Y)
                && location.isCollidingWithWarpOrDoor(bounds, player) == null
                && location.doesTileHaveProperty(tile.X, tile.Y, "TouchAction", "Back") == null
                && !location.isCollidingPosition(bounds, Game1.viewport, true, 0, false, player, false, false, false, true);
        }
    }
}
