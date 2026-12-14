using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.WorldMaps;

public sealed partial class Probe
{
    void MineEntranceWarp()
    {
        var mine = Game1.getLocationFromName("Mine");
        if (state == 2)
        {
            if (Game1.currentLocation?.Name!="Mine")
            {
                if(wait>180)throw new InvalidOperationException("Mine warp did not reach the lobby after the native transition.");
                return;
            }
            Require(Game1.currentLocation is not StardewValley.Locations.MineShaft,"arrived at the normal lobby map instead of a generated level");
            Require(Vector2.DistanceSquared(Game1.player.TilePoint.ToVector2(),new Vector2(18,13)) <= 9, "landed in entrance lobby near native arrival, not inside a mine level");
            state=-1; Log("PASS"); GameRunner.instance.Exit(); return;
        }
        if(state != 1 || !Context.IsPlayerFree) return;
        var native = Feature("NativeWorldMap");
        var travel = Feature("MapTravel");
        Set("WorldMapTravel",true); Set("WorldMapRegions",true); Set("WorldMapMarkers",false); Set("AutoQuickSave",false);
        var menu = new GameMenu(GameMenu.mapTab,-1,false);
        Game1.activeClickableMenu=menu;
        var page=(MapPage)menu.GetCurrentPage();
        var projection=Call(native,"GetCanvas",page,Call(native,"GetState",page));
        var region=(MapRegion)MapProp(projection,"Region");
        var mountain=region.GetAreas().Single(a=>a.Id=="Mountain");
        var tooltip=mountain.GetTooltips().Single(t=>t.NamespacedId=="Mountain/Mines");
        var pixel=tooltip.GetPixelArea().Center.ToVector2();
        var screen=((Vector2)Call(projection,"Project",pixel)).ToPoint();
        var target=((GameLocation,Point)?)Call(native,"FindTarget",projection,screen);
        Record("mine-marker",$"point={screen}; visible={MapProp(projection,"Visible")}; target={target?.Item1?.Name}:{target?.Item2}; tooltip={tooltip.GetPixelArea()}");
        object[] args={mine,new Point(17,12),false,null,default(Point),0,null};
        Game1.dayOfMonth=4;
        Game1.stats.DaysPlayed=4;
        Require((string)Call(travel,"AccessIssue",mine)=="map.travel-locked","day 4 mine remains locked");
        var click=HarmonyLib.AccessTools.DeclaredMethod(typeof(GameMenu),nameof(GameMenu.receiveRightClick),new[]{typeof(int),typeof(int),typeof(bool)});
        click.Invoke(menu,new object[]{screen.X,screen.Y,false});
        Require(Game1.activeClickableMenu==menu && !ReferenceEquals(Game1.currentLocation,mine),"locked marker right-click does not start travel");
        // Skip the vanilla first-visit cutscene only in this copied post-unlock fixture.
        Game1.player.eventsSeen.Add("100162");
        Game1.dayOfMonth=5;
        Game1.stats.DaysPlayed=5;
        Record("mine-plan",$"access={Call(travel,"AccessIssue",mine)}; accepted={Call(travel,"TryPlan",args)}; message={args[6]}; landing={args[4]}");
        Require(ReferenceEquals(target?.Item1,mine),"visible vanilla mine icon resolves to mine entrance lobby");
        click.Invoke(menu,new object[]{screen.X,screen.Y,false});
        Require(Game1.activeClickableMenu!=menu,"day 5 right-click exits menu and starts native mine entrance travel");
        state=2;wait=0;
    }
}

