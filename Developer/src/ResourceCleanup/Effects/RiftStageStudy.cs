using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using static System.MathF;

namespace FishCatchCount;

// Preview-only artwork. Break events are reported only after the vanilla tool callback succeeds.
internal sealed class RiftStageStudy : IDisposable
{

    private readonly record struct Piece(Vector2 Position,Vector2 Direction,float Speed,float Born,Color Color,int Size);
    private readonly List<Piece> shards=new();
    private readonly Random rng=new(427);
    private readonly Texture2D[] actors=new Texture2D[4];
    private readonly Vector2 landing;
    private readonly float widthAtCast,heightAtCast;
    private readonly bool highDetail;
    private readonly bool reduceEffects;
    private readonly float characterScale;
    internal RiftStageStudy(Vector2 landing,int width,int height,bool highDetail,int characterPercent,bool reduceEffects=false)
    {
        this.landing=landing;
        widthAtCast=Math.Max(1,width); heightAtCast=Math.Max(1,height);
        this.highDetail=highDetail;
        this.reduceEffects=reduceEffects;
        characterScale=Math.Clamp(characterPercent,50,150)*.01f;
    }
    internal Vector2 ProjectFoot(Vector2 camera)=>landing-camera;
    internal float CharacterHeight=>heightAtCast*.168f*characterScale;
    internal Vector2 ProjectMouth(Vector2 foot,float breath)
        =>foot-new Vector2(CharacterHeight*.025f,CharacterHeight*.646f*breath);
    internal bool MouthOpen,AbsorbStarted,Jumped;
    private float exitAge=-1;
    internal float RestAge=-1;
    internal int Events;
    internal float ImpactAge=-1;
    internal int ImpactFrames;
    private static float Sat(float v)=>Math.Clamp(v,0,1);
    private static float S(float a,float b,float x){var v=Sat((x-a)/(b-a));return v*v*(3-2*v);}
    private static Vector2 Rot(Vector2 p,float a)=>new(p.X*Cos(a)-p.Y*Sin(a),p.X*Sin(a)+p.Y*Cos(a));
    private static readonly Color Icy=new(157,211,255), Violet=new(179,139,255), Bright=new(243,247,222);
    internal void Break(Vector2 world,float age,object item)
    {
        Events++;

        var pixel=world-new Vector2(Game1.viewport.X,Game1.viewport.Y);
        if(pixel.X < -128 || pixel.Y < -128 || pixel.X>Game1.viewport.Width+128 || pixel.Y>Game1.viewport.Height+128)return;
        var crop=item is StardewValley.Object o && o.IsWeeds();
        var wood=item is StardewValley.TerrainFeatures.Tree || item is StardewValley.Object twig && twig.IsTwig();
        Color dark=crop?new(35,88,53):wood?new(111,71,43):new(97,103,112);
        Color light=crop?new(140,180,83):wood?new(214,148,86):new(191,201,204);
        int count=reduceEffects?3:wood?13:10;
        int limit=reduceEffects?120:420;
        for(int i=0;i<count && shards.Count<limit;i++){
            float a=(i*.618f+(float)rng.NextDouble()*.17f)*2*PI;
            var step=new Vector2(Cos(a),Sin(a)*.78f);
            shards.Add(new Piece(world+step*6,step,58+(float)rng.NextDouble()*94,age,Color.Lerp(dark,light,(i%5)/4f),rng.Next(5,14)));
        }
    }
    private void Load(GraphicsDevice device)
    {
        for(int n=0;n<actors.Length;n++){
            using var f=RiftPass.Asset($"whale-pose{n}.png");
            var sprite=Texture2D.FromStream(device,f);
            var colors=new Color[sprite.Width*sprite.Height];sprite.GetData(colors);
            for(int i=0;i<colors.Length;i++){
                var v=colors[i]; colors[i]=Color.FromNonPremultiplied(v.R,v.G,v.B,v.A);
            }
            if(highDetail)
            {
                int width=sprite.Width,height=sprite.Height;
                colors=PixelDouble(colors,width,height);
                colors=PixelDouble(colors,width*2,height*2);
                sprite.Dispose();
                sprite=new Texture2D(device,width*4,height*4);
            }
            sprite.SetData(colors);actors[n]=sprite;
        }
    }
    // Scale2x preserves the palette and transparency while refining diagonal edges.
    private static Color[] PixelDouble(Color[] src,int w,int h)
    {
        var dst=new Color[src.Length*4];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int i=y*w+x,j=y*w*4+x*2;
            Color a=src[i],n=src[Math.Max(0,y-1)*w+x],s=src[Math.Min(h-1,y+1)*w+x],
                l=src[y*w+Math.Max(0,x-1)],r=src[y*w+Math.Min(w-1,x+1)];
            bool edge=n!=s && l!=r;
            dst[j]=edge && l==n?l:a;dst[j+1]=edge && n==r?r:a;
            dst[j+w*2]=edge && l==s?l:a;dst[j+w*2+1]=edge && s==r?r:a;
        }
        return dst;
    }
    internal void Draw(SpriteBatch b,ModConfig c,float t,float age,List<SingularityRenderer.Flight> flights,bool impactOnly=false)
    {
        if(!impactOnly && actors[0]==null)Load(b.GraphicsDevice);
        float w=Game1.viewport.Width,h=Game1.viewport.Height,u=h/720f;
        var camera=new Vector2(Game1.viewport.X,Game1.viewport.Y);
        var foot=ProjectFoot(camera);
        var center=foot;
        var px=Game1.staminaRect;
        void Trace(Vector2 a,Vector2 p,float width,Color shade)
        {
            Vector2 v=p-a;
            b.Draw(px,a,null,shade,Atan2(v.Y,v.X),Vector2.Zero,new Vector2(v.Length()+.45f,width*u),SpriteEffects.None,0);
        }
        void Arc(float rr,float a0,float a1,float width,Color shade)
        {
            Vector2 p=default;
            const int segments=34;
            for(int i=0;i<=segments;i++){
                float q=i/(float)segments,a=a0+(a1-a0)*q;
                var next=center+new Vector2(Cos(a)*rr,Sin(a)*rr*.77f);
                if(i!=0)Trace(p,next,width,shade*Pow(Max(0,Sin(q*PI)),.44f));
                p=next;
            }
        }
        if(ImpactAge<0 && (impactOnly || t>=1.67f))ImpactAge=impactOnly?0:age;
        float aFirst=ImpactAge<0?-1:(age-ImpactAge)*.001f;
        if(aFirst>=0 && aFirst<.37f)
           b.Draw(px,new Rectangle(0,0,(int)w,(int)h),Color.Black*(.15f*(1-S(0,.34f,aFirst))));
        if(aFirst>=0 && aFirst<.88f){
            ImpactFrames++;
            float radius=(27+Math.Min(490,h*.61f)*(1-Pow(1-Sat(aFirst/.9f),2.35f)))*u/Math.Max(1,u*.76f);
            float strength=S(0,.074f,aFirst)*(1-S(.24f,.88f,aFirst));
            for(int i=0;i<4;i++){
                float a=i*1.56f+aFirst*.18f;
                Arc(radius,a-.10f,a+1.27f,reduceEffects?2.8f:5f,(i%2==0?Icy:Bright)*strength);
                if(!reduceEffects)Arc(radius-9*u,a+.12f,a+1.03f,2.1f,Violet*(strength*.74f));
            }
        }
        for(int i=shards.Count-1;i>=0;i--){
            var p=shards[i]; float dt=(age-p.Born)*.001f;
            if(dt>1.14f){shards.RemoveAt(i);continue;}
            if(dt<0)continue;
            float reach=p.Speed*(1-Pow(1-Sat(dt/.72f),2.65f));
            var pos=p.Position-camera+p.Direction*reach-new Vector2(0,Sin(PI*Sat(dt/.72f))*34);
            float fade=1-S(.59f,1.13f,dt);
            if(dt<.38f)
                Trace(pos-p.Direction*(26*(1-dt/.38f)),pos,2.2f,Bright*(fade*(1-dt/.39f)));
            b.Draw(px,pos,null,p.Color*fade,dt*7+p.Direction.X,new Vector2(.5f),new Vector2(p.Size),SpriteEffects.None,0);
        }
        if(impactOnly)return;
        // Every pose is foot-anchored, so the silhouette changes without jumping between poses.
        float bodyH=CharacterHeight;
        bool falling=t<1.67f;
        bool gulp=AbsorbStarted && (RestAge<0 || age-RestAge<500f);
        float rest=RestAge<0?-1:age-RestAge;
        bool bracing=rest>=1430f && rest<1500f;
        if(rest>=1500f && exitAge<0){exitAge=age;Jumped=true;}
        float hop=exitAge<0?0:Sat((age-exitAge)/640f);
        MouthOpen=gulp;
        float sit=S(1.67f,2.09f,t);
        int pose=falling || Jumped ? 0 : t<2.09f || bracing ? 1 : gulp ? 3 : 2;
        var actor=actors[pose];
        float breath=gulp?1+.041f*Sin((t-4.38f)*13.4f):rest>=0?1-.083f*(1-S(500,625,rest)):1+.016f*Sin(t*4.1f);
        float drop=Pow(Sat((t-.80f)/.87f),1.85f);
        float targetY=foot.Y-(falling?heightAtCast*.601f*(1-drop):0);
        if(Jumped)targetY-=heightAtCast*.716f*(1-Pow(1-hop,1.43f));
        float squash=falling?1+.10f*drop:pose==1?.82f+.12f*sit:breath;
        float desired=pose==1?bodyH*.80f:bodyH;
        float actorScale=desired/actor.Height;
        float vanish=Jumped && hop>=1?0:1;
        var footNow=new Vector2(foot.X+(Jumped ? widthAtCast*.195f*(.58f*hop+.42f*hop*hop):0),targetY);
        var mouth=ProjectMouth(foot,breath);
        var pullGoal=mouth;
        if(t>.70f)
        {
            float shadow=S(.87f,1.66f,t)*(1-S(0,.35f,hop))*vanish;
            for(int j=-5;j<=5;j++){
                float width=46*u*characterScale*Sqrt(Max(0,1-(j/6f)*(j/6f)));
                var a=foot+new Vector2(-width,j*1.6f*u*characterScale);
                Trace(a,a+new Vector2(width*2,0),1.7f,Color.Black*(shadow*.31f));
            }
        }
        if(falling && t>.94f)
        {
            float k=S(.94f,1.61f,t)*(1-S(1.57f,1.67f,t));
            for(int i=0;i<6;i++){
                float pos=(i-2.5f)*bodyH*.114f;
                float len=bodyH*(.58f+(i*3%5)*.13f)*drop;
                var loc=footNow+new Vector2(pos,-bodyH*(.80f+.044f*i));
                Trace(loc-new Vector2(0,len),loc,1.6f,Icy*(.58f*k));
            }
        }
        if(gulp)
        {
            float inhale=S(4.38f,4.53f,t);
            for(int i=0;i<10;i++){
                float seed=i*.618f;
                float q=(t*.74f+seed)%1f;
                float a0=i*2.39996f;
                Vector2 P(float a){
                    float r0=(h*(.31f+(i%4)*.042f))*(1-a*a);
                    return mouth+Rot(new Vector2(Cos(a0)*r0,Sin(a0)*r0*.74f),a*a*1.46f);
                }
                var p0=P(q);
                float intensity=inhale*Pow(Max(0,Sin(PI*q)),.91f)*(.41f+.19f*Sin(i*4.3f));
                for(int j=1;j<14;j++){
                    var p1=P(Max(0,q-j*.015f));
                    Trace(p0,p1,2.45f,Color.Lerp(Icy,Bright,(i%4)*.24f)*(intensity*(1-j/14f)));
                    p0=p1;
                }
            }
        }
        if(t>.73f && vanish>.001f)
        {
            float width=actorScale*(pose==1?1.08f:gulp?1+.012f*Sin(t*17f):1f);
            b.Draw(actor,footNow,null,Color.White*vanish,falling?-.046f*(1-drop):Jumped?-.15f*hop:0,
                new Vector2(actor.Width*.5f,actor.Height),new Vector2(width,actorScale*squash),SpriteEffects.None,0);
        }
        foreach(var f in flights){
            if(f.Time<0)continue;
            float q=Sat(f.Time/f.Duration);
            Vector2 delta=f.Origin-camera-pullGoal;
            Vector2 At(float k){
                float z=.20f*k+.80f*k*k;
                return pullGoal+(1-z)*Rot(delta,1.22f*z)-new Vector2(0,Sin(PI*k)*24*u);
            }
            var pt=At(q);
            float opacity=1-S(.88f,1,q);
            Vector2 old=pt;
            for(int j=1;j<=15;j++){
                var now=At(Max(0,q-.0125f*j));
                var hue=Color.Lerp(Icy,Violet,(f.Seed%3)*.32f);
                Trace(old,now,4.5f,hue*(opacity*(1-j/16f)*.88f));
                if(j<6)Trace(old,now,1.8f,Bright*(opacity*(1-j/7f)));
                old=now;
            }
            float icon=Math.Clamp(2.65f*u,1.6f,5.0f)*(1-.61f*S(.72f,1,q));
            b.Draw(f.Texture,pt,f.Source,Color.White*opacity,q*3.8f,f.Source.Size.ToVector2()*.5f,icon,SpriteEffects.None,0);
        }
        if(Jumped && hop<.39f)
        {
            float dust=(1-S(0,.39f,hop))*.76f;
            for(int i=0;i<8;i++){
                float x=(i-3.5f)*(5+24*hop)*u*characterScale;
                float y=-(2+absDust(i))*u*characterScale*Sin(PI*Sat(hop/.54f));
                var from=foot+new Vector2(x,y);
                Trace(from,from+new Vector2(i<4?-5:5,2)*u,2.1f,Bright*dust);
            }
        }
    }
    private static int absDust(int seed)=>(seed*17)%8;
    public void Dispose(){foreach(var a in actors)a?.Dispose();shards.Clear();}
}
