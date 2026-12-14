using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using Obj=StardewValley.Object;
public sealed partial class Probe
{
    private void LootCatalog(){
        if(!Context.IsPlayerFree)return;
        Set("BlackHoleProtect",new[]{"(O)336"});
        var plan=Activator.CreateInstance(Feature("SingularityWorld"),System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new object[]{config,true,Array.Empty<string>()},CultureInfo.InvariantCulture);
        var rs=Activator.CreateInstance(Feature("SingularityResources"),System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new[]{plan},CultureInfo.InvariantCulture);
        var tagged=(HashSet<Debris>)Field(rs,"dismantled");
        var data=DataLoader.Objects(Game1.content).Keys.Select(x=>"(O)"+x).Concat(DataLoader.BigCraftables(Game1.content).Keys.Select(x=>"(BC)"+x)).Distinct().Where(x=>!x.Contains("local.FishCatchCount",StringComparison.Ordinal)).ToArray();
        var inventory=new List<string>{"id\tname\tdebrisKind\tcollectible\tessential\tquest\tspecial\tprotected\temptyEquipment\tdismantledResult\tstacks"};
        var result=new Dictionary<string,bool>();
        int rare=0, protectedCount=0, normal=0;
        Vector2 pos=Game1.player.StandingPixel.ToVector2();
        foreach(var id in data){
            if(ItemRegistry.Create(id,allowNull:true) is not Obj item)continue;
            var drop=new Debris(item,pos,pos);
            bool accepted=Call(rs,"Loose",drop,false)!=null;
            bool safe=(bool)Call(Feature("SingularityWorld"),"EmptyEquipment",item);
            // Record dismantling classification independently from ordinary thrown items.
            bool dismantledOk=false;
            if(safe){
                tagged.Add(drop);
                dismantledOk=Call(rs,"Loose",drop,false)!=null;
                tagged.Remove(drop);
            }
            if(item.IsScarecrow() && safe && dismantledOk)rare++;
            if(drop.isEssentialItem())protectedCount++;
            if(accepted)normal++;
            result[id]=accepted;
            inventory.Add(string.Join("\t",id,item.Name.Replace('\t',' '),drop.debrisType.Value,accepted,drop.isEssentialItem(),item.questItem.Value,item.specialItem,id=="(O)336",safe,dismantledOk,item.maximumStackSize()));
        }
        Require(data.Length>500,"all vanilla object/big craftable IDs examined");
        Require(rare>=9,"ordinary scarecrow and all vanilla rarecrow variants pass dismantled filter");
        Require(new[]{"(O)Moss","(O)MossySeed","(O)Broccoli","(O)BroccoliSeeds","(O)MysteryBox","(O)MysticSyrup","(O)SmokedFish","(O)388","(O)390","(O)599","(BC)8","(BC)110"}.All(id=>result.TryGetValue(id,out bool keep)&&keep),"representative normal, named and equipment drops accepted");
        Require(!result["(O)336"] && !result["(O)73"] && !result["(BC)130"] && !result["(O)CalicoEgg"] && !result["(O)TroutDerbyTag"] && !result["(O)PrizeTicket"],"explicit exemption, golden walnut and storage item protected");
        File.WriteAllLines(Path.Combine(root,"loose-catalog.tsv"),inventory);
        Record("classified",$"catalog={data.Length} collection={normal} essential={protectedCount} scarecrowVariants={rare}");
        state=-1;Log("PASS");GameRunner.instance.Exit();
    }
}