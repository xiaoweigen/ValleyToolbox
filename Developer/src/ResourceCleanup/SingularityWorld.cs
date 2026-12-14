using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;
using StardewValley.Tools;
using Obj = StardewValley.Object;

namespace FishCatchCount;

// A cast never follows the player into a new location and never requests a new map.
internal sealed class SingularityWorld
{
    internal static readonly string[] Areas = { "Current","Farm","Greenhouse","Town","Beach","Forest","Mountain","Woods","Island","Mine","Skull","Desert" };
    private static readonly AccessTools.FieldRef<GameLocation,xTile.Map> Loaded =
        AccessTools.FieldRefAccess<GameLocation,xTile.Map>("map");
    private readonly HashSet<string> selected;
    private readonly bool world;
    private readonly ModConfig options;
    internal readonly bool Cheats;
    internal readonly List<GameLocation> Maps = new();
    private readonly HashSet<GameLocation> included = new();
    internal bool Includes(GameLocation location) => included.Contains(location);
    private readonly Dictionary<GameLocation,HashSet<Point>> regions = new();
    internal readonly HashSet<string> Protected;
    internal int Skipped;

    internal SingularityWorld(ModConfig config, bool all, IEnumerable<string> names)
    {
        options=config;
        Cheats=config.BlackHoleCheats && !RestrictionPolicy.Blocks(RestrictedFeature.BlackHoleCheats);
        selected=new(names,StringComparer.OrdinalIgnoreCase);
        world=all;
        Protected=new(config.BlackHoleProtect ?? Array.Empty<string>(),StringComparer.OrdinalIgnoreCase);
        foreach(var quest in Game1.player.questLog)
            if(quest is StardewValley.Quests.ItemDeliveryQuest delivery && !string.IsNullOrEmpty(delivery.ItemId.Value))
                Protected.Add(delivery.ItemId.Value);
        var seen=new HashSet<GameLocation>();
        void Consider(GameLocation map)
        {
            if(map==null || !seen.Add(map)) return;
            if(Eligible(map)){ Maps.Add(map); included.Add(map); }
            else if(all || Requested(map)) Skipped++;
        }
        Consider(Game1.currentLocation);
        if(all || selected.Any(x=>!x.Equals("Current",StringComparison.OrdinalIgnoreCase)))
            Utility.ForEachLocation(map=>{ Consider(map); return true; },includeInteriors:true,includeGenerated:false);
    }

    private bool Requested(GameLocation map)
    {
        if(selected.Contains("Current") && map==Game1.currentLocation) return true;
        if(map is MineShaft m) return map==Game1.currentLocation && selected.Contains(m.mineLevel>120?"Skull":"Mine");
        return selected.Contains(map.NameOrUniqueName) || (selected.Contains("Island") && map is IslandLocation);
    }

    internal bool Eligible(GameLocation map)
    {
        if(Loaded(map)==null || map.currentEvent!=null || (!world && !Requested(map))) return false;
        if(map is MineShaft mine)
            return !world && map==Game1.currentLocation && mine.mineLevel>0 && !mine.isSideBranch()
                && Game1.Date.TotalDays>=4 && (mine.mineLevel<=120 || Game1.player.hasSkullKey && Game1.MasterPlayer.mailReceived.Contains("ccVault"));
        var id=map.NameOrUniqueName;
        if(map is VolcanoDungeon || string.IsNullOrWhiteSpace(id) || id.Contains("Mine",StringComparison.OrdinalIgnoreCase)
            || id.Contains("Volcano",StringComparison.OrdinalIgnoreCase) || id.Contains("Skull",StringComparison.OrdinalIgnoreCase)
            || id.Contains("Dungeon",StringComparison.OrdinalIgnoreCase)) return false;
        bool visited = Game1.player.locationsVisited.Contains(id);
        switch(id)
        {
            case "Farm": case "FarmHouse": case "FarmCave": case "Town": case "BusStop": case "Forest":
            case "Backwoods": case "Mountain": case "Beach": case "Tunnel": case "Greenhouse":
            case "Railroad": case "Desert":
                return MapTravel.AccessIssue(map)==null;
            case "Woods":
                return visited && !Game1.getLocationFromName("Forest").resourceClumps.Any(c=>FarmChains.ResourceClumpId(c)==ResourceClump.hollowLogIndex);
            case "IslandWest": case "IslandEast": case "IslandSouth": case "IslandNorth": case "IslandSouthEast":
                return visited && MapTravel.AccessIssue(map)==null;
            case "IslandFarmHouse": case "IslandWestCave1": case "IslandSouthEastCave": case "IslandFieldOffice":
            case "IslandShrine": case "IslandHut":
                return visited && Game1.MasterPlayer.mailReceived.Contains("willyBoatFixed");
            default:
                // Only opt-in for new map IDs; never override a vanilla progress gate.
                if(visited && id.StartsWith("Custom_",StringComparison.Ordinal) && map.GetType()==typeof(GameLocation)
                    && options.BlackHoleCustomMaps?.Contains(id,StringComparer.Ordinal)==true) return true;
                ModEntry.Instance.Monitor.LogOnce($"[BlackHole] Skipped unverified location {id}",LogLevel.Trace);
                return false;
        }
    }

    internal bool Tile(GameLocation map,Vector2 v)
    {
        if(!map.isTileOnMap(v)) return false;
        int x=(int)v.X, y=(int)v.Y;
        if(map is Beach beach && !beach.bridgeFixed.Value && x>=58) return false;
        if(map is Mountain && (x>=92 && !Utility.doesMasterPlayerHaveMailReceivedButNotMailForTomorrow("ccCraftsRoom")
            || Game1.Date.TotalDays<4 && y<=22 && x>=44)) return false;
        if(map is Beach or Mountain || map.Name is "IslandNorth" or "IslandSouth" or "IslandSouthEast" or "IslandWest" or "IslandEast")
        {
            if(!regions.TryGetValue(map,out var set))
                regions[map]=set=MapTravel.ConnectedTiles(map,Game1.player);
            if(!set.Contains(new Point(x,y))) return false;
        }
        return true;
    }

    internal bool Denied(object entity, string id, string qualified=null)
        => Protected.Contains(id) || (qualified!=null && Protected.Contains(qualified))
        || entity!=null && (Protected.Contains(entity.GetType().Name) || Protected.Contains(entity.GetType().FullName));

    // Snapshot a single location without mutating its net collections during enumeration.
    internal static bool CanUseAnyAction(ModConfig c)
        =>c.BlackHoleCollectDrops || c.BlackHolePickForage || c.BlackHoleHarvestCrops
            || c.BlackHoleDestroy && (c.BlackHoleAll || c.BlackHoleTrees || c.BlackHoleStones || c.BlackHoleBrush || c.BlackHoleClumps || c.BlackHoleGrass);

    internal IEnumerable<(Vector2 Tile,object Entity)> Snapshot(GameLocation map)
    {
        if(!options.BlackHoleDestroy)
        {
            if(options.BlackHolePickForage && (world || map==Game1.currentLocation))
                foreach(var p in map.objects.Pairs)
                    if(CanHarvest(map,p.Key,p.Value))yield return (p.Key,p.Value);
            if(options.BlackHoleHarvestCrops && (world || map==Game1.currentLocation))
                foreach(var p in map.terrainFeatures.Pairs)
                    if(p.Value is (HoeDirt or FruitTree) && CanHarvest(map,p.Key,p.Value))yield return (p.Key,p.Value);
            yield break;
        }
        foreach(var p in map.objects.Pairs)
            if(p.Value?.GetType()==typeof(Obj) || options.BlackHoleAll && p.Value is Fence) yield return (p.Key,p.Value);
        foreach(var p in map.terrainFeatures.Pairs)
            if(p.Value is Tree or Grass || (options.BlackHoleAll && p.Value is (HoeDirt or FruitTree or Flooring))
                || (options.BlackHoleHarvestCrops && (map==Game1.currentLocation && p.Value is HoeDirt
                    || (world || map==Game1.currentLocation) && p.Value is FruitTree))) yield return (p.Key,p.Value);
        foreach(var c in map.resourceClumps)
            if(c.GetType()==typeof(ResourceClump)) yield return (c.Tile,c);
        // largeTerrainFeatures are bushes, quest structures and mod-defined features.
        // No vanilla entry in that collection has a safe destruction contract.
    }

    private static bool SafeObject(Obj o) => o!=null && o.GetType()==typeof(Obj) && !o.bigCraftable.Value
        && !o.questItem.Value && !o.specialItem && o.heldObject.Value==null && o.modData.Count()==0
        && !o.IsSprinkler() && !o.IsScarecrow() && !o.IsTapper();

    // Deliberately exclude storage, map props, custom classes, attached equipment and active machines.
    internal static bool EmptyEquipment(Obj obj)
    {
        // lastInputItem is recipe history; vanilla leaves it set after collection.
        // A pending output, readiness or running timer still protects the machine.
        if(obj.heldObject.Value!=null || obj.readyForHarvest.Value
            || obj.MinutesUntilReady>0 || obj.questItem.Value || obj.specialItem || obj.modData.Count()!=0
            || obj.IsTapper() || !int.TryParse(obj.ItemId,out _))return false;
        if(obj.GetType()==typeof(Fence))return true;
        if(obj.GetType()!=typeof(Obj))return false;
        return obj.IsSprinkler() || obj.IsScarecrow()
            || obj.bigCraftable.Value && obj.GetMachineData()!=null;
    }
    private bool ProtectedId(string id)=>string.IsNullOrEmpty(id)||!int.TryParse(id,out _)
        || id is "889" or "890" or "73" or "858" or "791" or "797" || Protected.Contains(id) || Protected.Contains("(O)"+id);

    // Stardew 1.6 added four vanilla crops with named seed and produce IDs.
    // Preserve the conservative policy for arbitrary mod IDs and quest/protected items.
    private bool SafeCropIds(Crop crop)
    {
        string seed=crop.netSeedIndex.Value, harvest=crop.indexOfHarvest.Value;
        if(int.TryParse(seed,out _) && int.TryParse(harvest,out _))
            return !ProtectedId(seed) && !ProtectedId(harvest);
        bool vanilla=(seed,harvest) is ("CarrotSeeds","Carrot") or ("SummerSquashSeeds","SummerSquash")
            or ("BroccoliSeeds","Broccoli") or ("PowdermelonSeeds","Powdermelon");
        return vanilla && !Protected.Contains(seed) && !Protected.Contains(harvest)
            && !Protected.Contains("(O)"+seed) && !Protected.Contains("(O)"+harvest);
    }

    internal bool CanHarvest(GameLocation map,Vector2 tile,object entity)
    {
        bool local=map==Game1.currentLocation;
        if((!local && !world) || !Tile(map,tile) || !Eligible(map))return false;
        if(options.BlackHolePickForage && entity is Obj o && SafeObject(o) && o.IsSpawnedObject && o.isForage()
            && !ProtectedId(o.ItemId) && !Denied(o,o.ItemId,o.QualifiedItemId))
        {
            var x=(int)tile.X;var y=(int)tile.Y;
            return map.objects.TryGetValue(tile,out var actual) && ReferenceEquals(o,actual)
                && map.doesTileHaveProperty(x,y,"Action","Buildings")==null
                && map.doesTileHaveProperty(x,y,"TouchAction","Back")==null;
        }
        if(options.BlackHoleHarvestCrops && entity is FruitTree fruit && fruit.GetType()==typeof(FruitTree))
            return map.terrainFeatures.TryGetValue(tile,out var tree) && ReferenceEquals(fruit,tree)
                && !map.objects.ContainsKey(tile) && fruit.modData.Count()==0 && !Denied(fruit,"FruitTree:"+fruit.treeId.Value)
                && !ProtectedId(fruit.treeId.Value) && fruit.growthStage.Value>=4 && !fruit.stump.Value
                && !fruit.falling.Value && fruit.health.Value>0 && fruit.fruit.Any(CanPickTreeFruit);
        return local && options.BlackHoleHarvestCrops && entity is HoeDirt soil && soil.GetType()==typeof(HoeDirt)
            && map.terrainFeatures.TryGetValue(tile,out var existing) && ReferenceEquals(soil,existing)
            && !map.objects.ContainsKey(tile) && soil.modData.Count()==0 && !Denied(soil,"HoeDirt")
            && soil.crop is Crop crop && crop.GetType()==typeof(Crop) && crop.modData.Count()==0
            && !crop.forageCrop.Value && !crop.dead.Value && !Denied(crop,"Crop") && soil.readyForHarvest()
            && SafeCropIds(crop);
    }

    // Only ordinary vanilla tree fruit can be serialized into a resource parcel.
    // Keep quest items and anything carrying custom state on the tree.
    internal bool CanPickTreeFruit(Item item) => item is Obj fruit && fruit.GetType()==typeof(Obj)
        && fruit.ItemId is ("91" or "613" or "634" or "635" or "636" or "637" or "638" or "834")
        && fruit.Stack>0 && !ProtectedId(fruit.ItemId) && !Denied(fruit,fruit.ItemId,fruit.QualifiedItemId)
        && !fruit.questItem.Value && !fruit.specialItem && !fruit.bigCraftable.Value
        && fruit.heldObject.Value==null && fruit.modData.Count()==0;

    internal bool CanBreak(GameLocation map, Vector2 tile, object entity)
    {
        if(!options.BlackHoleDestroy || !Tile(map,tile) || !Eligible(map)) return false;
        map.objects.TryGetValue(tile,out var obj);
        map.terrainFeatures.TryGetValue(tile,out var tf);
        bool all=options.BlackHoleAll;
        if(entity is Obj equip && all && obj==equip && !Denied(equip,equip.ItemId,equip.QualifiedItemId)
            && EmptyEquipment(equip))return true;
        if(entity is Obj o)
            return obj==o && SafeObject(o) && !Denied(o,o.ItemId,o.QualifiedItemId)
                && (int.TryParse(o.ItemId,out _) || o.ItemId is "GreenRainWeeds0" or "GreenRainWeeds1" or "GreenRainWeeds2" or "GreenRainWeeds3" or "GreenRainWeeds4" or "GreenRainWeeds5" or "GreenRainWeeds6" or "GreenRainWeeds7") && ((all || options.BlackHoleStones) && o.IsBreakableStone()
                || (all || options.BlackHoleBrush) && (o.IsTwig() || o.IsWeeds()));
        if(obj!=null) return false;
        if(all && tf==entity && tf.modData.Count()==0)
        {
            if(tf is HoeDirt soil && tf.GetType()==typeof(HoeDirt) && soil.crop is Crop crop)
                return !options.BlackHoleHarvestCrops && crop.GetType()==typeof(Crop) && crop.modData.Count()==0 && !crop.forageCrop.Value
                    && !Denied(soil,"HoeDirt") && !Denied(crop,"Crop") && SafeCropIds(crop);
            if(tf is FruitTree fruit && tf.GetType()==typeof(FruitTree))
                return !options.BlackHoleHarvestCrops && !fruit.falling.Value && fruit.health.Value>0 && !ProtectedId(fruit.treeId.Value)
                    && !Denied(fruit,"FruitTree:"+fruit.treeId.Value)
                    && fruit.fruit.All(item=>item is Obj o2 && !o2.questItem.Value && !ProtectedId(o2.ItemId));
            if(tf is Flooring floor && tf.GetType()==typeof(Flooring))
                return int.TryParse(floor.whichFloor.Value,out _) && !Denied(floor,"Flooring:"+floor.whichFloor.Value);
        }
        // Vanilla reserves permanent Town trees on these map path tiles.
        // Green-rain temporary trees remain eligible as in the native tool path.
        if(entity is Tree townTree && map is Town && tile.X<100 && !townTree.isTemporaryGreenRainTree.Value
            && map.getTileIndexAt((int)tile.X,(int)tile.Y,"Paths") is 9 or 10 or 11)return false;
        if(entity is Tree tree)
            return (all || options.BlackHoleTrees) && tf==tree && tree.GetType()==typeof(Tree)
                && tree.modData.Count()==0 && !tree.tapped.Value && !tree.falling.Value && tree.health.Value>0
                && tree.treeType.Value is "1" or "2" or "3" or "8" or Tree.palmTree or Tree.palmTree2 or Tree.greenRainTreeBushy or Tree.greenRainTreeLeafy or Tree.greenRainTreeFern && (all || tree.growthStage.Value>=5)
                && !Denied(tree,"Tree:"+tree.treeType.Value);
        if(entity is Grass grass)
            return (all || options.BlackHoleGrass) && tf==grass && grass.GetType()==typeof(Grass) && grass.modData.Count()==0 && !Denied(grass,"Grass");
        if(entity is not ResourceClump c || (!all && !(c.IsGreenRainBush()?options.BlackHoleBrush:options.BlackHoleClumps)) || c.GetType()!=typeof(ResourceClump)
            || c.Tile!=tile || !map.resourceClumps.Contains(c) || c.modData.Count()!=0) return false;
        int id=FarmChains.ResourceClumpId(c);
        if(Denied(c,"Clump:"+id,id.ToString())) return false;
        if(id==ResourceClump.hollowLogIndex && map is Forest) return false;
        if(c.IsGreenRainBush())
        {
            if(c.width.Value!=2 || c.height.Value!=2 || c.textureName.Value!="TileSheets\\Objects_2")return false;
            for(int x=0;x<2;x++)for(int y=0;y<2;y++)
            {
                var v=tile+new Vector2(x,y);
                if(!Tile(map,v) || map.objects.ContainsKey(v) || map.terrainFeatures.ContainsKey(v))return false;
            }
            return true;
        }
        if(id is not (ResourceClump.stumpIndex or ResourceClump.hollowLogIndex or ResourceClump.boulderIndex
            or ResourceClump.meteoriteIndex or ResourceClump.quarryBoulderIndex or ResourceClump.mineRock1Index
            or ResourceClump.mineRock2Index or ResourceClump.mineRock3Index or ResourceClump.mineRock4Index)) return false;
        if(map is not Farm and not Woods and not MineShaft and not IslandWest) return false;
        int level=id==ResourceClump.stumpIndex?1:id==ResourceClump.meteoriteIndex?3:2;
        bool wood=id is ResourceClump.stumpIndex or ResourceClump.hollowLogIndex;
        if(!Cheats && !Game1.player.Items.OfType<Tool>().Any(t=>(wood?t is Axe:t is Pickaxe) && t.UpgradeLevel>=level)) return false;
        for(int x=0;x<c.width.Value;x++) for(int y=0;y<c.height.Value;y++)
        {
            var v=tile+new Vector2(x,y);
            if(!Tile(map,v) || map.objects.ContainsKey(v) || map.terrainFeatures.ContainsKey(v)) return false;
        }
        return true;
    }
}

