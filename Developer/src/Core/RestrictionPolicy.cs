using System;
using System.Collections.Generic;
using StardewModdingAPI;

namespace FishCatchCount
{
    internal enum RestrictedFeature
    {
        MapTravel, AutoFishing, FishingRewards, MonsterAdjustments, PlantGrowth,
        ForageTracking, WorldMapRegions, SmartTools, FarmPassage, Chains, InPlaceSave, MouseFacing, ToolMovement,
        FarmInspection, Coverage, Reminders, Waypoints, BlackHole, Backpack, Storage, Recycle, BlackHoleCheats, FarmInspectionWarp, NativeMapWarp, AutoCheckpointSave
    }

    internal static class RestrictionPolicy
    {
        private sealed class Settings
        {
            public bool Enabled { get; set; }
            public Dictionary<string, bool> Disabled { get; set; }
        }

        internal const string FileName = "restriction.json";
        internal static bool Active { get; private set; }
        internal static bool Locked { get; private set; }
        private static IModHelper helper;
        private static Settings settings;

        internal static void Load(IModHelper modHelper, IMonitor monitor)
        {
            helper = modHelper;
            try
            {
                settings = helper.Data.ReadJsonFile<Settings>(FileName);
                settings ??= new Settings();
                var selections = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                if (settings.Disabled != null)
                    foreach (var selection in settings.Disabled)
                        selections[selection.Key] = selection.Value;
                settings.Disabled = selections;
                bool migrated = false;
                foreach (var feature in Enum.GetValues<RestrictedFeature>())
                {
                    if (settings.Disabled.TryAdd(feature.ToString(), Default(feature)))
                        migrated = true;
                }
                if (migrated)
                    helper.Data.WriteJsonFile(FileName, settings);
            }
            catch (Exception ex)
            {
                settings = new Settings { Enabled = true };
                monitor.Log($"读取 {FileName} 失败，将按限制模式启动。{ex.Message}", LogLevel.Warn);
            }
            Active = Locked = settings.Enabled;
        }

        internal static bool Blocks(RestrictedFeature feature) => Active && Selected(feature);

        internal static bool Selected(RestrictedFeature feature)
            => settings?.Disabled != null && settings.Disabled.TryGetValue(feature.ToString(), out bool blocked)
                ? blocked : Default(feature);

        private static bool Default(RestrictedFeature feature) => feature is RestrictedFeature.MapTravel or RestrictedFeature.AutoFishing
            or RestrictedFeature.FishingRewards or RestrictedFeature.MonsterAdjustments or RestrictedFeature.PlantGrowth or RestrictedFeature.BlackHole or RestrictedFeature.BlackHoleCheats or RestrictedFeature.FarmInspectionWarp or RestrictedFeature.NativeMapWarp;

        internal static void SetSelected(RestrictedFeature feature, bool value)
        {
            if (Locked || Selected(feature) == value)
                return;
            var next = new Settings
            {
                Enabled = settings.Enabled,
                Disabled = new Dictionary<string, bool>(settings.Disabled, StringComparer.OrdinalIgnoreCase) { [feature.ToString()] = value }
            };
            helper.Data.WriteJsonFile(FileName, next);
            settings = next;
            ApplyStops();
        }

        internal static void SetForSession(bool value)
        {
            if (Locked || Active == value)
                return;
            if (value && !settings.Enabled)
            {
                var next = new Settings { Enabled = true, Disabled = settings.Disabled };
                helper.Data.WriteJsonFile(FileName, next);
                settings = next;
            }
            Active = value;
            ApplyStops();
        }

        private static void ApplyStops()
        {
            if (Blocks(RestrictedFeature.BlackHole)) Singularity.Stop();
            CheckpointSave.SyncTimer();
            FieldGuide.Invalidate();
            if (Blocks(RestrictedFeature.AutoFishing))
                AutoFishing.Stop();
            if (Blocks(RestrictedFeature.MonsterAdjustments))
                MonsterTweaks.OnDayStarted();
            if (Blocks(RestrictedFeature.Chains))
                FarmChains.Reset();
        }
    }
}
