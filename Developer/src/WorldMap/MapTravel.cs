using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;

namespace FishCatchCount
{
    internal static class MapTravel
    {
        private static readonly Point[] directions = { new(0, 1), new(1, 0), new(-1, 0), new(0, -1) };
        private static readonly HashSet<string> publicMaps = new(StringComparer.Ordinal)
        {
            "Farm", "FarmHouse", "FarmCave", "BusStop", "Backwoods", "Town", "Forest", "Mountain", "Beach",
            "Tunnel", "Desert", "Railroad", "Mine", "Greenhouse", "IslandSouth", "IslandEast", "IslandWest", "IslandNorth", "IslandSouthEast"
        };

        internal static List<GameLocation> MapLocations()
        {
            var maps = new HashSet<GameLocation>();
            Utility.ForEachLocation(map =>
            {
                if (map?.Map?.Layers.Count > 0 && map is not MineShaft and not VolcanoDungeon)
                    maps.Add(map);
                return true;
            }, includeInteriors: true, includeGenerated: false);
            if (Game1.currentLocation != null)
                maps.Add(Game1.currentLocation);
            return maps.OrderBy(ForageReport.DisplayName, StringComparer.CurrentCulture)
                .ThenBy(map => map.NameOrUniqueName, StringComparer.Ordinal).ToList();
        }

        internal static (GameLocation, Point)? FindMineEntrance()
        {
            var mountain = Game1.getLocationFromName("Mountain") as Mountain;
            var lobby = Game1.getLocationFromName("Mine");
            if (mountain == null || lobby?.Map?.Layers.Count is not > 0 || lobby is MineShaft)
                return null;

            // Use the normal Mountain cave entrance, never the separate Quarry gate.
            var entrance = mountain.warps.FirstOrDefault(w => w.TargetName == lobby.Name && w.X < 92);
            return entrance == null ? null : (lobby, new Point(entrance.TargetX, entrance.TargetY));
        }

        internal static string AccessIssue(GameLocation map)
        {
            var player = Game1.player;
            if (map == null || player == null || map is MineShaft or VolcanoDungeon || string.IsNullOrEmpty(map.NameOrUniqueName))
                return "map.travel-unverified";

            var island = Game1.getLocationFromName("IslandSouth") as IslandSouth;
            bool boat = Game1.MasterPlayer.mailReceived.Contains("willyBoatFixed");
            bool open = map.Name switch
            {
                "Desert" => Game1.MasterPlayer.mailReceived.Contains("ccVault"),
                "IslandSouth" or "IslandEast" => boat,
                "IslandNorth" => boat && Game1.MasterPlayer.hasOrWillReceiveMail("Island_FirstParrot"),
                "IslandWest" => boat && island?.westernTurtleMoved.Value == true,
                "IslandSouthEast" => boat && island?.resortRestored.Value == true,
                "Railroad" => Game1.Date.TotalDays >= 30,
                "Mine" => Game1.stats.DaysPlayed >= 5,
                "Greenhouse" => Game1.getFarm().greenhouseUnlocked.Value,
                _ => true
            };
            if (!open)
                return "map.travel-locked";
            return ReferenceEquals(map, player.currentLocation) || publicMaps.Contains(map.Name)
                ? null : "map.travel-unverified";
        }

        internal static bool TryPlan(GameLocation map, Point target, bool adjacent, out LocationRequest request,
            out Point landing, out int facing, out string message)
        {
            request = null;
            landing = default;
            facing = 2;
            message = "travel.unavailable";
            var player = Game1.player;
            if (RestrictionPolicy.Blocks(RestrictedFeature.MapTravel) || !Context.IsWorldReady || player == null || Game1.eventUp || Game1.isFestival()
                || player.UsingTool || player.isRidingHorse() || player.swimming.Value || Game1.fadeToBlack)
                return false;

            message = AccessIssue(map);
            if (message != null)
                return false;
            if (map.Map == null || map.Map.Layers.Count == 0 || !map.isTileOnMap(target.ToVector2()))
            {
                message = "travel.no-landing";
                return false;
            }
            if (!ProgressAllowsTile(map, target))
            {
                message = "map.travel-disconnected";
                return false;
            }
            request = Game1.getLocationRequest(map.NameOrUniqueName, map.isStructure.Value);
            if (request?.Location != map)
            {
                message = "travel.unavailable";
                return false;
            }

            HashSet<Point> region = map.Name is "Beach" or "Mountain" or "IslandSouth" or "IslandEast" or "IslandWest" or "IslandNorth" or "IslandSouthEast"
                || !publicMaps.Contains(map.Name) ? ConnectedTiles(map, player) : null;
            bool Safe(Point tile) => (region == null || region.Contains(tile)) && CanStand(map, player, tile);
            if (!adjacent && NearestGroundLanding(map, target, Safe) is Point nearest)
            {
                landing = nearest;
                return true;
            }
            if (adjacent)
            {
                foreach (Point direction in directions)
                {
                    Point candidate = target + direction;
                    if (!Safe(candidate))
                        continue;
                    landing = candidate;
                    Point offset = target - candidate;
                    facing = offset.X > 0 ? 1 : offset.X < 0 ? 3 : offset.Y > 0 ? 2 : 0;
                    return true;
                }
            }

            message = region != null && !region.Contains(target) ? "map.travel-disconnected" : "travel.no-landing";
            return false;
        }

        private static Point? NearestGroundLanding(GameLocation map, Point target, Func<Point, bool> safe)
        {
            var layer = map.Map.GetLayer("Back") ?? map.Map.Layers[0];
            return FindNearest(target, layer.LayerWidth, layer.LayerHeight, safe);
        }

        // Search outward by square perimeter. Keep the best actual distance:
        // a corner on one ring may be farther away than an edge on the next ring.
        internal static Point? FindNearest(Point target, int width, int height, Func<Point, bool> safe)
        {
            if (target.X < 0 || target.Y < 0 || target.X >= width || target.Y >= height)
                return null;
            if (safe(target))
                return target;

            Point? best = null;
            long bestDistance = long.MaxValue;
            int maximumRadius = Math.Max(Math.Max(target.X, width - 1 - target.X),
                Math.Max(target.Y, height - 1 - target.Y));

            void Consider(int x, int y)
            {
                long dx = (long)x - target.X, dy = (long)y - target.Y;
                long distance = dx * dx + dy * dy;
                if (distance >= bestDistance)
                    return;
                var candidate = new Point(x, y);
                if (safe(candidate))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }

            for (int radius = 1; radius <= maximumRadius && (long)radius * radius < bestDistance; radius++)
            {
                int left = target.X - radius, right = target.X + radius;
                int top = target.Y - radius, bottom = target.Y + radius;
                int x0 = Math.Max(0, left), x1 = Math.Min(width - 1, right);
                bool topOnMap = top >= 0, bottomOnMap = bottom < height;
                for (int x = x0; x <= x1; x++)
                {
                    if (topOnMap) Consider(x, top);
                    if (bottomOnMap) Consider(x, bottom);
                }
                int y0 = Math.Max(0, top + 1), y1 = Math.Min(height - 1, bottom - 1);
                for (int y = y0; y <= y1; y++)
                {
                    if (left >= 0) Consider(left, y);
                    if (right < width) Consider(right, y);
                }
            }
            return best;
        }

        internal static HashSet<Point> ConnectedTiles(GameLocation map, Farmer player)
        {
            var region = new HashSet<Point>();
            var queue = new Queue<Point>();
            void Seed(Point point, int radius, Func<Point, bool> restrict = null)
            {
                Point? start = Nearby(point, radius).Where(tile => (restrict == null || restrict(tile)) && Walkable(map, tile))
                    .Select(tile => (Point?)tile).FirstOrDefault();
                if (start.HasValue && region.Add(start.Value))queue.Enqueue(start.Value);
            }
            if (ReferenceEquals(map, player.currentLocation))
                Seed(player.TilePoint, 2);

            // Enter from any verified normal entrance, even when the player's previous
            // position is in a different connected piece of a vanilla map.
            var (source, fallback) = map.Name switch
            {
                "Beach" => ("Town", new Point(20, 5)),
                "Mountain" => ("Backwoods", new Point(15, 35)),
                "IslandSouth" => ((string)null, new Point(11, 11)),
                "IslandEast" => ("IslandSouth", new Point(2, 16)),
                "IslandWest" => ("IslandSouth", new Point(91, 40)),
                "IslandNorth" => ("IslandSouth", new Point(35, 89)),
                "IslandSouthEast" => ("IslandSouth", new Point(5, 23)),
                _ => ((string)null, player.TilePoint)
            };
            var route = source == null ? null : Game1.getLocationFromName(source)?.warps.Where(w => w.TargetName == map.Name).ToArray();
            if(route is { Length: >0 })
                foreach(var w in route)Seed(new Point(w.TargetX,w.TargetY), 2);
            else Seed(fallback, 2);

            // These are documented vanilla crossing intervals. The native bridge
            // tiles may not be materialized until warp/reset; seed their far exits
            // only when vanilla's authoritative progress flag is already open.
            // Landing still requires a valid unoccupied tile on the actual bank.
            if (map is Beach beach && beach.bridgeFixed.Value)
                Seed(new Point(63,14), 5, tile => tile.X>=62);
            if (map is Mountain && QuarryBridgeOpen())
                Seed(new Point(101,26), 9, tile => tile.X>=97);
            while (queue.Count > 0 && region.Count <= 32000)
            {
                Point from = queue.Dequeue();
                foreach (var direction in directions)
                {
                    Point next = from + direction;
                    if (!region.Contains(next) && Walkable(map, next))
                    {
                        queue.Enqueue(next);
                        region.Add(next);
                    }
                }
            }
            return region;
        }

        private static IEnumerable<Point> Nearby(Point tile, int radius)
        {
            for (int distance = 0; distance <= radius; distance++)
                for (int y = -distance; y <= distance; y++)
                    for (int x = -distance; x <= distance; x++)
                        if (Math.Abs(x) + Math.Abs(y) == distance)
                            yield return tile + new Point(x, y);
        }

        private static bool QuarryBridgeOpen()
            => Utility.doesMasterPlayerHaveMailReceivedButNotMailForTomorrow("ccCraftsRoom");

        private static bool ProgressAllowsTile(GameLocation map, Point point)
            => !(map is Beach beach && !beach.bridgeFixed.Value && point.X >= 58)
                && !(map is Mountain && point.X >= 92 && !QuarryBridgeOpen());

        private static bool Walkable(GameLocation map, Point point)
        {
            Vector2 tile = point.ToVector2();
            return ProgressAllowsTile(map, point) && map.isTileOnMap(tile)
                && map.isTilePassable(tile) && !map.isWaterTile(point.X, point.Y);
        }

        private static bool CanStand(GameLocation map, Farmer player, Point point)
        {
            if (!Walkable(map, point)
                || map.IsTileOccupiedBy(point.ToVector2(), CollisionMask.All & ~CollisionMask.Flooring, CollisionMask.Flooring, false))
                return false;
            var bounds = new Rectangle(point.X * 64 + 8, point.Y * 64 + 8, 48, 48);
            return map.isCollidingWithWarpOrDoor(bounds, player) == null
                && map.doesTileHaveProperty(point.X, point.Y, "TouchAction", "Back") == null;
        }
    }
}


