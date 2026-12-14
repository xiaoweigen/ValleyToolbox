using System;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
public sealed partial class Probe
{
    object shortCast, shortRenderer;
    bool endedWhileWorking;
    float quickEnd=-1;
    void ShortEffects()
    {
        var p=Game1.player;var f=Game1.currentLocation;
        bool fold=suite=="bhQuickFold";
        if(state==1){
            if(!Context.IsPlayerFree)return;
            foreach(var k in new[]{"BlackHoleGround","BlackHoleAutoClaim","AutoQuickSave","BlackHoleConfirmEveryUse","BlackHoleHarvestCrops","BlackHolePickForage"})Set(k,false);
            foreach(var k in new[]{"BlackHoleEnabled","BlackHoleShowEffects","BlackHoleLowFX","BlackHoleCollectDrops","BlackHolePack"})Set(k,true);
            Set("BlackHoleDestroy",fold);Set("BlackHoleWhaleScale",50);
            var m=AuditMenu("BlackHole");
            MeasureIntensityClick(m,"bh.animation",fold?4:3,true);
            Game1.exitActiveMenu();
            Require((int)Cfg("BlackHoleAnimation")== (fold?4:3),"animation selectable through actual menu");
            if(fold){
                for(int i=0;i<295;i++){var pt=new Point(18+i%31,12+i/31);Clear(f,pt);Place(f,pt,"(O)343");}
                for(int i=0;i<1200;i++){
                    var at=new Vector2((18+i%31)*64+22,(12+i/31%10)*64+22);
                    f.debris.Add(new Debris("(O)388",1,at,at,1f));
                }
                p.modData.Remove(QueueId);
            }
            p.Items[0]=ItemRegistry.Create(fold?key:regionKey);p.CurrentToolIndex=0;
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            shortCast=Session;Require(shortCast!=null,"actual held cleanup starter launched animation");
            shortRenderer=Field(shortCast,"renderer");
            state=2;return;
        }
        if(Session!=null){
            if(fold && (bool)Field(shortRenderer,"QuickVisualEnded") && !endedWhileWorking){
                endedWhileWorking=true;quickEnd=(float)Field(shortCast,"age");
            }
            return;
        }
        if(fold){
            Require(endedWhileWorking && quickEnd>=1760 && quickEnd<=1900,"visual closes at 1.76 s while large job remains active");
            Require((int)Field(shortCast,"broken")>=290 && (int)Field(shortCast,"removed")>=1150,"native world task finishes after short animation");
            Record("short",$"visualEnd={quickEnd:F1}, jobEnd={Field(shortCast,"age")} ms");
        }else{
            var study=Field(shortRenderer,"study");
            float impact=(float)Field(study,"ImpactAge");
            int frames=(int)Field(study,"ImpactFrames");
            Require((int)Field(study,"Events")==0,"collect-only Whale does not need a destruction event");
            Require(impact>=1670 && impact<1830 && frames>=10,"landing ring drawn at touchdown at minimum size and reduced effects");
            Require((bool)Field(study,"Jumped"),"existing Whale jump-away completes");
            Record("landing",$"impact={impact:F1}, ringFrames={frames}");
        }
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}