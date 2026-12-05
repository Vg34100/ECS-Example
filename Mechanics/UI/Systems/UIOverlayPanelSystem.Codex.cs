using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>Codex screens (<see cref="UICodexViewComponent"/>): the hub of page tiles and the page view.</summary>
    public partial class UIOverlayPanelSystem
    {
        private static readonly Color CodexAccent = new Color(137, 218, 255);
        private static readonly Color CodexGold = new Color(255, 215, 115);
        private static readonly Color CodexInk = new Color(225, 238, 255);
        private static readonly Color CodexBody = new Color(190, 205, 225);
        private static readonly Color CodexSilhouette = new Color(44, 50, 66);
        private static readonly Color CodexLine = new Color(48, 62, 84);

        private void DrawCodexViews(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UICodexViewComponent>())
            {
                var view = world.GetComponent<UICodexViewComponent>(entity);
                if (!view.Visible) continue;
                // Full-screen like the other menus: the UI scale can only shrink it (about the centre).
                if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, UIScaling.MenuMatrix());
                spriteBatch.Draw(_pixel, view.Bounds, new Color(10, 10, 19, 246));
                if (view.Hub) DrawCodexHub(spriteBatch, font, view);
                else DrawCodexPage(spriteBatch, font, view);
                DrawBackButton(spriteBatch, font, UICodexGeometry.Back(view.Bounds), view.BackSelected);
                DrawHintRow(spriteBatch, font, view.Hints, new Vector2(view.Bounds.X + UICodexGeometry.Left, view.Bounds.Bottom - 65), TextAlignment.Left);
                if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, Matrix.Identity);
            }
        }

        /// <summary>Kicker, big title and the completion readout on the right.</summary>
        private void DrawCodexHeader(SpriteBatch spriteBatch, SpriteFont font, UICodexViewComponent view, float titleScale)
        {
            var b = view.Bounds;
            int left = b.X + UICodexGeometry.Left, right = b.Right - UICodexGeometry.Right;
            if (!string.IsNullOrEmpty(view.Kicker)) DrawText(spriteBatch, font, view.Kicker, new Vector2(left, b.Y + 22), SettingsMuted, .76f);
            DrawText(spriteBatch, font, view.Title, new Vector2(left, b.Y + 38), CodexInk, titleScale);
            string percent = $"{view.Percent}%";
            DrawText(spriteBatch, font, percent, new Vector2(right, b.Y + 28), view.Percent >= 100 ? CodexGold : CodexAccent, 1.9f, TextAlignment.Right);
            DrawText(spriteBatch, font, $"{view.Found} OF {view.Total} FOUND", new Vector2(right, b.Y + 72), SettingsMuted, .72f, TextAlignment.Right);
        }

        private void DrawCodexHub(SpriteBatch spriteBatch, SpriteFont font, UICodexViewComponent view)
        {
            DrawCodexHeader(spriteBatch, font, view, 2.2f);
            var b = view.Bounds;
            if (!string.IsNullOrEmpty(view.Subtitle))
                DrawText(spriteBatch, font, view.Subtitle, new Vector2(b.X + UICodexGeometry.Left, b.Y + 98), CodexBody, .82f);
            var cards = view.Cards ?? Array.Empty<UICodexCard>();
            for (int i = 0; i < cards.Length; i++)
            {
                var tile = UICodexGeometry.HubTile(b, i, cards.Length);
                var card = cards[i];
                bool selected = i == view.Selected && !view.BackSelected;
                DrawPanel(spriteBatch, tile, selected ? new Color(42, 65, 98, 250) : new Color(22, 26, 38, 235), selected ? CodexAccent : new Color(75, 86, 104));
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(tile.X, tile.Bottom - 3, tile.Width, 3), CodexAccent);
                float bob = view.CalmMotion || !selected ? 0f : MathF.Sin(view.AnimationTime * 2.2f) * 3f;
                DrawPreviewShape(spriteBatch, new Vector2(tile.Center.X, tile.Y + 62 + bob), card.Shape, card.Color, 2.4f);
                DrawFittedText(spriteBatch, font, card.Name, new Vector2(tile.Center.X, tile.Y + 104), tile.Width - 24, selected ? Color.White : new Color(215, 225, 240), 1.15f, TextAlignment.Center);
                var bar = new Rectangle(tile.X + 30, tile.Y + 146, tile.Width - 60, 6);
                spriteBatch.Draw(_pixel, bar, new Color(30, 36, 50));
                spriteBatch.Draw(_pixel, new Rectangle(bar.X, bar.Y, bar.Width * Math.Clamp(card.Percent, 0, 100) / 100, bar.Height), card.Percent >= 100 ? CodexGold : CodexAccent);
                DrawText(spriteBatch, font, card.Caption, new Vector2(bar.X, bar.Bottom + 8), SettingsMuted, .74f);
                DrawText(spriteBatch, font, $"{card.Percent}%", new Vector2(bar.Right, bar.Bottom + 8), card.Percent >= 100 ? CodexGold : new Color(215, 225, 240), .74f, TextAlignment.Right);
                if (!string.IsNullOrEmpty(card.Badge)) DrawBadge(spriteBatch, font, new Vector2(tile.Right - 10, tile.Y + 10), card.Badge, TextAlignment.Right);
            }
        }

        private void DrawCodexPage(SpriteBatch spriteBatch, SpriteFont font, UICodexViewComponent view)
        {
            DrawCodexHeader(spriteBatch, font, view, 2.0f);
            var b = view.Bounds;
            var tabs = view.Tabs ?? Array.Empty<string>();
            for (int t = 0; t < tabs.Length; t++)
            {
                var tab = UICodexGeometry.Tab(b, t, tabs.Length);
                bool active = t == view.ActiveTab;
                DrawPanel(spriteBatch, tab, active ? new Color(38, 62, 92, 255) : new Color(18, 22, 32, 230), active ? CodexAccent : new Color(65, 75, 90));
                DrawFittedText(spriteBatch, font, tabs[t], new Vector2(tab.Center.X, tab.Y + 7), tab.Width - 10, active ? Color.White : new Color(165, 180, 200), .76f, TextAlignment.Center);
                int percent = view.TabPercents != null && t < view.TabPercents.Length ? Math.Clamp(view.TabPercents[t], 0, 100) : 0;
                spriteBatch.Draw(_pixel, new Rectangle(tab.X + 1, tab.Bottom - 4, tab.Width - 2, 3), new Color(30, 36, 50));
                spriteBatch.Draw(_pixel, new Rectangle(tab.X + 1, tab.Bottom - 4, (tab.Width - 2) * percent / 100, 3), percent >= 100 ? CodexGold : active ? CodexAccent : CodexAccent * .55f);
            }

            var cards = view.Cards ?? Array.Empty<UICodexCard>();
            int firstRow = UICodexGeometry.FirstRowFor(view.Selected, cards.Length, view.FirstRow);
            var grid = UICodexGeometry.Grid(b);
            var moreColor = new Color(140, 160, 185);
            if (firstRow > 0)
            {
                DrawArrowGlyph(spriteBatch, new Vector2(grid.Center.X - 22, grid.Y - 5), -Vector2.UnitY, 5f, moreColor);
                DrawText(spriteBatch, font, "MORE", new Vector2(grid.Center.X - 10, grid.Y - 13), moreColor, .68f);
            }
            if (firstRow < UICodexGeometry.MaxFirstRow(cards.Length))
            {
                DrawArrowGlyph(spriteBatch, new Vector2(grid.Center.X - 22, grid.Bottom + 9), Vector2.UnitY, 5f, moreColor);
                DrawText(spriteBatch, font, "MORE", new Vector2(grid.Center.X - 10, grid.Bottom + 1), moreColor, .68f);
            }
            for (int i = 0; i < cards.Length; i++)
            {
                if (!UICodexGeometry.CardVisible(i, firstRow)) continue;
                var rect = UICodexGeometry.Card(b, i, firstRow);
                var card = cards[i];
                bool selected = i == view.Selected && !view.BackSelected;
                DrawPanel(spriteBatch, rect, selected ? new Color(42, 65, 98, 250) : card.Discovered ? new Color(22, 26, 38, 235) : new Color(16, 18, 27, 235),
                    selected ? CodexAccent : card.Discovered ? new Color(75, 86, 104) : new Color(48, 54, 68));
                var iconCenter = new Vector2(rect.Center.X, rect.Y + 38);
                if (card.Discovered)
                {
                    DrawPreviewShape(spriteBatch, iconCenter, card.Shape, card.Color, 1.45f);
                    DrawFittedText(spriteBatch, font, card.Name, new Vector2(rect.Center.X, rect.Y + 72), rect.Width - 12, selected ? Color.White : new Color(215, 225, 240), .74f, TextAlignment.Center);
                }
                else
                {
                    DrawPreviewShape(spriteBatch, iconCenter, card.Shape == UIPreviewShape.None ? UIPreviewShape.Octagon : card.Shape, CodexSilhouette, 1.45f);
                    DrawText(spriteBatch, font, "?", new Vector2(iconCenter.X, iconCenter.Y - (font?.LineSpacing ?? 16) * .5f), new Color(120, 132, 156), 1f, TextAlignment.Center);
                    DrawText(spriteBatch, font, "???", new Vector2(rect.Center.X, rect.Y + 72), new Color(110, 118, 134), .74f, TextAlignment.Center);
                }
                if (!string.IsNullOrEmpty(card.Badge)) DrawBadge(spriteBatch, font, new Vector2(rect.Right - 6, rect.Y + 6), card.Badge, TextAlignment.Right);
            }

            DrawCodexDetail(spriteBatch, font, UICodexGeometry.Detail(b), view.Detail, view.AnimationTime, view.CalmMotion);
        }

        private void DrawCodexDetail(SpriteBatch spriteBatch, SpriteFont font, Rectangle d, UICodexDetail detail, float time, bool calm)
        {
            DrawPanel(spriteBatch, d, new Color(18, 22, 33, 245), new Color(85, 115, 150));
            if (detail == null || font == null) return;

            // Animated preview: the real glyph and colour, idling the way the unit moves in play (still with Reduced Flashing).
            var box = UICodexGeometry.DetailPreview(d);
            DrawPanel(spriteBatch, box, new Color(12, 15, 24, 250), new Color(70, 85, 105));
            var center = box.Center.ToVector2();
            Color ring = detail.Discovered ? detail.Color * .22f : CodexSilhouette * .6f;
            DrawCodexMask(spriteBatch, center, UIPreviewShape.ThinRing, ring, 4.4f, 0f, false);
            DrawCodexMask(spriteBatch, center, UIPreviewShape.ThinRing, ring * .6f, 3.25f, 0f, false);
            float rotation = calm || !detail.Discovered ? 0f : detail.Spin * time;
            float pulse = calm || !detail.Discovered ? 1f : 1f + detail.Pulse * MathF.Sin(time * MathHelper.TwoPi * Math.Max(.1f, detail.PulseFrequency));
            float bob = calm || !detail.Discovered || detail.Spin != 0f || detail.Pulse != 0f ? 0f : MathF.Sin(time * 1.7f) * 4f;
            var shape = detail.Shape == UIPreviewShape.None ? UIPreviewShape.Octagon : detail.Shape;
            if (detail.Discovered)
            {
                DrawCodexMask(spriteBatch, center + new Vector2(0f, bob), shape, new Color(4, 4, 8), 3.0f * pulse * 1.1f, rotation, true);
                DrawCodexMask(spriteBatch, center + new Vector2(0f, bob), shape, detail.Color, 3.0f * pulse, rotation, false);
            }
            else
            {
                DrawCodexMask(spriteBatch, center, shape, CodexSilhouette, 3.0f, 0f, false);
                DrawText(spriteBatch, font, "?", new Vector2(center.X, center.Y - font.LineSpacing * 1.6f / 2f), new Color(130, 142, 166), 1.6f, TextAlignment.Center);
            }

            int x = box.Right + 18, width = d.Right - 18 - x;
            if (!string.IsNullOrEmpty(detail.Kicker)) DrawFittedText(spriteBatch, font, detail.Kicker, new Vector2(x, d.Y + 20), width, SettingsMuted, .72f);
            DrawFittedText(spriteBatch, font, detail.Discovered ? detail.Name : "???", new Vector2(x, d.Y + 38), width, detail.Discovered ? Color.White : new Color(140, 148, 166), 1.5f);
            float badgeX = x;
            foreach (var badge in detail.Badges ?? Array.Empty<string>())
                badgeX += DrawBadge(spriteBatch, font, new Vector2(badgeX, d.Y + 74), badge) + 6f;
            int summaryTop = detail.Badges != null && detail.Badges.Length > 0 ? d.Y + 98 : d.Y + 80;
            DrawWrappedTextLeft(spriteBatch, font, detail.Summary, new Rectangle(x, summaryTop, width, box.Bottom - summaryTop + 4), detail.Discovered ? CodexBody : new Color(150, 160, 180), .8f);

            int y = box.Bottom + 14;
            int recordsTop = d.Bottom - 54;
            bool hasRecords = detail.Records != null && detail.Records.Length > 0;
            // The tip follows the content (never below this line); the records strip sits on the bottom edge.
            const int tipHeight = 58;
            int tipTop = (hasRecords ? recordsTop : d.Bottom - 10) - (string.IsNullOrEmpty(detail.Tip) ? 0 : tipHeight + 4);
            int contentEnd = y + 10;
            spriteBatch.Draw(_pixel, new Rectangle(d.X + 18, y, d.Width - 36, 1), CodexLine);
            y += 10;

            if (!string.IsNullOrEmpty(detail.Body))
            {
                DrawWrappedTextLeft(spriteBatch, font, detail.Body, new Rectangle(d.X + 18, y, d.Width - 36, tipTop - y - 6), CodexBody, .84f);
                contentEnd = tipTop;
            }
            else
            {
                var stats = detail.Stats ?? Array.Empty<UICodexStat>();
                int columnWidth = (d.Width - 36 - 24) / 2;
                int rows = (stats.Length + 1) / 2;
                for (int i = 0; i < stats.Length; i++)
                {
                    int cx = d.X + 18 + (i % 2) * (columnWidth + 24);
                    int cy = y + (i / 2) * 23;
                    DrawText(spriteBatch, font, stats[i].Label, new Vector2(cx, cy + 2), SettingsMuted, .7f);
                    float labelWidth = UIFonts.Measure(font, stats[i].Label, TextScale(.7f)).X + 10f;
                    DrawFittedText(spriteBatch, font, stats[i].Value, new Vector2(cx + columnWidth, cy), columnWidth - labelWidth, Color.White, .8f, TextAlignment.Right);
                    spriteBatch.Draw(_pixel, new Rectangle(cx, cy + 20, columnWidth, 1), new Color(30, 38, 54));
                }
                y += rows * 23 + (rows > 0 ? 8 : 0);

                var lines = detail.Lines ?? Array.Empty<UICodexStat>();
                if (lines.Length > 0 && y < tipTop - 20)
                {
                    if (!string.IsNullOrEmpty(detail.LinesTitle)) { DrawText(spriteBatch, font, detail.LinesTitle, new Vector2(d.X + 18, y), CodexAccent, .72f); y += 20; }
                    float scale = TextScale(.72f);
                    float lineHeight = font.LineSpacing * scale + 2f;
                    // One label column for every line, so the texts line up.
                    float column = 0f;
                    foreach (var line in lines) if (!string.IsNullOrEmpty(line.Label)) column = Math.Max(column, Math.Max(84f, UIFonts.Measure(font, line.Label, scale).X + 14f));
                    foreach (var line in lines)
                    {
                        float labelWidth = string.IsNullOrEmpty(line.Label) ? 0f : column;
                        var wrapped = WrapLines(font, line.Value, d.Width - 36 - labelWidth, scale, 3);
                        if (y + lineHeight * Math.Max(1, wrapped.Count) > tipTop - 4) break;
                        if (labelWidth > 0f) DrawText(spriteBatch, font, line.Label, new Vector2(d.X + 18, y), CodexGold, scale);
                        foreach (var text in wrapped) { DrawText(spriteBatch, font, text, new Vector2(d.X + 18 + labelWidth, y), CodexBody, scale); y += (int)lineHeight; }
                        y += 3;
                    }
                }
                contentEnd = Math.Max(contentEnd, y + 6);
            }
            if (!string.IsNullOrEmpty(detail.Tip)) tipTop = Math.Min(tipTop, contentEnd);

            if (!string.IsNullOrEmpty(detail.Tip))
            {
                spriteBatch.Draw(_pixel, new Rectangle(d.X + 18, tipTop, 3, tipHeight - 6), CodexGold);
                DrawText(spriteBatch, font, detail.TipLabel, new Vector2(d.X + 28, tipTop), CodexGold, .7f);
                DrawWrappedTextLeft(spriteBatch, font, detail.Tip, new Rectangle(d.X + 28, tipTop + 18, d.Width - 46, tipHeight - 18), CodexBody, .76f);
            }

            if (hasRecords)
            {
                var strip = new Rectangle(d.X + 12, recordsTop, d.Width - 24, 42);
                spriteBatch.Draw(_pixel, strip, new Color(12, 15, 24, 250));
                int cell = strip.Width / detail.Records.Length;
                for (int i = 0; i < detail.Records.Length; i++)
                {
                    int cx = strip.X + i * cell + 12;
                    DrawText(spriteBatch, font, detail.Records[i].Label, new Vector2(cx, strip.Y + 4), SettingsMuted, .68f);
                    DrawFittedText(spriteBatch, font, detail.Records[i].Value, new Vector2(cx, strip.Y + 18), cell - 18, CodexGold, .92f);
                }
            }
        }

        /// <summary>A preview mask centred, rotated and scaled (28 px x <paramref name="size"/>), with the usual ink shadow.</summary>
        private void DrawCodexMask(SpriteBatch spriteBatch, Vector2 center, UIPreviewShape shape, Color color, float size, float rotation, bool shadow)
        {
            Texture2D mask = MaskFor(shape);
            var origin = new Vector2(mask.Width / 2f, mask.Height / 2f);
            var scale = new Vector2(28f * size / mask.Width);
            if (shadow) spriteBatch.Draw(mask, center + new Vector2(3f, 4f), null, new Color(8, 7, 13, 170), rotation, origin, scale, SpriteEffects.None, 0f);
            spriteBatch.Draw(mask, center, null, color, rotation, origin, scale, SpriteEffects.None, 0f);
        }
    }
}
