using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
public sealed partial class Probe
{
    private void NavigationFrequency()
    {
        if(state!=1||!Context.IsPlayerFree)return;
        Set("AutoQuickSave",false);
        var pins=(List<string>)Cfg("PinnedPages");
        pins.Clear();
        var menu=AuditMenu("Forage");
        string[] Order()=>((IEnumerable)Call(menu,"Navigation")).Cast<object>().Select(x=>x.ToString()).ToArray();
        var expected=new[]{"BlackHole","Storage","Recycle","Inspection","Forage","Backpack"};
        var ordering=Order();
        Require(ordering.Take(expected.Length).SequenceEqual(expected),"common actions are first in the default menu");
        Require(ordering.Distinct().Count()==ordering.Length && !ordering.Contains("Routes"),"no duplicate pages and routes remain a dedicated shortcut");
        Require(Array.IndexOf(ordering,"ToolMotion")>Array.IndexOf(ordering,"Backpack")
            && Array.IndexOf(ordering,"Restriction")>Array.IndexOf(ordering,"BlackHole"),"configuration-only pages are below frequent actions");
        var rects=(IList)Field(menu,"_navRects");
        Point NavPoint(string p) {
            var pg=Enum.Parse(Field(menu,"_page").GetType(),p);
            return ((Rectangle)rects[Convert.ToInt32(pg)]).Center;
        }
        var c=NavPoint("Storage");
        menu.receiveLeftClick(c.X,c.Y,false);
        Require(Field(menu,"_page").ToString()=="Storage","actual click on early navigation row opens the right page");
        pins.Add("Restriction");
        Call(menu,"RevealPage");
        Require(Order()[0]=="Restriction","user-pinned settings keep priority over defaults");
        AccessTools.Field(menu.GetType(),"_query").SetValue(menu,"ToolMotion");
        Call(menu,"RevealPage");
        Require(Order().SequenceEqual(new[]{"ToolMotion"}),"search preserves access to a lower-frequency setting");
        c=NavPoint("ToolMotion");
        menu.receiveLeftClick(c.X,c.Y,false);
        Require(Field(menu,"_page").ToString()=="ToolMotion","filtered result maps to correct page on click");
        pins.Clear();Game1.exitActiveMenu();
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
