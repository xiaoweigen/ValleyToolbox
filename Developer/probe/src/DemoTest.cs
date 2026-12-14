using System;
using System.Linq;
using System.IO;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewModdingAPI;
using StardewModdingAPI.Events;
public sealed partial class Probe {
    FileStream movie;
    int recorded, present;
    Color[] frame;
    byte[] rgb=new byte[1280*720*3];
    int objectCount;
    void FXFrame(object sender,RenderedEventArgs args){
        if(Session==null||movie==null)return;
        int frameNo=suite=="bhFilm"?recorded:Math.Min(287,(int)((float)Field(Session,"age")*.03f));
        if(recorded>frameNo || recorded>=288)return;
        var gd=Game1.graphics.GraphicsDevice;
        var rt=gd.GetRenderTargets().FirstOrDefault().RenderTarget as Microsoft.Xna.Framework.Graphics.RenderTarget2D;
        int w=rt?.Width??gd.PresentationParameters.BackBufferWidth,h=rt?.Height??gd.PresentationParameters.BackBufferHeight;
        if(recorded==0)Log($"viewport={w} x {h}");
        frame??=new Color[w*h];
        if(rt!=null)rt.GetData(frame);else gd.GetBackBufferData(frame);
        int n=0;
        for(int y=0;y<720;y++){
            int row=(rt!=null?y*h/720:h-1-y*h/720)*w;
            for(int x=0;x<1280;x++){
                var c=frame[row+x*w/1280];rgb[n++]=c.R;rgb[n++]=c.G;rgb[n++]=c.B;
            }
        }
        present++;
        while(recorded<=frameNo){movie.Write(rgb); recorded++;}
    }
    void DemoTest(){
        if(state==1){
            if(!Context.IsPlayerFree)return;
            Set("BlackHoleEnabled",true);
            Set("AutoQuickSave",false);
            // The save/load fixture fills every slot. Clear the hand on the disposable film
            // copy before demo entry to avoid recording the item placement cursor.
            if(suite=="bhFilm"){Game1.player.CurrentToolIndex=0; Game1.player.Items[0]=null;}
            objectCount=Game1.currentLocation.objects.Count();
            var menu=AuditMenu("BlackHole");
            Call(black,"Demo",menu);
            Require(Session!=null && (bool)Field(Session,"demo"),"demo started via menu");
            movie=File.Create(Path.Combine(root,suite=="bhFilm"?"film.rgb":"demo.rgb"));
            Helper.Events.Display.Rendered+=FXFrame;
            state=2;return;
        }
        if(Session!=null){
            // Film capture steps only the harmless demo clock. bhFX always measures normal play.
            if(suite=="bhFilm" && (bool)Field(Session,"demo"))
                HarmonyLib.AccessTools.Field(Session.GetType(),"age").SetValue(Session,recorded*(1000f/30));
            if((float)Field(Session,"age")>3000 && state==2){
                var r=Field(Session,"renderer");
                Require(!(bool)Field(r,"fallback") && Field(r,"pass")!=null,"using live shader");
                var audio=Field(r,"audio");
                Require(Field(audio,"opening")!=null && !(bool)Field(audio,"failed"),"sound initialized");
                state=3;
            }
            return;
        }
        Helper.Events.Display.Rendered-=FXFrame;
        movie.Dispose();movie=null;
        Log("Captured "+present+" frames at "+recorded+" timeline slots");
        if(suite=="bhFilm")Require(recorded==288 && present==288,"every capture frame sampled");
        Require(state==3 && present>50 && recorded>265,"complete 9.6s demo");
        Require(objectCount==Game1.currentLocation.objects.Count(),"demo unchanged objects");
        Done();
    }
}
