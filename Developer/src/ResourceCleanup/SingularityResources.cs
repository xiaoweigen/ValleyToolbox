using System.Linq;
using System;
using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Tools;
using StardewValley.TerrainFeatures;
using Obj=StardewValley.Object;

namespace FishCatchCount;

internal sealed class SingularityResources
{
    private static readonly AccessTools.FieldRef<Tool, Farmer> Last = AccessTools.FieldRefAccess<Tool, Farmer>("lastUser");
    private static readonly AccessTools.FieldRef<Tree,float> Rotation=AccessTools.FieldRefAccess<Tree,float>("shakeRotation");
    private static readonly AccessTools.FieldRef<FruitTree,float> FruitRotation=AccessTools.FieldRefAccess<FruitTree,float>("shakeRotation");
    private readonly HashSet<Debris> dismantled=new();
    private readonly Axe axe=new();
    private readonly Pickaxe pick=new();
    private readonly MeleeWeapon blade=(MeleeWeapon)ItemRegistry.Create("(W)47");
    private readonly SingularityWorld world;
    internal SingularityResources(SingularityWorld plan)
    {
        world=plan;
        foreach(Tool tool in new Tool[]{axe,pick,blade}) Last(tool)=Game1.player;
    }

    internal bool Harvest(GameLocation map,Vector2 tile,object entity,SingularityPacks packs,Netcode.NetCollection<Debris>.ContentsChangeEvent onCropDrop,Action<Item> onPickedFruit)
    {
        if(!world.CanHarvest(map,tile,entity))return false;
        if(entity is Obj obj)
        {
            // A batch must not run map-interaction scripts. Resolve ordinary forage
            // with vanilla quality/XP and commit the safe result to the same reserve,
            // including on the current map or when the backpack is full.
            return HarvestLooseForage(map,tile,obj,Game1.player,packs);
        }
        if(entity is FruitTree tree)
        {
            if(!packs.CanStoreOwner())return false;
            bool picked=false;
            // FruitTree stores real items (including their original quality).
            // Avoid a shake: it would release all fruit, even protected items.
            for(int i=tree.fruit.Count-1;i>=0;i--)
            {
                if(!world.CanPickTreeFruit(tree.fruit[i]) || tree.fruit[i] is not Obj fruit)continue;
                var entry=SingularityPacks.PrepareForage(fruit,fruit.Stack);
                tree.fruit.RemoveAt(i);
                packs.Record(entry);
                onPickedFruit(fruit);
                picked=true;
            }
            return picked;
        }
        if(entity is not HoeDirt soil || soil.crop is not Crop crop)return false;
        int phase=crop.dayOfCurrentPhase.Value;
        bool full=crop.fullyGrown.Value;
        // Vanilla crop harvest computes yields; the scythe route emits the primary
        // output as native ground debris instead of interrupting on inventory space.
        map.debris.OnValueAdded+=onCropDrop;
        try
        {
            bool remove=crop.harvest((int)tile.X,(int)tile.Y,soil,null,true);
            if(remove && ReferenceEquals(soil.crop,crop))soil.destroyCrop(false);
            return remove || !ReferenceEquals(soil.crop,crop) || phase!=crop.dayOfCurrentPhase.Value || full!=crop.fullyGrown.Value;
        }
        finally {map.debris.OnValueAdded-=onCropDrop;}
    }

    private static bool HarvestLooseForage(GameLocation map,Vector2 tile,Obj source,Farmer player,SingularityPacks packs)
    {
        // Remote map actions can play sounds, animate the player or trigger map scripts.
        // Reuse vanilla forage quality/XP without invoking checkAction off-screen.
        if(!SingularityPacks.CanStore(player) || source.getOne() is not Obj item)return false;
        var roll=Utility.CreateDaySaveRandom(tile.X,tile.Y*777,0);
        item.Quality=map.GetHarvestSpawnedObjectQuality(player,true,source.TileLocation,roll);
        bool inside=map.isFarmBuildingInterior();
        int count=!inside && player.professions.Contains(13) && roll.NextDouble()<0.2?2:1;
        var entry=SingularityPacks.PrepareForage(item,count);
        if(!map.objects.TryGetValue(tile,out var live) || !ReferenceEquals(live,source) || !map.objects.Remove(tile))return false;
        packs.Record(entry);
        Game1.stats.ItemsForaged++;
        if(inside)player.gainExperience(0,5);
        else
        {
            map.OnHarvestedForage(player,source);
            if(count==2)player.gainExperience(2,7);
        }
        return true;
    }

    internal bool Destroy(GameLocation map, Vector2 tile,object entity)
    {
        if(!world.CanBreak(map,tile,entity)) return false;
        switch(entity)
        {
            case HoeDirt soil:
                // Leave the soil, its fertilizer and the player's water state intact.
                soil.destroyCrop(false);
                return soil.crop==null;
            case Flooring floor:
                return floor.performToolAction(pick,0,tile) && map.terrainFeatures.Remove(tile);
            case FruitTree fruit:
                // FruitTree settles its fruit, sapling and timber on separate native callbacks.
                for(int hit=0;hit<32;hit++)
                {
                    if(fruit.performToolAction(axe,0,tile))return map.terrainFeatures.Remove(tile);
                    if(fruit.falling.Value)
                    {
                        FruitRotation(fruit)=1.8f;
                        if(fruit.tickUpdate(Game1.currentGameTime))return map.terrainFeatures.Remove(tile);
                    }
                }
                return false;
            case Fence fence:
                if(!fence.performToolAction(axe) && !fence.performToolAction(pick))return false;
                return !map.objects.ContainsKey(tile) || (map.objects[tile]==fence && map.objects.Remove(tile));
            case Obj equipment when equipment.bigCraftable.Value || equipment.IsSprinkler() || equipment.IsScarecrow():
                var drop=new Debris(equipment.getOne(),tile*64+new Vector2(32),tile*64+new Vector2(32));
                equipment.performRemoveAction();
                if(!map.objects.TryGetValue(tile,out var check) || check!=equipment || !map.objects.Remove(tile))return false;
                map.debris.Add(drop);
                dismantled.Add(drop);
                return true;
            case Obj o:
                if(o.IsBreakableStone())
                {
                    // Never run an area tool: that can hit an adjacent crop or device.
                    map.OnStoneDestroyed(o.ItemId,(int)tile.X,(int)tile.Y,Game1.currentLocation is StardewValley.Locations.MineShaft && map!=Game1.currentLocation?null:Game1.player);
                    o.performRemoveAction();
                }
                else if(!o.performToolAction(o.IsTwig()?axe:blade)) return false;
                return map.objects.TryGetValue(tile,out var current) && current==o && map.objects.Remove(tile);
            // instantDestroy passes a null tool to performSeedDestroy on stage-zero trees.
            case Tree sapling when sapling.growthStage.Value<5:
                for(int hit=0;hit<16;hit++)
                    if(sapling.performToolAction(axe,0,tile))return map.terrainFeatures.Remove(tile);
                return false;
            case Tree tree:
                // Vanilla resolves trunk loot when the falling tree reaches the ground.
                if(tree.hasMoss.Value)
                {
                    // Normal tool hits can show the Town's no-chopping dialogue based on the
                    // feature's map, even when the player is on another map.
                    var moss=Tree.CreateMossItem();
                    var pos=tile*64+new Vector2(32);
                    tree.hasMoss.Value=false;
                    map.debris.Add(new Debris(moss,pos,pos));
                    Game1.player.gainExperience(2,moss.Stack);
                    Game1.stats.Increment("mossHarvested",1);
                }
                if(!tree.stump.Value)
                {
                    tree.lastPlayerToHit.Value=Game1.player.UniqueMultiplayerID;
                    tree.instantDestroy(tile);
                    if(tree.falling.Value)
                    {
                        Rotation(tree)=1.8f;
                        tree.tickUpdate(Game1.currentGameTime);
                    }
                }
                if(tree.falling.Value || !tree.stump.Value || map.objects.ContainsKey(tile) || !tree.instantDestroy(tile)) return false;
                return map.terrainFeatures.Remove(tile);
            case Grass grass:
                for(int i=0;i<5;i++)
                    if(grass.performToolAction(blade,0,tile)) return map.terrainFeatures.Remove(tile);
                return false;
            case ResourceClump c:
                int id=FarmChains.ResourceClumpId(c);
                if(map==Game1.currentLocation)
                {
                    if(!c.destroy(c.IsGreenRainBush() || id is ResourceClump.hollowLogIndex or ResourceClump.stumpIndex?axe:pick,map,tile)) return false;
                }
                else
                {
                    // Vanilla destroy uses Game1.currentLocation for some item spawns.
                    // Route remote yields explicitly, never swap Game1.currentLocation.
                    void Drop(string item,int n)=>Game1.createMultipleObjectDebris(item,(int)tile.X,(int)tile.Y,n,Game1.player.UniqueMultiplayerID,map);
                    if(c.IsGreenRainBush())
                    {
                        // Match the native green-rain loot roll without spawning on the player map.
                        var roll=Utility.CreateRandom(Game1.uniqueIDForThisGame,Game1.stats.DaysPlayed,tile.X*7d,tile.Y*11d);
                        var center=tile*64+new Vector2(32);
                        void Spawn(string key,int qty)=>map.debris.Add(new Debris(ItemRegistry.Create(key,qty),center,center));
                        Spawn("(O)Moss",roll.Next(2,4));
                        Spawn("(O)771",roll.Next(2,4));
                        if(roll.NextDouble()<.05)Spawn("(O)MossySeed",1);
                        Game1.player.gainExperience(2,15);
                    }
                    else switch(id)
                    {
                        case ResourceClump.stumpIndex: Drop("(O)709",2); break;
                        case ResourceClump.hollowLogIndex: Drop("(O)709",8); break;
                        case ResourceClump.meteoriteIndex: Drop("(O)386",6); Drop("(O)390",6); Drop("(O)535",2); break;
                        default: Drop("(O)390",10); break;
                    }
                }
                return map.resourceClumps.Remove(c);
            default: return false;
        }
    }

    private readonly Dictionary<string,Obj> samples=new();
    internal Obj Loose(Debris d,bool nativeHarvest=false)
    {
        if(d==null || d.GetType()!=typeof(Debris) || d.debrisType.Value is not (Debris.DebrisType.OBJECT or Debris.DebrisType.RESOURCE)
            || d.Chunks.Count==0) return null;
        // Only equipment removed by this specific cast may join its loot.
        if(dismantled.Contains(d))return d.item as Obj;
        if(d.isEssentialItem())return null;
        Obj o=d.item as Obj;
        if(d.item==null)
        {
            string key=d.itemId.Value;
            if(string.IsNullOrEmpty(key)) return null;
            if(!samples.TryGetValue(key,out o))
                samples[key]=o=ItemRegistry.Create(key,allowNull:true) as Obj;
        }
        if(o!=null && !world.Denied(o,o.ItemId,o.QualifiedItemId) && !world.Denied(d,"Debris")
            && d.item!=null && (o.bigCraftable.Value || o.IsSprinkler() || o.IsScarecrow()) && SingularityWorld.EmptyEquipment(o)
            && o is not Fence && o.canBeTrashed())return o;
        if(o==null || (o.GetType()!=typeof(Obj) && o.GetType()!=typeof(StardewValley.Objects.ColoredObject)) || (!int.TryParse(o.ItemId,out int id)
            && o.ItemId is not ("Broccoli" or "Carrot" or "SummerSquash" or "Powdermelon" or "Moss" or "MossySeed"
                or "BroccoliSeeds" or "CarrotSeeds" or "SummerSquashSeeds" or "PowdermelonSeeds" or "MixedFlowerSeeds"
                or "MysteryBox" or "GoldenMysteryBox" or "MysticTreeSeed" or "MysticSyrup" or "Raisins" or "DriedFruit" or "DriedMushrooms"
                or "SmokedFish" or "DeluxeBait" or "SpecificBait" or "ChallengeBait" or "TentKit" or "TreasureTotem"
                or "SeaJelly" or "CaveJelly" or "RiverJelly" or "Goby" or "BlueGrassStarter" or "MossSoup" or "GoldenAnimalCracker"
                or "ButterflyPowder" or "StardropTea"))
            || world.Denied(o,o.ItemId,o.QualifiedItemId) || world.Denied(d,"Debris")
            || o.bigCraftable.Value || o.heldObject.Value!=null || o.questItem.Value || o.specialItem
            || o.modData.Count()!=0 || !o.canBeTrashed() || o.IsSprinkler() || o.IsScarecrow() || o.IsTapper()
            || o.Type is "Quest" or "Arch" || id is 73 or 79 or 102 or 326 or 434 or 460 or 791 or 797 or 842 or 843 or 858 or 859 or 860 or 861 or 870 or 877 or 890 or 896 or 897 or 898 or 899 or 900 or 901 or 902)
            return null;
        return o;
    }
}
