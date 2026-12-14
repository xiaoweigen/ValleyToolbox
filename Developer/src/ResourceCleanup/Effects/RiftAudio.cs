
using System;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using StardewModdingAPI;
using StardewValley;

namespace FishCatchCount;

internal sealed class RiftAudio : IDisposable
{
    private sealed class Cue : IDisposable
    {
        private readonly SoundEffect sound;
        internal readonly SoundEffectInstance Voice;
        internal Cue(string file,float volume,bool external=false)
        {
            using var stream=external?File.OpenRead(file):RiftPass.Asset(file);
            sound=SoundEffect.FromStream(stream);
            try { Voice=sound.CreateInstance();Voice.Volume=volume;Voice.Play(); }
            catch { Voice?.Dispose();sound.Dispose();throw; }
        }
        public void Dispose(){Voice.Dispose();sound.Dispose();}
    }

    private static readonly string[] CustomFiles={"classic.wav","pressure.wav","void.wav","whale.wav","fold.wav","direct.wav"};
    private static readonly string[] Themes={"vt-classic","vt-gravity","vt-void"};
    internal static string CustomFolder => Path.Combine(ModEntry.Instance.Helper.DirectoryPath,"custom-audio");
    internal static string CustomFile(int style) => Path.Combine(CustomFolder,CustomFiles[Math.Clamp(style,0,5)]);
    internal static bool IsEnabled(ModConfig c,int style)
        => c.BlackHoleAudio && c.BlackHoleAudioVolume>0 && (c.BlackHoleMutedAnimations & (1 << Math.Clamp(style,0,5)))==0;
    internal static void SetStyleEnabled(ModConfig c,int style,bool enabled)
    {
        int bit=1 << Math.Clamp(style,0,5);
        if(enabled)c.BlackHoleMutedAnimations &= ~bit;
        else c.BlackHoleMutedAnimations |=bit;
    }

    private Cue opening,bed,ending,custom;
    private bool customChecked,started,released,failed;
    // These keys identify the currently selected built-in cues for integration tests.
    internal string OpeningCue {get;private set;}
    internal string IntakeCue {get;private set;}
    internal string EndingCue {get;private set;}
    private void Start(string name,float level)
    {
        if(started)return;
        started=true;
        opening=new Cue(name+".wav",level);
        OpeningCue=name;
    }
    private void Sustain(string name,float level)
    {
        if(bed==null){bed=new Cue(name+".wav",level);IntakeCue=name;}
        else {bed.Voice.Volume=level;if(bed.Voice.State==SoundState.Stopped)bed.Voice.Play();}
    }
    private void Release(string name,float level)
    {
        if(released)return;
        released=true;
        bed?.Dispose();bed=null;
        ending=new Cue(name+".wav",level);
        EndingCue=name;
    }
    private static float Ease(float a,float b,float x)
    {
        float p=Math.Clamp((x-a)/(b-a),0,1);return p*p*(3-2*p);
    }
    internal void Render(ModConfig config,int variant,float time,bool pulling=false,float whaleRest=-1,bool whaleGotLoot=false)
    {
        if(!IsEnabled(config,variant) || Game1.options.soundVolumeLevel<=0)
        {
            Dispose();return;
        }
        if(failed)return;
        try
        {
            float level=Math.Clamp(Game1.options.soundVolumeLevel*.68f,0,1)*Math.Clamp(config.BlackHoleAudioVolume,0,100)*.01f;
            if(!customChecked && config.BlackHoleCustomAudio)
            {
                customChecked=true;
                var file=CustomFile(variant);
                // Preserve older direct-impact replacement files unless a dedicated one exists.
                if(variant==5 && !File.Exists(file))file=CustomFile(3);
                try
                {
                    var info=new FileInfo(file);
                    if(info.Exists && info.Length is >44 and <=12582912)custom=new Cue(file,level,true);
                    else ModEntry.Instance.Monitor.LogOnce("[Rift] Missing or oversized custom WAV: "+Path.GetFileName(file),LogLevel.Warn);
                }
                catch(Exception ex){ModEntry.Instance.Monitor.LogOnce("[Rift] Could not use custom WAV: "+ex.GetType().Name,LogLevel.Warn);}
            }
            if(custom!=null){custom.Voice.Volume=level;return;}
            if(variant==3)
            {
                if(time>=1.67f && !released)Start("vt-whale-land",level);
                if(whaleRest>=500)Release(whaleGotLoot?"vt-whale-got":"vt-whale-empty",level);
                else if(pulling && !released)Sustain("vt-whale-pull",level*.78f*(whaleRest<0?1f:1-Ease(360,500,whaleRest)));
                return;
            }
            if(variant==4)
            {
                if(time>=.18f && time<1.13f)Start("vt-fold-split",level);
                if(time>=1.13f)Release("vt-fold-return",level);
                return;
            }
            if(variant==5)
            {
                Start("vt-direct-hit",level);
                if(pulling && time>=.14f)Release("vt-direct-pull",level);
                return;
            }
            string theme=Themes[Math.Clamp(variant,0,2)];
            float end=variant==2?8.10f:variant==1?8.53f:8.90f;
            if(time<end)Start(theme+"-open",level);
            if(time>=end)Release(theme+"-end",level);
            else if(time>=4.12f && !released)
                Sustain(theme+"-pull",level*Ease(4.12f,4.85f,time)*(1-Ease(end-.55f,end-.10f,time)));
        }
        catch(Exception ex)
        {
            failed=true;
            Dispose();
            ModEntry.Instance.Monitor.LogOnce("[Rift] Audio: "+ex.GetType().Name,LogLevel.Warn);
        }
    }
    public void Dispose(){opening?.Dispose();bed?.Dispose();ending?.Dispose();custom?.Dispose();opening=bed=ending=custom=null;}
}