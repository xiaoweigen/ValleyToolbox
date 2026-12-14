using StardewModdingAPI;
using StardewValley;

namespace FishCatchCount;

// Check the engine as well as SMAPI. A local server can be up before the second screen loads.
internal static class SessionAccess
{
    internal static bool Solo => Context.IsWorldReady && Context.IsMainPlayer && Game1.player != null
        && Game1.multiplayerMode == 0 && Game1.server == null && Game1.client == null
        && !Context.IsMultiplayer && !Context.IsSplitScreen;
}
