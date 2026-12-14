using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using StardewModdingAPI;
using StardewValley;

namespace FishCatchCount;

internal sealed partial class SingularityPacks
{
    private static string hudQueueRaw;
    private static int hudQueueCount;
    internal static int ReserveHudCount()
    {
        if(!HasPending || !Game1.player.modData.TryGetValue(Reserve,out string raw))
        {
            hudQueueRaw=null;
            return hudQueueCount=0;
        }
        if(raw==hudQueueRaw)return hudQueueCount;
        hudQueueRaw=raw;
        hudQueueCount=0;
        try
        {
            var queue=JsonConvert.DeserializeObject<List<string>>(raw);
            if(queue!=null && queue.All(s=>!string.IsNullOrWhiteSpace(s)))hudQueueCount=queue.Count;
        }
        catch(JsonException){/* The existing claim path remains responsible for damaged data. */}
        return hudQueueCount;
    }

    private static Rectangle ReserveHudBounds()
        =>new(Math.Max(0,Game1.uiViewport.Width-112),Math.Max(0,Game1.uiViewport.Height-112),94,38);
    private static bool ReserveHudAllowed()=>Context.IsWorldReady && Game1.displayHUD && Context.IsPlayerFree
        && Safe && !Game1.isFestival() && Game1.activeClickableMenu==null && !Game1.player.UsingTool && !Preferences.Paused;
    private static bool TryReserveHudClick(Point mouse)
    {
        if(!ReserveHudAllowed() || !ReserveHudBounds().Contains(mouse) || ReserveHudCount()==0)return false;
        if(Game1.player.Items.Take(Game1.player.MaxItems).Any(item=>item==null))Claim();
        else Singularity.Reject("reserve-hud-full");
        return true;
    }
    private static Point ReserveMouse()=>new(Game1.getMouseX(),Game1.getMouseY());
    private static void RegisterReserveHud(IModHelper h)
    {
        h.Events.Input.ButtonPressed+=(_,e)=>
        {
            if(e.Button==SButton.MouseLeft && TryReserveHudClick(ReserveMouse()))h.Input.Suppress(e.Button);
        };
        h.Events.Display.RenderedHud+=(_,e)=>
        {
            if(!ReserveHudAllowed())return;
            int count=ReserveHudCount();
            if(count==0)return;
            var b=e.SpriteBatch;
            var r=ReserveHudBounds();
            bool hot=r.Contains(ReserveMouse());
            var ink=new Color(245,225,166);
            var border=new Color(175,117,60);
            b.Draw(Game1.staminaRect,new Rectangle(r.X+2,r.Y+3,r.Width,r.Height),Color.Black*.45f);
            b.Draw(Game1.staminaRect,r,border);
            b.Draw(Game1.staminaRect,new Rectangle(r.X+2,r.Y+2,r.Width-4,r.Height-4),
                hot?new Color(73,48,32):new Color(48,34,26));
            var icon=ItemRegistry.GetDataOrErrorItem(Key);
            b.Draw(icon.GetTexture(),new Rectangle(r.X+7,r.Y+4,30,30),icon.GetSourceRect(),Color.White);
            string amount=count>99?"99+":"× "+count;
            b.DrawString(Game1.smallFont,amount,new Vector2(r.X+42,r.Y+8),ink,0,Vector2.Zero,.82f,SpriteEffects.None,0);
            if(hot)
            {
                string text=Singularity.T("reserve-hud-hover");
                var size=Game1.smallFont.MeasureString(text)*.82f;
                int x=Math.Max(4,r.Right-(int)Math.Ceiling(size.X)-14),y=Math.Max(4,r.Y-(int)Math.Ceiling(size.Y)-14);
                b.Draw(Game1.staminaRect,new Rectangle(x,y,(int)Math.Ceiling(size.X)+14,(int)Math.Ceiling(size.Y)+8),new Color(48,34,26));
                b.DrawString(Game1.smallFont,text,new Vector2(x+7,y+4),ink,0,Vector2.Zero,.82f,SpriteEffects.None,0);
            }
        };
    }
}
