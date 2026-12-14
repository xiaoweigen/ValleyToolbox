using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

public sealed partial class Probe
{
    private void RecycleTabs()
    {
        if(state!=1||!Context.IsPlayerFree)return;
        Set("AutoQuickSave",false);Set("BinAuto",false);
        var player=Game1.player;
        player.MaxItems=24;
        player.Items.OverwriteWith(Enumerable.Repeat<Item>(null,24).ToList());
        var aid=Feature("InventoryAid");
        var types=(HashSet<string>)AccessTools.Field(aid,"blacklist").GetValue(null);
        types.Clear();
        foreach(var id in DataLoader.Objects(Game1.content).Keys.Take(58))
            types.Add("(O)"+id);
        Require(types.Count>36,"fixture blacklist exceeds recovery capacity");
        var inv=(StardewValley.Inventories.Inventory)AccessTools.Property(aid,"Bin").GetValue(null);
        inv.Clear();
        for(int i=0;i<36;i++)inv.Add(ItemRegistry.Create("(O)388",i==0?17:1));
        var menu=AuditMenu("Recycle");
        IList Rows()=>(IList)Call(menu,"Settings");
        string TextKey(string key)=>(string)Call(Feature("PainPointMenu"),"Text",key);
        string Caption(object row)=>(string)AccessTools.Property(row.GetType(),"Caption").GetValue(row);
        Require(Rows().Count==36&&Rows().Cast<object>().All(r=>Caption(r)==TextKey("bin.take")),"default tab displays only the 36 recovered stacks");
        Call(menu,"MoveSettings",999);
        Require((int)Field(menu,"_settingsFirst")>0,"fixture scrolls to the bottom of the recovery list");
        var black=(Rectangle)Call(menu,"RecycleTab",true);
        menu.receiveLeftClick(black.Center.X,black.Center.Y,false);
        Require((bool)Field(menu,"_recycleBlacklist")&&(int)Field(menu,"_settingsFirst")==0,"the visible blacklist tab opens directly at top after scrolling recovery");
        Require(Rows().Cast<object>().Count(r=>Caption(r)==TextKey("bin.remove"))==types.Count
            && !Rows().Cast<object>().Any(r=>Caption(r)==TextKey("bin.take")),"blacklist shows every listed type without mixing in recovered items");
        Require(Rows().Cast<object>().Any(r=>Caption(r)==TextKey("bin.pick")),"multi-select picker stays in blacklist tab");
        var picker=(Rectangle)Call(menu,"SettingControl",(Rectangle)Call(menu,"SettingsRow",1));
        menu.receiveLeftClick(picker.Center.X,picker.Center.Y,false);
        Require(Field(menu,"_picking")!=null,"fixed tab still opens real blacklist picker");
        Call(menu,"CancelPicker");
        Require((bool)Field(menu,"_recycleBlacklist"),"closing picker returns to blacklist tab");
        var recovery=(Rectangle)Call(menu,"RecycleTab",false);
        menu.receiveLeftClick(recovery.Center.X,recovery.Center.Y,false);
        Require(!(bool)Field(menu,"_recycleBlacklist")&&(int)Field(menu,"_settingsFirst")==0&&Rows().Count==36,"recovery tab restores its own list without blacklist rows");
        var take=(Rectangle)Call(menu,"SettingControl",(Rectangle)Call(menu,"SettingsRow",0));
        menu.receiveLeftClick(take.Center.X,take.Center.Y,false);
        Require(inv.Count==35&&player.Items.CountId("(O)388")==17&&types.Count==58,"real recovery succeeds once and does not alter blacklist entries");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
