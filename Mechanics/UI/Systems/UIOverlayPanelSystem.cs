using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace ECS_Base.Mechanics.UI.Systems
{
    public class UIOverlayPanelSystem
    {
        private readonly Texture2D _pixel;
        private readonly Texture2D _trianglePreviewMask;
        private readonly Texture2D _diamondPreviewMask;
        private readonly Texture2D _octagonPreviewMask;
        private readonly Texture2D _circlePreviewMask;
        private readonly Texture2D _pentagonPreviewMask;
        private readonly Texture2D _hexagonPreviewMask;
        private readonly Texture2D _plusPreviewMask;
        private readonly UIIconSystem _iconSystem;

        public UIOverlayPanelSystem(GraphicsDevice graphicsDevice, UIIconSystem iconSystem)
        {
            _iconSystem = iconSystem;
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
            _trianglePreviewMask = CreateTrianglePreviewMask(graphicsDevice);
            _diamondPreviewMask = CreatePreviewMask(graphicsDevice, UIPreviewShape.Diamond);
            _octagonPreviewMask = CreatePreviewMask(graphicsDevice, UIPreviewShape.Octagon);
            _circlePreviewMask = CreatePreviewMask(graphicsDevice, UIPreviewShape.Circle);
            _pentagonPreviewMask = CreatePreviewMask(graphicsDevice, UIPreviewShape.Pentagon);
            _hexagonPreviewMask = CreatePreviewMask(graphicsDevice, UIPreviewShape.Hexagon);
            _plusPreviewMask = CreatePreviewMask(graphicsDevice, UIPreviewShape.Plus);
        }

        public void Draw(World world, SpriteBatch spriteBatch, SpriteFont defaultFont)
        {
            DrawResourceDisplays(world, spriteBatch, defaultFont);
            DrawLoadoutDisplays(world, spriteBatch, defaultFont);
            DrawToolPalettes(world, spriteBatch, defaultFont);
            DrawContextPrompts(world, spriteBatch, defaultFont);
            DrawSelectionMenus(world, spriteBatch, defaultFont);
        }

        private void DrawLoadoutDisplays(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UILoadoutDisplayComponent>())
            {
                var display = world.GetComponent<UILoadoutDisplayComponent>(entity);
                if (!display.Visible) continue;
                DrawPanel(spriteBatch, display.Bounds, new Color(16, 19, 28, 232), display.Accent);
                DrawPreviewShape(spriteBatch, new Vector2(display.Bounds.X + 27, display.Bounds.Center.Y), display.Shape, display.Accent, 1.15f);
                DrawText(spriteBatch, font, display.Hint, new Vector2(display.Bounds.X + 52, display.Bounds.Y + 7), new Color(169, 182, 205), .52f);
                DrawWrappedText(spriteBatch, font, display.Label, new Rectangle(display.Bounds.X + 52, display.Bounds.Y + 22, display.Bounds.Width - 60, 27), Color.White, .68f);
            }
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

                if (!menu.UseHomeLayout && !menu.UseLoadoutLayout && !menu.UseShopLayout && !menu.UseRunCompleteLayout && !menu.UseStoryLayout)
                {
                    DrawPanel(spriteBatch, menu.Bounds, new Color(14, 16, 22, 238), new Color(118, 126, 142));
                    DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.X + 14, menu.Bounds.Y + 10), Color.White, 1.0f);
                }

                if (menu.UseHomeLayout)
                {
                    DrawHomeLayout(spriteBatch, font, menu);
                }
                else if (menu.UseLoadoutLayout)
                {
                    DrawLoadoutLayout(spriteBatch, font, menu);
                }
                else if (menu.UseShopLayout)
                {
                    DrawShopLayout(spriteBatch, font, menu);
                }
                else if (menu.UseUpgradeTableLayout)
                {
                    DrawUpgradeTable(spriteBatch, font, menu);
                }
                else if (menu.UseLargeCardLayout)
                {
                    DrawLargeCardMenu(spriteBatch, font, menu);
                }
                else if (menu.UseRunCompleteLayout)
                {
                    DrawRunCompleteLayout(spriteBatch, font, menu);
                }
                else if (menu.UseStoryLayout)
                {
                    DrawStoryLayout(spriteBatch, font, menu);
                }
                else if (menu.GridColumns > 0)
                {
                    DrawGridMenu(spriteBatch, font, menu);
                }
                else if (menu.HorizontalLayout)
                {
                    DrawHorizontalMenu(spriteBatch, font, menu);
                }
                else
                {
                    int lineY = menu.Bounds.Y + 38;
                    for (int i = 0; i < menu.Entries.Length; i++)
                    {
                        var row = new Rectangle(menu.Bounds.X + 12, lineY + (i * 26), menu.Bounds.Width - 24, 22);
                        bool selected = i == menu.SelectedIndex;
                        if (selected)
                            spriteBatch.Draw(_pixel, row, new Color(42, 58, 84, 200));

                        DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 8, row.Y + 3), selected ? Color.White : new Color(206, 210, 220), 1.0f);
                    }

                    if (menu.SelectedIndex >= 0 && menu.Details != null && menu.SelectedIndex < menu.Details.Length)
                    {
                        var detailBounds = new Rectangle(menu.Bounds.X + 12, menu.Bounds.Bottom - 70, menu.Bounds.Width - 24, 56);
                        spriteBatch.Draw(_pixel, detailBounds, new Color(20, 24, 34, 220));
                        DrawText(spriteBatch, font, menu.Details[menu.SelectedIndex], new Vector2(detailBounds.X + 8, detailBounds.Y + 8), new Color(210, 214, 222), 0.85f);
                    }
                }

                if (menu.ShowControls)
                    DrawText(spriteBatch, font, "[F/X] Select   [Esc/B] Close", new Vector2(menu.Bounds.X + 14, menu.Bounds.Bottom - 20), new Color(184, 190, 202), 0.85f);
            }
        }

        private void DrawUpgradeTable(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            const int rowHeight = 62;
            const int headerHeight = 42;
            const int footerHeight = 24;
            int available = menu.Bounds.Height - headerHeight - footerHeight - 12;
            int visibleRows = Math.Max(1, available / rowHeight);
            int maxStart = Math.Max(0, menu.Entries.Length - visibleRows);
            int first = Math.Clamp(menu.SelectedIndex - visibleRows / 2, 0, maxStart);
            int nameX = menu.Bounds.X + 62;
            int descriptionX = menu.Bounds.X + 220;
            int barX = menu.Bounds.Right - 155;

            for (int local = 0; local < visibleRows; local++)
            {
                int i = first + local;
                if (i >= menu.Entries.Length) break;
                var row = new Rectangle(menu.Bounds.X + 12, menu.Bounds.Y + headerHeight + local * rowHeight, menu.Bounds.Width - 24, rowHeight - 5);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, row, selected ? new Color(39, 58, 86, 245) : new Color(21, 25, 34, 230), selected ? new Color(206, 232, 255) : new Color(76, 84, 98));
                if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length)
                    DrawPreviewShape(spriteBatch, new Vector2(row.X + 27, row.Center.Y), menu.EntryPreviewShapes[i], menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White);

                DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(nameX, row.Y + 9, 145, row.Height - 12), selected ? Color.White : new Color(220, 225, 233), .70f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(descriptionX, row.Y + 8, barX - descriptionX - 12, row.Height - 10), selected ? new Color(222, 228, 239) : new Color(170, 178, 192), .58f);

                int maxRank = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? Math.Max(1, menu.EntryMaxRanks[i]) : 1;
                int rank = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length ? Math.Clamp(menu.EntryCurrentRanks[i], 0, maxRank) : 0;
                int segmentWidth = 20;
                int totalWidth = maxRank * segmentWidth + (maxRank - 1) * 4;
                int start = barX + (132 - totalWidth) / 2;
                for (int segment = 0; segment < maxRank; segment++)
                {
                    var part = new Rectangle(start + segment * (segmentWidth + 4), row.Center.Y - 8, segmentWidth, 16);
                    Color color = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : new Color(164, 211, 246);
                    DrawPanel(spriteBatch, part, segment < rank ? color : new Color(45, 51, 63), segment < rank ? Color.White : new Color(94, 104, 120));
                }
                DrawText(spriteBatch, font, $"{rank}/{maxRank}", new Vector2(row.Right - 13, row.Y + 5), new Color(195, 202, 214), .50f, TextAlignment.Right);
            }

            if (menu.Entries.Length > visibleRows)
            {
                float fill = visibleRows / (float)menu.Entries.Length;
                int trackHeight = visibleRows * rowHeight - 5;
                int thumbHeight = Math.Max(18, (int)(trackHeight * fill));
                int thumbY = menu.Bounds.Y + headerHeight + (int)((trackHeight - thumbHeight) * (first / (float)Math.Max(1, maxStart)));
                spriteBatch.Draw(_pixel, new Rectangle(menu.Bounds.Right - 7, thumbY, 3, thumbHeight), new Color(166, 194, 225, 190));
            }
            DrawText(spriteBatch, font, "UP / DOWN SELECT     LEFT / RIGHT CHANGE RANK", new Vector2(menu.Bounds.X + 14, menu.Bounds.Bottom - 18), new Color(180, 190, 205), .62f);
        }

        private void DrawLoadoutLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            string header = (menu.Title != null && menu.Title.StartsWith("STORY")) ? "STORY" : "ARCADE";
            DrawText(spriteBatch, font, header, new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 34), new Color(225, 237, 255), 2.5f, TextAlignment.Center);
            Vector2 playerCenter = new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 178);
            DrawPreviewShape(spriteBatch, playerCenter, UIPreviewShape.RoundedSquare, Color.White, 3.1f);

            const int slotWidth = 270, slotHeight = 112;
            int slotY = menu.Bounds.Y + 270;
            int slotStart = menu.Bounds.Center.X - (slotWidth * 3 + 28 * 2) / 2;
            for (int i = 0; i < 3; i++)
            {
                var card = new Rectangle(slotStart + i * (slotWidth + 28), slotY, slotWidth, slotHeight);
                DrawLoadoutCard(spriteBatch, font, menu, i, card, 1.10f, .72f);
            }

            int metaY = slotY + 148;
            int metaGap = 12;
            int metaWidth = 170;
            var shop = new Rectangle(menu.Bounds.X + 70, metaY, 110, 78);
            bool shopSelected = menu.SelectedIndex == 8;
            DrawPanel(spriteBatch, shop, shopSelected ? new Color(46, 66, 97, 250) : new Color(25, 28, 39, 232), shopSelected ? new Color(211, 235, 255) : new Color(90, 100, 116));
            DrawText(spriteBatch, font, "SHOP", new Vector2(shop.Center.X, shop.Y + 18), Color.White, .85f, TextAlignment.Center);
            DrawText(spriteBatch, font, "C", new Vector2(shop.Center.X, shop.Y + 42), new Color(246, 220, 146), 1.15f, TextAlignment.Center);
            int metaStart = menu.Bounds.Center.X - (metaWidth * 5 + metaGap * 4) / 2 + 55;
            for (int i = 0; i < 5; i++)
            {
                var card = new Rectangle(metaStart + i * (metaWidth + metaGap), metaY, metaWidth, 78);
                DrawLoadoutCard(spriteBatch, font, menu, i + 3, card, .70f, .50f);
            }

            var begin = new Rectangle(menu.Bounds.Center.X - 210, menu.Bounds.Bottom - 74, 420, 42);
            bool beginSelected = menu.SelectedIndex == 9;
            DrawText(spriteBatch, font, menu.Entries[9], new Vector2(begin.Center.X, begin.Y), beginSelected ? Color.White : new Color(200, 208, 223), beginSelected ? 1.15f : 1f, TextAlignment.Center);
            if (beginSelected) spriteBatch.Draw(_pixel, new Rectangle(begin.X, begin.Bottom - 2, begin.Width, 2), new Color(137, 218, 255));
        }

        private void DrawHomeLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(13, 11, 24, 228));
            DrawText(spriteBatch, font, "VECTOR", new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 115), new Color(210, 234, 255), 3.75f, TextAlignment.Center);
            for (int i = 0; i < Math.Min(5, menu.Entries.Length); i++)
            {
                bool selected = i == menu.SelectedIndex;
                float scale = i < 2 ? (selected ? 1.55f : 1.3f) : (selected ? 1.08f : .92f);
                Color color = i == 1 ? new Color(137, 148, 169) : selected ? Color.White : new Color(191, 202, 220);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 250 + i * 58), color, scale, TextAlignment.Center);
                if (selected) DrawText(spriteBatch, font, ">", new Vector2(menu.Bounds.Center.X - 175, menu.Bounds.Y + 249 + i * 58), new Color(138, 222, 250), .72f);
            }
            if (menu.Entries.Length > 5)
            {
                bool selected = menu.SelectedIndex == 5;
                DrawText(spriteBatch, font, menu.Entries[5], new Vector2(menu.Bounds.Right - 46, menu.Bounds.Bottom - 48), selected ? Color.White : new Color(162, 181, 204), selected ? 1.05f : .85f, TextAlignment.Right);
            }
        }

        private void DrawLoadoutCard(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int index, Rectangle card, float titleScale, float detailScale)
        {
            bool selected = menu.SelectedIndex == index;
            DrawPanel(spriteBatch, card, selected ? new Color(38, 56, 82, 245) : new Color(22, 26, 34, 230), selected ? new Color(206, 232, 255) : new Color(88, 94, 108));
            if (menu.EntryPreviewShapes != null && index < menu.EntryPreviewShapes.Length && menu.EntryPreviewShapes[index] != UIPreviewShape.None)
                DrawPreviewShape(spriteBatch, new Vector2(card.X + 22, card.Center.Y), menu.EntryPreviewShapes[index], menu.EntryPreviewColors != null && index < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[index] : Color.White);
            DrawWrappedText(spriteBatch, font, menu.Entries[index], new Rectangle(card.X + 42, card.Y + 7, card.Width - 48, card.Height - 12), selected ? Color.White : new Color(214, 218, 226), titleScale);
        }

        private void DrawGridMenu(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            int columns = System.Math.Max(1, menu.GridColumns);
            int rows = (menu.Entries.Length + columns - 1) / columns;
            int gap = 10;
            int cardWidth = (menu.Bounds.Width - 28 - gap * (columns - 1)) / columns;
            int cardHeight = System.Math.Max(72, (menu.Bounds.Height - 70 - gap * (rows - 1)) / System.Math.Max(1, rows));
            for (int i = 0; i < menu.Entries.Length; i++)
            {
                int column = i % columns, row = i / columns;
                var card = new Rectangle(menu.Bounds.X + 14 + column * (cardWidth + gap), menu.Bounds.Y + 42 + row * (cardHeight + gap), cardWidth, cardHeight);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, card, selected ? new Color(38, 56, 82, 245) : new Color(22, 26, 34, 230), selected ? new Color(206, 232, 255) : new Color(88, 94, 108));
                if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length && menu.EntryPreviewShapes[i] != UIPreviewShape.None)
                    DrawPreviewShape(spriteBatch, new Vector2(card.Center.X, card.Y + 28), menu.EntryPreviewShapes[i], menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White);
                else if (menu.EntryIcons != null && i < menu.EntryIcons.Length)
                    _iconSystem.DrawSingle(spriteBatch, menu.EntryIcons[i], new Vector2(card.Center.X - 14, card.Y + 8), selected ? Color.White : new Color(205, 210, 220), 3);
                DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(card.X + 6, card.Y + 43, card.Width - 12, 20), selected ? Color.White : new Color(214, 218, 226), .72f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(card.X + 7, card.Y + 64, card.Width - 14, card.Height - 70), selected ? new Color(225, 231, 241) : new Color(166, 174, 188), .58f);
            }
        }

        private void DrawPreviewShape(SpriteBatch spriteBatch, Vector2 center, UIPreviewShape shape, Color color, float size = 1f)
        {
            var shadow = new Color(8, 7, 13, 210);
            Action<Vector2, Color> draw = (at, tint) =>
            {
                if (shape == UIPreviewShape.RoundedSquare) spriteBatch.Draw(_pixel, new Rectangle((int)(at.X - 12 * size), (int)(at.Y - 12 * size), (int)(24 * size), (int)(24 * size)), tint);
                else
                {
                    Texture2D mask = shape switch
                    {
                        UIPreviewShape.Triangle => _trianglePreviewMask,
                        UIPreviewShape.Diamond => _diamondPreviewMask,
                        UIPreviewShape.Circle => _circlePreviewMask,
                        UIPreviewShape.Pentagon => _pentagonPreviewMask,
                        UIPreviewShape.Hexagon => _hexagonPreviewMask,
                        UIPreviewShape.Plus => _plusPreviewMask,
                        _ => _octagonPreviewMask
                    };
                    spriteBatch.Draw(mask, new Rectangle((int)(at.X - 14 * size), (int)(at.Y - 14 * size), (int)(28 * size), (int)(28 * size)), tint);
                }
            };
            draw(center + new Vector2(2, 3), shadow); draw(center, color);
        }

        private static Texture2D CreateTrianglePreviewMask(GraphicsDevice graphicsDevice)
        {
            const int size = 64, samples = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int covered = 0;
                for (int sy = 0; sy < samples; sy++) for (int sx = 0; sx < samples; sx++)
                {
                    float px = ((x + (sx + .5f) / samples) / size) * 2f - 1f;
                    float py = ((y + (sy + .5f) / samples) / size) * 2f - 1f;
                    Vector2 center = new Vector2(0f, .16f);
                    Vector2[] triangle =
                    {
                        Vector2.Lerp(new Vector2(0f, -.64f), center, .13f),
                        Vector2.Lerp(new Vector2(.705f, .58f), center, .13f),
                        Vector2.Lerp(new Vector2(-.705f, .58f), center, .13f)
                    };
                    if (IsRoundedPolygon(new Vector2(px, py), triangle, .105f)) covered++;
                }
                byte alpha = (byte)(covered * 255 / (samples * samples));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private static Texture2D CreatePreviewMask(GraphicsDevice graphicsDevice, UIPreviewShape shape)
        {
            const int size = 64, samples = 4;
            var texture = new Texture2D(graphicsDevice, size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int covered = 0;
                for (int sy = 0; sy < samples; sy++) for (int sx = 0; sx < samples; sx++)
                {
                    float px = ((x + (sx + .5f) / samples) / size) * 2f - 1f;
                    float py = ((y + (sy + .5f) / samples) / size) * 2f - 1f;
                    if (IsInsidePreviewShape(new Vector2(px, py), shape)) covered++;
                }
                byte alpha = (byte)(covered * 255 / (samples * samples));
                pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
            }
            texture.SetData(pixels);
            return texture;
        }

        private static bool IsInsidePreviewShape(Vector2 point, UIPreviewShape shape)
        {
            if (shape == UIPreviewShape.Circle) return point.LengthSquared() <= .82f * .82f;
            if (shape == UIPreviewShape.Plus)
                return DistanceToSegment(point, new Vector2(-.52f, 0f), new Vector2(.52f, 0f)) <= .31f || DistanceToSegment(point, new Vector2(0f, -.52f), new Vector2(0f, .52f)) <= .31f;
            if (shape == UIPreviewShape.Diamond) return IsRoundedPolygon(point, new[] { new Vector2(0f, -.69f), new Vector2(.69f, 0f), new Vector2(0f, .69f), new Vector2(-.69f, 0f) }, .12f);
            if (shape == UIPreviewShape.Pentagon) return IsRoundedRegularPolygon(point, 5, -MathF.PI / 2f);
            if (shape == UIPreviewShape.Hexagon) return IsRoundedRegularPolygon(point, 6, MathF.PI / 6f);
            return IsRoundedPolygon(point, RegularPolygon(8, MathF.PI / 8f, .68f), .105f);
        }

        private static bool IsRoundedRegularPolygon(Vector2 point, int sides, float angle) => IsRoundedPolygon(point, RegularPolygon(sides, angle, .68f), .105f);

        private static Vector2[] RegularPolygon(int sides, float startAngle, float radius)
        {
            var vertices = new Vector2[sides];
            for (int i = 0; i < sides; i++) { float angle = startAngle + MathF.Tau * i / sides; vertices[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius; }
            return vertices;
        }

        private static bool IsRoundedPolygon(Vector2 point, Vector2[] vertices, float radius) => IsInsideConvex(point, vertices) || DistanceToPolygon(point, vertices) <= radius;

        private static bool IsInsideConvex(Vector2 point, Vector2[] vertices)
        {
            float sign = 0f;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 a = vertices[i], edge = vertices[(i + 1) % vertices.Length] - a;
                float cross = edge.X * (point.Y - a.Y) - edge.Y * (point.X - a.X);
                if (MathF.Abs(cross) < .0001f) continue;
                if (sign == 0f) sign = MathF.Sign(cross); else if (MathF.Sign(cross) != sign) return false;
            }
            return true;
        }

        private static float DistanceToPolygon(Vector2 point, Vector2[] vertices)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < vertices.Length; i++) nearest = Math.Min(nearest, DistanceToSegment(point, vertices[i], vertices[(i + 1) % vertices.Length]));
            return nearest;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 edge = b - a;
            float t = MathHelper.Clamp(Vector2.Dot(point - a, edge) / edge.LengthSquared(), 0f, 1f);
            return Vector2.Distance(point, a + edge * t);
        }

        private void DrawHorizontalMenu(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            int cardWidth = System.Math.Max(180, (menu.Bounds.Width - 56) / System.Math.Max(1, menu.Entries.Length));
            int cardHeight = System.Math.Max(180, menu.Bounds.Height - 76);
            int gap = 12;
            int totalWidth = (menu.Entries.Length * cardWidth) + ((menu.Entries.Length - 1) * gap);
            int startX = menu.Bounds.X + (menu.Bounds.Width - totalWidth) / 2;
            int y = menu.Bounds.Y + 42;

            for (int i = 0; i < menu.Entries.Length; i++)
            {
                var card = new Rectangle(startX + (i * (cardWidth + gap)), y, cardWidth, cardHeight);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, card, selected ? new Color(36, 50, 76, 235) : new Color(22, 26, 34, 220), selected ? new Color(182, 206, 255) : new Color(88, 94, 108));

                if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length && menu.EntryPreviewShapes[i] != UIPreviewShape.None)
                    DrawPreviewShape(spriteBatch, new Vector2(card.Center.X, card.Y + 30), menu.EntryPreviewShapes[i], menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White);
                else if (menu.EntryIcons != null && i < menu.EntryIcons.Length)
                    _iconSystem.DrawSingle(spriteBatch, menu.EntryIcons[i], new Vector2(card.X + 43, card.Y + 10), selected ? Color.White : new Color(192, 198, 208), 3);

                DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(card.X + 12, card.Y + 56, card.Width - 24, 42), selected ? Color.White : new Color(214, 218, 226), 0.85f);

                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(card.X + 14, card.Y + 112, card.Width - 28, card.Height - 126), selected ? new Color(232, 236, 242) : new Color(176, 182, 192), 0.72f);
            }
        }

        private void DrawLargeCardMenu(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.X + 72, menu.Bounds.Y + 56), new Color(239, 228, 198), 2.25f);
            int count = Math.Max(1, menu.Entries.Length);
            const int gap = 24;
            int width = (menu.Bounds.Width - 140 - gap * (count - 1)) / count;
            int startX = menu.Bounds.X + 70;
            for (int i = 0; i < menu.Entries.Length; i++)
            {
                var card = new Rectangle(startX + i * (width + gap), menu.Bounds.Y + 155, width, 420);
                bool selected = menu.SelectedIndex == i;
                DrawPanel(spriteBatch, card, selected ? new Color(42, 61, 90, 250) : new Color(23, 26, 37, 244), selected ? new Color(210, 238, 255) : new Color(83, 91, 109));
                Color color = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White;
                UIPreviewShape shape = menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length ? menu.EntryPreviewShapes[i] : UIPreviewShape.RoundedSquare;
                DrawPreviewShape(spriteBatch, new Vector2(card.Center.X, card.Y + 105), shape, color, 4.8f);
                DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(card.X + 18, card.Y + 185, card.Width - 36, 65), selected ? Color.White : new Color(219, 224, 233), 1.1f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(card.X + 28, card.Y + 272, card.Width - 56, 105), selected ? new Color(225, 233, 245) : new Color(177, 185, 199), .78f);
                int maxRank = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? Math.Max(1, menu.EntryMaxRanks[i]) : 1;
                int rank = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length ? Math.Clamp(menu.EntryCurrentRanks[i], 0, maxRank) : 0;
                int segmentWidth = 25;
                int totalWidth = maxRank * segmentWidth + (maxRank - 1) * 6;
                int start = card.Center.X - totalWidth / 2;
                for (int segment = 0; segment < maxRank; segment++)
                {
                    var part = new Rectangle(start + segment * (segmentWidth + 6), card.Bottom - 38, segmentWidth, 13);
                    DrawPanel(spriteBatch, part, segment < rank ? color : new Color(46, 52, 65), segment < rank ? Color.White : new Color(89, 99, 117));
                }
            }
            DrawText(spriteBatch, font, "SELECT A MODULE", new Vector2(menu.Bounds.X + 72, menu.Bounds.Bottom - 64), new Color(176, 191, 212), .9f);
        }

        private void DrawRunCompleteLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(10, 11, 20, 250));
            var board = new Rectangle(menu.Bounds.Center.X - 390, 42, 780, 636);
            DrawPanel(spriteBatch, board, new Color(19, 29, 43, 250), new Color(123, 181, 207));
            DrawText(spriteBatch, font, menu.Title, new Vector2(board.Center.X, 66), new Color(238, 91, 81), 3.45f, TextAlignment.Center);
            DrawText(spriteBatch, font, "ENDLESS ARCADE // RESULTS", new Vector2(board.Center.X, 144), new Color(156, 192, 212), .72f, TextAlignment.Center);
            var best = new Rectangle(board.X + 38, 174, board.Width - 76, 60);
            DrawPanel(spriteBatch, best, new Color(39, 58, 77), new Color(145, 207, 226));
            DrawText(spriteBatch, font, "BEST RUN", new Vector2(best.X + 18, best.Y + 16), new Color(204, 235, 245), 1.05f);
            string score = menu.Entries.Length > 0 ? menu.Entries[0] : "0";
            DrawText(spriteBatch, font, score, new Vector2(best.Right - 24, best.Y + 9), new Color(255, 213, 111), 2.0f, TextAlignment.Right);
            if (menu.Details != null && menu.Details.Length > 0)
                DrawText(spriteBatch, font, menu.Details[0], new Vector2(best.Right - 18, best.Y - 10), new Color(255, 232, 143), .74f, TextAlignment.Right);
            for (int i = 1; i < Math.Min(6, menu.Entries.Length); i++)
            {
                int local = i - 1;
                var stat = new Rectangle(board.X + 38 + (local % 2) * 237, 256 + (local / 2) * 57, 220, 47);
                DrawPanel(spriteBatch, stat, new Color(33, 46, 64), new Color(87, 123, 149));
                DrawText(spriteBatch, font, menu.Details[i], new Vector2(stat.X + 10, stat.Y + 7), new Color(157, 195, 217), .61f);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(stat.Right - 10, stat.Y + 14), i == 5 ? new Color(153, 235, 205) : new Color(236, 242, 250), .95f, TextAlignment.Right);
            }
            var defeat = new Rectangle(board.X + 528, 256, 214, 172);
            DrawPanel(spriteBatch, defeat, new Color(25, 35, 51), new Color(105, 138, 163));
            DrawText(spriteBatch, font, menu.SideDetails, new Vector2(defeat.Center.X, defeat.Y + 10), new Color(157, 195, 217), .63f, TextAlignment.Center);
            UIPreviewShape shape = menu.SidePreviewShapes != null && menu.SidePreviewShapes.Length > 0 ? menu.SidePreviewShapes[0] : UIPreviewShape.Circle;
            Color color = menu.SidePreviewColors != null && menu.SidePreviewColors.Length > 0 ? menu.SidePreviewColors[0] : new Color(235, 90, 105);
            DrawPreviewShape(spriteBatch, new Vector2(defeat.Center.X, defeat.Y + 83), shape, color, 2.8f);
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(defeat.Center.X, defeat.Bottom - 38), new Color(231, 236, 246), .72f, TextAlignment.Center);
            var newRun = new Rectangle(board.X + 38, 530, board.Width - 76, 45);
            bool newRunHover = newRun.Contains(Mouse.GetState().Position);
            DrawPanel(spriteBatch, newRun, newRunHover ? new Color(184, 59, 63) : new Color(139, 45, 51), newRunHover ? new Color(255, 232, 193) : new Color(255, 150, 135));
            DrawText(spriteBatch, font, menu.Entries.Length > 6 ? menu.Entries[6] : "NEW RUN", new Vector2(newRun.Center.X, newRun.Y + 9), new Color(255, 245, 237), 1.15f, TextAlignment.Center);
            var mainMenu = new Rectangle(board.X + 38, 586, board.Width - 76, 45);
            bool mainMenuHover = mainMenu.Contains(Mouse.GetState().Position);
            DrawPanel(spriteBatch, mainMenu, mainMenuHover ? new Color(51, 101, 121) : new Color(40, 74, 91), mainMenuHover ? new Color(212, 251, 255) : new Color(140, 216, 234));
            DrawText(spriteBatch, font, menu.Entries.Length > 7 ? menu.Entries[7] : "MAIN MENU", new Vector2(mainMenu.Center.X, mainMenu.Y + 9), new Color(237, 252, 255), 1.15f, TextAlignment.Center);
        }

        private void DrawStoryLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(11, 14, 25, 246));
            DrawText(spriteBatch, font, "VECTOR", new Vector2(menu.Bounds.Center.X, 72), new Color(215, 236, 255), 3.25f, TextAlignment.Center);
            DrawText(spriteBatch, font, "PILOT EPISODE // TRANSMISSION 01", new Vector2(menu.Bounds.Center.X, 122), new Color(130, 192, 222), .78f, TextAlignment.Center);
            var panel = new Rectangle(180, 174, 920, 330);
            DrawPanel(spriteBatch, panel, new Color(24, 37, 55, 248), new Color(119, 190, 219));
            DrawText(spriteBatch, font, menu.Title, new Vector2(panel.X + 42, panel.Y + 38), new Color(255, 213, 116), 2.0f);
            if (menu.Details != null && menu.Details.Length > 0)
                DrawWrappedText(spriteBatch, font, menu.Details[0], new Rectangle(panel.X + 44, panel.Y + 96, 520, 145), new Color(218, 232, 245), 1.0f);
            DrawPreviewShape(spriteBatch, new Vector2(panel.Right - 176, panel.Center.Y), UIPreviewShape.Diamond, new Color(135, 215, 244), 6.2f);
            int mission = menu.EntryCurrentRanks != null && menu.EntryCurrentRanks.Length > 0 ? Math.Clamp(menu.EntryCurrentRanks[0], 0, 4) : 0;
            int mapY = 515;
            spriteBatch.Draw(_pixel, new Rectangle(355, mapY, 570, 2), new Color(67, 117, 143));
            for (int node = 0; node < 5; node++)
            {
                Color nodeColor = node < mission ? new Color(105, 195, 208) : node == mission ? new Color(255, 216, 119) : new Color(57, 76, 96);
                DrawPreviewShape(spriteBatch, new Vector2(355 + node * 142, mapY + 1), node == 4 ? UIPreviewShape.Octagon : UIPreviewShape.Diamond, nodeColor, node == mission ? 1.55f : 1.12f);
            }
            bool routeChoice = menu.Entries.Length > 1;
            for (int i = 0; i < Math.Max(1, menu.Entries.Length); i++)
            {
                var launch = routeChoice ? new Rectangle(264 + i * 388, 545, 364, 58) : new Rectangle(342, 545, 596, 58);
                bool hover = launch.Contains(Mouse.GetState().Position);
                bool selected = menu.SelectedIndex == i;
                DrawPanel(spriteBatch, launch, hover || selected ? new Color(48, 100, 119) : new Color(31, 66, 83), hover || selected ? new Color(225, 252, 255) : new Color(137, 214, 237));
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(launch.Center.X, launch.Y + 13), Color.White, routeChoice ? 1.0f : 1.35f, TextAlignment.Center);
            }
            DrawText(spriteBatch, font, "ENTER / A TO DEPLOY     BACK TO RETURN", new Vector2(menu.Bounds.Center.X, 635), new Color(142, 171, 194), .68f, TextAlignment.Center);
        }

        private void DrawShopLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, "SHOP", new Vector2(menu.Bounds.X + 72, menu.Bounds.Y + 52), new Color(242, 222, 157), 2.5f);
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.X + 74, menu.Bounds.Y + 96), new Color(177, 191, 214), .75f);
            int rowHeight = 86;
            int visibleRows = Math.Min(5, menu.Entries.Length);
            int first = Math.Clamp(menu.SelectedIndex - visibleRows / 2, 0, Math.Max(0, menu.Entries.Length - visibleRows));
            for (int local = 0; local < visibleRows; local++)
            {
                int i = first + local;
                var row = new Rectangle(menu.Bounds.X + 70, menu.Bounds.Y + 145 + local * (rowHeight + 10), 675, rowHeight);
                bool selected = i == menu.SelectedIndex;
                Color accent = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White;
                DrawPanel(spriteBatch, row, selected ? new Color(43, 61, 90, 250) : new Color(23, 26, 37, 244), selected ? new Color(210, 238, 255) : new Color(82, 91, 108));
                if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length)
                    DrawPreviewShape(spriteBatch, new Vector2(row.X + 42, row.Center.Y), menu.EntryPreviewShapes[i], accent, 1.8f);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 88, row.Y + 15), selected ? Color.White : new Color(221, 226, 235), .95f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(row.X + 88, row.Y + 42, 400, 34), new Color(177, 186, 202), .62f);
                int cost = menu.EntryCosts != null && i < menu.EntryCosts.Length ? menu.EntryCosts[i] : 0;
                DrawText(spriteBatch, font, $"C {cost}", new Vector2(row.Right - 24, row.Y + 13), new Color(246, 220, 146), .9f, TextAlignment.Right);
                int current = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length ? menu.EntryCurrentRanks[i] : 0;
                int maximum = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? Math.Max(1, menu.EntryMaxRanks[i]) : 1;
                for (int segment = 0; segment < maximum; segment++)
                {
                    var segmentRect = new Rectangle(row.Right - 134 + segment * 29, row.Bottom - 23, 22, 8);
                    DrawPanel(spriteBatch, segmentRect, segment < current ? accent : new Color(48, 54, 68), segment < current ? Color.White : new Color(92, 101, 117));
                }
            }
            if (menu.Entries.Length > visibleRows)
            {
                int trackHeight = visibleRows * (rowHeight + 10) - 10;
                int thumbHeight = Math.Max(22, trackHeight * visibleRows / menu.Entries.Length);
                int maxFirst = Math.Max(1, menu.Entries.Length - visibleRows);
                int thumbY = menu.Bounds.Y + 145 + (trackHeight - thumbHeight) * first / maxFirst;
                spriteBatch.Draw(_pixel, new Rectangle(menu.Bounds.X + 754, thumbY, 4, thumbHeight), new Color(186, 210, 241, 210));
            }
            var side = new Rectangle(menu.Bounds.Right - 390, menu.Bounds.Y + 145, 290, 400);
            DrawPanel(spriteBatch, side, new Color(20, 23, 33, 246), new Color(79, 91, 112));
            DrawPreviewShape(spriteBatch, new Vector2(side.Center.X, side.Y + 105), UIPreviewShape.RoundedSquare, Color.White, 4.2f);
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(side.Center.X, side.Y + 195), new Color(220, 230, 245), 1.05f, TextAlignment.Center);
            for (int i = 0; i < 3; i++)
            {
                if (menu.SidePreviewShapes == null || i >= menu.SidePreviewShapes.Length) break;
                var slot = new Rectangle(side.X + 22 + i * 84, side.Y + 220, 72, 62);
                DrawPanel(spriteBatch, slot, new Color(30, 35, 49, 245), new Color(92, 105, 126));
                Color tint = menu.SidePreviewColors != null && i < menu.SidePreviewColors.Length ? menu.SidePreviewColors[i] : Color.White;
                DrawPreviewShape(spriteBatch, new Vector2(slot.Center.X, slot.Center.Y), menu.SidePreviewShapes[i], tint, 1.35f);
            }
            DrawWrappedText(spriteBatch, font, menu.SideDetails, new Rectangle(side.X + 24, side.Y + 302, side.Width - 48, 80), new Color(184, 195, 212), .78f);
            DrawText(spriteBatch, font, "BACK RETURNS TO ARCADE", new Vector2(menu.Bounds.Right - 98, menu.Bounds.Bottom - 54), new Color(156, 174, 199), .65f, TextAlignment.Right);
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
            DrawText(spriteBatch, font, text, new Vector2(bounds.Center.X, bounds.Y + 2), Color.White, 0.9f, TextAlignment.Center);
        }

        private static void DrawText(SpriteBatch spriteBatch, SpriteFont font, string text, Vector2 position, Color color, float scale, TextAlignment alignment = TextAlignment.Left)
        {
            if (font == null || string.IsNullOrEmpty(text))
                return;

            // Avoid coarse quarter-step quantization: it made small menu copy collapse to
            // a visibly tiny, inconsistent raster size.  Eighth steps keep text crisp while
            // preserving intended hierarchy.
            scale = Math.Max(.68f, (float)Math.Round(scale * 8f) / 8f);
            if (alignment != TextAlignment.Left)
            {
                Vector2 size = font.MeasureString(text) * scale;
                if (alignment == TextAlignment.Center)
                    position.X -= size.X / 2f;
                else if (alignment == TextAlignment.Right)
                    position.X -= size.X;
            }

            position.X = (float)Math.Round(position.X);
            position.Y = (float)Math.Round(position.Y);
            spriteBatch.DrawString(font, text, position + new Vector2(1f, 1f), new Color((byte)0, (byte)0, (byte)0, (byte)color.A), 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        private static void DrawWrappedText(SpriteBatch spriteBatch, SpriteFont font, string text, Rectangle bounds, Color color, float scale)
        {
            if (font == null || string.IsNullOrWhiteSpace(text)) return;
            string[] words = text.Replace("\n", " \n ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string line = string.Empty;
            float y = bounds.Y;
            foreach (string word in words)
            {
                if (word == "\n")
                {
                    if (y + font.LineSpacing * scale > bounds.Bottom) break;
                    DrawText(spriteBatch, font, line, new Vector2(bounds.Center.X, y), color, scale, TextAlignment.Center);
                    line = string.Empty; y += font.LineSpacing * scale + 3; continue;
                }
                string candidate = string.IsNullOrEmpty(line) ? word : line + " " + word;
                if (!string.IsNullOrEmpty(line) && font.MeasureString(candidate).X * scale > bounds.Width)
                {
                    if (y + font.LineSpacing * scale > bounds.Bottom) break;
                    DrawText(spriteBatch, font, line, new Vector2(bounds.Center.X, y), color, scale, TextAlignment.Center);
                    y += font.LineSpacing * scale + 3;
                    line = word;
                }
                else line = candidate;
            }
            if (!string.IsNullOrEmpty(line) && y < bounds.Bottom) DrawText(spriteBatch, font, line, new Vector2(bounds.Center.X, y), color, scale, TextAlignment.Center);
        }
    }
}
