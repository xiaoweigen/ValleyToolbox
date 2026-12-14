using Microsoft.Xna.Framework;
using StardewValley;

namespace FishCatchCount
{
    internal static class ForageTravel
    {
        internal static bool TryPlan(ForageEntry entry, out LocationRequest request, out Point landing,
            out int facing, out string message)
        {
            bool trackingBlocked = RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking);
            if (!trackingBlocked && entry?.Location != null && entry.IsPresent())
                return MapTravel.TryPlan(entry.Location, new Point(entry.TileX, entry.TileY), true,
                    out request, out landing, out facing, out message);
            request = null;
            landing = default;
            facing = 0;
            message = trackingBlocked ? "travel.unavailable" : "travel.gone";
            return false;
        }
    }
}
