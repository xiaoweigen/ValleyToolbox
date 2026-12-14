using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace FishCatchCount;

// Overlay only the native held icon. No farmer pose, item position or cleanup timing is written.
internal static class CleanupCoreGlow
{
    internal const float Duration=235;
    private static readonly Dictionary<string,Texture2D> masks=new(StringComparer.Ordinal);

    internal static float Strength(float age,bool reduced)
    {
        if(age<0 || age>=Duration)return 0;
        float fade=age<45 ? age/45 : (Duration-age)/(Duration-45);
        return Math.Clamp(fade,0,1)*(reduced?.42f:.65f);
    }

    internal static bool Draw(SpriteBatch batch,Vector2 nativePosition,Farmer farmer,string id,float age,bool reduced)
    {
        float strength=Strength(age,reduced);
        if(strength<=0)return false;
        try
        {
            if(!masks.TryGetValue(id,out var mask) || mask.IsDisposed || mask.GraphicsDevice!=batch.GraphicsDevice)
            {
                string file=id switch
                {
                    SingularityCore.Key=>"cleanup-world",
                    SingularityCore.RegionKey=>"cleanup-region",
                    SingularityCore.TrialWorldKey=>"cleanup-world-trial",
                    SingularityCore.TrialRegionKey=>"cleanup-region-trial",
                    _=>null
                };
                if(file==null)return false;
                using var data=RiftPass.Asset(file+"-glow.png");
                mask=Texture2D.FromStream(batch.GraphicsDevice,data);
                masks[id]=mask;
            }
            Color tint=SingularityCore.IsWorld(id)?new Color(255,225,169):new Color(183,236,255);
            float layer=Math.Max(0,(farmer.StandingPixel.Y+3)*.0001f)+.000002f;
            // The mask has 2 transparent pixels of padding; the icon itself is never redrawn or moved.
            batch.Draw(mask,nativePosition-new Vector2(8),null,tint*strength,0,Vector2.Zero,4f,SpriteEffects.None,layer);
            return true;
        }
        catch(Exception ex){ModEntry.Instance.Monitor.LogOnce("[CleanupCoreGlow] "+ex.GetType().Name,LogLevel.Warn);return false;}
    }

    internal static void Release()
    {
        foreach(var texture in masks.Values)texture.Dispose();
        masks.Clear();
    }
}