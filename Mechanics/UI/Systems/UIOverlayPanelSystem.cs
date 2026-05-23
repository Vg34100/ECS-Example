using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    public class UIOverlayPanelSystem
    {
        private readonly Texture2D _pixel;
        private readonly UIIconSystem _iconSystem;

        public UIOverlayPanelSystem(GraphicsDevice graphicsDevice, UIIconSystem iconSystem)
        {
            _iconSystem = iconSystem;
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Draw(World world, SpriteBatch spriteBatch, SpriteFont defaultFont)
        {
            DrawResourceDisplays(world, spriteBatch, defaultFont);
            DrawToolPalettes(world, spriteBatch, defaultFont);
            DrawContextPrompts(world, spriteBatch, defaultFont);
            DrawSelectionMenus(world, spriteBatch, defaultFont);
        }

        private void DrawResourceDisplays(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UIResourceDisplayComponent>())
            {
                var display = world.GetComponent<UIResourceDisplayComponent>(entity);
                if (!display.Visible)
                    continue;

                DrawPanel(spriteBatch, display.Bounds, new Color(18, 22, 30, 220), display.AccentColor);
                _iconSystem.DrawSingle(spriteBatch, display.Icon, new Vector2(display.Bounds.X + 10, display.Bounds.Y + 8), display.AccentColor, 2);
                DrawText(spriteBatch, font, display.Label, new Vector2(display.Bounds.X + 34, display.Bounds.Y + 6), new Color(190, 200, 214), 0.7f);
                DrawText(spriteBatch, font, display.Value, new Vector2(display.Bounds.Right - 10, display.Bounds.Y + 18), Color.White, 0.95f, TextAlignment.Right);
            }
        }

        private void DrawToolPalettes(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UIToolPaletteComponent>())
            {
                var palette = world.GetComponent<UIToolPaletteComponent>(entity);
                if (!palette.Visible || palette.Icons == null || palette.Icons.Length == 0)
                    continue;

                DrawPanel(spriteBatch, palette.Bounds, new Color(16, 18, 24, 220), new Color(82, 92, 110));
                DrawKeycap(spriteBatch, font, new Rectangle(palette.Bounds.X + 8, palette.Bounds.Y + 16, 18, 18), palette.LeftHint);
                DrawKeycap(spriteBatch, font, new Rectangle(palette.Bounds.Right - 26, palette.Bounds.Y + 16, 18, 18), palette.RightHint);

                int slotX = palette.Bounds.X + 34;
                int slotY = palette.Bounds.Y + 8;
                for (int i = 0; i < palette.Icons.Length; i++)
                {
                    var slot = new Rectangle(slotX + (i * 28), slotY, 24, 24);
                    bool selected = i == palette.SelectedIndex;
                    DrawPanel(spriteBatch, slot, selected ? new Color(44, 60, 86, 255) : new Color(24, 28, 36, 210), selected ? new Color(178, 205, 255) : new Color(68, 74, 84));
                    _iconSystem.DrawSingle(spriteBatch, palette.Icons[i], new Vector2(slot.X + 4, slot.Y + 4), selected ? Color.White : new Color(165, 170, 184, 150), 2);
                }

                if (palette.SelectedIndex >= 0 && palette.Labels != null && palette.SelectedIndex < palette.Labels.Length)
                    DrawText(spriteBatch, font, palette.Labels[palette.SelectedIndex], new Vector2(palette.Bounds.X + 10, palette.Bounds.Bottom - 16), Color.White, 0.75f);
            }
        }

        private void DrawContextPrompts(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UIContextPromptComponent>())
            {
                var prompt = world.GetComponent<UIContextPromptComponent>(entity);
                if (!prompt.Visible)
                    continue;

                DrawPanel(spriteBatch, prompt.Bounds, new Color(18, 18, 24, 232), new Color(124, 138, 160));
                DrawKeycap(spriteBatch, font, new Rectangle(prompt.Bounds.X + 10, prompt.Bounds.Y + 10, 28, 20), prompt.KeyText);
                DrawText(spriteBatch, font, prompt.ActionText, new Vector2(prompt.Bounds.X + 48, prompt.Bounds.Y + 8), Color.White, 0.92f);
                if (!string.IsNullOrWhiteSpace(prompt.DetailText))
                    DrawText(spriteBatch, font, prompt.DetailText, new Vector2(prompt.Bounds.X + 48, prompt.Bounds.Y + 24), new Color(200, 204, 214), 0.72f);
            }
        }

        private void DrawSelectionMenus(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                if (!menu.Visible)
                    continue;

                DrawPanel(spriteBatch, menu.Bounds, new Color(14, 16, 22, 238), new Color(118, 126, 142));
                DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.X + 14, menu.Bounds.Y + 10), Color.White, 1.0f);

                int lineY = menu.Bounds.Y + 38;
                for (int i = 0; i < menu.Entries.Length; i++)
                {
                    var row = new Rectangle(menu.Bounds.X + 12, lineY + (i * 26), menu.Bounds.Width - 24, 22);
                    bool selected = i == menu.SelectedIndex;
                    if (selected)
                        spriteBatch.Draw(_pixel, row, new Color(42, 58, 84, 200));

                    DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 8, row.Y + 3), selected ? Color.White : new Color(206, 210, 220), 0.82f);
                }

                if (menu.SelectedIndex >= 0 && menu.Details != null && menu.SelectedIndex < menu.Details.Length)
                {
                    var detailBounds = new Rectangle(menu.Bounds.X + 12, menu.Bounds.Bottom - 62, menu.Bounds.Width - 24, 48);
                    spriteBatch.Draw(_pixel, detailBounds, new Color(20, 24, 34, 220));
                    DrawText(spriteBatch, font, menu.Details[menu.SelectedIndex], new Vector2(detailBounds.X + 8, detailBounds.Y + 8), new Color(210, 214, 222), 0.72f);
                }

                if (menu.ShowControls)
                    DrawText(spriteBatch, font, "[F/X] Select   [Esc/B] Close", new Vector2(menu.Bounds.X + 14, menu.Bounds.Bottom - 16), new Color(184, 190, 202), 0.65f);
            }
        }

        private void DrawPanel(SpriteBatch spriteBatch, Rectangle bounds, Color fill, Color border)
        {
            spriteBatch.Draw(_pixel, bounds, fill);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 1), border);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Bottom - 1, bounds.Width, 1), border);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, 1, bounds.Height), border);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.Right - 1, bounds.Y, 1, bounds.Height), border);
        }

        private void DrawKeycap(SpriteBatch spriteBatch, SpriteFont font, Rectangle bounds, string text)
        {
            DrawPanel(spriteBatch, bounds, new Color(30, 36, 46, 255), new Color(162, 172, 188));
            DrawText(spriteBatch, font, text, new Vector2(bounds.Center.X, bounds.Y + 4), Color.White, 0.68f, TextAlignment.Center);
        }

        private static void DrawText(SpriteBatch spriteBatch, SpriteFont font, string text, Vector2 position, Color color, float scale, TextAlignment alignment = TextAlignment.Left)
        {
            if (font == null || string.IsNullOrEmpty(text))
                return;

            if (alignment != TextAlignment.Left)
            {
                Vector2 size = font.MeasureString(text) * scale;
                if (alignment == TextAlignment.Center)
                    position.X -= size.X / 2f;
                else if (alignment == TextAlignment.Right)
                    position.X -= size.X;
            }

            spriteBatch.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }
    }
}
