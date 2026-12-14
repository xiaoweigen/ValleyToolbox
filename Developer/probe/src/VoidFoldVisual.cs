using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

public sealed partial class Probe
{
    FileStream voidFootage;
    int voidFrames,voidW,voidH;
    Color[] voidPixels;
    byte[] voidRGB=new byte[768*432*3];
    float voidPeak;
    bool foldShaderFrame;
    object voidSession;
    int voidCapturedPeak;
    int minImpacts=999; float lastImpactX=float.MinValue; bool forwardImpacts;
    void VoidFoldVisual()
    {
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            foreach(var k in new[]{"BlackHoleGround","BlackHoleAutoClaim","AutoQuickSave","BlackHoleConfirmEveryUse","BlackHoleHarvestCrops","BlackHolePickForage","BlackHoleLowFX","BlackHoleMuteMusic"})Set(k,false);
            foreach(var k in new[]{"BlackHoleEnabled","BlackHoleShowEffects","BlackHoleLiveFX","BlackHoleDestroy","BlackHoleCollectDrops","BlackHolePack"})Set(k,true);
            Set("BlackHoleAnimation",4);Set("BlackHoleAll",true);Set("BlackHoleStones",true);Set("BlackHoleBrush",true);
            var map=Game1.currentLocation;
            var player=Game1.player;
            Game1.graphics.PreferredBackBufferWidth=1280;
            Game1.graphics.PreferredBackBufferHeight=720;
            Game1.graphics.IsFullScreen=false;
            Game1.graphics.ApplyChanges();
            state=4;wait=0;return;
        }
        if(state==4)
        {
            if(wait<32)return;
            var map=Game1.currentLocation;
            var player=Game1.player;
            var view=Game1.viewport;
            int staged=0;
            for(int i=0;i<6;i++){
                float u=.16f+.134f*i;
                float v=.935f-.87f*u-.035f*MathF.Sin(7.5f*u+.20f)-.026f*MathF.Sin(18*u+1.1f);
                var core=new Point((int)((view.X+u*view.Width)/64),(int)((view.Y+v*view.Height)/64));
                for(int j=0;j<6;j++){
                    var pt=core+new Point(j%3-1,j/3-1);
                    if(!map.isTileOnMap(pt.ToVector2()) || map.isWaterTile(pt.X,pt.Y))continue;
                    Clear(map,pt);
                    if(j==4 && i is 1 or 4)map.terrainFeatures[pt.ToVector2()]=new StardewValley.TerrainFeatures.Tree(i==1?"1":"3",5);
                    else if(j==4 && i is 2 or 5)Place(map,pt,i==2?"(BC)13":"(BC)20");
                    else Place(map,pt,j%3==0?"(O)294":"(O)343");
                    staged++;
                }
            }
            Require(staged>=22,"scene includes trees, equipment, stones and twigs along the fault");

            player.Items[0]=ItemRegistry.Create(regionKey);player.CurrentToolIndex=0;
            voidFootage=File.Create(Path.Combine(root,"void-fold-768x432-24.rgb"));
            Helper.Events.Display.Rendered+=VoidFoldFrame;
            state=2;return;
        }
        if(state==2)
        {
            if(voidFrames<1)return;
            Send(SButton.MouseRight);
            if(Game1.activeClickableMenu is ConfirmationDialog)Call(Game1.activeClickableMenu,"confirm");
            voidSession=Session;
            Require(voidSession!=null,"game starts through real equipped cleanup item's right-click");
            state=3;return;
        }
        if(Session!=null)
        {
            var render=Field(Session,"renderer");
            var gl=Field(render,"pass");
            if((bool)Field(render,"fallback"))throw new InvalidOperationException("Short animation fell back at runtime");
            if(gl!=null && (int)Field(gl,"foldProgram")>0)foldShaderFrame=true;
            float age=(float)Field(Session,"age");
            voidPeak=Math.Max(voidPeak,age);
            var hit=(System.Collections.Generic.List<(Vector2 Position,float Age,Color Tint)>)Field(render,"foldImpacts");
            if(hit.Count>=2){minImpacts=Math.Min(minImpacts,hit.Count);if(hit[^1].Position.X>lastImpactX)forwardImpacts=true;lastImpactX=hit[^1].Position.X;}
            return;
        }
        if(voidFrames<47)return;
        Helper.Events.Display.Rendered-=VoidFoldFrame;
        voidFootage.Dispose();voidFootage=null;
        Require(foldShaderFrame,"live framebuffer shader compiled and rendered");
        Require(voidCapturedPeak>=9 && voidFrames==47,"capture has moving opening, peak and closed frames");
        Require((int)Field(voidSession,"broken")>=12 && (int)Field(voidSession,"removed")>0,"native destruction and collection still complete");
        Require(voidPeak>=1640,"normal visual timeline reached final seam closure");
        Require(forwardImpacts&&minImpacts>=2,"real destruction emits impact pieces as the fault sweeps right");
        Record("frames",$"{voidFrames} frames, {voidW}x{voidH} source, peak frames={voidCapturedPeak}, age={voidPeak:F1}");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
    void VoidFoldFrame(object sender,RenderedEventArgs e)
    {
        if(voidFootage==null || voidFrames>=47 || state<2)return;
        int wanted;
        if(state==2)wanted=0;
        else if(Session!=null)
        {
            float age=(float)Field(Session,"age");
            wanted=Math.Min(43,1+(int)(age*.024f));
            if(age>=350 && age<1300 && wanted>=voidFrames)voidCapturedPeak++;
        }
        else wanted=voidFrames+2;
        if(wanted<voidFrames)return;
        var gd=Game1.graphics.GraphicsDevice;
        var rt=gd.GetRenderTargets().FirstOrDefault().RenderTarget as RenderTarget2D;
        int w=rt?.Width??gd.PresentationParameters.BackBufferWidth,h=rt?.Height??gd.PresentationParameters.BackBufferHeight;
        if(voidPixels==null || voidW!=w || voidH!=h){voidW=w;voidH=h;voidPixels=new Color[w*h];}
        if(rt!=null)rt.GetData(voidPixels);else gd.GetBackBufferData(voidPixels);
        int n=0;
        for(int yy=0;yy<432;yy++){
            int row=(rt!=null?yy*h/432:h-1-yy*h/432)*w;
            for(int x=0;x<768;x++){
                var c=voidPixels[row+x*w/768];
                voidRGB[n++]=c.R;voidRGB[n++]=c.G;voidRGB[n++]=c.B;
            }
        }
        while(voidFrames<=wanted && voidFrames<47){voidFootage.Write(voidRGB);voidFrames++;}
    }
}
