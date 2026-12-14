using System;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace FishCatchCount
{
    public partial class ModConfig
    {
        public bool ChainCrossGroups { get; set; }
        public bool ProtectFruitTrees { get; set; } = true;
        public bool ProtectYoungTrees { get; set; } = true;
        public bool ProtectFruitingTrees { get; set; } = true;
        public bool ProtectTappers { get; set; } = true;
        public bool ChainBoulders { get; set; } = true;
        public bool ChainReduceBreakFragments { get; set; }
        public bool ChainShowCost { get; set; } = true;
        public int ChainCap { get; set; }
        public int ChainWaterReserve { get; set; }
        public int ChainStaminaReserve { get; set; }
        public int PreferredSlot { get; set; }
        public KeybindList StopActionsKey { get; set; } = new();
        public KeybindList PauseKey { get; set; } = new();
        public bool InspectionWarp { get; set; }
        public bool InspectGreenhouse { get; set; } = true;
        public bool InspectIsland { get; set; } = true;
        public bool MorningReport { get; set; }
        public bool PreviewSprinklers { get; set; }
        public bool PreviewScarecrows { get; set; }
        public bool CoverageGaps { get; set; } = true;
        public bool CoverageOverlap { get; set; } = true;
        public bool AlertBackpack { get; set; }
        public int FreeSlots { get; set; } = 2;
        public bool AlertLate { get; set; }
        public int LateTime { get; set; } = 2400;
        public bool AlertMachines { get; set; }
        public bool GuideArrow { get; set; } = true;
        public List<string> PinnedPages { get; set; } = new();
    }

    internal sealed record Bookmark(string Map, int X, int Y, string Name);

    internal static class Preferences
    {
        private sealed class Profile
        {
            public bool Independent { get; set; }
            public ModConfig Settings { get; set; }
            public List<Bookmark> Places { get; set; } = new();
        }

        private static Profile profile = new();
        private static string path;
        private static IModHelper Helper => ModEntry.Instance.Helper;
        internal static bool Independent => profile.Independent;
        internal static List<Bookmark> Places => profile.Places;
        internal static bool Paused => Context.IsWorldReady && ModEntry.Config.PauseKey?.IsDown() == true;
        internal static int RoundTime(int value) => Math.Clamp(value / 100 * 100 + (value % 100 >= 30 ? 30 : 0), 600, 2600);

        internal static void Normalize(ModConfig c)
        {
            c.StopActionsKey ??= new KeybindList();
            c.PauseKey ??= new KeybindList();
            c.PinnedPages ??= new();
            c.ChainCap = Math.Clamp(c.ChainCap, 0, 256);
            c.ChainWaterReserve = Math.Clamp(c.ChainWaterReserve, 0, 100);
            c.ChainStaminaReserve = Math.Clamp(c.ChainStaminaReserve, 0, 200);
            c.PreferredSlot = Math.Clamp(c.PreferredSlot, 0, 12);
            c.FreeSlots = Math.Clamp(c.FreeSlots, 0, 12);
            c.LateTime = Math.Min(2530, RoundTime(c.LateTime));
        }

        internal static void Load()
        {
            if (Context.IsSplitScreen) return;
            path = $"profiles/{Game1.uniqueIDForThisGame}-{Game1.player.UniqueMultiplayerID}.json";
            try
            {
                profile = Helper.Data.ReadJsonFile<Profile>(path) ?? new();
                profile.Places ??= new();
                profile.Places.RemoveAll(p => string.IsNullOrWhiteSpace(p?.Map) || string.IsNullOrWhiteSpace(p.Name));
                if (profile.Independent)
                    ModEntry.Config = profile.Settings ?? Helper.ReadConfig<ModConfig>();
            }
            catch (Exception ex)
            {
                ModEntry.Instance.Monitor.Log($"Cannot read {path}: {ex.Message}", LogLevel.Warn);
                path = null;
                profile = new();
            }
        }

        internal static bool CanEdit => path != null && !Context.IsSplitScreen;
        internal static void Toggle(bool value)
        {
            if (!CanEdit || value == Independent) return;
            if (value) profile.Settings ??= ModEntry.Config;
            profile.Independent = value;
            ModEntry.Config = value ? profile.Settings : Helper.ReadConfig<ModConfig>();
            ModEntry.Normalize(ModEntry.Config);
            ModEntry.InvalidateFishIndex();
            FarmChains.Reset();
            AutoFishing.Stop();
            FieldGuide.Invalidate();
            CheckpointSave.SyncTimer();
            SaveProfile();
        }

        internal static void SaveProfile()
        {
            if (!CanEdit) return;
            if (Independent) profile.Settings = ModEntry.Config;
            Helper.Data.WriteJsonFile(path, profile);
        }

        internal static void SaveVisualSettings()
        {
            if (Independent) SaveProfile();
            else Helper.WriteConfig(ModEntry.Config);
        }

        internal static void Save()
        {
            SaveVisualSettings();
            CheckpointSave.SyncTimer();
            FieldGuide.Invalidate();
        }

        internal static void Close()
        {
            if (Independent)
            {
                ModEntry.Config = Helper.ReadConfig<ModConfig>();
                ModEntry.Normalize(ModEntry.Config);
            }
            profile = new();
            path = null;
        }
    }
}
