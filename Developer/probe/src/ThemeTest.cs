using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

public sealed partial class Probe
{
    int variant, stage, framesLeft, initialObjects, initialDrops, captures;
    private void ThemeRendered(object o,StardewModdingAPI.Events.RenderedEventArgs e){captures++;}
    (int style,bool local,bool gl)[] combos={(0,false,true),(1,false,true),(2,true,true),(2,false,true),(0,true,true),(2,true,false)};
    private void ThemesTest()
    {
        if(!Context.IsPlayerFree)return;
        if(stage==0)
        {
            if(variant==0)Helper.Events.Display.Rendered+=ThemeRendered;
            Set("BlackHoleEnabled",true);Set("AutoQuickSave",false);
            Set("BlackHoleAudio",true);
            var cfg=combos[variant];
            var menu=AuditMenu("BlackHole");
            var rows=((IEnumerable)Call(menu,"Settings")).Cast<object>().ToArray();
            object animation=rows.Single(x=>(AccessTools.Property(x.GetType(),"Choices").GetValue(x) as string[])?.Length==4 &&
               ((string[])AccessTools.Property(x.GetType(),"Choices").GetValue(x)).Any(a=>a.Contains("Gravity")||a.Contains("低鸣")));
            object coverage=rows.Single(x=>(AccessTools.Property(x.GetType(),"Choices").GetValue(x) as string[])?.Any(a=>a.Contains("visual only")||a.Contains("只影响画面"))==true);
            ((Action<int>)AccessTools.Property(animation.GetType(),"Set").GetValue(animation))(cfg.style);
            ((Action<int>)AccessTools.Property(coverage.GetType(),"Set").GetValue(coverage))(cfg.local?1:0);
            Set("BlackHoleLiveFX",cfg.gl);
            initialObjects=Game1.currentLocation.objects.Count();initialDrops=Game1.currentLocation.debris.Count;
            Call(black,"Demo",menu);
            Require(Session!=null && (bool)Field(Session,"demo"),$"variant {variant}: demo via menu settings");
            var r=Field(Session,"renderer");
            Require((int)Field(r,"Style")==cfg.style && (bool)Field(r,"local")==cfg.local,$"variant {variant}: selected settings reached renderer");
            stage=1;framesLeft=captures+3;return;
        }
        if(captures<framesLeft)return;
        if(stage==1)
        {
            var r=Field(Session,"renderer");
            var audio=Field(r,"audio");
            Require(Field(audio,"opening")!=null && !(bool)Field(audio,"failed"),$"variant {variant}: opening sound initialized");
            var cfg=combos[variant];
            if(cfg.gl)Require(Field(r,"pass")!=null && !(bool)Field(r,"fallback"),$"variant {variant}: live GLSL rendered");
            else Require(Field(r,"pass")==null && Field(r,"veil")!=null,"local SpriteBatch fallback drew");
            if(variant==0)Helper.Events.Display.Rendered+=Shot;
            AccessTools.Field(Session.GetType(),"age").SetValue(Session,6800f);
            captureBH="theme-"+variant+"-infall";
            stage=2;framesLeft=captures+3;return;
        }
        if(stage==2)
        {
            var r=Field(Session,"renderer");
            var audio=Field(r,"audio");
            if(combos[variant].style!=0)Require(Field(audio,"bed")!=null && !(bool)Field(audio,"failed"),$"variant {variant}: sustained cue playing");
            AccessTools.Field(Session.GetType(),"age").SetValue(Session, combos[variant].style==2?8450f:8720f);
            captureBH="theme-"+variant+"-release";
            stage=3;framesLeft=captures+3;return;
        }
        if(stage==3)
        {
            var audio=Field(Field(Session,"renderer"),"audio");
            if(combos[variant].style!=0)Require(Field(audio,"ending")!=null && Field(audio,"bed")==null,$"variant {variant}: release replaces bed");
            Call(black,"Stop",false);
            Require(Session==null && initialObjects==Game1.currentLocation.objects.Count() && initialDrops==Game1.currentLocation.debris.Count,
               $"variant {variant}: demo kept objects and drops");
            variant++;stage=0;
            if(variant>=combos.Length)
            {
                Helper.Events.Display.Rendered-=Shot;
                Helper.Events.Display.Rendered-=ThemeRendered;
                state=-1;Log("PASS");GameRunner.instance.Exit();
            }
        }
    }
}