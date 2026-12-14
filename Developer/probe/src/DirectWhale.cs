using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    object directSession,directStage;
    float directBrokenAt=-1,directAbsorbAt=-1;
    readonly Point directTarget=new(37,25);
    void DirectWhale()
    {
        var player=Game1.player;var map=Game1.currentLocation;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            foreach(var k in new[]{"BlackHoleGround","BlackHoleAutoClaim","AutoQuickSave","BlackHoleConfirmEveryUse","BlackHoleHarvestCrops","BlackHolePickForage","BlackHoleAudio"})Set(k,false);
            foreach(var k in new[]{"BlackHoleEnabled","BlackHoleShowEffects","BlackHoleDestroy","BlackHoleCollectDrops","BlackHolePack","BlackHoleAll"})Set(k,true);
            var m=AuditMenu("BlackHole");
            MeasureIntensityClick(m,"bh.animation",5,true);
            Game1.exitActiveMenu();
            Require((int)Cfg("BlackHoleAnimation")==5,"direct visual mode selectable from real menu");
            Clear(map,directTarget);Place(map,directTarget,"(BC)13");
            player.Items[0]=ItemRegistry.Create(regionKey);player.CurrentToolIndex=0;
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            directSession=Session;
            Require(directSession!=null && !(bool)Field(directSession,"demo"),"actual held regional item launches direct attack");
            directStage=Field(Field(Session,"renderer"),"study");
            state=2;return;
        }
        if(Session!=null)
        {
            float age=(float)Field(Session,"age");
            if(directBrokenAt<0&&!map.objects.ContainsKey(directTarget.ToVector2()))directBrokenAt=age;
            if(directAbsorbAt<0&&(bool)Field(Session,"absorbing"))directAbsorbAt=age;
            return;
        }
        Require(directBrokenAt>=0&&directBrokenAt<620,"destruction starts without the whale entrance delay");
        Require(directAbsorbAt>=directBrokenAt&&directAbsorbAt-directBrokenAt<230,"absorption starts directly after actual job, no fixed cinematic wait");
        Require((int)Field(directStage,"ImpactFrames")>0 && (int)Field(directStage,"Events")>0,"same whale landing and debris renderer received real destruction");
        Require(((Microsoft.Xna.Framework.Graphics.Texture2D[])Field(directStage,"actors")).All(v=>v==null) && !(bool)Field(directStage,"Jumped"),"does not load the character or play jump-away");
        Require((int)Field(directSession,"removed")>0,"real collection job finished");
        Record("direct",$"break={directBrokenAt:F1}, absorb={directAbsorbAt:F1}, end={Field(directSession,"age")}ms");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
