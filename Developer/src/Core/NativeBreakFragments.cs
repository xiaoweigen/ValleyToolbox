using StardewValley;

namespace FishCatchCount;

// Only inspect particles from the calling operation, never the global debris pool.
internal static class NativeBreakFragments
{
    internal static bool IsCosmetic(Debris debris)
        => debris!=null && debris.GetType()==typeof(Debris) && debris.Chunks.Count>0
            && debris.debrisType.Value is (Debris.DebrisType.CHUNKS or Debris.DebrisType.SPRITECHUNKS)
            && debris.item==null && !debris.isEssentialItem();
}