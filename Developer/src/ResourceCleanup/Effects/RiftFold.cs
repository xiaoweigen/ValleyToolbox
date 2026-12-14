using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using static System.MathF;

namespace FishCatchCount;

// Texture-free fallback previews the same traveling jagged silhouette without claiming terrain refraction.
internal static class RiftFold
{
    private static float S(float a,float b,float t){float v=Math.Clamp((t-a)/(b-a),0,1);return v*v*(3-2*v);}
    private static readonly Color Core=new(5,9,20), Steel=new(114,152,191), Mist=new(31,43,61);
    internal static void Draw(SpriteBatch b,Vector2 anchor,float t,bool low,int shake)
    {
        var v=Game1.viewport;
        if(v.Width<=0 || v.Height<=0 || t<=.07f || t>=1.70f)return;
        float reveal=-.18f+1.41f*S(.07f,.85f,t), close=1-S(1.02f,1.58f,t);
        float scale=S(.075f,.34f,t)*close;
        int n=low?84:132;
        int x=0;
        for(int i=0;i<n;i++)
        {
            float u=(i+.5f)/n,j=u*19, f=j-Floor(j);
            float A(int k)=>((k*1337+97)*(k*23+101)%401)/400f;
            int k=(int)j;
            float jag=.054f*(A(k)*(1-f)+A(k+1)*f-.5f);
            float y=v.Height*(.935f-.87f*u-.035f*Sin(7.5f*u+.2f)-.026f*Sin(18*u+1.1f)-jag);
            float show=S(-.027f,.085f,reveal-u);
            float a=scale*show*(.025f+.105f*(.63f+.27f*Sin(8*u-2.2f)+.10f*Sin(33.3f*u+2f)));
            int x2=(i+1)*v.Width/n,w=Math.Max(1,x2-x),hh=(int)(v.Height*a);
            if(hh>1)
            {
                int top=(int)y-hh/2;
                b.Draw(Game1.staminaRect,new Rectangle(x,top,w,hh),Core*(.97f*show));
                b.Draw(Game1.staminaRect,new Rectangle(x,top+hh/4,w,Math.Max(1,hh/11)),Mist*(.55f*scale*show));
                b.Draw(Game1.staminaRect,new Rectangle(x,top,w,Math.Max(1,v.Height/480)),Steel*(.64f*scale*show));
                b.Draw(Game1.staminaRect,new Rectangle(x,top+hh,w,Math.Max(1,v.Height/720)),Steel*(.45f*scale*show));
            }
            x=x2;
        }
    }
    internal static void DrawBreaks(SpriteBatch b,System.Collections.Generic.List<(Vector2 Position,float Age,Color Tint)> impacts,float age,bool low)
    {
        var view=Game1.viewport;
        if(view.Width<=0||view.Height<=0)return;
        var camera=new Vector2(view.X,view.Y);
        float scale=Max(.65f,view.Height/720f);
        float collapse=S(.91f,1.52f,age*.001f);
        for(int j=0;j<impacts.Count;j++){
            var (world,born,tint)=impacts[j];
            float seconds=(age-born)*.001f;
            if(seconds<0||seconds>.99f)continue;
            var source=world-camera;
            if(source.X < -72 || source.Y < -72 || source.X >view.Width+72 || source.Y>view.Height+72)continue;
            float p=S(0,.39f,seconds),fade=(1-S(.49f,.99f,seconds))*(1-.66f*collapse);
            float tier=1+((j*17)%13)/20f;
            for(int k=0;k<(low?3:6);k++){
                float angle=k*2.399963f+j*1.67f;
                Vector2 delta=new(Cos(angle),Sin(angle)*.59f);
                float reach=(24f+((j+2)*11+k*7)%31)*tier*scale;
                var at=source+delta*(reach*p);
                at.Y-=Sin(PI*S(0,.58f,seconds))*(10+3*k)*scale;
                float seamY=view.Height*(.935f-.87f*at.X/view.Width);
                float aim=(seamY-at.Y)*(.41f+.025f*k);
                at.Y+=collapse*Math.Clamp(aim,-84*scale,84*scale);
                float chip=(3.8f+k%3*1.9f)*scale*(1-.36f*p);
                float spin=angle+seconds*4.4f;
                b.Draw(Game1.staminaRect,at+new Vector2(scale*.8f,scale),null,new Color(20,18,29)*fade,spin,new Vector2(.5f),new Vector2(chip,chip*.63f),SpriteEffects.None,0);
                b.Draw(Game1.staminaRect,at,null,tint*fade,spin,new Vector2(.5f),new Vector2(chip,chip*.50f),SpriteEffects.None,0);
                if(k%2==0)b.Draw(Game1.staminaRect,at+delta*scale,null,new Color(233,225,197)*(.60f*fade),spin,new Vector2(.5f),new Vector2(chip*.56f,Max(1,scale)),SpriteEffects.None,0);
            }
            float bite=1-S(.012f,.112f,seconds);
            float spread=(3+22*S(0,.116f,seconds))*scale;
            if(bite>0)
              for(int k=0;k<4;k++){
                  float angle=k*PI*.5f+.41f+(j%3)*.30f;
                  var dir=new Vector2(Cos(angle),Sin(angle)*.62f);
                  b.Draw(Game1.staminaRect,source+dir*spread,null,new Color(239,194,133)*(bite*.62f),Atan2(dir.Y,dir.X),new Vector2(.3f,.5f),new Vector2(scale*(8+7*bite),Max(1,scale*1.35f)),SpriteEffects.None,0);
              }
        }
    }

}
