using System;
using System.Collections;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private readonly Point inspectFixture=new(41,24);
    private readonly Point initialInspectTile=new(36,25);
    void InspectionWarpTest()
    {
        var player=Game1.player;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Require(!(bool)Cfg("InspectionWarp"),"fresh config leaves inspection teleport off");
            Set("AutoQuickSave",false);
            var farm=Game1.currentLocation;
            Clear(farm,inspectFixture);
            Place(farm,inspectFixture,"(BC)13");
            var device=farm.objects[inspectFixture.ToVector2()];
            device.heldObject.Value=(StardewValley.Object)ItemRegistry.Create("(O)334");
            device.readyForHarvest.Value=true;
            IClickableMenu OpenAt(out Point pt)
            {
                var menu=AuditMenu("Inspection");
                var list=(IList)Field(menu,"_results");
                int index=-1;
                for(int i=0;i<list.Count;i++)
                    if((Point)AccessTools.Property(list[i].GetType(),"Tile").GetValue(list[i])==inspectFixture){index=i;break;}
                Require(index>=0,"real inspection list contains the ready machine");
                AccessTools.Field(menu.GetType(),"_first").SetValue(menu,index);
                pt=((Rectangle)Call(menu,"JournalRow",0)).Center;
                return menu;
            }
            var menu=OpenAt(out var hit);
            menu.receiveRightClick(hit.X,hit.Y,false);
            Require(ReferenceEquals(Game1.activeClickableMenu,menu)&&Game1.locationRequest==null,"right-click with cheat off does not travel");
            menu.receiveLeftClick(hit.X,hit.Y,false);
            var guide=Feature("FieldGuide");
            var goal=AccessTools.Field(guide,"Goal").GetValue(null);
            Require(goal!=null && (Point)AccessTools.Property(goal.GetType(),"Tile").GetValue(goal)==inspectFixture,"left-click still selects the inspection target");
            Set("InspectionWarp",true);
            var policy=Feature("RestrictionPolicy");
            var lockProp=AccessTools.Property(policy,"Active");
            try{
                lockProp.SetValue(null,true);
                menu=OpenAt(out hit);menu.receiveRightClick(hit.X,hit.Y,false);
                Require(Game1.locationRequest==null&&ReferenceEquals(Game1.activeClickableMenu,menu),"restricted mode blocks the enabled cheat");
            }finally{lockProp.SetValue(null,false);}
            menu=OpenAt(out hit);
            device.readyForHarvest.Value=false;
            menu.receiveRightClick(hit.X,hit.Y,false);
            Require(Game1.locationRequest==null&&ReferenceEquals(Game1.activeClickableMenu,menu),"a stale inspection alert cannot teleport");
            device.readyForHarvest.Value=true;
            menu=OpenAt(out hit);menu.receiveRightClick(hit.X,hit.Y,false);
            Require(Game1.activeClickableMenu==null,"enabled right-click closes the list and starts native travel");
            state=2;wait=0;return;
        }
        if(!Context.IsPlayerFree)return;
        var at=player.TilePoint;
        Require(at!=initialInspectTile && Math.Abs(at.X-inspectFixture.X)+Math.Abs(at.Y-inspectFixture.Y)==1,"lands adjacent to device without standing on it");
        Require(Game1.currentLocation.objects.ContainsKey(inspectFixture.ToVector2()),"inspection travel never consumes the device");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
