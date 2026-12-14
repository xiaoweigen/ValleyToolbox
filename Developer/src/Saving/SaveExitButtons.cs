using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace FishCatchCount
{
    internal static class SaveExitButtons
    {
        private sealed record Layout(Rectangle Title, Rectangle Desktop)
        {
            public Rectangle SaveTitle;
            public Rectangle SaveDesktop;
        }

        private static readonly ConditionalWeakTable<ExitPage, Layout> layouts = new();

        internal static void Register(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(ExitPage), nameof(ExitPage.draw), new[] { typeof(SpriteBatch) }),
                prefix: new HarmonyMethod(typeof(SaveExitButtons), nameof(BeforeDraw)),
                postfix: new HarmonyMethod(typeof(SaveExitButtons), nameof(AfterDraw)));
            harmony.Patch(AccessTools.Method(typeof(ExitPage), nameof(ExitPage.receiveLeftClick), new[] { typeof(int), typeof(int), typeof(bool) }),
                prefix: new HarmonyMethod(typeof(SaveExitButtons), nameof(BeforeClick)));
        }

        private static bool IsExitTab(ExitPage page)
            => Context.IsWorldReady && Game1.activeClickableMenu is GameMenu game && game.GetCurrentPage() == page;

        private static Layout Arrange(ExitPage page)
        {
            var layout = layouts.GetValue(page, p => new Layout(p.exitToTitle.bounds, p.exitToDesktop.bounds));
            if (!SessionAccess.Solo || !IsExitTab(page) || RestrictionPolicy.Blocks(RestrictedFeature.InPlaceSave) || !ModEntry.Config.QuickSave)
            {
                page.exitToTitle.bounds = layout.Title;
                page.exitToDesktop.bounds = layout.Desktop;
                layout.SaveTitle = Rectangle.Empty;
                layout.SaveDesktop = Rectangle.Empty;
                return layout;
            }

            int width = Math.Max(layout.Title.Width, layout.Desktop.Width);
            int left = layout.Title.Center.X - width - 14;
            int right = layout.Title.Center.X + 14;
            page.exitToTitle.bounds = new Rectangle(left, layout.Title.Y, layout.Title.Width, layout.Title.Height);
            page.exitToDesktop.bounds = new Rectangle(left, layout.Desktop.Y, layout.Desktop.Width, layout.Desktop.Height);
            int saveWidth = Math.Max(width, 214);
            layout.SaveTitle = new Rectangle(right, layout.Title.Y, saveWidth, layout.Title.Height);
            layout.SaveDesktop = new Rectangle(right, layout.Desktop.Y, saveWidth, layout.Desktop.Height);
            return layout;
        }

        private static void BeforeDraw(ExitPage __instance) => Arrange(__instance);

        private static void AfterDraw(ExitPage __instance, SpriteBatch b)
        {
            Layout layout = Arrange(__instance);
            if (layout.SaveTitle.Width == 0)
                return;
            bool available = CheckpointSave.Available();
            Draw(b, layout.SaveTitle, "exit.save-title", available);
            Draw(b, layout.SaveDesktop, "exit.save-desktop", available);
            __instance.drawMouse(b);
        }

        private static void Draw(SpriteBatch b, Rectangle bounds, string key, bool available)
        {
            string label = ModEntry.Instance.Helper.Translation.Get(key);
            bool hover = bounds.Contains(Game1.getMouseX(), Game1.getMouseY());
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                bounds.X, bounds.Y, bounds.Width, bounds.Height,
                available ? hover ? Color.White : new Color(246, 217, 175) : new Color(197, 177, 151), 0.85f);
            Vector2 size = Game1.smallFont.MeasureString(label);
            b.DrawString(Game1.smallFont, label, bounds.Center.ToVector2() - size / 2f, Game1.textColor);
        }

        private static bool BeforeClick(ExitPage __instance, int x, int y)
        {
            if (!IsExitTab(__instance))
                return true;

            Layout layout = Arrange(__instance);
            var action = layout.SaveTitle.Contains(x, y) ? CheckpointSave.ExitAction.Title
                : layout.SaveDesktop.Contains(x, y) ? CheckpointSave.ExitAction.Desktop : CheckpointSave.ExitAction.None;
            if (action == CheckpointSave.ExitAction.None)
                return true;

            CheckpointSave.Confirm(Game1.activeClickableMenu, action);
            return false;
        }
    }
}


