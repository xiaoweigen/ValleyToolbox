using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace FishCatchCount
{
    /// <summary>
    /// 作物两项：成熟天数、无视季节。
    ///
    /// 成熟天数：原版按「阶段天数」算，Crop.phaseDays = Data/Crops 的 DaysInPhase + 末尾 99999 哨兵，
    /// 成熟天数就是这个列表（去掉哨兵）的总和。这里按目标天数等比缩放每个阶段，每个阶段至少 1 天，
    /// 所以目标天数比阶段数还小的时候会按阶段数保底。改的是 phaseDays，游戏每天推进的逻辑不用碰。
    ///
    /// 无视季节：原版种下去能不能活全看 <see cref="GameLocation.SeedsIgnoreSeasonsHere"/>（温室返回 true），
    /// HoeDirt.plant / canPlantThisSeedHere 直接用这个判断，Crop.newDay 换季时调 IsInSeason 判死。
    /// 两处都拦掉就等于「哪季都能种、换季也不枯」。
    /// </summary>
    internal static class CropTweaks
    {
        internal const int DaysMin = 0;      // 0 = 不修改
        internal const int DaysMax = 28;
        internal const int DaysStep = 1;

        internal const int TreeDaysMax = 60;
        internal const int TreeDaysStep = 1;

        internal const int FruitDaysMax = 60;
        internal const int FruitDaysStep = 1;

        private const string FruitProgressKey = "local.FishCatchCount.fruitTreeGrowth";
        private const string TreeProgressKey = "local.FishCatchCount.treeGrowth";
        private const int MatureTreeStage = 5;
        private const int MatureFruitStage = 4;
        private const int FruitVanillaDays = 28;
        private const int Sentinel = 99999;

        internal static void AfterPlant(HoeDirt __instance, bool isFertilizer, bool __result)
        {
            if (__result && !isFertilizer)
                Apply(__instance.crop);
        }

        internal static bool BeforeIsInSeason(ref bool __result)
        {
            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || config == null || !config.CropTweaks || !config.AnySeasonCrops)
                return true;

            __result = true;
            return false;
        }

        internal static bool BeforeSeedsIgnoreSeasons(ref bool __result)
        {
            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || config == null || !config.CropTweaks || !config.AnySeasonCrops)
                return true;

            __result = true;
            return false;
        }

        internal static int AdvanceAllStages() => AdvanceCrops(false);

        internal static int RipenAll() => AdvanceCrops(true);

        private static int AdvanceCrops(bool ripen)
        {
            int count = 0;
            foreach (Crop crop in CropsHere())
            {
                int last = crop.phaseDays.Count - 1;
                if (crop.currentPhase.Value >= last)
                    continue;

                bool seasonalSeed = crop.isWildSeedCrop();
                if (ripen || crop.currentPhase.Value + 1 == last)
                {
                    crop.growCompletely();
                    GameLocation location = crop.currentLocation;
                    if (seasonalSeed && location != null && crop.IsInSeason(location)
                        && !location.objects.ContainsKey(crop.tilePosition))
                        crop.newDay(1);
                }
                else
                {
                    crop.currentPhase.Value = Math.Max(0, crop.currentPhase.Value + 1);
                    crop.dayOfCurrentPhase.Value = 0;
                    if (seasonalSeed && crop.currentPhase.Value > 0 && crop.phaseToShow.Value < 0)
                        crop.phaseToShow.Value = Game1.random.Next(1, 7);
                    crop.updateDrawMath(crop.tilePosition);
                }

                count++;
            }

            return count;
        }

        private static IEnumerable<Crop> CropsHere()
        {
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || Game1.currentLocation?.terrainFeatures == null)
                yield break;

            foreach (var pair in Game1.currentLocation.terrainFeatures.Pairs)
            {
                if (pair.Value is HoeDirt dirt && dirt.crop is Crop crop
                    && !crop.forageCrop.Value && !crop.dead.Value && !crop.IsErrorCrop()
                    && crop.phaseDays.Count >= 2)
                    yield return crop;
            }
        }

        /// <summary>当前地点的树木各推进一级（树苗 0 → 成材 5）。</summary>
        internal static int AdvanceAllTreeStages()
        {
            int count = 0;
            foreach (Tree tree in TreesHere())
            {
                try
                {
                    if (tree.growthStage.Value >= MatureTreeStage)
                        continue;

                    tree.growthStage.Value++;
                    tree.modData.Remove(TreeProgressKey);
                    tree.CheckForNewTexture();
                    if (tree.growthStage.Value >= MatureTreeStage)
                        FinishTree(tree);

                    count++;
                }
                catch
                {
                    // 单棵出错不影响其它
                }
            }

            return count;
        }

        /// <summary>当前地点的树木直接成材。</summary>
        internal static int RipenAllTrees()
        {
            int count = 0;
            foreach (Tree tree in TreesHere())
            {
                try
                {
                    if (tree.growthStage.Value >= MatureTreeStage)
                        continue;

                    tree.growthStage.Value = MatureTreeStage;
                    tree.modData.Remove(TreeProgressKey);
                    tree.CheckForNewTexture();
                    FinishTree(tree);
                    count++;
                }
                catch
                {
                    // 单棵出错不影响其它
                }
            }

            return count;
        }

        private static void FinishTree(Tree tree)
        {
            if (tree.health.Value < 10f)
                tree.health.Value = 10f;
        }

        internal static void BeforeTreeDayUpdate(Tree __instance, out int __state)
        {
            __state = __instance.growthStage.Value;
        }

        internal static void AfterTreeDayUpdate(Tree __instance, int __state)
        {
            ModConfig config = ModEntry.Config;
            Tree tree = __instance;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || config == null || !config.CropTweaks || config.TreeGrowthDays <= 0
                || __state >= MatureTreeStage || tree.stump.Value)
                return;

            double progress = Math.Max(__state, ReadProgress(tree, TreeProgressKey, __state, MatureTreeStage));
            int localLimit = tree.GetMaxSizeHere(false);
            if (__state < localLimit && !tree.IsGrowthBlockedByNearbyTree())
                progress = Math.Min(localLimit, progress + MatureTreeStage / (double)config.TreeGrowthDays);

            int stage = (int)Math.Floor(progress + 1e-9);
            if (tree.growthStage.Value != stage)
            {
                tree.growthStage.Value = stage;
                tree.CheckForNewTexture();
            }

            if (stage >= MatureTreeStage)
                FinishTree(tree);

            WriteProgress(tree, TreeProgressKey, progress, MatureTreeStage);
        }

        internal static void BeforeFruitTreeDayUpdate(FruitTree __instance, out int __state)
        {
            __state = __instance.daysUntilMature.Value;
        }

        internal static void AfterFruitTreeDayUpdate(FruitTree __instance, int __state)
        {
            ModConfig config = ModEntry.Config;
            FruitTree tree = __instance;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || config == null || !config.CropTweaks || config.FruitTreeGrowthDays <= 0
                || __state <= 0 || tree.stump.Value || tree.Location == null)
                return;

            double original = Math.Clamp(1 - __state / (double)FruitVanillaDays, 0, 1) * MatureFruitStage;
            double progress = ReadProgress(tree, FruitProgressKey, original, MatureFruitStage);
            if (!FruitTree.IsGrowthBlocked(tree.Tile, tree.Location))
                progress = Math.Min(MatureFruitStage, progress + MatureFruitStage / (double)config.FruitTreeGrowthDays);

            int remaining = (int)Math.Ceiling((1 - progress / MatureFruitStage) * FruitVanillaDays - 1e-9);
            tree.daysUntilMature.Value = remaining;
            tree.growthStage.Value = FruitTree.DaysUntilMatureToGrowthStage(remaining);
            WriteProgress(tree, FruitProgressKey, progress, MatureFruitStage);
        }

        private static double ReadProgress(TerrainFeature tree, string key, double fallback, int mature)
        {
            if (tree.modData.TryGetValue(key, out string raw)
                && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double progress)
                && double.IsFinite(progress))
                return Math.Clamp(progress, 0, mature);

            return fallback;
        }

        private static void WriteProgress(TerrainFeature tree, string key, double progress, int mature)
        {
            if (progress + 1e-9 >= mature)
                tree.modData.Remove(key);
            else
                tree.modData[key] = progress.ToString("R", CultureInfo.InvariantCulture);
        }

        internal static void RestoreLegacyForage()
        {
            if (!Context.IsMainPlayer)
                return;

            int restored = 0;
            Utility.ForEachLocation(location =>
            {
                foreach (var pair in location.terrainFeatures.Pairs)
                {
                    if (pair.Value is not HoeDirt dirt || dirt.crop is not Crop crop
                        || !crop.forageCrop.Value || !string.IsNullOrEmpty(crop.netSeedIndex.Value)
                        || crop.rowInSpriteSheet.Value != 23
                        || !HasLegacyForagePhases(crop))
                        continue;

                    // 1.9.2–1.9.3 mistakenly wrote seasonal seed IDs onto native forage crops.
                    string kind = (location.Name, crop.whichForageCrop.Value) switch
                    {
                        ("Forest", "495") => "1",
                        ("IslandNorth" or "IslandWest", "496") => "2",
                        _ => null
                    };
                    if (kind == null)
                        continue;

                    dirt.crop = new Crop(true, kind, (int)pair.Key.X, (int)pair.Key.Y, location);
                    restored++;
                }

                return true;
            }, includeInteriors: true, includeGenerated: false);

            if (restored > 0)
                ModEntry.Instance.Monitor.Log($"已恢复旧版误改的野生葱和姜，共 {restored} 株。", LogLevel.Info);
        }

        private static bool HasLegacyForagePhases(Crop crop)
        {
            var days = crop.phaseDays;
            return (days.Count == 3 && days[0] == 3 && days[1] == 4 && days[2] == Sentinel)
                || (days.Count == 6 && days[0] == 1 && days[1] == 1 && days[2] == 1
                    && days[3] == 1 && days[4] == 1 && days[5] == Sentinel);
        }

        /// <summary>当前地点的果树各推进一级（阶段 0–3 → 4 为成树）。</summary>
        internal static int AdvanceAllFruitTreeStages()
        {
            int count = 0;
            foreach (FruitTree tree in FruitTreesHere())
            {
                try
                {
                    if (tree.growthStage.Value >= MatureFruitStage)
                        continue;

                    SetFruitStage(tree, tree.growthStage.Value + 1);
                    count++;
                }
                catch
                {
                    // 单棵出错不影响其它
                }
            }

            return count;
        }

        /// <summary>当前地点的果树直接成树（可结果）。</summary>
        internal static int RipenAllFruitTrees()
        {
            int count = 0;
            foreach (FruitTree tree in FruitTreesHere())
            {
                try
                {
                    if (tree.growthStage.Value >= MatureFruitStage)
                        continue;

                    SetFruitStage(tree, MatureFruitStage);
                    count++;
                }
                catch
                {
                    // 单棵出错不影响其它
                }
            }

            return count;
        }

        /// <summary>
        /// 果树只看 daysUntilMature（28/14/7/0 对应阶段 1/2/3/4），
        /// 所以改阶段要同时把剩余天数按原版换算表写回去，不然第二天 dayUpdate 会把它打回原形。
        /// </summary>
        private static void SetFruitStage(FruitTree tree, int stage)
        {
            stage = Math.Clamp(stage, 0, MatureFruitStage);
            tree.growthStage.Value = stage;
            tree.daysUntilMature.Value = FruitTree.GrowthStageToDaysUntilMature(stage);
            tree.modData.Remove(FruitProgressKey);
        }

        private static IEnumerable<FruitTree> FruitTreesHere()
        {
            GameLocation location = Game1.currentLocation;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || location?.terrainFeatures == null)
                yield break;

            foreach (var pair in location.terrainFeatures.Pairs)
            {
                if (pair.Value is FruitTree tree && !tree.stump.Value)
                    yield return tree;
            }
        }

        private static IEnumerable<Tree> TreesHere()
        {
            GameLocation location = Game1.currentLocation;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || location?.terrainFeatures == null)
                yield break;

            foreach (var pair in location.terrainFeatures.Pairs)
            {
                if (!(pair.Value is Tree tree))
                    continue;

                // 树桩不会再长，跳过
                if (tree.stump.Value)
                    continue;

                yield return tree;
            }
        }

        private static void Apply(Crop crop)
        {
            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.PlantGrowth) || config == null || !config.CropTweaks || config.CropGrowthDays <= 0)
                return;

            if (crop == null || crop.dead.Value || crop.IsErrorCrop())
                return;

            // 野种子（forageCrop）走自己那套阶段逻辑，phaseDays 可能是空的，不碰它
            if (crop.forageCrop.Value)
                return;

            // 已经在长的阶段不动：改阶段天数而不管当前进度，会把长了一半的作物弄乱
            if (crop.currentPhase.Value > 0)
                return;

            try
            {
                List<int> original = crop.GetData()?.DaysInPhase;
                if (original == null || original.Count == 0)
                    return;

                int originalTotal = 0;
                foreach (int day in original)
                    originalTotal += day;

                if (originalTotal <= 0)
                    return;

                // 每个阶段至少 1 天，所以目标天数不能低于阶段数
                int target = Math.Max(config.CropGrowthDays, original.Count);
                double scale = target / (double)originalTotal;
                List<int> scaled = new List<int>(original.Count);
                int sum = 0;
                foreach (int day in original)
                {
                    int value = Math.Max(1, (int)Math.Round(day * scale));
                    scaled.Add(value);
                    sum += value;
                }

                // 四舍五入的零头补到各阶段上，保证总和正好等于目标
                int diff = target - sum;
                for (int i = 0; diff != 0 && i < 2000; i++)
                {
                    int index = i % scaled.Count;
                    if (diff > 0)
                    {
                        scaled[index]++;
                        diff--;
                    }
                    else if (scaled[index] > 1)
                    {
                        scaled[index]--;
                        diff++;
                    }
                }

                var phaseDays = crop.phaseDays;
                phaseDays.Set(scaled);

                // 末尾哨兵原版就有，去掉会让最后阶段永远长不满
                phaseDays.Add(Sentinel);
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Monitor.Log($"作物天数调整失败：{ex.Message}", LogLevel.Warn);
            }
        }
    }
}




