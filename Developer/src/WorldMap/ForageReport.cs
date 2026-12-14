using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.ItemTypeDefinitions;
using StardewValley.TerrainFeatures;

namespace FishCatchCount
{
    using SObject = StardewValley.Object;

    /// <summary>一条野外采集物记录：什么、在哪、几号格。</summary>
    internal sealed class ForageEntry
    {
        public GameLocation Location;
        public SObject Object;
        public Crop Crop;
        public string LocationName;
        public int TileX;
        public int TileY;
        public string ItemName;
        public Texture2D Texture;
        public Rectangle SourceRect;

        /// <summary>true = 杂物（杂草、石头、树枝这类每日刷出的东西），false = 真正的采集品。</summary>
        public bool IsDebris;

        public bool IsPresent()
        {
            var tile = new Vector2(TileX, TileY);
            if (Crop != null)
                return Location.terrainFeatures.TryGetValue(tile, out var feature)
                    && feature is HoeDirt dirt && ReferenceEquals(dirt.crop, Crop) && GetNativeForageId(Crop) != null;

            return Location.objects.TryGetValue(tile, out var obj) && ReferenceEquals(obj, Object);
        }

        internal static string GetNativeForageId(Crop crop)
        {
            if (crop == null || !crop.forageCrop.Value || !crop.fullyGrown.Value || crop.dead.Value)
                return null;

            return crop.whichForageCrop.Value switch { "1" => "(O)399", "2" => "(O)829", _ => null };
        }
    }

    /// <summary>
    /// 当场扫描当前存档里所有地点的野外采集物。
    /// 不做缓存：菜单每次打开（或点刷新）都重扫一遍，所以摘掉/换日立刻反映出来。
    /// </summary>
    internal static class ForageReport
    {
        internal static List<ForageEntry> Scan(out int totalLocations)
        {
            var entries = new List<ForageEntry>();
            if (RestrictionPolicy.Blocks(RestrictedFeature.ForageTracking))
            {
                totalLocations = 0;
                return entries;
            }
            int visited = 0;
            var locations = new HashSet<GameLocation>();
            Utility.ForEachLocation(location => { locations.Add(location); return true; },
                includeInteriors: true, includeGenerated: true);
            if (Game1.currentLocation is GameLocation current)
                locations.Add(current);
            foreach (GameLocation location in locations)
            {
                if (location == null || location.objects == null)
                    continue;

                visited++;

                string locationName = DisplayName(location);
                foreach (KeyValuePair<Vector2, SObject> pair in location.objects.Pairs)
                {
                    SObject obj = pair.Value;
                    if (obj != null && TryClassify(obj, out bool debris))
                        AddEntry(location, locationName, pair.Key, obj.QualifiedItemId, obj, null, debris);
                }

                foreach (var pair in location.terrainFeatures.Pairs)
                {
                    if (pair.Value is HoeDirt dirt && ForageEntry.GetNativeForageId(dirt.crop) is string id)
                        AddEntry(location, locationName, pair.Key, id, null, dirt.crop, false);
                }
            }

            void AddEntry(GameLocation location, string locationName, Vector2 tile, string id, SObject obj, Crop crop, bool debris)
            {
                try
                {
                    ParsedItemData data = ItemRegistry.GetData(id);
                    Texture2D texture = data?.GetTexture();
                    if (texture == null)
                        return;

                    entries.Add(new ForageEntry
                    {
                        Location = location,
                        LocationName = locationName,
                        Object = obj,
                        Crop = crop,
                        TileX = (int)tile.X,
                        TileY = (int)tile.Y,
                        ItemName = string.IsNullOrEmpty(data.DisplayName) ? id : data.DisplayName,
                        Texture = texture,
                        SourceRect = data.GetSourceRect(0, null),
                        IsDebris = debris
                    });
                }
                catch (Exception ex)
                {
                    ModEntry.Instance.Monitor.Log($"采集物 {id} 的图标无法读取：{ex.Message}", StardewModdingAPI.LogLevel.Trace);
                }
            }

            entries.Sort((a, b) =>
            {
                int c = string.Compare(a.LocationName, b.LocationName, StringComparison.CurrentCulture);
                if (c != 0)
                    return c;
                c = string.Compare(a.Location?.Name ?? "", b.Location?.Name ?? "", StringComparison.Ordinal);
                if (c != 0)
                    return c;
                c = a.TileY.CompareTo(b.TileY);
                return c != 0 ? c : a.TileX.CompareTo(b.TileX);
            });

            totalLocations = visited;
            return entries;
        }

        /// <summary>地点显示名，处理 "Strings\..." 这种没本地化的原始键。</summary>
        internal static string DisplayName(GameLocation location)
            => LocationNames.Get(location);

        /// <summary>野外能捡的东西：采集品类别，或当天刷出来的采集物。</summary>
        private static bool TryClassify(SObject obj, out bool debris)
        {
            debris = obj.IsWeeds() || obj.IsBreakableStone() || obj.IsTwig();
            return debris || obj.isForage();
        }
    }
}
