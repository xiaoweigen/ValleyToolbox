using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Reflection;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Network;

public sealed partial class Probe
{
    private bool guestChecked, joined, slotSent;
    private int clientTicks, started;
    private long hostId;
    private static void LimitToLocal(Harmony h)
    {
        // Test-only. Bind the built-in local co-op listener solely to this PC.
        var asm=Assembly.Load("Lidgren.Network");
        var ctor=AccessTools.Constructor(asm.GetType("Lidgren.Network.NetServer"),new[]{asm.GetType("Lidgren.Network.NetPeerConfiguration")});
        h.Patch(ctor,prefix:new HarmonyMethod(typeof(Probe),nameof(LoopbackOnly)));
    }
    private static void LoopbackOnly(object __0)
    {
        var property=AccessTools.Property(__0.GetType(),"LocalAddress");
        property.SetValue(__0,IPAddress.Loopback);
        Require(IPAddress.Loopback.Equals(property.GetValue(__0)),"local listener uses loopback");
    }
    private void CheckDenied(string role)
    {
        Log($"{role} screen={Context.ScreenId} mode={Game1.multiplayerMode} split={Context.IsSplitScreen} multiplayer={Context.IsMultiplayer} online={Game1.getOnlineFarmers().Count()}");
        var p=Game1.player;
        var bag=p.Items.ToArray();
        string balance=p.modData.TryGetValue("local.FishCatchCount/ParcelQueue",out var raw)?raw:null;
        Require(!(bool)Call(checkpoint,"Available") && !(bool)Call(checkpoint,"Begin"),role+" no local save");
        Require(!(bool)Call(Feature("SingularityCore"),"Craft",true),role+" cannot claim a core");
        var oldMenu=Game1.activeClickableMenu;
        Call(black,"Preview",oldMenu,false,0,null);
        Require(Session==null && Game1.activeClickableMenu==oldMenu,role+" no cast");
        Call(Feature("SingularityPacks"),"Claim");
        Set("BoxDeposit",true);Set("BoxFind",true);Set("BagGuard",true);Set("BinAuto",true);
        var aid=Feature("InventoryAid");
        Require(!(bool)Call(aid,"SortBag") && (int)Call(aid,"Deposit")==0 && ((Array)Call(aid,"Catalog")).Length==0,role+" no sorting, chest transfers or scans");
        Require(!((System.Collections.Generic.IEnumerable<Item>)AccessTools.Property(aid,"Recoverable").GetValue(null)).Any(),role+" no recycle inventory");
        Require(bag.SequenceEqual(p.Items) && (p.modData.TryGetValue("local.FishCatchCount/ParcelQueue",out var after)?after:null)==balance,role+" reserve and inventory unchanged");
    }
    private void Host()
    {
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            Set("AutoQuickSave",false);Set("QuickSave",true);Set("BlackHoleEnabled",true);Set("BlackHoleRequireCore",false);
            hostId=Game1.player.UniqueMultiplayerID;
            Require((bool)Call(checkpoint,"Available"),"solo save available before hosting");
            var farm=Game1.getFarm();
            Require(farm.buildStructure("Cabin",new Vector2(29,20),Game1.player,out var building,true,true),"temporary cabin built");
            building.FinishConstruction();
            var cabin=(Cabin)building.GetIndoors();
            if(!Game1.getAllFarmhands().Any())cabin.CreateFarmhand();
            var farmhand=Game1.getAllFarmhands().First();
            farmhand.Name="Probe";
            farmhand.isCustomized.Value=true;
            farmhand.homeLocation.Value=cabin.NameOrUniqueName;
            Game1.StartLocalMultiplayerIfNecessary();
            Require(Game1.server!=null && Game1.server.IsLocalMultiplayerInitiatedServer(),"local-only host started");
            CheckDenied("host before join");
            started=tick;state=2;return;
        }
        if(state==2 && tick-started>45)
        {
            state=3;
            GameRunner.instance.AddGameInstance(PlayerIndex.Two);
            Log("Second game instance requested");
            return;
        }
        if(state==3 && tick%120==0)Log("host online="+Game1.getOnlineFarmers().Count()+" split="+Context.IsSplitScreen+" guestTicks="+clientTicks);
        if(state==3 && guestChecked && Game1.getOnlineFarmers().Count()==2)
        {
            Require(Context.IsSplitScreen && Context.IsMultiplayer && Game1.IsMasterGame,"two farmers connected, primary screen");
            CheckDenied("host after join");
            Done();
        }
        if(tick-started>1400)throw new TimeoutException("second player join");
    }
    private void Guest()
    {
        clientTicks++;
        var menu=Game1.activeClickableMenu;
        var sub=menu is TitleMenu?TitleMenu.subMenu:menu;
        if(clientTicks==1 || clientTicks%90==0)Log($"guest menu={menu?.GetType().Name} sub={sub?.GetType().Name} world={Context.IsWorldReady} mode={Game1.multiplayerMode}");
        if(!Context.IsWorldReady && !joined && clientTicks>=15){
            if(sub is not FarmhandMenu){
                var client=((Multiplayer)AccessTools.Field(typeof(Game1),"multiplayer").GetValue(null)).InitClient(new LidgrenClient("127.0.0.1"));
                if(menu is TitleMenu)TitleMenu.subMenu=new FarmhandMenu(client);
                else Game1.activeClickableMenu=new FarmhandMenu(client);
            }
            joined=true;
        }
        if(sub is FarmhandMenu fm && !slotSent && Field(fm,"menuSlots") is IList list && list.Count>0)
        {
            Log("Choosing "+list[0].GetType().Name);
            slotSent=true;
            Call(list[0],"Activate");
        }
        if(Context.IsWorldReady && !guestChecked && Game1.player!=null && Game1.getOnlineFarmers().Count()>=2)
        {
            Require(Game1.player.UniqueMultiplayerID!=hostId && !Context.IsMainPlayer && Game1.client!=null,"second screen connected as a distinct farmhand");
            CheckDenied("farmhand");
            guestChecked=true;
        }
    }
}
