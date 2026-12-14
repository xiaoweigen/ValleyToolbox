using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Objects;
using StardewValley.Tools;
using Obj = StardewValley.Object;

public sealed partial class Probe
{
    private Type aid => Feature("InventoryAid");
    private Item[] Recycled => ((IEnumerable<Item>)AccessTools.Property(aid,"Recoverable").GetValue(null)).ToArray();
    private static Item Make(string id,int n=1,int q=0)=>ItemRegistry.Create("(O)"+id,n,q);
    private void PressBag(string key)
    {
        forcedKey=(KeybindList)Cfg(key);
        Require((bool)Call(aid,"Input"),key+" dispatched");
        forcedKey=null;
    }
    private Chest SetBox(int x,int y, params Item[] items)
    {
        var tile=Game1.player.Tile+new Vector2(x,y);
        var b=new Chest(true,tile,"130");
        b.Items.AddRange(items);
        Game1.currentLocation.objects[tile]=b;
        return b;
    }

    private void StorageTest()
    {
        var p=Game1.player;
        var bag=p.Items;
        if(state==1)
        {
            if(!Context.IsPlayerFree)return;
            foreach(string prop in new[]{"BagGuard","BoxDeposit","BoxFind","BinAuto","QuickSave"})Set(prop,true);
            Set("BagAuto",false);Set("BoxRadius",4);Set("BoxKeepBar",true);Set("BagKeepBar",true);
            if(suite=="bhStorageLoad")
            {
                Require(Recycled.Length==1 && Recycled[0].QualifiedItemId=="(O)390" && Recycled[0].Stack==7 && Recycled[0].Quality==2,"exact recycle contents persisted across process restart");
                Require((bool)Call(aid,"Marked",Make("388")) && !Make("388").canBeTrashed(),"trash protection persisted");
                Require(((IEnumerable<string>)AccessTools.Property(aid,"Blacklist").GetValue(null)).Contains("(O)390"),"blacklist persisted");
                Set("BinAuto",false);
                Call(aid,"Recover",Recycled.Single());
                Require(Recycled.Length==0 && bag.Any(x=>x?.ItemId=="390" && x.Quality==2 && x.Stack==7),"recovered with auto mode off");
                Set("BinAuto",true);
                var bin = (StardewValley.Inventories.Inventory)AccessTools.Property(aid,"Bin").GetValue(null);
                while(bin.Count<36) bin.Add(Make("152",999));
                bag[27]=Make("390",9);
                state=90;wait=0;return;
            }
            Require(Session==null && Recycled.Length==0,"isolated clean bin");
            p.MaxItems=36;
            while(bag.Count<36)bag.Add(null);
            for(int i=0;i<bag.Count;i++)bag[i]=null;
            p.CurrentToolIndex=0;
            bag[0]=Make("388",4);
            bag[2]=Make("390",3);
            var anchor=bag[0];
            Require(anchor.canBeTrashed(),"normal wood initially trashable");
            PressBag("BagGuardKey");
            Require(!anchor.canBeTrashed() && !Make("388",1,2).canBeTrashed() && Make("390").canBeTrashed(),"guard by type and quality, unrelated item unchanged");
            bag[17]=Make("388",8);bag[18]=new Axe();bag[19]=Make("390",10);
            var quest=(Obj)Make("390",2);quest.questItem.Value=true;bag[23]=quest;
            var special=Make("390",5);special.modData["test"]="tag";bag[24]=special;
            PressBag("BagSortKey");
            Require(bag[0]==anchor && bag[2].Stack==3 && bag[12]?.Stack==10 && bag[17]?.Stack==8 && bag[18] is Axe && bag[23]==quest && bag[24]==special,"sort anchors toolbar, guard, quest, tool and metadata");
            Require(!(bool)Call(aid,"SortBag"),"idempotent sort");
            foreach(var tile in Game1.currentLocation.objects.Pairs.Where(pair=>pair.Value is Chest && Vector2.Distance(p.Tile,pair.Key)<7).Select(pair=>pair.Key).ToArray())
                Game1.currentLocation.objects.Remove(tile);
            var near=SetBox(1,0,Make("390",998),Make("388",2));
            var far=SetBox(5,0,Make("390",4));
            var fridge=SetBox(0,1,Make("390",5));fridge.fridge.Value=true;
            var other=SetBox(1,1,Make("390",6));other.specialChestType.Value=Chest.SpecialChestTypes.JunimoChest;
            bag[20]=Make("72",3);bag[21]=Make("390",1,2);
            var cat=((ValueTuple<string,string>[])Call(aid,"Catalog"));
            Log("near="+near.QualifiedItemId+" catalog="+string.Join(",",cat.Select(c=>c.Item2)));
            Require(cat.Any(c=>c.Item1=="(O)390" && c.Item2.EndsWith("998")),"catalog excludes fridge, special and distant chests");
            PressBag("BoxFindKey");
            Require(((System.Collections.IDictionary)AccessTools.Field(aid,"markers").GetValue(null)).Count==1,"locates matching chest");
            PressBag("BoxDepositKey");
            Require(near.Items[0].Stack==999 && near.Items[2].Stack==9 && bag[12]==null && bag[2].Stack==3,"fills partial stack then moves remainder");
            Require(near.Items[1].Stack==2 && bag[17].Stack==8 && bag[20].Stack==3 && bag[21].Quality==2 && bag[23]==quest && bag[24]==special,"protected, unmatched, quality, quest and tagged items retained");
            Require(far.Items[0].Stack==4 && fridge.Items[0].Stack==5 && other.Items[0].Stack==6,"excluded chests untouched");
            for(int i=near.Items.Count;i<near.GetActualCapacity();i++)near.Items.Add(Make("152",999));
            near.Items[2].Stack=999;
            bag[15]=Make("390",8);
            Require((int)Call(aid,"Deposit")==0 && bag[15].Stack==8,"full chest keeps source");
            foreach(var name in new[]{"Backpack","Storage","Recycle","Hotkeys","Help"}){
                var menu=AuditMenu(name);Capture(menu,"bag-"+name);Game1.exitActiveMenu();
            }
            state++;wait=0;return;
        }
        if(state==90)
        {
            Require(bag[27]?.ItemId=="390" && bag[27].Stack==9 && Recycled.Length==36,"full bin rejects pickup without loss");
            Call(aid,"ToggleBlacklist","(O)390");
            Require(!((IEnumerable<string>)AccessTools.Property(aid,"Blacklist").GetValue(null)).Any(),"blacklist removable without holding item");
            Set("BinAuto",false);
            bag[0]=Make("388");bag[1]=Make("390");bag[2]=Make("390",4,2);bag[3]=new Axe();
            bag[4]=Make("72");bag[5]=Make("168");bag[6]=Make("169");bag[7]=Make("170");bag[8]=Make("757");
            bag[9]=Make("60");bag[10]=Make("382");bag[11]=Make("334");bag[12]=Make("24");
            p.CurrentToolIndex=1;
            var m=AuditMenu("Recycle");
            void Click(Rectangle r)=>m.receiveLeftClick(r.Center.X,r.Center.Y);
            void Begin()=>Click((Rectangle)Call(m,"SettingControl",Call(m,"SettingsRow",2)));
            void Pick(int n)=>Click((Rectangle)Call(m,"PickCell",n));
            string[] Listed()=>((IEnumerable<string>)AccessTools.Property(aid,"Blacklist").GetValue(null)).ToArray();
            Begin();
            string[] Ids()=>((Array)Field(m,"_picking")).Cast<object>().Select(e=>(string)AccessTools.Property(e.GetType(),"Id").GetValue(e)).ToArray();
            var items=Ids();
            Log("catalog count="+items.Length);
            Require(items.Length>1000 && items.Any(s=>s.StartsWith("(H)")) && items.Contains("(O)388") && items.Count(i=>i=="(O)390")==1,"all-item catalog includes absent types, unique by ID");
            Require(!items.Contains("(O)757"),"unresolved object is not selectable");
            Pick(0);Pick(1);
            m.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Escape);
            Require(Listed().Length==0 && Field(m,"_picking")==null && Game1.activeClickableMenu==m,"escape discards draft without closing menu");
            Begin();Pick(0);Pick(1);Pick(2);Pick(2);
            Capture(m,"bag-picker");
            Click((Rectangle)AccessTools.Property(m.GetType(),"ApplyPick").GetValue(m));
            Require(Listed().Length==2 && Listed().Contains(items[0]) && Listed().Contains(items[1]),"multi-select applies only checked types");
            Require(bag[2].Stack==4 && Recycled.Length==36 && !(bool)Cfg("BinAuto"),"confirm leaves inventory and auto switch untouched");
            Done();return;
        }
        if(state==2)
        {
            p.CurrentToolIndex=2;
            PressBag("BinKey");
            Set("BagAuto",true);
            bag[35]=Make("72",5);
            bag[15].Stack+=4;
            bag[29]=Make("390",3);
            state++;wait=0;return;
        }
        if(state==3)
        {
            if(wait<60)return;
            Log("bin="+string.Join(",",Recycled.Select(i=>i.ItemId+"x"+i.Stack))+" stone="+bag.CountId("(O)390"));
            Require(Recycled.Sum(i=>i.Stack)==7 && bag[2].Stack==3 && bag.Any(i=>i?.ItemId=="390" && i.Stack==8),"actual additions and quantity increases only");
            Require(bag[35]==null && bag.Any(i=>i?.ItemId=="72" && i.Stack==5),"automatic sort after pickup");
            Set("BagAuto",false);
            for(int i=0;i<bag.Count;i++)bag[i]=Make("152",999);
            var stack=Recycled.Single();
            Call(aid,"Recover",stack);
            Require(Recycled.Single()==stack && stack.Stack==7 && bag.All(x=>x.Stack==999),"full bag rejected without loss");
            bag[14]=Make("390",996);bag[15]=null;
            var menu=AuditMenu("Recycle");Capture(menu,"bag-bin-full");
            Call(aid,"Recover",stack);
            Require(Recycled.Length==0 && bag[14].Stack==999 && bag[15].Stack==4,"menu recovery fills partial stack and empty slot");
            state++;wait=0;return;
        }
        if(state==4)
        {
            Require(Recycled.Length==0 && bag[14].Stack==999 && bag[15].Stack==4,"no immediate re-recycling");
            p.CurrentToolIndex=15;
            PressBag("BagGuardKey");
            bag[22]=Make("390",8);
            state++;wait=0;return;
        }
        if(state==5)
        {
            Require(Recycled.Length==0 && bag[22]?.Stack==8,"protection wins over blacklist");
            PressBag("BagGuardKey");
            bag[21]=Make("390",7,2);
            state++;wait=0;return;
        }
        if(state==6)
        {
            Require(Recycled.Single().Stack==7 && Recycled.Single().Quality==2 && bag[21]==null,"quality retained and existing stacks untouched");
            string path=(string)AccessTools.Method(AccessTools.TypeByName("StardewValley.Program"),"GetSavesFolder").Invoke(null,null);
            Require(Path.GetFullPath(path)==Path.GetFullPath(Path.Combine(root,"Saves")),"storage test save redirected");
            Require((bool)Call(checkpoint,"Begin"),"checkpoint launched");
            state++;wait=0;return;
        }
        if(AccessTools.Field(checkpoint,"writer").GetValue(null)!=null || Game1.activeClickableMenu!=null || wait<45)return;
        Require(File.ReadAllText(SaveFile()).Contains("local.FishCatchCount/Recycle/"),"saved private recycle inventory");
        Done();
    }
}
