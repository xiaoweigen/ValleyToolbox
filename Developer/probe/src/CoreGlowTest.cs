
using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;

public sealed partial class Probe
{
    private int glowRound;
    private int expiredDraws=-1;
    void CoreGlowTest()
    {
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            TimingOptions();Set("BlackHoleDestroy",false);
            bool effects=glowRound!=2;
            Set("BlackHoleShowEffects",effects);
            Set("BlackHoleAnimation",glowRound==1?5:3);
            Game1.currentLocation.debris.Clear();
            var obj=Feature("CleanupCoreGlow");
            Func<float,bool,float> brightness=(t,reduced)=>(float)Call(obj,"Strength",t,reduced);
            Require(brightness(0,false)==0 && brightness(45,false)>.5f && brightness(235,false)==0 && brightness(45,true)<brightness(45,false),
                "glow has a gentle rise, fixed end and lower reduced-effects strength");
            var native=AccessTools.Method(typeof(StardewValley.Object),"drawWhenHeld",new[]{typeof(SpriteBatch),typeof(Vector2),typeof(Farmer)});
            Require(Harmony.GetPatchInfo(native)?.Postfixes.Any(x=>x.PatchMethod.Name=="GlowHeldCore")==true,
                "original held drawing is preserved and only the overlay is registered");
            TimingUse();
            Require(Game1.player.CanMove && Game1.player.Items[0].QualifiedItemId==regionKey && Game1.player.Items[0].Stack==1,
                "held core and player movement unchanged");
            Require(((string)Field(timingCast,"glowingCore")==regionKey)==effects,"accepted item casts glow only with effects enabled");
            expiredDraws=-1;
            state=2;return;
        }
        if(state!=2)return;
        int draws=(int)Field(timingCast,"HeldGlowDraws");
        if(Session!=null)
        {
            if((float)Field(timingCast,"age")>=260)
            {
                if(expiredDraws<0)expiredDraws=draws;
                else if(draws!=expiredDraws)throw new Exception("Held glow continued after pulse");
            }
            return;
        }
        Require((draws>0)==(glowRound!=2),"native right-click draw played expected glow: "+glowRound);
        if(++glowRound<3){state=1;return;}
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}