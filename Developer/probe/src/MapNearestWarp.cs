using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

public sealed partial class Probe
{
    private Point expectedNearestWarp;

    void MapNearestWarp()
    {
        GameLocation town = Game1.getLocationFromName("Town");
        if (state == 2)
        {
            if (!ReferenceEquals(Game1.currentLocation, town) || !Context.IsPlayerFree) return;
            Require(Game1.player.TilePoint == expectedNearestWarp, "landed on the exact nearest safe tile after native transition");
            state = -1; Log("PASS"); GameRunner.instance.Exit(); return;
        }
        if (state != 1 || !Context.IsPlayerFree) return;
        Set("WorldMapTravel", true); Set("WorldMapRegions", true); Set("WorldMapMarkers", false); Set("AutoQuickSave", false);
        Require(!ReferenceEquals(Game1.currentLocation, town), "start on a different map");
        var native = Feature("NativeWorldMap");
        var travel = Feature("MapTravel");
        var menu = new GameMenu(GameMenu.mapTab, -1, false);
        Game1.activeClickableMenu = menu;
        var page = (MapPage)menu.GetCurrentPage();
        var projection = Call(native, "GetCanvas", page, Call(native, "GetState", page));
        var visible = Rectangle.Intersect((Rectangle)MapProp(projection, "Visible"), new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height));
        var back = town.Map.GetLayer("Back");
        bool Safe(Point p) => (bool)Call(travel, "CanStand", town, Game1.player, p);
        bool Plan(Point p, out Point landing)
        {
            object[] args = {town, p, false, null, default(Point), 0, null};
            bool result = (bool)Call(travel, "TryPlan", args);
            landing = (Point)args[4];
            return result;
        }
        var clicks = from y in Enumerable.Range(visible.Top, visible.Height).Where((_,i) => i % 3 == 0)
                     from x in Enumerable.Range(visible.Left, visible.Width).Where((_,i) => i % 3 == 0)
                     let screen = new Point(x,y)
                     let hit = ((GameLocation,Point)?)Call(native, "FindTarget", projection, screen)
                     where hit.HasValue && ReferenceEquals(hit.Value.Item1, town)
                     let tile = hit.Value.Item2
                     where tile.X >= 4 && tile.Y >= 4 && tile.X < back.LayerWidth-4 && tile.Y < back.LayerHeight-4
                           && Safe(tile) && Safe(tile + new Point(3,0))
                     select (screen, tile);
        var (at, target) = clicks.First();
        Require(Plan(target, out var direct) && direct == target, "unobstructed click keeps the exact clicked tile");
        for (int y = -2; y <= 2; y++)
        for (int x = -2; x <= 2; x++)
        {
            Point tile = target + new Point(x,y);
            if (!Safe(tile)) continue;
            town.Objects[tile.ToVector2()] = new Chest(true);
        }
        Require(!Safe(target), "original target occupied by a chest");
        var expected = (from y in Enumerable.Range(target.Y-3,7)
                        from x in Enumerable.Range(target.X-3,7)
                        let p = new Point(x,y)
                        let distance = Vector2.DistanceSquared(p.ToVector2(), target.ToVector2())
                        where distance <= 9 && Safe(p)
                        select p).ToArray();
        bool planned = Plan(target, out expectedNearestWarp);
        Require(planned && expected.Contains(expectedNearestWarp)
            && Vector2.DistanceSquared(expectedNearestWarp.ToVector2(), target.ToVector2()) == 9,
            "all closer squares blocked; planner finds a nearest safe tile three squares away");
        var click = HarmonyLib.AccessTools.DeclaredMethod(typeof(GameMenu), nameof(GameMenu.receiveRightClick),
            new[] {typeof(int),typeof(int),typeof(bool)});
        click.Invoke(menu, new object[]{at.X, at.Y, false});
        Require(Game1.activeClickableMenu != menu, "blocked native-map click starts warp without a second click");
        state = 2; wait = 0;
    }
}