using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    private Debris simpleLoose;
    private Point simpleStone;
    private object simpleRun;
    private int simpleStart;
    private void NoCleanupFx()
    {
        if(!StardewModdingAPI.Context.IsPlayerFree)return;
        var p=Game1.player;var map=Game1.currentLocation;
        if(state==1)
        {
            Require((bool)Cfg("BlackHoleShowEffects"),"new setting defaults to effects on");
            Set("BlackHoleEnabled",true);Set("BlackHoleShowEffects",false);
            Set("BlackHoleAnimation",3);Set("BlackHolePack",false);
            Set("BlackHoleDestroy",true);Set("BlackHoleCollectDrops",true);
            Set("BlackHoleAll",false);Set("BlackHoleStones",true);
            foreach(var opt in new[]{"BlackHoleTrees","BlackHoleGrass","BlackHoleClumps","BlackHoleBrush","BlackHolePickForage","BlackHoleHarvestCrops","BlackHoleGround","BlackHoleAutoClaim"})
                Set(opt,false);
            simpleStone=p.TilePoint+new Point(5,0);
            var looseTile=p.TilePoint+new Point(6,0);
            Clear(map,simpleStone,looseTile);
            Place(map,simpleStone,"(O)343");
            simpleLoose=new Debris(ItemRegistry.Create("(O)388",17,2),looseTile.ToVector2()*64+new Vector2(32));
            map.debris.Add(simpleLoose);
            FillBag();p.modData.Remove(QueueId);
            p.Items[0]=ItemRegistry.Create(regionKey);p.CurrentToolIndex=0;
            Send(StardewModdingAPI.SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"actual area core starts without effects");
            simpleRun=Session;simpleStart=tick;
            Require(Field(simpleRun,"renderer")==null,"no renderer, music ducking or custom sound created");
            state=2;return;
        }
        if(Session!=null)return;
        Require(tick-simpleStart<120,"does not wait for formation and ending animation");
        Require(!map.objects.ContainsKey(simpleStone.ToVector2()),"no-effects mode still breaks selected resources");
        Require(map.debris.Contains(simpleLoose) && simpleLoose.item.Stack==17 && simpleLoose.item.Quality==2,
            "exact loot stack/quality survives a full inventory even with packing disabled");
        Require(simpleLoose.Chunks.All(c=>Vector2.Distance(c.position.Value,p.Tile*64+new Vector2(32,42))<32),
            "original drop arrives by the player rather than converting to a parcel");
        Require(!p.modData.ContainsKey(QueueId),"local drops did not get sealed or duplicated");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }

    private static readonly (int w,int h,float scale)[] RealModes={
        (1280,720,1f),(1600,900,1.25f),(1920,1080,1f),(2560,1440,1f),(1280,720,1.5f)
    };
    private IClickableMenu sizeMenu;
    private int sizeIndex=-1,sizeTick;
    private bool sizeApplied;
    private void VerifyAudioOptions()
    {
        var type=Feature("RiftAudio");
        object NewAudio()=>Activator.CreateInstance(type,true);
        string file=(string)Call(type,"CustomFile",3);
        Require(System.IO.Path.GetFileName(file)=="whale.wav" && System.IO.Path.GetFileName((string)Call(type,"CustomFile",0))=="classic.wav",
            "each animation has its own optional WAV");
        string parent=System.IO.Path.GetFullPath(System.IO.Path.GetDirectoryName(file));
        Require(parent.StartsWith(System.IO.Path.GetFullPath(root)+System.IO.Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),
            "custom audio fixture is inside the isolated mod folder");
        System.IO.Directory.CreateDirectory(parent);
        using(var source=(System.IO.Stream)Call(Feature("RiftPass"),"Asset","impact.wav"))
        using(var target=System.IO.File.Create(file))source.CopyTo(target);
        float original=Game1.options.soundVolumeLevel;
        try
        {
            Game1.options.soundVolumeLevel=1f;
            Set("BlackHoleAudio",true);Set("BlackHoleCustomAudio",true);Set("BlackHoleAudioVolume",42);
            using(var audio=(IDisposable)NewAudio())
            {
                Call(audio,"Render",config,3,0f);
                var cue=Field(audio,"custom");
                Require(cue!=null && Field(audio,"opening")==null,"custom whale track replaces built-in opening");
                var voice=(Microsoft.Xna.Framework.Audio.SoundEffectInstance)Field(cue,"Voice");
                Require(Math.Abs(voice.Volume-.2856f)<.001f,"separate slider scales custom audio");
            }
            using(var missing=(IDisposable)NewAudio()){
                Call(missing,"Render",config,1,0f);
                Require(Field(missing,"custom")==null && Field(missing,"opening")!=null,"missing custom file falls back to original sound");
            }
            Set("BlackHoleAudio",false);
            using(var silent=(IDisposable)NewAudio()){
                Call(silent,"Render",config,3,0f);
                Require(Field(silent,"custom")==null && Field(silent,"opening")==null,"sound switch is silent even with a WAV installed");
            }
        }
        finally {Game1.options.soundVolumeLevel=original;}
    }
    private void ResolutionUi()
    {
        if(sizeIndex<0 && !StardewModdingAPI.Context.IsPlayerFree)return;
        if(sizeIndex>=0 && !sizeApplied && tick-sizeTick>=12)
        {
            var request=RealModes[sizeIndex];
            Call(Game1.game1,"SetWindowSize",request.w,request.h);
            sizeApplied=true;
            return;
        }
        if(sizeIndex<0 || tick-sizeTick>=35)
        {
            if(sizeIndex>=0)
            {
                var mode=RealModes[sizeIndex];
                var pp=Game1.graphics.GraphicsDevice.PresentationParameters;
                int w=Game1.uiViewport.Width,h=Game1.uiViewport.Height;
                string label=$"{mode.w}x{mode.h}-{mode.scale*100:0}";
                var scene=Game1.game1.screen;
                float zoom=Game1.options.zoomLevel;
                Record(label,$"game-render={scene.Width}x{scene.Height} presentation={pp.BackBufferWidth}x{pp.BackBufferHeight} ui={w}x{h} scale={Game1.options.uiScale} zoom={zoom}");
                Require(Math.Abs(scene.Width*zoom-mode.w)<=2 && Math.Abs(scene.Height*zoom-mode.h)<=2 &&
                    Math.Abs(w*mode.scale-mode.w)<=3 && Math.Abs(h*mode.scale-mode.h)<=3,
                    "actual gameplay and UI render dimensions reflect the requested resolution "+label);
                Require(Math.Abs(Game1.options.uiScale-mode.scale)<.02,"actual UI scaling "+label);
                Require(sizeMenu.xPositionOnScreen>=0 && sizeMenu.yPositionOnScreen>=0 &&
                    sizeMenu.xPositionOnScreen+sizeMenu.width<=w && sizeMenu.yPositionOnScreen+sizeMenu.height<=h,
                    "menu stays in UI viewport after resize "+label);
                var body=(Rectangle)Field(sizeMenu,"_settingsBody");
                var header=(Rectangle)AccessTools.Property(sizeMenu.GetType(),"HeaderRow").GetValue(sizeMenu);
                var reset=(Rectangle)AccessTools.Property(sizeMenu.GetType(),"ResetPage").GetValue(sizeMenu);
                Require(header.Y-sizeMenu.yPositionOnScreen>=18 && reset.Top==header.Top && reset.Bottom==header.Bottom,
                    "reset button has native top padding and aligns with title "+label);
                Require(reset.Bottom+6<=sizeMenu.yPositionOnScreen+60,"reset button clears divider "+label);
                Require(body.Width>0 && body.Height>=58 && body.Left>=0 && body.Right<=w && body.Bottom<=h,"settings body fits "+label);
                var flags=((IEnumerable)Call(sizeMenu,"Settings")).Cast<object>().ToArray();
                var type=Feature("PainPointMenu");
                bool Has(string k)=>flags.Any(f=>(string)AccessTools.Property(f.GetType(),"Title").GetValue(f)==(string)Call(type,"Text",k));
                Require(Has("bh.effects") && !Has("bh.animation") && Has("bh.collect-drops"),"mode switch remains usable, animation options hidden "+label);
                var close=sizeMenu.upperRightCloseButton.bounds;
                Require(close.Left>=0 && close.Top>=0 && close.Right<=w && close.Bottom<=h,"close button fully visible "+label);
                var lines=((IEnumerable)Call(sizeMenu,"SettingLines")).Cast<object>().ToArray();
                string effectLabel=(string)Call(type,"Text","bh.effects");
                int effect=Array.FindIndex(lines,x=>{
                    var first=AccessTools.Property(x.GetType(),"First").GetValue(x);
                    return (string)AccessTools.Property(first.GetType(),"Title").GetValue(first)==effectLabel;
                });
                Require(effect>=0,"displayed effect setting row "+label);
                Call(sizeMenu,"MoveSettings",effect-(int)Field(sizeMenu,"_settingsFirst"));
                Rectangle hit=(Rectangle)Call(sizeMenu,"SettingsRow",effect-(int)Field(sizeMenu,"_settingsFirst"));
                sizeMenu.receiveLeftClick(hit.Center.X,hit.Center.Y,false);
                Require((bool)Cfg("BlackHoleShowEffects"),"actual click restores animation options "+label);
                Set("BlackHoleShowEffects",false);
                Call(sizeMenu,"MoveSettings",-999);
                Capture(sizeMenu,"actual-"+label);
                if(sizeIndex+1==RealModes.Length){sizeMenu.exitThisMenu(false);VerifyAudioOptions();state=-1;Log("PASS");GameRunner.instance.Exit();return;}
            }
            if(sizeIndex<0)
            {
                Game1.graphics.IsFullScreen=false;
                GameRunner.instance.Window.IsBorderless=false;
                Game1.game1.Window.AllowUserResizing=true;
                Game1.graphics.ApplyChanges();
            }
            var next=RealModes[++sizeIndex];
            Game1.options.desiredUIScale=next.scale;
            sizeApplied=false;
            Set("BlackHoleShowEffects",false);
            sizeMenu??=AuditMenu("BlackHole");
            sizeTick=tick;
        }
    }
}
