using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace FishCatchCount
{
    internal static class LocationPreview
    {
        private static readonly string[] layers = { "Back", "Buildings", "Paths", "Front", "AlwaysFront" };

        internal static RenderTarget2D Build(GameLocation location, bool debris, out int columns, out int rows)
        {
            columns = rows = 0;
            var map = location?.Map;
            var layer = map?.GetLayer("Back") ?? (map?.Layers.Count > 0 ? map.Layers[0] : null);
            if (layer == null || layer.LayerWidth <= 0 || layer.LayerHeight <= 0)
                return null;
            int px = 16;
            while (px > 1 && Math.Max(layer.LayerWidth, layer.LayerHeight) * (long)px > 4000)
                px /= 2;
            if (Math.Max(layer.LayerWidth, layer.LayerHeight) * (long)px > 4000)
                return null;

            var device = Game1.graphics.GraphicsDevice;
            var previous = device.GetRenderTargets();
            RenderTarget2D image = null;
            try
            {
                image = new RenderTarget2D(device, layer.LayerWidth * px, layer.LayerHeight * px, false, SurfaceFormat.Color, DepthFormat.None);
                device.SetRenderTarget(image);
                device.Clear(new Color(22, 24, 20));
                var loaded = new Dictionary<string, Texture2D>();
                bool drewTiles = false;
                using var batch = new SpriteBatch(device);
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
                foreach (string layerId in layers)
                {
                    if (layerId == "Paths" && !debris)
                        continue;
                    var tiles = map.GetLayer(layerId);
                    if (tiles == null)
                        continue;
                    for (int y = 0; y < tiles.LayerHeight; y++)
                    {
                        for (int x = 0; x < tiles.LayerWidth; x++)
                        {
                            var tile = tiles.Tiles[x, y];
                            if (tile?.TileSheet == null)
                                continue;
                            string key = tile.TileSheet.ImageSource ?? "";
                            if (!loaded.TryGetValue(key, out var texture))
                                loaded[key] = texture = Load(key);
                            if (texture == null)
                                continue;
                            var part = tile.TileSheet.GetTileImageBounds(tile.TileIndex);
                            if (part.Width <= 0 || part.Height <= 0 || part.X + part.Width > texture.Width || part.Y + part.Height > texture.Height)
                                continue;
                            batch.Draw(texture, new Rectangle(x * px, y * px, px, px),
                                new Rectangle(part.X, part.Y, part.Width, part.Height), Color.White);
                            drewTiles = true;
                        }
                    }
                }
                batch.End();
                if (drewTiles)
                {
                    columns = layer.LayerWidth;
                    rows = layer.LayerHeight;
                    return image;
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance.Monitor.Log($"无法绘制 {location.Name} 的地图预览。{ex.Message}", LogLevel.Warn);
            }
            finally
            {
                device.SetRenderTargets(previous);
                if (columns == 0)
                    image?.Dispose();
            }
            return null;
        }

        private static Texture2D Load(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;
            string asset = name.Replace('\\', '/');
            if (asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                asset = asset[..^4];
            string mapsAsset = "Maps/" + asset[(asset.LastIndexOf('/') + 1)..];
            foreach (string candidate in new[] { asset, mapsAsset }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { return Game1.content.Load<Texture2D>(candidate); }
                catch (ContentLoadException) { }
            }
            return null;
        }
    }
}
