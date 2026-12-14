using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Inventories;
using Microsoft.Xna.Framework;

public sealed partial class Probe
{
    private const string NativeRegion="local.FishCatchCount.Cleanup.Region";
    private const string NativeWorld="local.FishCatchCount.Cleanup.World";
    private const string FixtureTwin="independent.Fixture.SameIngredients";
    private void RegisterNativeCraftFixture(IModHelper helper)
    {
        helper.Events.Content.AssetRequested+=(_,e)=>
        {
            if(e.NameWithoutLocale.IsEquivalentTo("Data/CraftingRecipes"))
                e.Edit(a=>a.AsDictionary<string,string>().Data.Add(FixtureTwin,"(O)334 1 (O)388 2/" + "Home" + "/(O)390 1/false/null"),
                    StardewModdingAPI.Events.AssetEditPriority.Late);
        };
    }
    private void NativeCraftUi()
    {
        if(state!=1 || !Context.IsPlayerFree)return;
        var p=Game1.player;
        var origKnown=p.craftingRecipes.Count();
        Require(p.craftingRecipes.ContainsKey(NativeRegion) && p.craftingRecipes.ContainsKey(NativeWorld),
            "existing save learns both native recipes without a mail quest or crafting command");
        Require(CraftingRecipe.craftingRecipes.ContainsKey("Chest") && CraftingRecipe.craftingRecipes.ContainsKey(FixtureTwin),
            "vanilla and separately added recipe entries coexist");
        Require(!CraftingRecipe.craftingRecipes.Values.Any(x=>x.Contains("local.FishCatchCount_Singularity_Trial")),
            "one-use trial items are not craftable");
        p.craftingRecipes[FixtureTwin]=0;
        float before=Utility.getCraftedRecipesPercent(p);
        var counted=CraftingRecipe.craftingRecipes.Keys.Where(x=>x!="Wedding Ring" && x!=NativeRegion && x!=NativeWorld).ToArray();
        int craftedBefore=counted.Count(x=>p.craftingRecipes.TryGetValue(x,out int n) && n>0);
        Require(Math.Abs(before-craftedBefore/(float)counted.Length)<.00001f,"uncrafted cleanup recipes do not lower vanilla perfection");
        Set("BlackHoleEnabled",true);
        void Empty()
        {
            foreach(var i in Enumerable.Range(0,p.MaxItems))p.Items[i]=null;
        }
        void Items(params (string id,int n)[] mats)
        {
            Empty();int i=0;foreach(var m in mats)p.Items[i++]=ItemRegistry.Create(m.id,m.n);
        }
        var menu=new GameMenu(GameMenu.craftingTab,-1,false);
        Game1.activeClickableMenu=menu;
        Require(menu.GetCurrentPage() is CraftingPage,"opened the real crafting tab through the game inventory menu");
        var page=(CraftingPage)menu.GetCurrentPage();
        var materialRows=(List<Dictionary<ClickableTextureComponent,CraftingRecipe>>)Field(page,"pagesOfCraftingRecipes");
        ClickableTextureComponent Find(CraftingPage target,string which)
        {
            var pages=(List<Dictionary<ClickableTextureComponent,CraftingRecipe>>)Field(target,"pagesOfCraftingRecipes");
            for(int j=0;j<pages.Count;j++)
            {
                var match=pages[j].FirstOrDefault(x=>x.Value.name==which);
                if(match.Key==null)continue;
                int now=(int)Field(target,"currentCraftingPage");
                while(now!=j){
                    var key=now<j?"downButton":"upButton";
                    var nav=(ClickableTextureComponent)Field(target,key);
                    target.receiveLeftClick(nav.bounds.Center.X,nav.bounds.Center.Y,false);
                    int next=(int)Field(target,"currentCraftingPage");
                    Require(next!=now,"native crafting page navigation accepts a click");
                    now=next;
                }
                return match.Key;
            }
            throw new Exception("Missing native recipe icon: "+which);
        }
        Item Held(CraftingPage target)=>(Item)Field(target,"heldItem");
        void Click(CraftingPage target,ClickableTextureComponent icon)
        {
            var pt=icon.bounds.Center;
            if(target==page)menu.receiveLeftClick(pt.X,pt.Y,false);
            else target.receiveLeftClick(pt.X,pt.Y,false);
        }
        void Store(CraftingPage target,int slot)
        {
            var inv=(InventoryMenu)Field(target,"inventory");
            var pt=inv.inventory[slot].bounds.Center;
            if(target==page)menu.receiveLeftClick(pt.X,pt.Y,false);
            else target.receiveLeftClick(pt.X,pt.Y,false);
            Require(Held(target)==null && p.Items[slot]!=null,"placing the crafted output in the backpack works");
        }
        Require(materialRows.SelectMany(x=>x.Values).Count(x=>x.name==NativeRegion || x.name==NativeWorld || x.name==FixtureTwin)==3,
            "both unique cleanup icons and a competing same-ingredients icon appear together");
        Items(("(O)334",1),("(O)388",1));
        var region=Find(page,NativeRegion);
        Click(page,region);
        Require(Held(page)==null && p.Items.CountId("(O)334")==1 && p.Items.CountId("(O)388")==1,"insufficient ingredients cannot craft or charge");
        Items(("(O)335",1),("(O)388",2));
        Click(page,region);
        Require(Held(page)==null && p.Items.CountId("(O)335")==1 && p.Items.CountId("(O)388")==2,
            "legacy iron bar is not accepted in place of copper");
        Items(("(O)334",2),("(O)388",4));
        Click(page,region);
        Require(Held(page)?.QualifiedItemId==regionKey && Held(page).Stack==1 &&
            p.Items.CountId("(O)334")==1 && p.Items.CountId("(O)388")==2,
            "native region click yields one core and charges 1 copper bar and 2 wood");
        Store(page,10);
        Require(Math.Abs(Utility.getCraftedRecipesPercent(p)-before)<.00001f,"crafting the region core does not change vanilla progress");
        Click(page,Find(page,FixtureTwin));
        Require(Held(page)?.QualifiedItemId=="(O)390" && p.Items.CountId("(O)334")==0 && p.Items.CountId("(O)388")==0,
            "same-ingredients competing recipe still crafts its own item, not a core");
        Store(page,9);
        Items(("(O)335",3),("(O)382",5),("(O)769",3),("(O)768",1));
        Click(page,Find(page,NativeWorld));
        Require(Held(page)?.QualifiedItemId==key && Held(page).Stack==1 &&
            new[]{"335","382","769","768"}.All(id=>p.Items.CountId("(O)"+id)==0),
            "native world click yields one permanent core and exactly charges original cost");
        Store(page,11);
        Require(Math.Abs(Utility.getCraftedRecipesPercent(p)-(craftedBefore+1)/(float)counted.Length)<.00001f,
            "other mod recipe still counts while this mod's world core does not");
        Require(p.craftingRecipes[NativeWorld]==1 && p.craftingRecipes[NativeRegion]==1 && p.craftingRecipes[FixtureTwin]==1
            && p.craftingRecipes.Count()==origKnown+1,"three native craft counters remain independent");
        menu.exitThisMenu(false);
        Empty();
        var chest=new Inventory();
        chest.Add(ItemRegistry.Create("(O)334",1));chest.Add(ItemRegistry.Create("(O)388",2));
        var workbench=new CraftingPage(100,80,800,650,false,true,new List<IInventory>{chest});
        Game1.activeClickableMenu=workbench;
        Click(workbench,Find(workbench,NativeRegion));
        Require(Held(workbench)?.QualifiedItemId==regionKey && !chest.Any(x=>x!=null),
            "native workbench crafting consumes connected-container ingredients exactly once");
        Store(workbench,11);
        workbench.exitThisMenu(false);
        Set("BlackHoleCheats",false);
        var toolbox=AuditMenu("BlackHole");
        var mt=Feature("PainPointMenu");
        var coreType=Feature("SingularityCore");
        object Prop(object o,string key)=>HarmonyLib.AccessTools.Property(o.GetType(),key).GetValue(o);
        int CheatRow(string label)
        {
            var lines=((System.Collections.IEnumerable)Call(toolbox,"SettingLines")).Cast<object>().ToArray();
            string name=(string)Call(mt,"Text","bh.cheat."+label);
            return Array.FindIndex(lines,x=>(string)Prop(Prop(x,"First"),"Title")==name);
        }
        Items(("(O)334",1),("(O)388",2));
        Require(CheatRow("region")<0 && CheatRow("world")<0 &&
            !(bool)Call(coreType,"ClaimCheat",false),"ordinary mode hides both free actions and rejects direct grant");
        Set("BlackHoleCheats",true);
        void ClickGrant(string label)
        {
            int index=CheatRow(label);
            Require(index>=0,"cheat menu shows "+label+" grant action");
            Call(toolbox,"MoveSettings",index-(int)Field(toolbox,"_settingsFirst"));
            var hit=(Rectangle)Call(toolbox,"SettingsRow",index-(int)Field(toolbox,"_settingsFirst"));
            var button=(Rectangle)Call(toolbox,"SettingControl",hit); toolbox.receiveLeftClick(button.Center.X,button.Center.Y,false);
        }
        ClickGrant("region");ClickGrant("world");ClickGrant("region");
        Require(p.Items.CountId(regionKey)==1 && p.Items.CountId(key)==1 &&
            p.Items.CountId("(O)334")==1 && p.Items.CountId("(O)388")==2,
            "free menu buttons grant permanent cores without materials or duplicate backpack cores");
        FillBag();
        ClickGrant("world");
        Require(p.Items.CountId(key)==0 && p.Items.CountId("(O)152")==p.MaxItems*999,"full backpack refuses free grant without changing items");
        var policy=Feature("RestrictionPolicy");
        var active=HarmonyLib.AccessTools.Property(policy,"Active");
        var original=(bool)active.GetValue(null);
        try
        {
            active.SetValue(null,true);
            Require(CheatRow("region")<0 && CheatRow("world")<0 &&
                !(bool)Call(coreType,"ClaimCheat",true),"restricted mode hides and blocks the free grant");
        }
        finally {active.SetValue(null,original);}
        toolbox.exitThisMenu(false);
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}
