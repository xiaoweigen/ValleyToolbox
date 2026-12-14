using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using Microsoft.Xna.Framework.Audio;
using StardewModdingAPI;
using static System.MathF;

namespace FishCatchCount;

// IIc with a portable SpriteBatch fallback.
internal sealed class SingularityRenderer : IDisposable
{
    internal sealed class Flight
    {
        internal readonly Vector2 Origin;
        internal readonly Texture2D Texture;
        internal readonly Rectangle Source;
        internal readonly int Seed;
        internal readonly float Duration;
        internal float Time;
        internal Flight(Vector2 origin,Item item,int seed)
        {
            Origin=origin;Seed=seed;Duration=710+(seed%9)*34;
            var data=ItemRegistry.GetDataOrErrorItem(item.QualifiedItemId);
            Texture=data.GetTexture();
            Source=data.GetSourceRect();
        }
    }
    private const float Tilt=-0.205f;
    private Texture2D disk;
    private static float Sat(float t)=>Math.Clamp(t,0,1);
    private static float Ease(float t)=>t*t*(3-2*t);
    private static float Gauss(float x)=>Exp(-x*x);
    private static readonly Color glow=new(129,191,253);
    private static readonly Color hot=new(255,241,210);
    private void Bake(GraphicsDevice device,ModConfig cfg)
    {
        int w=cfg.BlackHoleLowFX?256:448,h=w*2/3;
        float lens=cfg.BlackHoleDistortion*.01f;
        var data=new Color[w*h];
        for(int j=0;j<h;j++) for(int i=0;i<w;i++)
        {
            float x=(i-w*.5f)*6/w,y=(j-h*.5f)*6/w;
            float r=Sqrt(x*x+y*y);
            float a=Atan2(y,x);
            float core=Sat((.92f-r)*60);
            float ring=r-.93f;
            float halo=(.26f+.13f*Cos(a+1.9f))*Gauss(ring*3.3f);
            float light=Gauss(ring*65)+.26f*Gauss(ring*18);
            float arc=ring-.08f-.13f*Max(0,-Sin(a))*lens;
            float arcCloud=Gauss(arc*6.7f)*(.77f+.12f*Cos(155*r+3*a)+.07f*Sin(310*r+6*a));
            light+=arcCloud*(.62f-.36f*Sin(a)+.16f*Cos(a));
            float v=y-(.06f+.06f*lens)*Gauss(x*.8f);
            float d=Sqrt(x*x+v*v*44);
            float belt=Gauss((d-1.43f)*1.48f)*(.84f+.10f*Sin(d*58+x*4)+.06f*Sin(d*109-x*5));
            float front=Sat((v+.015f)*55);
            float band=(.35f+.85f*front)*belt+Gauss(v*25)*Gauss(x*.65f)*.56f;
            float outer=Sat((2.87f-d)*1.6f);
            float face=front+(1-front)*(1-core);
            float bright=(light+halo)*(1-core)+face*outer*band*(1.06f-.21f*x);
            float alpha=Sat(bright*1.6f+core+halo);
            Color rgb=Color.Lerp(glow,hot,Sat(bright*.94f));
            rgb=Color.Lerp(rgb,Color.White,Sat(bright-1));
            data[i+j*w]=Color.Lerp(new Color(3,5,15),rgb,Sat(bright*1.45f))*alpha;
        }
        disk=new Texture2D(device,w,h);
        disk.SetData(data);
    }

    private RiftPass pass;
    private readonly RiftStageStudy study;
    internal readonly Vector2 ImpactWorld;
    private readonly bool muteMusic;


    internal bool IsWhale=>Style==3;
    internal bool IsQuick=>Style==4;
    internal bool IsDirect=>Style==5;
    internal bool QuickVisualEnded;
    internal const float QuickDuration=1760;
    internal const float QuickImpact=210;
    internal void ArmAbsorb()=>study.AbsorbStarted=true;
    private bool whaleGotLoot;
    internal bool FinishWhale(float age,bool gotLoot)
    {
        if(study.RestAge<0){study.RestAge=age;whaleGotLoot=gotLoot;}

        return age-study.RestAge>=2200f;
    }
    private readonly List<(Vector2 Position,float Age,Color Tint)> foldImpacts=new();
    internal void MarkBreak(Vector2 at,float age,object item)
    {
        if(IsWhale || IsDirect){study.Break(at,age,item);return;}
        if(!IsQuick || age>1130)return;
        var v=Game1.viewport;
        if(at.X<v.X-32 || at.Y<v.Y-32 || at.X>v.X+v.Width+32 || at.Y>v.Y+v.Height+32)return;
        if(foldImpacts.Count>=32)return;
        var tint=item is StardewValley.TerrainFeatures.Tree or StardewValley.TerrainFeatures.FruitTree
            || item is StardewValley.Object o && (o.IsTwig()||o.IsWeeds())
            ? new Color(151,116,76):item is StardewValley.TerrainFeatures.Flooring
            ? new Color(173,150,119):new Color(147,152,162);
        foldImpacts.Add((at,age,tint));
    }

    private readonly RiftAudio audio=new();
    private readonly bool local;
    private Texture2D veil;
    internal readonly int Style;
    private bool fallback;
    internal SingularityRenderer(ModConfig c)
    {
        Style=c.BlackHoleAnimation is >=1 and <=5 ? c.BlackHoleAnimation : 0;
        local=c.BlackHoleLocalFX;
        muteMusic=c.BlackHoleMuteMusic;
        var view=Game1.viewport;
        ImpactWorld=new Vector2(view.X+view.Width*.552f,view.Y+view.Height*.566f);
        study=new RiftStageStudy(ImpactWorld,view.Width,view.Height,c.BlackHoleWhaleHD,c.BlackHoleWhaleScale,c.BlackHoleLowFX);
    }
    internal void Render(SpriteBatch b,ModConfig c,float time,List<Flight> flights,float age,float motion)
    {
        if(IsDirect)
        {
            if(muteMusic)RiftMusic.Begin();
            audio.Render(c,Style,age*.001f,pulling:study.AbsorbStarted);
            study.Draw(b,c,age*.001f,age,flights,impactOnly:true);
            var view=Game1.viewport;
            Items(b,flights,ImpactWorld-new Vector2(view.X,view.Y),false);
            return;
        }
        if(IsQuick)
        {
            if(age>=QuickDuration)
            {
                if(!QuickVisualEnded){QuickVisualEnded=true;if(muteMusic)RiftMusic.End();audio.Dispose();}
                return;
            }
            if(muteMusic)RiftMusic.Begin();
            audio.Render(c,Style,age*.001f,pulling:study.AbsorbStarted);
            if(!fallback && c.BlackHoleLiveFX && OperatingSystem.IsWindows())
            {
                b.End();
                try
                {
                    pass??=new RiftPass();
                    pass.DrawFold(age*.001f,c.BlackHoleLowFX);
                }
                catch(Exception ex)
                {
                    fallback=true;
                    ModEntry.Instance.Monitor.Log("[Fold] SpriteBatch fallback: "+ex,LogLevel.Warn);
                }
                finally{b.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp);}
            }
            else RiftFold.Draw(b,ImpactWorld,age*.001f,c.BlackHoleLowFX,c.BlackHoleShake);
            RiftFold.DrawBreaks(b,foldImpacts,age,c.BlackHoleLowFX);
            return;
        }
        if(muteMusic)RiftMusic.Begin();
        audio.Render(c,Style,time,study.AbsorbStarted,study.RestAge<0?-1:age-study.RestAge,whaleGotLoot);
        if(IsWhale){study.Draw(b,c,time,age,flights);return;}
        if(!fallback && c.BlackHoleLiveFX && OperatingSystem.IsWindows())
        {
            b.End();
            try
            {
                pass??=new RiftPass();
                pass.Draw(time,c,Style,local,motion);
            }
            catch(Exception ex)
            {
                fallback=true;
                ModEntry.Instance.Monitor.Log("[Rift] SpriteBatch fallback: "+ex,LogLevel.Warn);
            }
            finally { b.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp); }
            if(!fallback)
            {
                Items(b,flights,new Vector2(Game1.viewport.Width*.5f,Game1.viewport.Height*.5f),local);
                return;
            }
        }
        Draw(b,c,time*1000,Sat(time/1.67f),Sat((time-4.38f)/4.18f),flights,motion);
    }
    private void Draw(SpriteBatch b,ModConfig cfg,float age,float formed,float end,List<Flight> flights,float motion)
    {
        if(disk==null) Bake(b.GraphicsDevice,cfg);
        float t=motion*cfg.BlackHoleSpeed*.01f;
        float fade=Sat((1-end)*13);
        float f=Ease(formed);
        float radius=Math.Min(124,Game1.viewport.Height*.098f)*cfg.BlackHoleScale*.01f;
        float size=radius*f*(1-.86f*Ease(end))*(1+.035f*Sin(4*t))*(local ? .49f : 1f);
        var center=new Vector2(Game1.viewport.Width*.5f,Game1.viewport.Height*(local ? .5f : .31f));
        var pixel=Game1.staminaRect;
        var full=new Rectangle(0,0,Game1.viewport.Width,Game1.viewport.Height);
        int rw=(int)(full.Width*.58f),rh=(int)(full.Height*.58f);
        var bounds=new Rectangle((full.Width-rw)/2,(full.Height-rh)/2,rw,rh);
        if(local && veil==null)
        {
            const int dim=96;
            var pixels=new Color[dim*dim];
            for(int y=0;y<dim;y++)for(int x=0;x<dim;x++)
            {
                float a=(x+.5f)*2/dim-1,b2=(y+.5f)*2/dim-1;
                pixels[y*dim+x]=Color.White*(1-Ease(Sat((Sqrt(a*a+b2*b2)-.69f)/.31f)));
            }
            veil=new Texture2D(b.GraphicsDevice,dim,dim);veil.SetData(pixels);
        }
        b.Draw(local?veil:pixel,local?bounds:full,new Color(5,9,30)*(.23f*f*fade));
        float pulse=Sat((age-cfg.BlackHoleFormationMs)/620);
        float tilt=Tilt+.032f*Sin(1.5f*t);
        if(pulse>0 && pulse<1)
            b.Draw(local?veil:pixel,local?bounds:full,hot*(.13f*(1-pulse)*(1-pulse)));
        b.Draw(disk,center,null,Color.White*fade,tilt,new Vector2(disk.Width,disk.Height)*.5f,
            new Vector2(size*6/disk.Width,size*6/disk.Width*(1-.47f*end)),SpriteEffects.None,0);
        void Line(Vector2 from,Vector2 to,float width,Color color)
        {
            Vector2 diff=to-from;
            b.Draw(pixel,from,null,color,Atan2(diff.Y,diff.X),Vector2.Zero,new Vector2(diff.Length()+1,width),SpriteEffects.None,0);
        }
        Vector2 Spin(float x,float y)=>center+new Vector2(x*Cos(tilt)-y*Sin(tilt),x*Sin(tilt)+y*Cos(tilt))*size;
        int trails=cfg.BlackHoleLowFX?9:21;
        for(int k=0;k<trails;k++)
        {
            float orbit=1.06f+(k*13%23)*.065f;
            float angle=t*4.7f/Pow(orbit,1.5f)+k*2.4f;
            Vector2 prev=default;
            for(int j=0;j<=16;j++)
            {
                float u=angle+j*.046f,x=Cos(u)*orbit,y=Sin(u);
                float bend=cfg.BlackHoleDistortion*.01f;
                float z=y<0 ? -Sqrt(Max(0,1.12f-x*x))*bend : .1f*Gauss(.8f*x);
                Vector2 next=Spin(x,(z+y*orbit*.135f)*(1-.52f*end));
                if(j>0 && (y>=0 || x*x+(z+y*orbit*.135f)*(z+y*orbit*.135f)>.92f))
                    Line(prev,next,Math.Max(1,size*.017f),Color.Lerp(glow,hot,(k%5)/4f)*(Sin(j*PI/17)*.72f*fade*f));
                prev=next;
            }
        }
        for(int k=0;k<(cfg.BlackHoleLowFX?cfg.BlackHoleParticles/3:cfg.BlackHoleParticles);k++)
        {
            float q=(k*.618034f+t*.4f)%1, r=3.25f-2.32f*q;
            float a=k*23+q*q*6;
            Vector2 pos=Spin(r*Cos(a),r*Sin(a)*.59f);
            if(Vector2.DistanceSquared(pos,center)<size*size) continue;
            Line(pos,pos+(center-pos)*.031f,1.6f,glow*(Sin(PI*q)*.95f*fade*f));
        }
        if(Style==2 && age>6200 && age<9530)
        {
            float cut=Ease(Sat((age-6200)/850))* (1-Ease(Sat((age-9000)/530)));
            b.Draw(local?veil:pixel,local?bounds:full,new Color(4,7,17)*cut);
            if(age<8100)
            {
                float scale=(local ? .72f : 1.6f)*(1-.18f*Ease(Sat((age-6950)/1150)));
                b.Draw(disk,center,null,Color.White*cut,Tilt,new Vector2(disk.Width,disk.Height)*.5f,scale*.47f,SpriteEffects.None,0);
            }
            else
            {
                float ring=Sat((age-8100)/800);
                float rx=(local ? rh*.43f : full.Height*.54f)*ring;
                Vector2 last=center+new Vector2(rx,0);
                for(int k=1;k<=48;k++)
                {
                    float angle=k*2*PI/48;
                    Vector2 next=center+new Vector2(Cos(angle),Sin(angle))*rx;
                    Line(last,next,2.5f,glow*(1-ring));last=next;
                }
            }
        }
        else if(Style==1 && age>8060 && age<8500)
        {
            float k=Ease(Sat((age-8060)/280))*(1-Ease(Sat((age-8400)/100)));
            b.Draw(local?veil:pixel,local?bounds:full,new Color(4,7,17)*(.30f*k));
        }
        Items(b,flights,center,local);
        if(Style!=2 && end>.8f&&end<1)
        {
            float s=Sin((end-.8f)*5*PI);
            Line(center-new Vector2(43*s,0),center+new Vector2(43*s,0),3,hot*s);
            Line(center-new Vector2(0,17*s),center+new Vector2(0,17*s),2,Color.White*s);
        }
    }
    internal void RenderAfterRift(SpriteBatch b,ModConfig cfg,List<Flight> flights)
    {
        RiftMusic.End();
        audio.Render(cfg,Style,9.60f);
        var player=Game1.player.Position+new Vector2(32,32)-new Vector2(Game1.viewport.X,Game1.viewport.Y);
        Items(b,flights,player,false,true);
    }
    private static void Items(SpriteBatch b,List<Flight> flights,Vector2 center,bool local,bool towardPlayer=false)
    {
        foreach(var flight in flights)
        {
            float q=Sat(flight.Time/flight.Duration);
            var p=flight.Origin-new Vector2(Game1.viewport.X,Game1.viewport.Y);
            Vector2 v=p-center;
            if(local)
            {
                // Confine item sprites to the visible aperture without changing what is collected.
                var normal=new Vector2(v.X/(Game1.viewport.Width*.25f),v.Y/(Game1.viewport.Height*.25f));
                v/=Math.Max(1,normal.Length());
            }
            float theta=towardPlayer?0:q*q*1.18f;
            Vector2 point=center+(1-q*q)*new Vector2(v.X*Cos(theta)-v.Y*Sin(theta),v.X*Sin(theta)+v.Y*Cos(theta));
            point.Y-=Sin(PI*q)*(towardPlayer ? 22 : local ? 34 : 86);
            if(local)
            {
                var delta=point-center;
                var normal=new Vector2(delta.X/(Game1.viewport.Width*.245f),delta.Y/(Game1.viewport.Height*.245f));
                point=center+delta/Math.Max(1,normal.Length());
            }
            b.Draw(flight.Texture,point,flight.Source,Color.White*Sat((1-q)*3),theta*4,
                flight.Source.Size.ToVector2()*.5f,3.2f*(1-q*q),SpriteEffects.None,0);
        }
    }
    public void Dispose()
    {
        RiftMusic.End();
        study.Dispose();audio.Dispose();pass?.Dispose();disk?.Dispose();veil?.Dispose();
    }
}
