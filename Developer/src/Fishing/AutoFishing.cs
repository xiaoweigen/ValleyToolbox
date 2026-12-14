using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Tools;

namespace FishCatchCount
{
    public enum FishingAutomationMode { Manual, Assist, Skip }

    internal static class AutoFishing
    {
        private sealed record Cast(FishingRod Rod, GameLocation Map, Vector2 Position, int Facing, float Power)
        {
            public bool Landed;
            public Point Water;
            public int IdleTicks;
        }

        private static readonly PerScreen<Cast> sessions = new();
        private static Cast current { get => sessions.Value; set => sessions.Value = value; }
        private static bool startingRecast;
        private static readonly Action<FishingRod> StartCasting = AccessTools.MethodDelegate<Action<FishingRod>>(
            AccessTools.Method(typeof(FishingRod), "startCasting"));
        private static readonly AccessTools.FieldRef<FishingRod, float> Power =
            AccessTools.FieldRefAccess<FishingRod, float>("castingPower");
        private static readonly AccessTools.FieldRef<FishingRod, bool> HasCatch =
            AccessTools.FieldRefAccess<FishingRod, bool>("fishCaught");
        private static readonly AccessTools.FieldRef<BobberBar, float> Progress =
            AccessTools.FieldRefAccess<BobberBar, float>("distanceFromCatching");
        private static readonly AccessTools.FieldRef<BobberBar, float> FishPosition =
            AccessTools.FieldRefAccess<BobberBar, float>("bobberPosition");
        private static readonly AccessTools.FieldRef<BobberBar, float> BarPosition =
            AccessTools.FieldRefAccess<BobberBar, float>("bobberBarPos");
        private static readonly AccessTools.FieldRef<BobberBar, float> BarSpeed =
            AccessTools.FieldRefAccess<BobberBar, float>("bobberBarSpeed");
        private static readonly AccessTools.FieldRef<BobberBar, int> BarHeight =
            AccessTools.FieldRefAccess<BobberBar, int>("bobberBarHeight");
        private static readonly AccessTools.FieldRef<BobberBar, bool> Perfect =
            AccessTools.FieldRefAccess<BobberBar, bool>("perfect");
        private static readonly AccessTools.FieldRef<BobberBar, bool> FadeIn =
            AccessTools.FieldRefAccess<BobberBar, bool>("fadeIn");
        private static readonly AccessTools.FieldRef<BobberBar, bool> FadeOut =
            AccessTools.FieldRefAccess<BobberBar, bool>("fadeOut");
        private static readonly AccessTools.FieldRef<BobberBar, bool> Treasure =
            AccessTools.FieldRefAccess<BobberBar, bool>("treasure");
        private static readonly AccessTools.FieldRef<BobberBar, bool> TreasureCaught =
            AccessTools.FieldRefAccess<BobberBar, bool>("treasureCaught");
        private static readonly AccessTools.FieldRef<BobberBar, float> TreasureTimer =
            AccessTools.FieldRefAccess<BobberBar, float>("treasureAppearTimer");
        private static readonly AccessTools.FieldRef<BobberBar, float> TreasurePosition =
            AccessTools.FieldRefAccess<BobberBar, float>("treasurePosition");

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(FishingRod), "startCasting"),
                prefix: new HarmonyMethod(typeof(AutoFishing), nameof(CastStarted)));
            harmony.Patch(AccessTools.Method(typeof(FishingRod), "calculateTimeUntilFishingBite"),
                postfix: new HarmonyMethod(typeof(AutoFishing), nameof(AdjustBite)));
            harmony.Patch(AccessTools.Method(typeof(BobberBar), nameof(BobberBar.update)),
                prefix: new HarmonyMethod(typeof(AutoFishing), nameof(Steer)));
        }

        private static bool Enabled => ModEntry.Config.AutoFish && !RestrictionPolicy.Blocks(RestrictedFeature.AutoFishing);

        private static void CastStarted(FishingRod __instance)
        {
            if (!Enabled || !Context.IsWorldReady || startingRecast || Game1.player.CurrentTool != __instance
                || Game1.eventUp || Game1.isFestival())
                return;
            var player = Game1.player;
            current = new Cast(__instance, player.currentLocation, player.Position,
                player.FacingDirection, Math.Clamp(Power(__instance), .05f, 1f));
        }

        private static void AdjustBite(FishingRod __instance, Farmer who, ref float __result)
        {
            if (Enabled && who == Game1.player && current?.Rod == __instance && __result > 200f
                && ModEntry.Config.AutoFishBiteSpeed > 100)
                __result = Math.Max(200f, __result * 100f / ModEntry.Config.AutoFishBiteSpeed);
        }

        internal static void Stop() => current = null;

        internal static void ObserveInput(SButton button)
        {
            if (current != null && button is SButton.Escape or SButton.W or SButton.A or SButton.S or SButton.D
                or SButton.Up or SButton.Down or SButton.Left or SButton.Right)
                Stop();
        }

        internal static void Update()
        {
            if (current == null)
                return;

            var player = Game1.player;
            if (!Enabled || !Context.IsWorldReady || player?.CurrentTool != current.Rod
                || player.currentLocation != current.Map || Game1.eventUp || Game1.isFestival()
                || Vector2.DistanceSquared(player.Position, current.Position) > 12 * 12)
            {
                Stop();
                return;
            }

            ModConfig config = ModEntry.Config;
            var rod = current.Rod;
            if (Game1.activeClickableMenu is ItemGrabMenu chest && chest.source == ItemGrabMenu.source_fishingChest
                && ReferenceEquals(chest.context, rod) && config.AutoFishTreasure)
            {
                CollectTreasure(chest, player);
                return;
            }
            if (Game1.activeClickableMenu is BobberBar)
                return;
            if (Game1.activeClickableMenu != null)
            {
                Stop();
                return;
            }

            if (rod.isFishing)
            {
                current.Water = (rod.bobber.Value / Game1.tileSize).ToPoint();
                current.Landed = current.Map.isTileFishable(current.Water.X, current.Water.Y);
                current.IdleTicks = 0;
                if (config.AutoFishHook && rod.isNibbling && !rod.hit && !rod.isReeling)
                    rod.DoFunction(current.Map, (int)rod.bobber.X, (int)rod.bobber.Y, 1, player);
                return;
            }
            if (HasCatch(rod))
            {
                if (config.AutoFishCollect)
                    rod.doneHoldingFish(player, false);
                return;
            }
            if (rod.inUse() || player.UsingTool || !Context.IsPlayerFree || Game1.fadeToBlack)
                return;

            if (!config.AutoFishRecast || !current.Landed || !current.Map.isTileFishable(current.Water.X, current.Water.Y)
                || Game1.timeOfDay >= config.AutoFishStopTime || player.Stamina <= config.AutoFishMinStamina
                || player.isInventoryFull())
            {
                Stop();
                return;
            }
            if (++current.IdleTicks < config.AutoFishDelay * 60)
                return;

            startingRecast = true;
            try
            {
                current.Landed = false;
                current.IdleTicks = 0;
                player.faceDirection(current.Facing);
                player.BeginUsingTool();
                if (rod.isTimingCast)
                {
                    Power(rod) = current.Power;
                    StartCasting(rod);
                }
            }
            finally
            {
                startingRecast = false;
            }
        }

        private static void CollectTreasure(ItemGrabMenu chest, Farmer player)
        {
            var slots = chest.ItemsToGrabMenu;
            for (int i = 0; i < slots.actualInventory.Count && i < slots.inventory.Count; i++)
            {
                Item item = slots.actualInventory[i];
                if (item == null)
                    continue;
                if (!player.couldInventoryAcceptThisItem(item))
                {
                    Stop();
                    return;
                }
                Point center = slots.inventory[i].bounds.Center;
                chest.receiveLeftClick(center.X, center.Y, false);
                return;
            }
            if (chest.areAllItemsTaken() && chest.readyToClose())
                chest.exitThisMenu(false);
        }

        private static void Steer(BobberBar __instance)
        {
            if (current == null || !Enabled || Game1.activeClickableMenu != __instance || FadeIn(__instance) || FadeOut(__instance))
                return;
            var mode = ModEntry.Config.AutoFishMinigame;
            if (mode == FishingAutomationMode.Skip)
            {
                Perfect(__instance) = false;
                Progress(__instance) = 1f;
                return;
            }
            if (mode != FishingAutomationMode.Assist)
                return;

            float target = FishPosition(__instance);
            if (ModEntry.Config.AutoFishAimTreasure && Treasure(__instance) && !TreasureCaught(__instance)
                && TreasureTimer(__instance) <= 0 && Progress(__instance) >= .38f)
                target = TreasurePosition(__instance);
            float aim = Math.Clamp(target + 12 - BarHeight(__instance) / 2f, 0, Math.Max(0, 568 - BarHeight(__instance)));
            float difference = aim - BarPosition(__instance);
            BarSpeed(__instance) = Math.Clamp(difference * .28f, -19f, 19f);
        }
    }
}
