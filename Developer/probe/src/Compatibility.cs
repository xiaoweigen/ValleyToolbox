using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private int compatObjects, compatStacks, passes;
    private const string ReserveKey="local.FishCatchCount/ParcelQueue";
    private void Compat()
    {
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Set("BlackHoleEnabled",true);
            Set("BlackHolePack",true);
            Set("AutoQuickSave",false);
            var user=Game1.player;
            var data=user.modData;
            data.TryGetValue(ReserveKey,out string original);
            data[ReserveKey]="corrupt";
            Call(Feature("SingularityPacks"),"Claim");
            Call(black,"Preview",null,false,0,null);
            Require(Session==null && Game1.activeClickableMenu==null && data[ReserveKey]=="corrupt","invalid reserve not overwritten or consumed");
            if(original==null)data.Remove(ReserveKey);else data[ReserveKey]=original;
            int index=user.CurrentToolIndex;
            var previous=user.Items[index];
            var damaged=ItemRegistry.Create(parcel);
            damaged.modData["local.FishCatchCount/Contents"]="not json";
            user.Items[index]=damaged;
            Call(Feature("SingularityPacks"),"Open");
            Require(user.CurrentItem==damaged && damaged.Stack==1,"unreadable parcel still sealed");
            user.Items[index]=previous;
            Set("BlackHoleAll",false);Set("BlackHoleRequireCore",false);
            Call(black,"Preview",null,false,0,null);
            Require(Game1.activeClickableMenu is ConfirmationDialog,"normal preview");
            Set("BlackHoleAll",true);
            Call(Game1.activeClickableMenu,"confirm");
            Require(Session==null,"scope cannot escalate during confirmation");
            Set("BlackHoleAll",false);
            compatObjects=Game1.currentLocation.objects.Count();
            compatStacks=user.Items.Sum(i=>i?.Stack??0);
            Helper.Events.Display.Rendered+=Shot;
            BeginCompatDemo(true,false);
            state=2;return;
        }
        if(Session!=null)
        {
            float ms=(float)Field(Session,"age");
            if(ms>2200 && passes!=state)
            {
                var renderer=Field(Session,"renderer");
                Require(!(bool)Field(renderer,"fallback"),"renderer has no initialization error "+state);
                Require((Field(renderer,"pass")!=null)==(state!=4),"selected rendering path "+state);
                Require((Field(renderer,"voice")!=null)==(state==2),"sound toggle "+state);
                captureBH="render-"+state;passes=state;
            }
            if(ms>2600 && state>2)Call(black,"Stop",false);
            return;
        }
        Require(passes==state,"demo ran "+state);
        Require(compatObjects==Game1.currentLocation.objects.Count() && compatStacks==Game1.player.Items.Sum(i=>i?.Stack??0),"no change to objects or stack totals "+state);
        if(state==2){state=3;BeginCompatDemo(true,true);return;}
        if(state==3){state=4;BeginCompatDemo(false,false);return;}
        var menu=AuditMenu("BlackHole");
        Capture(menu,"render-menu");
        Game1.exitActiveMenu();
        Require((bool)Call(checkpoint,"Available"),"save available after effects");
        Done();
    }
    private void BeginCompatDemo(bool live,bool low)
    {
        Set("BlackHoleLiveFX",live);Set("BlackHoleLowFX",low);Set("BlackHoleAudio",state==1);
        Call(black,"Demo",AuditMenu("BlackHole"));
        Require(Session!=null && (bool)Field(Session,"demo"),"preview only");
    }
}
