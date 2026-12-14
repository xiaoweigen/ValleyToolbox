using System;
using System.Linq;
using System.Collections;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using StardewValley.Menus;
using StardewModdingAPI;
using Obj=StardewValley.Object;
public sealed partial class Probe{
    const string parcel="(O)local.FishCatchCount_Parcel";
    void AllTest(){
        var f=Game1.currentLocation;var p=Game1.player;
        Point A(int i)=>new(30+i,23);
        Vector2 V(int i)=>A(i).ToVector2();
        var packs=Feature("SingularityPacks");
        const string reserve="local.FishCatchCount/ParcelQueue";
        const string payload="local.FishCatchCount/Contents";
        if(state==1){
            if(!Context.IsPlayerFree)return;
            Set("AutoQuickSave",false);
            Set("BlackHoleEnabled",true);
            Set("BlackHoleScope",0);
            Set("BlackHoleAll",true);
            Set("BlackHolePack",true);Set("BlackHoleGround",false);
            Set("BlackHoleProtect",new[]{"(BC)13","(O)336"});
            p.modData.Remove(reserve);
            p.Items.Clear();p.Items.OverwriteWith(Enumerable.Range(0,p.MaxItems).Select(i=>ItemRegistry.Create("(O)152",999)).ToList());
            for(int i=0;i<16;i++)Clear(f,A(i));
            f.objects[V(0)]=new Fence(V(0),"322",false);
            f.terrainFeatures[V(1)]=new Flooring("0");
            f.terrainFeatures[V(2)]=new HoeDirt(1,new Crop("472",32,23,f));
            f.terrainFeatures[V(3)]=new FruitTree("628",4);
            f.terrainFeatures[V(4)]=new FruitTree("628",0);
            f.objects[V(5)]=chest=new Chest(true);chest.Items.Add(ItemRegistry.Create("(O)386",8));
            Place(f,A(6),"(BC)12");
            Place(f,A(7),"(BC)12");machine=f.objects[V(7)];machine.heldObject.Value=(Obj)ItemRegistry.Create("(O)388",9);
            Place(f,A(8),"(BC)8");Place(f,A(9),"(O)599");
            Place(f,A(10),"(BC)13");Place(f,A(11),"(BC)12");f.objects[V(11)].MinutesUntilReady=50;
            Place(f,A(12),"(O)599");f.objects[V(12)].modData["Test/tag"]="keep";
            Place(f,A(13),"(BC)12");f.objects[V(13)].lastInputItem.Value=ItemRegistry.Create("(O)388");
            f.terrainFeatures[V(14)]=new HoeDirt(1,new Crop("890",44,23,f));
            old=PutLoot(f,A(1),"(O)336");
            foreach(var id in new[]{"72","74","60","62","64"}){
                var d=PutLoot(f,A(6),"(O)"+id);
                d.item.Stack=7;d.item.Quality=2;
            }
            BHKey();Require(Game1.activeClickableMenu is ConfirmationDialog,"all confirmation");
            Capture(Game1.activeClickableMenu,"all-confirm");
            Call(Game1.activeClickableMenu,"confirm");
            Require(Session!=null,"all active"); state=2;return;
        }
        if(Session!=null)return;
        Log("remain "+string.Join(",",Enumerable.Range(0,15).Where(i=>f.objects.ContainsKey(V(i))||f.terrainFeatures.ContainsKey(V(i)))));
        Require(!f.objects.ContainsKey(V(0))&&!f.terrainFeatures.ContainsKey(V(1)),"floor and fence");
        Require(f.terrainFeatures[V(2)] is HoeDirt soil && soil.crop==null,"crop gone, soil remains");
        Require(!f.terrainFeatures.ContainsKey(V(3))&&!f.terrainFeatures.ContainsKey(V(4)),"mature fruit tree and young fruit tree");
        Require(f.objects[V(5)]==chest && chest.Items[0].Stack==8 && machine==f.objects[V(7)] && machine.heldObject.Value.Stack==9,"held outputs and chest");
        Require(!f.objects.ContainsKey(V(6))&&!f.objects.ContainsKey(V(8))&&!f.objects.ContainsKey(V(9)),"empty equipment, scarecrow, sprinkler");
        Require(Enumerable.Range(10,4).All(i=>f.objects.ContainsKey(V(i))),"protected, running, moddata and input machine");
        Require(((HoeDirt)f.terrainFeatures[V(14)]).crop!=null,"quest crop");
        Require(p.modData.ContainsKey(reserve)&&!p.Items.Any(i=>i?.QualifiedItemId==parcel),"full backpack queued without replacing items");
        var saved=p.modData[reserve];
        Call(packs,"Claim");Require(p.modData[reserve]==saved,"claim when full is safe");
        p.Items[0]=null;
        Call(packs,"Claim");Require(p.Items[0]?.QualifiedItemId==parcel,"claim available slot");
        p.CurrentToolIndex=0;
        var par=p.Items[0];
        Require(par.maximumStackSize()==1,"cannot stack parcels");
        for(int i=1;i<p.Items.Count;i++)p.Items[i]=null;
        Call(packs,"Claim");
        var items=p.Items.Where(i=>i?.QualifiedItemId==parcel).ToList();
        Log("Parcels "+items.Count);
        int K(Item a)=>a.modData[payload].Split("\"Kind\"").Length-1;
        Require(items.All(i=>K(i)>=1 && K(i)<=4),"1 to 4 entries per parcel");
        var multi=items.First(i=>K(i)>1);
        p.CurrentToolIndex=p.Items.IndexOf(multi);
        for(int i=0;i<p.Items.Count;i++)if(p.Items[i]==null)p.Items[i]=ItemRegistry.Create("(O)152",999);
        var before=p.Items.ToArray();
        var stacks=before.Select(x=>x.Stack).ToArray();
        Call(packs,"Open");Require(p.Items.SequenceEqual(before)&&p.Items.Select(x=>x.Stack).SequenceEqual(stacks),"refused open has no partial changes");
        for(int i=0;i<p.Items.Count;i++)if(p.Items[i].QualifiedItemId!=parcel)p.Items[i]=null;
        var recovered=new System.Collections.Generic.List<Item>();
        foreach(var item in items){
            int i=p.Items.IndexOf(item);
            (p.Items[0],p.Items[i])=(p.Items[i],p.Items[0]);
            p.CurrentToolIndex=0;
            Call(packs,"Open");
            Require(!p.Items.Contains(item),"parcel opened");
            // Empty unpacked stacks into simulated storage before opening the next parcel.
            for(int j=0;j<p.Items.Count;j++)if(p.Items[j] is Item loot && loot.QualifiedItemId!=parcel){
                recovered.Add(loot);p.Items[j]=null;
            }
        }
        Require(!p.Items.Any(i=>i?.QualifiedItemId==parcel),"parcels opened");
        Require(recovered.Any(i=>i.QualifiedItemId=="(O)72"&&i.Stack==7&&i.Quality==2),"preserve quality, stack");
        Require(new[]{"(BC)12","(BC)8","(O)599"}.All(id=>recovered.Any(i=>i.QualifiedItemId==id)),"recover equipment");
        Require(recovered.All(i=>i.QualifiedItemId!="(O)336"),"protected drop not packed");
        Done();
    }
}
