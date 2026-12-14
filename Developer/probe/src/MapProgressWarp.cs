using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.WorldMaps;

public sealed partial class Probe
{

    private static Point? mapProbePointer;
    private static void ProbeMapMouseX(ref int __result){if(mapProbePointer is Point p)__result=p.X;}
    private static void ProbeMapMouseY(ref int __result){if(mapProbePointer is Point p)__result=p.Y;}
    private static object MapProp(object obj,string key)
        => HarmonyLib.AccessTools.Property(obj.GetType(),key).GetValue(obj);

    void MapProgressWarp()
    {
        var native=Feature("NativeWorldMap");
        var travel=Feature("MapTravel");
        var beach=(Beach)Game1.getLocationFromName("Beach");
        var mountain=(Mountain)Game1.getLocationFromName("Mountain");
        var player=Game1.player;
        var master=Game1.MasterPlayer;
        // Reflection invokes the actual Harmony-detoured native methods. A direct
        // call to the tiny original method can be inlined into a test probe.
        var wheel=HarmonyLib.AccessTools.DeclaredMethod(typeof(GameMenu),nameof(GameMenu.receiveScrollWheelAction));
        var click=HarmonyLib.AccessTools.DeclaredMethod(typeof(GameMenu),nameof(GameMenu.receiveRightClick),new[]{typeof(int),typeof(int),typeof(bool)});
        void NativeWheel(GameMenu menu,Point at,int amount){
            var h=new HarmonyLib.Harmony("local.RiftIsolated.MapPointer");
            var gx=HarmonyLib.AccessTools.Method(typeof(Game1),"getMouseX",new[]{typeof(bool)});
            var gy=HarmonyLib.AccessTools.Method(typeof(Game1),"getMouseY",new[]{typeof(bool)});
            h.Patch(gx,postfix:new HarmonyLib.HarmonyMethod(typeof(Probe),nameof(ProbeMapMouseX)));
            h.Patch(gy,postfix:new HarmonyLib.HarmonyMethod(typeof(Probe),nameof(ProbeMapMouseY)));
            try {mapProbePointer=at;wheel.Invoke(menu,new object[]{amount});}
            finally {
                mapProbePointer=null;
                h.Unpatch(gx,HarmonyLib.HarmonyPatchType.Postfix,h.Id);
                h.Unpatch(gy,HarmonyLib.HarmonyPatchType.Postfix,h.Id);
            }
        }
        bool Plan(GameLocation map,Point aim,out Point landing,out string message){
            object[] args={map,aim,false,null,default(Point),0,null};
            bool ok=(bool)Call(travel,"TryPlan",args);
            landing=(Point)args[4];
            message=(string)args[6];
            return ok;
        }
        string Access(string location)=>(string)Call(travel,"AccessIssue",Game1.getLocationFromName(location));
        (GameMenu Menu,MapPage Page) OpenMap(){
            var menu=new GameMenu(GameMenu.mapTab,-1,false);
            Game1.activeClickableMenu=menu;
            return (menu,(MapPage)menu.GetCurrentPage());
        }
        object Projection(MapPage page)=>Call(native,"GetCanvas",page,Call(native,"GetState",page));
        Point Screen(object projection,Vector2 tile)=>((Vector2)Call(projection,"Project",tile)).ToPoint();
        (GameLocation,Point)? Target(object projection,Point screen)
            => ((GameLocation,Point)?)Call(native,"FindTarget",projection,screen);
        void Warp(GameMenu menu,MapPage page,GameLocation map,int minX,int maxX,int y0,int y1){
            var projection=Projection(page);
            var visible=(Rectangle)MapProp(projection,"Visible");
            var points=from yy in Enumerable.Range(y0,y1-y0+1)
                from xx in Enumerable.Range(minX,maxX-minX+1)
                let tile=new Point(xx,yy)
                let data=WorldMapManager.GetPositionDataWithoutFallback(map,tile)
                where data!=null
                let pt=Screen(projection,data.GetMapPixelPosition(map,tile))
                where visible.Contains(pt)
                select pt;
            foreach(var pt in points.Distinct())
            {
                if(Target(projection,pt) is not (var target,var tile) || !ReferenceEquals(target,map) || tile.X<minX)continue;
                if(!Plan(target,tile,out var landing,out _) || landing.X<minX)continue;
                click.Invoke(menu,new object[]{pt.X,pt.Y,false});
                Require(Game1.activeClickableMenu!=menu,"native map right-click exits menu and starts actual "+map.Name+" warp");
                return;
            }
            throw new Exception("No clickable safe destination in "+map.Name+" progress region");
        }

        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Set("WorldMapTravel",true);Set("WorldMapRegions",true);Set("WorldMapMarkers",false);Set("AutoQuickSave",false);
            Require(Game1.currentLocation.Name=="Farm","start away from both bridge entrances");
            beach.bridgeFixed.Value=false;
            master.mailReceived.Remove("ccCraftsRoom");
            master.mailForTomorrow.Remove("ccCraftsRoom");
            master.mailReceived.Remove("ccVault");master.mailReceived.Remove("willyBoatFixed");
            Require(!Plan(beach,new Point(64,14),out _,out var beachLock)&&beachLock=="map.travel-disconnected","unrepaired beach bridge denies east beach");
            Require(!Plan(beach,new Point(59,14),out _,out _),"cannot silently land across the locked beach seam");
            Require(!Plan(mountain,new Point(104,27),out _,out var mountainLock)&&mountainLock=="map.travel-disconnected","unrepaired mountain bridge denies quarry");
            Require(Access("Desert")=="map.travel-locked" && Access("IslandSouth")=="map.travel-locked","unrepaired bus and boat deny travel");
            master.mailReceived.Add("ccVault");
            Require(Access("Desert")==null && Access("IslandSouth")=="map.travel-locked","bus repair opens desert only");
            master.mailReceived.Add("willyBoatFixed");
            Require(Access("IslandSouth")==null && Access("IslandWest")=="map.travel-locked","boat repair opens island dock but not west gate");
            var dock=Game1.getLocationFromName("IslandSouth") as IslandSouth;
            dock.westernTurtleMoved.Value=true;
            Require(Access("IslandWest")==null,"local island unlock opens west gate");
            // Set only the save's progress flags: do not update or visit either map.
            beach.bridgeFixed.Value=true;
            var (menu,page)=OpenMap();
            var old=Projection(page);
            var oldVisible=(Rectangle)MapProp(old,"Visible");
            var center=oldVisible.Center;
            var original=(Vector2)Call(old,"Unproject",center);
            // Wheel is dispatched using the real native entry.
            NativeWheel(menu,center,120);
            var zoomed=Projection(page);
            var expanded=(float)MapProp(zoomed,"Scale");
            var patch=HarmonyLib.Harmony.GetPatchInfo(wheel);
            Require(patch?.Prefixes.Any(x=>x.PatchMethod.Name=="BeforeZoom")==true,"native GameMenu wheel hook is attached");
            if(expanded<=(float)MapProp(old,"Scale"))
            {
                bool accepted=(bool)Call(native,"ZoomAt",page,center,120);
                Record("map-wheel",$"bounds={oldVisible}; point={center}; actual=({Game1.getMouseX(true)},{Game1.getMouseY(true)}); handlerAccepted={accepted}; active={ReferenceEquals(menu,Game1.activeClickableMenu)}");
            }
            Require(expanded>(float)MapProp(old,"Scale"),"native menu mouse wheel zooms M map");
            Require(Vector2.DistanceSquared((Vector2)Call(zoomed,"Unproject",center),original)<4,"zoom anchors map content under the pointer");
            Point drag=oldVisible.Center+new Point(10,10);
            menu.receiveLeftClick(drag.X,drag.Y,false);
            menu.leftClickHeld(drag.X+34,drag.Y-21);
            menu.releaseLeftClick(drag.X+34,drag.Y-21);
            Require((Rectangle)MapProp(Projection(page),"Bounds") != (Rectangle)MapProp(zoomed,"Bounds"),"native map click drag pans the zoomed map");
            // Reset just one wheel step, then zoom around the beach so it stays visible.
            // Wheel is dispatched using the real native entry.
            NativeWheel(menu,center,-120);
            var baseProjection=Projection(page);
            var fixedBeach=new Point(66,15);
            var data=WorldMapManager.GetPositionDataWithoutFallback(beach,fixedBeach);
            var beachFocus=Screen(baseProjection,data.GetMapPixelPosition(beach,fixedBeach));
            Record("beach-projection",$"focus={beachFocus}, visible={MapProp(baseProjection,"Visible")}, viewport={Game1.uiViewport.Width}x{Game1.uiViewport.Height}");
            if(((Rectangle)MapProp(baseProjection,"Visible")).Contains(beachFocus) && new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height).Contains(beachFocus))
            {
                NativeWheel(menu,beachFocus,120);
                Require((float)MapProp(Projection(page),"Scale")>(float)MapProp(baseProjection,"Scale"),"can zoom around east beach before selecting a tile");
            }
            Warp(menu,page,beach,62,79,10,25);
            state=2;return;
        }
        if(state==2)
        {
            if(!ReferenceEquals(Game1.currentLocation,beach) || !Context.IsPlayerFree)return;
            Require(Game1.player.TilePoint.X>=62,"landed beyond repaired beach bridge without walking to entrance");
            master.mailReceived.Add("ccCraftsRoom");
            master.mailForTomorrow.Remove("ccCraftsRoom");
            var (menu,page)=OpenMap();
            Warp(menu,page,mountain,97,117,24,41);
            state=3;return;
        }
        if(state==3)
        {
            if(!ReferenceEquals(Game1.currentLocation,mountain)||!Context.IsPlayerFree)return;
            Require(Game1.player.TilePoint.X>=97,"landed in quarry from Beach without first entering Mountain");
            state=-1;Log("PASS");GameRunner.instance.Exit();
        }
    }
}
