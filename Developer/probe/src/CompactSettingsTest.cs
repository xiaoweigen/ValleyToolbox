using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

public sealed partial class Probe
{
    private void UiCompact()
    {
        if(state!=1 || !Context.IsPlayerFree)return;
        var type=Feature("PainPointMenu");
        var menu=AuditMenu("Fishing");
        var bodyField=AccessTools.Field(type,"_settingsBody");
        var firstField=AccessTools.Field(type,"_settingsFirst");
        var original=(Rectangle)bodyField.GetValue(menu);
        var wide=new Rectangle(original.X,original.Y,940,580);
        bodyField.SetValue(menu,wide);
        firstField.SetValue(menu,0);
        var collect=(string)Call(type,"Text","fish.auto.collect");
        var treasure=(string)Call(type,"Text","fish.auto.treasure");
        object P(object o,string name)=>o==null?null:AccessTools.Property(o.GetType(),name).GetValue(o);
        string Title(object o)=>P(o,"Title") as string;
        object[] Lines() => ((IEnumerable)Call(menu,"SettingLines")).Cast<object>().ToArray();
        var rows=Lines();
        int row=Array.FindIndex(rows,x=>Title(P(x,"First"))==collect && Title(P(x,"Second"))==treasure);
        Require(row>=0,"related collection settings share a row in the wide viewport");
        var master=rows.Single(x=>Title(P(x,"First"))==(string)Call(type,"Text","fish.auto.enabled"));
        var choice=rows.Single(x=>Title(P(x,"First"))==(string)Call(type,"Text","fish.auto.game"));
        Require(P(master,"Second")==null && P(choice,"Second")==null,"master and minigame choice stay full width");
        var bounds=(Rectangle)Call(menu,"SettingsRow",row);
        var left=(Rectangle)Call(type,"SettingCell",bounds,true,false);
        var right=(Rectangle)Call(type,"SettingCell",bounds,true,true);
        bool a=(bool)Cfg("AutoFishCollect"),b=(bool)Cfg("AutoFishTreasure");
        Call(menu,"ClickSettings",left.Right+3,bounds.Center.Y);
        Require((bool)Cfg("AutoFishCollect")==a && (bool)Cfg("AutoFishTreasure")==b,"gutter clicks do not toggle either setting");
        Call(menu,"ClickSettings",left.X+15,bounds.Center.Y);
        Require((bool)Cfg("AutoFishCollect")!=a && (bool)Cfg("AutoFishTreasure")==b,"left label toggles left setting only");
        Call(menu,"ClickSettings",right.X+15,bounds.Center.Y);
        Require((bool)Cfg("AutoFishCollect")!=a && (bool)Cfg("AutoFishTreasure")!=b,"right label toggles right setting only");
        Require(!(bool)Call(type,"CanPair","a","a",750,355f,70f),"long translated text falls back to own row");
        bodyField.SetValue(menu,new Rectangle(original.X,original.Y,420,400));
        Require(Lines().All(x=>P(x,"Second")==null),"narrow viewport switches back to one column");
        bodyField.SetValue(menu,original);
        Call(menu,"MoveSettings",999);
        Require((int)firstField.GetValue(menu)==Math.Max(0,Lines().Length-(int)AccessTools.Property(type,"SettingsCapacity").GetValue(menu)),
            "scroll ends at the actual visual row count");
        Call(menu,"MoveSettings",-999);
        Capture(menu,"layout-fishing");
        menu.exitThisMenu(false);
        foreach(var page in new[]{"Coverage","Passage","Chains","SmartTools","BlackHole"})
        {
            menu=AuditMenu(page);
            bodyField.SetValue(menu,wide);
            Require(Lines().Any(x=>P(x,"Second")!=null),page+" exercises the shared paired renderer");
            menu.exitThisMenu(false);
        }
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
