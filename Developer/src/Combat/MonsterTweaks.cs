using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;

namespace FishCatchCount
{
    /// <summary>
    /// 怪物调整：战利品掉率、稀有掉率、刷怪倍率。
    /// 刷怪不再动 monsterChance（那只管「石头还是怪」的权重，原版还有一堆写死的
    /// 0.33/0.4/0.6 分支直接塞怪，乘系数拉不动），改成在 populateLevel 之后按最终数量补齐。
    /// </summary>
    internal static class MonsterTweaks
    {
        internal const int LootMin = 100;
        internal const int LootMax = 500;
        internal const int RareMin = 100;
        internal const int RareMax = 1000;
        internal const int SpawnMin = 100;
        internal const int SpawnMax = 1000;

        internal const int LootStep = 10;
        internal const int RareStep = 50;
        internal const int SpawnStep = 50;

        /// <summary>一层最多塞多少只，防止倍数拉到 10 倍把画面塞爆。</summary>
        private const int SpawnCap = 80;

        /// <summary>原版概率不超过这个值的条目算「稀有」（五彩碎片、钻石这类）。</summary>
        private const double RareThreshold = 0.1;

        private static readonly FieldInfo DropField = AccessTools.Field(typeof(Monster), "objectsToDrop");

        private static bool _lootBroken;

        // ---------------- 战利品掉率 ----------------

        /// <summary>
        /// parseMonsterInfo 里掉落就已经摇完写进 objectsToDrop 了，所以这里按倍率补掷：
        /// 每条掉落多出 (倍率-1)×概率 的机会，命中就往包里再塞一份。
        /// 稀有条目另有一套更高的倍率。
        /// </summary>
        internal static void AfterParseMonsterInfo(Monster __instance, string name)
        {
            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.MonsterAdjustments) || config == null || !config.MonsterTweaks)
                return;

            bool loot = config.MonsterLootPercent > LootMin;
            bool rare = config.MonsterRarePercent > RareMin;
            if (!loot && !rare)
                return;

            if (_lootBroken || __instance == null || string.IsNullOrEmpty(name) || DropField == null)
                return;

            try
            {
                double normalExtra = Math.Max(0, config.MonsterLootPercent / 100.0 - 1.0);
                double rareExtra = Math.Max(0, config.MonsterRarePercent / 100.0 - 1.0);
                if (normalExtra <= 0 && rareExtra <= 0)
                    return;

                Dictionary<string, string> monsters = DataLoader.Monsters(Game1.content);
                if (monsters == null || !monsters.TryGetValue(name, out string raw) || string.IsNullOrEmpty(raw))
                    return;

                string[] fields = raw.Split('/');
                if (fields.Length <= 6)
                    return;

                string[] drops = ArgUtility.SplitBySpace(fields[6]);
                if (drops == null || drops.Length < 2)
                    return;

                if (!(DropField.GetValue(__instance) is ICollection<string> bag))
                    return;

                for (int i = 0; i + 1 < drops.Length; i += 2)
                {
                    string itemId = drops[i];
                    if (string.IsNullOrWhiteSpace(itemId))
                        continue;

                    if (!double.TryParse(drops[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double chance))
                        continue;

                    // 已经是必掉的（>=1）不用再补
                    if (chance <= 0 || chance >= 1)
                        continue;

                    double fraction = chance <= RareThreshold ? rareExtra : normalExtra;
                    double extra = chance * fraction;
                    while (extra > 0)
                    {
                        if (Game1.random.NextDouble() < Math.Min(1.0, extra))
                            bag.Add(itemId);

                        extra -= 1.0;
                    }
                }
            }
            catch (Exception ex)
            {
                _lootBroken = true;
                ModEntry.Instance?.Monitor.Log($"战利品掉率补掷失败（本局不再尝试）：{ex.Message}", StardewModdingAPI.LogLevel.Warn);
            }
        }

        // ---------------- 刷怪倍率 ----------------

        /// <summary>
        /// 每层怪物目标数。原版 populateLevel 之后怪物还会随时间慢慢冒，所以不能在生成那一刻
        /// 数数量（普通矿井经常只有 1 只，乘 5 倍也才 6 只）。改成进层后按面积给基准：
        /// 基准 = max(当前数量, 面积/220, 4)，目标 = 基准 × 倍率，一层封顶 80。
        /// </summary>
        private static readonly ConditionalWeakTable<MineShaft, SpawnBaseline> Baselines = new();

        private sealed class SpawnBaseline
        {
            public int Count;
        }

        private const int TilesPerMonster = 220;
        private const int MinBaseCount = 4;

        /// <summary>进层后等两帧再补，避免原版还没把怪物放完。</summary>
        private static int _pendingTicks;
        private static MineShaft _pendingShaft;

        private static void ClearPending()
        {
            _pendingTicks = 0;
            _pendingShaft = null;
        }

        internal static void OnWarped(GameLocation location)
        {
            ClearPending();

            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.MonsterAdjustments) || !Context.IsWorldReady || !Context.IsMainPlayer || config == null
                || !config.MonsterTweaks || config.MonsterSpawnPercent <= SpawnMin)
                return;

            if (!(location is MineShaft shaft))
                return;

            _pendingShaft = shaft;
            _pendingTicks = 2;
        }

        internal static void OnDayStarted()
        {
            Baselines.Clear();
            ClearPending();
        }

        /// <summary>每帧检查一次待补的层。</summary>
        internal static void Update()
        {
            if (_pendingTicks <= 0)
                return;

            _pendingTicks--;
            if (_pendingTicks > 0)
                return;

            MineShaft shaft = _pendingShaft;
            ClearPending();

            if (shaft != null && ReferenceEquals(Game1.currentLocation, shaft))
                ApplyToLevel(shaft, true);
        }

        /// <summary>每 10 分钟补一次，被清掉的怪会慢慢补回来。</summary>
        internal static void OnTimeChanged()
        {
            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.MonsterAdjustments) || !Context.IsWorldReady || !Context.IsMainPlayer || config == null
                || !config.MonsterTweaks || config.MonsterSpawnPercent <= SpawnMin)
                return;

            if (Game1.currentLocation is MineShaft shaft)
                ApplyToLevel(shaft, false);
        }

        private static void ApplyToLevel(MineShaft shaft, bool firstEntry)
        {
            ModConfig config = ModEntry.Config;
            if (RestrictionPolicy.Blocks(RestrictedFeature.MonsterAdjustments) || !Context.IsWorldReady || !Context.IsMainPlayer || config == null
                || !config.MonsterTweaks || config.MonsterSpawnPercent <= SpawnMin)
                return;

            if (shaft?.map == null || shaft.map.Layers.Count == 0)
                return;

            try
            {
                int count = CountMonsters(shaft);
                bool newLevel = !Baselines.TryGetValue(shaft, out SpawnBaseline baseline);
                if (newLevel)
                {
                    int area = shaft.map.Layers[0].LayerWidth * shaft.map.Layers[0].LayerHeight;
                    baseline = new SpawnBaseline { Count = Math.Max(count, Math.Max(MinBaseCount, area / TilesPerMonster)) };
                    Baselines.Add(shaft, baseline);
                }

                int target = Math.Min(SpawnCap, (int)Math.Ceiling(baseline.Count * (config.MonsterSpawnPercent / 100.0)));
                if (!firstEntry && count * 5 >= target * 3)
                    return;

                int need = firstEntry ? target - count : Math.Min(target - count, 8);
                if (need <= 0)
                    return;

                int w = shaft.map.Layers[0].LayerWidth;
                int h = shaft.map.Layers[0].LayerHeight;
                int spawned = 0;

                for (int tries = 0; tries < need * 25 && spawned < need; tries++)
                {
                    int x = Game1.random.Next(w);
                    int y = Game1.random.Next(h);

                    if (TrySpawnAt(shaft, x, y))
                        spawned++;
                }

                // 随机点常常撞在石头/水面上，补不满就把整层格子打乱扫一遍
                if (spawned < need)
                {
                    int total = w * h;
                    int[] order = new int[total];
                    for (int i = 0; i < total; i++)
                        order[i] = i;

                    for (int i = total - 1; i > 0; i--)
                    {
                        int j = Game1.random.Next(i + 1);
                        (order[i], order[j]) = (order[j], order[i]);
                    }

                    for (int i = 0; i < total && spawned < need; i++)
                    {
                        if (TrySpawnAt(shaft, order[i] % w, order[i] / w))
                            spawned++;
                    }
                }

                if (spawned > 0)
                {
                    ModEntry.Instance?.Monitor.Log(
                        $"矿井 {shaft.mineLevel} 层补怪：{count} → {count + spawned}（目标 {target}，倍率 {config.MonsterSpawnPercent}%）",
                        LogLevel.Trace);
                }
            }
            catch (Exception ex)
            {
                ModEntry.Instance?.Monitor.Log($"补怪失败：{ex.Message}", LogLevel.Warn);
            }
        }

        private static bool TrySpawnAt(MineShaft shaft, int x, int y)
        {
            Monster monster = shaft.getMonsterForThisLevel(shaft.mineLevel, x, y);
            if (monster == null)
                return false;

            monster = shaft.BuffMonsterIfNecessary(monster);
            return shaft.tryToAddMonster(monster, x, y);
        }

        private static int CountMonsters(GameLocation loc)
        {
            int n = 0;
            foreach (NPC character in loc.characters)
            {
                if (character is Monster)
                    n++;
            }

            return n;
        }
    }
}
