using System;
using System.Reflection;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Audio;

namespace FishCatchCount;

// Mute only the music mixer. Don't touch options or stop/restart a game cue.
internal static class RiftMusic
{
    private static IAudioCategory held;
    private static bool ready,writing;
    private static float requested;
    private static FieldInfo playerVolume;
    internal static void Register(Harmony harmony, IModHelper helper)
    {
        try
        {
            var wrapper=AccessTools.TypeByName("StardewValley.Audio.AudioCategoryWrapper");
            if(wrapper==null)return;
            var volume=AccessTools.Method(wrapper,"SetVolume",new[]{typeof(float)});
            playerVolume=AccessTools.Field(typeof(Game1),"musicPlayerVolume");
            if(volume==null)return;
            harmony.Patch(volume,prefix:new HarmonyMethod(typeof(RiftMusic),nameof(Intercept)));
            ready=true;
        }
        catch(Exception ex){ModEntry.Instance.Monitor.LogOnce("[Rift] Music mute unavailable: "+ex.Message,LogLevel.Warn);}
    }
    private static void Intercept(object __instance,ref float __0)
    {
        if(!writing && ReferenceEquals(__instance,held))
        {
            requested=__0;
            __0=0;
        }
    }
    internal static void Begin()
    {
        if(!ready || held!=null || Game1.musicCategory==null)return;
        held=Game1.musicCategory;
        requested=playerVolume?.GetValue(null) is float live ? live : Game1.options.musicVolumeLevel;
        Set(held,0);
    }
    internal static void End()
    {
        var channel=held;
        held=null;
        if(channel!=null)Set(channel,requested);
    }
    private static void Set(IAudioCategory channel,float volume)
    {
        try { writing=true;channel.SetVolume(Math.Clamp(volume,0,1)); }
        catch(Exception ex){ModEntry.Instance.Monitor.LogOnce("[Rift] Music volume: "+ex.Message,LogLevel.Warn);}
        finally { writing=false; }
    }
}
