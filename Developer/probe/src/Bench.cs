using System;
using System.Diagnostics;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

public sealed partial class Probe
{
    // Measure the real absorption queue without charging the renderer or constructing items in the timed region.
    private void Bench()
    {
        if(!Context.IsPlayerFree)return;
        Set("BlackHoleEnabled",true);
        Set("BlackHoleBatch",100);
        Set("BlackHoleRequireCore",false);
        Set("BlackHolePack",true);
        Set("BlackHoleAll",false);
        foreach(string group in new[]{"Brush","Stones","Grass","Trees","Clumps"})Set("BlackHole"+group,false);
        var farm=Game1.currentLocation;
        for(int trial=0;trial<4;trial++)
        {
            int count=trial==0?128:2200;
            farm.debris.Clear();
            for(int i=0;i<count;i++)PutLoot(farm,new Point(7+i%8,12),"(O)390");
            Call(black,"Preview",null,false,0,null);
            Call(Game1.activeClickableMenu,"confirm");
            object session=Session;
            var step=(Action<float>)AccessTools.Method(black,"Tick").CreateDelegate(typeof(Action<float>),session);
            var absorbed=AccessTools.Field(black,"absorbing");
            for(int n=0;n<300 && !(bool)absorbed.GetValue(session);n++)step(50);
            Require((bool)absorbed.GetValue(session),"began absorption");
            int calls=0;
            var timer=new Stopwatch();
            long before=GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            while(farm.debris.Count>0 && calls++<3000)step(16);
            timer.Stop();
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            Require((int)Field(session,"removed")==count && farm.debris.Count==0,"exact debris count");
            Log($"SAMPLE {trial} count={count} bytes={bytes} ticks={calls} ms={timer.Elapsed.TotalMilliseconds:F3}");
            Call(black,"Stop",false);
        }
        Done();
    }
}
