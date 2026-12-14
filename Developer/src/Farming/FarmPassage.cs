using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace FishCatchCount
{
    internal static class FarmPassage
    {
        [ThreadStatic]
        private static Farmer walker;

        internal static void Register(Harmony harmony)
        {
            var collision = AccessTools.Method(typeof(GameLocation), nameof(GameLocation.isCollidingPosition), new[]
            {
                typeof(Rectangle), typeof(xTile.Dimensions.Rectangle), typeof(bool), typeof(int), typeof(bool),
                typeof(Character), typeof(bool), typeof(bool), typeof(bool), typeof(bool)
            });
            harmony.Patch(collision,
                prefix: new HarmonyMethod(typeof(FarmPassage), nameof(BeforeCollision)),
                finalizer: new HarmonyMethod(typeof(FarmPassage), nameof(AfterCollision)));
            harmony.Patch(AccessTools.Method(typeof(StardewValley.Object), nameof(StardewValley.Object.isPassable)),
                postfix: new HarmonyMethod(typeof(FarmPassage), nameof(AllowFarmObject)));
            harmony.Patch(AccessTools.Method(typeof(HoeDirt), nameof(HoeDirt.isPassable)),
                postfix: new HarmonyMethod(typeof(FarmPassage), nameof(AllowTrellis)));
        }

        private static void BeforeCollision(bool isFarmer, Character character, bool pathfinding, bool projectile, out Farmer __state)
        {
            __state = walker;
            walker = isFarmer && !pathfinding && !projectile && Context.IsWorldReady && !Game1.eventUp
                && !RestrictionPolicy.Blocks(RestrictedFeature.FarmPassage) && ModEntry.Config.FarmPassage && character is Farmer farmer && farmer.IsLocalPlayer
                ? farmer : null;
        }

        private static Exception AfterCollision(Exception __exception, Farmer __state)
        {
            walker = __state;
            return __exception;
        }

        private static void AllowFarmObject(StardewValley.Object __instance, ref bool __result)
        {
            if (!__result && walker != null
                && ((ModEntry.Config.PassSprinklers && __instance.IsSprinkler())
                    || (ModEntry.Config.PassScarecrows && __instance.IsScarecrow())))
                __result = true;
        }

        private static void AllowTrellis(HoeDirt __instance, Character c, ref bool __result)
        {
            if (!__result && walker != null && (c == null || ReferenceEquals(c, walker))
                && ModEntry.Config.PassTrellises && __instance.crop?.raisedSeeds.Value == true)
                __result = true;
        }
    }
}

