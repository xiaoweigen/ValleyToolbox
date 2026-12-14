using Microsoft.Xna.Framework;

using System;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;

public sealed partial class Probe
{
    private int whaleSoundRound;
    private object whaleSound;
    private bool whaleSoundHeard;
    private static string CueName(object audio,string name)
        => (string)AccessTools.Property(audio.GetType(),name).GetValue(audio);

    private void AnimationAudio()
    {
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            TimingOptions();
            Set("BlackHoleDestroy",false);
            Set("BlackHoleAudio",true);
            Set("BlackHoleCustomAudio",false);
            Set("BlackHoleAudioVolume",75);
            Set("BlackHoleMutedAnimations",0);
            Game1.options.soundVolumeLevel=.8f;
            if(whaleSoundRound==0)
            {
                var styleType=Feature("RiftAudio");
                Set("BlackHoleAnimation",3);
                TimingControl(AuditMenu("BlackHole"),"bh.audio.current",0,false);
                Require(!(bool)Call(styleType,"IsEnabled",config,3) && (bool)Call(styleType,"IsEnabled",config,5),"actual menu mutes only Whale Girl");
                TimingControl(AuditMenu("BlackHole"),"bh.audio.current",0,false);
                Require((bool)Call(styleType,"IsEnabled",config,3),"actual menu restores Whale Girl sound");
                string[][] expected={
                    new[]{"vt-classic-open","vt-classic-pull","vt-classic-end"},
                    new[]{"vt-gravity-open","vt-gravity-pull","vt-gravity-end"},
                    new[]{"vt-void-open","vt-void-pull","vt-void-end"},
                    new[]{"vt-whale-land","vt-whale-pull","vt-whale-empty"},
                    new[]{"vt-fold-split",null,"vt-fold-return"},
                    new[]{"vt-direct-hit",null,"vt-direct-pull"}
                };
                for(int style=0;style<expected.Length;style++)
                {
                    using var cue=(IDisposable)Activator.CreateInstance(styleType,true);
                    float first=style==3?1.67f:style==4?.21f:0f;
                    Call(cue,"Render",config,style,first,false,-1f,false);
                    if(style<=3)Call(cue,"Render",config,style,5f,true,-1f,false);
                    Call(cue,"Render",config,style,style<3?9.3f:style==4?1.2f:style==5?.2f:5f,true,style==3?500f:-1f,false);
                    Require(CueName(cue,"OpeningCue")==expected[style][0] && CueName(cue,"IntakeCue")==expected[style][1]
                        && CueName(cue,"EndingCue")==expected[style][2],"unique WAVs decode and play at their assigned stage: "+style);
                }
                using var muted=(IDisposable)Activator.CreateInstance(styleType,true);
                Set("BlackHoleAudio",false);
                Call(muted,"Render",config,3,6f,true,500f,false);
                Require(CueName(muted,"EndingCue")==null,"master mute suppresses even a result cue");
                Set("BlackHoleAudio",true);
            }
            Set("BlackHoleAnimation",3);
            var map=Game1.currentLocation;
            map.debris.Clear(); Game1.player.modData.Remove(QueueId);
            FillBag();
            if(whaleSoundRound==0)
            {
                var p=Game1.player.TilePoint;
                var drop=PutLoot(map,p+new Point(1,0),timingItem);
                drop.item.Stack=7;drop.item.Quality=2;
            }
            TimingUse();
            whaleSound=Field(Field(timingCast,"renderer"),"audio");
            whaleSoundHeard=false;state=2;return;
        }
        if(state!=2)return;
        var ending=CueName(whaleSound,"EndingCue");
        if(ending!=null)
        {
            string expected=whaleSoundRound==0?"vt-whale-got":"vt-whale-empty";
            if(ending!=expected)throw new Exception("Unexpected real Whale Girl reaction: "+ending);
            whaleSoundHeard=true;
        }
        if(Session!=null)return;
        Require(whaleSoundHeard,"real held core cast played "+ending);
        Require(TimingStored(timingItem,2)==(whaleSoundRound==0?7:0),"actual loot agrees with the sound outcome");
        if(++whaleSoundRound<2){state=1;return;}
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}