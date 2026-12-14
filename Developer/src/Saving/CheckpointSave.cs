using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

namespace FishCatchCount
{
    internal static class CheckpointSave
    {
        private const string Key = "local.FishCatchCount/Checkpoint";
        private static IEnumerator<int> writer;
        private static SaveProgress overlay;
        private static bool autoWriting;
        private static Checkpoint restore;
        private static string prior;
        private static bool completed;
        private static bool requested;
        internal enum ExitAction { None, Title, Desktop }
        private static ExitAction requestedExit;
        private static ExitAction afterSave;
        private static DateTime nextSave;
        private static (bool Enabled, int Minutes) timer;
        private static DateTime? lastSave;
        private static (bool Enabled, int Minutes) TimerSettings => (ModEntry.Config.AutoQuickSave && ModEntry.Config.QuickSave
            && !RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave) && !RestrictionPolicy.Blocks(RestrictedFeature.AutoCheckpointSave)
            && SessionAccess.Solo, ModEntry.Config.AutoSaveMinutes);
        internal static void Register(Harmony harmony)
        {
            var draw=AccessTools.Method(typeof(Game1),"_draw",new[]{typeof(GameTime),typeof(RenderTarget2D)});
            if(draw==null)
            {
                ModEntry.Instance.Monitor.Log("Could not find the checkpoint draw entry point.",LogLevel.Warn);
                return;
            }
            harmony.Patch(draw,transpiler:new HarmonyMethod(typeof(CheckpointSave),nameof(AutoSaveDraw)));
        }

        private static IEnumerable<CodeInstruction> AutoSaveDraw(IEnumerable<CodeInstruction> source)
        {
            var code=new List<CodeInstruction>(source);
            var getter=AccessTools.PropertyGetter(typeof(Game1),nameof(Game1.IsSaving));
            int hits=0;
            foreach(var instruction in code)
                if(instruction.Calls(getter))hits++;
            if(hits!=1)
            {
                ModEntry.Instance.Monitor.Log("Checkpoint draw compatibility: expected exactly one save-screen branch.",LogLevel.Warn);
                return code;
            }
            var guard=AccessTools.Method(typeof(CheckpointSave),nameof(UseVanillaSaveScreen));
            foreach(var instruction in code)
                if(instruction.Calls(getter)){instruction.opcode=OpCodes.Call;instruction.operand=guard;}
            return code;
        }

        // Keep the original saving flag for Update and serialization.
        // Only the world draw skips the native black screen during our automatic checkpoint.
        private static bool UseVanillaSaveScreen(Game1 game)
            => game.IsSaving && !(writer!=null && autoWriting && overlay!=null
                && ReferenceEquals(Game1.activeClickableMenu,overlay));


        internal static string Status()
        {
            SyncTimer();
            var wait = nextSave - DateTime.UtcNow;
            return (lastSave?.ToString("HH:mm:ss") ?? "—") + "   /   " + (timer.Enabled ? (wait > TimeSpan.Zero ? wait.ToString(@"hh\:mm\:ss") : "00:00:00") : "—");
        }

        internal static void SyncTimer()
        {
            if (timer != TimerSettings)
                ResetTimer();
        }

        private sealed class Checkpoint
        {
            public int Day { get; set; }
            public int Time { get; set; }
            public string Map { get; set; }
            public bool Structure { get; set; }
            public int X { get; set; }
            public int Y { get; set; }
            public int Facing { get; set; }
        }

        internal static bool Available()
        {
            Farmer player = Game1.player;
            return !RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave) && ModEntry.Config.QuickSave && SessionAccess.Solo && !Singularity.Active && writer == null && !SaveGame.IsProcessing && !Game1.game1.IsSaving
                && !Game1.newDay && Game1.timeOfDay < 2600 && !Game1.showingEndOfNightStuff && !Game1.eventUp && !Game1.isFestival()
                && !Game1.fadeToBlack && Game1.locationRequest == null && Game1.currentMinigame == null
                && player != null && player.CanMove && player.health > 0 && !player.UsingTool
                && !player.isRidingHorse() && !player.swimming.Value && IsStable(Game1.currentLocation);
        }

        private static bool IsStable(GameLocation location)
            => location?.map != null && !location.IsTemporary && location is not MineShaft && location is not VolcanoDungeon;

        internal static void Confirm(IClickableMenu menu, ExitAction exit = ExitAction.None)
        {
            if (!Available())
            {
                Notice("save.unavailable", true);
                return;
            }

            string message = Text(exit switch
            {
                ExitAction.Title => "exit.confirm-title",
                ExitAction.Desktop => "exit.confirm-desktop",
                _ => "save.confirm"
            });
            Game1.activeClickableMenu = new ConfirmationDialog(message, _ =>
            {
                Game1.exitActiveMenu();
                Game1.activeClickableMenu = menu;
                menu?.exitThisMenu(false);
                requestedExit = exit;
                requested = true;
            }, _ =>
            {
                Game1.exitActiveMenu();
                Game1.activeClickableMenu = menu;
            });
        }

        internal static void SaveLoaded()
        {
            ResetTimer();
            // A write permission change must never discard a previously saved checkpoint.
            restore = null;
            lastSave = null;
            if (!SessionAccess.Solo
                || !Game1.player.modData.TryGetValue(Key, out string raw))
                return;

            try
            {
                Checkpoint state = JsonConvert.DeserializeObject<Checkpoint>(raw);
                if (state?.Day == (int)Game1.Date.TotalDays)
                    restore = state;
            }
            catch (JsonException ex)
            {
                ModEntry.Instance.Monitor.Log($"读取原地保存位置失败：{ex.Message}", LogLevel.Warn);
            }
        }

        internal static void EndDay()
        {
            Game1.player?.modData.Remove(Key);
            ResetTimer();
        }

        internal static void ReturnedToTitle()
        {
            requested = false;
            requestedExit = ExitAction.None;
            restore = null;
            if (writer != null && !SaveGame.IsProcessing)
                Finish(false);
        }

        internal static void Update()
        {
            if (!SessionAccess.Solo)
            {
                // Never execute a queued confirmation or resume a checkpoint on a different screen.
                requested = false;
                requestedExit = ExitAction.None;
                restore = null;
                return;
            }
            SyncTimer();
            if (writer != null || Game1.activeClickableMenu != null || !Context.IsWorldReady)
                return;

            if (restore != null && Context.IsPlayerFree && !Game1.fadeToBlack)
            {
                var state = restore;
                restore = null;
                Resume(state);
                return;
            }

            if (requested)
            {
                requested = false;
                ExitAction exit = requestedExit;
                requestedExit = ExitAction.None;
                if (!BeginCore(exit))
                    Notice("save.unavailable", true);
                return;
            }

            if (timer.Enabled && DateTime.UtcNow >= nextSave && (!Context.IsPlayerFree || !BeginCore(ExitAction.None,automatic:true)))
                nextSave = DateTime.UtcNow.AddSeconds(10);
        }

        internal static bool Writing => writer != null;
        internal static bool Begin() => BeginCore(ExitAction.None);

        private static bool BeginCore(ExitAction exit,bool automatic=false)
        {
            if (!Available() || Game1.activeClickableMenu != null)
                return false;

            GameLocation location = Game1.currentLocation;
            Farmer player = Game1.player;
            var request = Game1.getLocationRequest(location.NameOrUniqueName, location.isStructure.Value);
            if (!ReferenceEquals(request?.Location, location) || !FindLanding(location, player.TilePoint, out Point landing))
                return false;

            var state = new Checkpoint
            {
                Day = (int)Game1.Date.TotalDays, Time = Game1.timeOfDay, Map = location.NameOrUniqueName,
                Structure = location.isStructure.Value, X = landing.X, Y = landing.Y, Facing = player.FacingDirection
            };

            player.modData.TryGetValue(Key, out prior);
            player.modData[Key] = JsonConvert.SerializeObject(state);
            completed = false;
            afterSave = exit;
            autoWriting = automatic;
            writer = SaveGame.Save();
            overlay = new SaveProgress();
            Game1.activeClickableMenu = overlay;
            Game1.game1.IsSaving = true;
            return true;
        }

        private static void Resume(Checkpoint state)
        {
            if (state.Day != (int)Game1.Date.TotalDays)
                return;
            if (state.Time >= 600 && state.Time < 2600 && state.Time % 100 < 60)
                Game1.timeOfDay = state.Time;
            LocationRequest location = string.IsNullOrWhiteSpace(state.Map) ? null : Game1.getLocationRequest(state.Map, state.Structure);
            if (!IsStable(location?.Location) || location.Location.NameOrUniqueName != state.Map
                || !FindLanding(location.Location, new Point(state.X, state.Y), out Point tile))
            {
                Notice("save.restore-unavailable", true);
                return;
            }
            Game1.warpFarmer(location, tile.X, tile.Y, Math.Clamp(state.Facing, 0, 3));
        }

        private static bool FindLanding(GameLocation location, Point origin, out Point landing)
        {
            for (int radius = 0; radius <= 3; radius++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int dy = radius - Math.Abs(dx);
                    if (Safe(location, new Point(origin.X + dx, origin.Y + dy), out landing)
                        || (dy != 0 && Safe(location, new Point(origin.X + dx, origin.Y - dy), out landing)))
                        return true;
                }
            }

            landing = default;
            return false;
        }

        private static bool Safe(GameLocation location, Point point, out Point landing)
        {
            landing = point;
            Vector2 tile = point.ToVector2();
            return location.isTileOnMap(tile) && location.isTilePassable(tile)
                && !location.isWaterTile(point.X, point.Y)
                && !location.IsTileOccupiedBy(tile, CollisionMask.All & ~(CollisionMask.Flooring | CollisionMask.Farmers), CollisionMask.Flooring, false)
                && location.isCollidingWithWarpOrDoor(new Rectangle(point.X * 64 + 8, point.Y * 64 + 8, 48, 48), Game1.player) == null
                && location.doesTileHaveProperty(point.X, point.Y, "TouchAction", "Back") == null;
        }

        private static void Advance()
        {
            try
            {
                if (writer.MoveNext())
                    completed |= writer.Current == 100;
                else
                    Finish(completed);
            }
            catch (Exception ex)
            {
                ModEntry.Instance.Monitor.Log($"原地保存失败：{ex}", LogLevel.Error);
                Finish(false);
            }
        }

        private static void Finish(bool success)
        {
            bool wasAutomatic=autoWriting;
            autoWriting=false;
            writer?.Dispose();
            writer = null;
            Game1.game1.IsSaving = false;
            if (ReferenceEquals(Game1.activeClickableMenu, overlay))
                Game1.activeClickableMenu = null;
            overlay = null;

            if (!success && Game1.player != null)
            {
                if (prior == null)
                    Game1.player.modData.Remove(Key);
                else
                    Game1.player.modData[Key] = prior;
            }

            prior = null;
            if (success) lastSave = DateTime.Now;
            ResetTimer();
            ExitAction exit = afterSave;
            afterSave = ExitAction.None;
            if (success && exit == ExitAction.Title)
                Game1.ExitToTitle();
            else if (success && exit == ExitAction.Desktop)
                Game1.quit = true;
            else if (Context.IsWorldReady && (!wasAutomatic || !success))
                Notice(success ? "save.complete" : "save.failed", !success);
        }

        private static void ResetTimer()
            {
            timer = TimerSettings;
            nextSave = DateTime.UtcNow.AddMinutes(timer.Minutes);
        }

        private static string Text(string key) => ModEntry.Instance.Helper.Translation.Get(key);

        private static void Notice(string key, bool error)
            => Game1.addHUDMessage(new HUDMessage(Text(key), error ? HUDMessage.error_type : HUDMessage.newQuest_type));

        private sealed class SaveProgress : IClickableMenu
        {
            private readonly System.Diagnostics.Stopwatch blink=System.Diagnostics.Stopwatch.StartNew();
            public override void update(GameTime time) => Advance();
            public override bool readyToClose() => false;
            public override void receiveKeyPress(Keys key) { }

            public override void draw(SpriteBatch b)
            {
                if(autoWriting)
                {
                    var px=Game1.staminaRect;
                    var area=Game1.uiViewport;
                    float a=.60f+.38f*(.5f+.5f*MathF.Sin((float)blink.Elapsed.TotalSeconds*12f));
                    int badgeX=20,badgeY=Math.Max(12,area.Height-70);
                    b.Draw(px,new Rectangle(badgeX+2,badgeY+3,28,24),new Color(20,16,13)*(.68f*a));
                    b.Draw(px,new Rectangle(badgeX,badgeY,28,24),new Color(74,49,37)*a);
                    b.Draw(px,new Rectangle(badgeX+2,badgeY+2,24,20),new Color(254,221,147)*a);
                    b.Draw(px,new Rectangle(badgeX+7,badgeY+2,13,7),new Color(119,88,68)*a);
                    b.Draw(px,new Rectangle(badgeX+15,badgeY+3,3,4),new Color(242,231,189)*a);
                    b.Draw(px,new Rectangle(badgeX+6,badgeY+13,16,7),new Color(250,244,224)*a);
                    b.Draw(px,new Rectangle(badgeX+9,badgeY+16,10,1),new Color(177,127,70)*a);
                    return;
                }

                string text = Text("save.running");
                Vector2 size = Game1.smallFont.MeasureString(text);
                int x = (Game1.uiViewport.Width - (int)size.X) / 2;
                int y = (Game1.uiViewport.Height - (int)size.Y) / 2;
                drawTextureBox(b, x - 32, y - 24, (int)size.X + 64, (int)size.Y + 48, Color.White);
                b.DrawString(Game1.smallFont, text, new Vector2(x, y), Game1.textColor);
            }
        }
    }
}




