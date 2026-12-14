using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;

namespace ECS_Base.Mechanics.UI.Systems
{
    public partial class UIOverlayPanelSystem
    {
        private readonly Texture2D _pixel;
        private readonly Texture2D _trianglePreviewMask;
        private readonly Texture2D _diamondPreviewMask;
        private readonly Texture2D _octagonPreviewMask;
        private readonly Texture2D _circlePreviewMask;
        private readonly Texture2D _pentagonPreviewMask;
        private readonly Texture2D _hexagonPreviewMask;
        private readonly Texture2D _plusPreviewMask;
        /// <summary>Masks for the later shapes (TripleDot and up), keyed by shape.</summary>
        private readonly System.Collections.Generic.Dictionary<UIPreviewShape, Texture2D> _extraPreviewMasks = new();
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
            foreach (var extra in new[] { UIPreviewShape.TripleDot, UIPreviewShape.Bullseye, UIPreviewShape.Ring, UIPreviewShape.Star, UIPreviewShape.Burst,
                UIPreviewShape.Capsule, UIPreviewShape.Chevron, UIPreviewShape.Slash, UIPreviewShape.Bar, UIPreviewShape.Arc, UIPreviewShape.Fork,
                UIPreviewShape.Hook, UIPreviewShape.ThinRing, UIPreviewShape.RoundedSquare })
                _extraPreviewMasks[extra] = CreatePreviewMask(graphicsDevice, extra);
        }

        public void Draw(World world, SpriteBatch spriteBatch, SpriteFont defaultFont)
        {
            DrawResourceDisplays(world, spriteBatch, defaultFont);
            DrawTitleCards(world, spriteBatch, defaultFont);
            DrawObjectivePanels(world, spriteBatch, defaultFont);
            DrawDialogueBoxes(world, spriteBatch, defaultFont);
            DrawLoadoutDisplays(world, spriteBatch, defaultFont);
            DrawAlertTags(world, spriteBatch, defaultFont);
            DrawStatusTagRows(world, spriteBatch, defaultFont);
            DrawToolPalettes(world, spriteBatch, defaultFont);
            DrawContextPrompts(world, spriteBatch, defaultFont);
            DrawTutorialPrompts(world, spriteBatch, defaultFont);
            DrawSelectionMenus(world, spriteBatch, defaultFont);
            DrawCodexViews(world, spriteBatch, defaultFont);
        }

        /// <summary>Coaching panel: title (with a tick when done), wrapped body, step pips, skip hint and a progress line.</summary>
        private void DrawTutorialPrompts(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UITutorialPromptComponent>())
            {
                var prompt = world.GetComponent<UITutorialPromptComponent>(entity);
                if (!prompt.Visible) continue;
                var b = prompt.Bounds;
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(b.Center.ToVector2())); scaled = true; }
                Color edge = prompt.Done ? prompt.DoneColor : prompt.Accent;
                DrawPanel(spriteBatch, b, new Color(14, 17, 26, 220), edge * .65f);
                spriteBatch.Draw(_pixel, new Rectangle(b.X, b.Y, 3, b.Height), edge);

                // Title, with a drawn tick in front of it once the step is complete.
                string title = prompt.Title ?? string.Empty;
                Vector2 titleSize = font != null ? UIFonts.Measure(font, title, 1f) : Vector2.Zero;
                DrawText(spriteBatch, font, title, new Vector2(b.Center.X, b.Y + 9), prompt.Done ? prompt.DoneColor : Color.White, 1f, TextAlignment.Center);
                if (prompt.Done)
                {
                    var tick = new Vector2(b.Center.X - titleSize.X / 2f - 24f, b.Y + 9 + titleSize.Y * .5f);
                    DrawLine(spriteBatch, tick + new Vector2(0f, 0f), tick + new Vector2(6f, 6f), prompt.DoneColor, 3f);
                    DrawLine(spriteBatch, tick + new Vector2(5f, 6f), tick + new Vector2(16f, -7f), prompt.DoneColor, 3f);
                }

                DrawWrappedText(spriteBatch, font, prompt.Body, new Rectangle(b.X + 20, b.Y + 40, b.Width - 40, b.Height - 62), new Color(205, 216, 232), .8f);

                // Step pips (bottom centre): done / current / to do.
                if (prompt.StepCount > 0)
                {
                    const int pipWidth = 16, pipGap = 6;
                    int total = prompt.StepCount * pipWidth + (prompt.StepCount - 1) * pipGap;
                    int x = b.Center.X - total / 2;
                    int y = b.Bottom - 15;
                    for (int i = 0; i < prompt.StepCount; i++, x += pipWidth + pipGap)
                    {
                        bool past = prompt.Step < 0 || i < prompt.Step || (i == prompt.Step && prompt.Done);
                        Color pip = past ? prompt.DoneColor : i == prompt.Step ? prompt.Accent : new Color(58, 68, 88);
                        spriteBatch.Draw(_pixel, new Rectangle(x, y, pipWidth, 4), pip);
                    }
                }
                if (!string.IsNullOrEmpty(prompt.Hint))
                    DrawHintRow(spriteBatch, font, new[] { UIKeyHints.Parse(prompt.Hint) }, new Vector2(b.Right - 12, b.Bottom - 26), TextAlignment.Right, new Color(140, 165, 195), 16);

                // Step progress along the bottom edge.
                float progress = MathHelper.Clamp(prompt.Progress, 0f, 1f);
                if (progress > 0f) spriteBatch.Draw(_pixel, new Rectangle(b.X, b.Bottom - 2, (int)(b.Width * progress), 2), edge);
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        private void DrawLine(SpriteBatch spriteBatch, Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            float length = delta.Length();
            if (length <= .01f) return;
            spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
        }

        private static readonly Color HudLabel = new Color(150, 166, 192);
        private static readonly Color HudPanelFill = new Color(14, 18, 28, 232);

        /// <summary>
        /// Loadout cards: icon well on the left (with the recharge veil and seconds left), keycap + slot label, item name,
        /// a charge bar along the bottom while recharging, and a READY pulse when the slot comes back.
        /// </summary>
        private void DrawLoadoutDisplays(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UILoadoutDisplayComponent>())
            {
                var display = world.GetComponent<UILoadoutDisplayComponent>(entity);
                if (!display.Visible) continue;
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(display.Bounds.Center.ToVector2())); scaled = true; }
                var b = display.Bounds;
                float remaining = display.CooldownTotal >= display.ShowFillAbove ? UICooldownReadout.Remaining01(display.CooldownRemaining, display.CooldownTotal) : 0f;
                bool charging = remaining > 0f;
                float pulse = MathHelper.Clamp(display.ReadyPulse, 0f, 1f);
                Color border = charging ? display.Accent * .45f : display.Accent;
                if (pulse > 0f && !display.CalmPulse) border = Color.Lerp(border, Color.White, pulse);

                // READY ring: a short outline that grows out of the card (no flash with Reduced Flashing).
                if (pulse > 0f && !display.CalmPulse)
                {
                    int grow = (int)((1f - pulse) * 9f) + 1;
                    DrawOutline(spriteBatch, new Rectangle(b.X - grow, b.Y - grow, b.Width + grow * 2, b.Height + grow * 2), display.Accent * (pulse * .8f), 2);
                }
                DrawPanel(spriteBatch, b, HudPanelFill, border);

                Rectangle well = UICooldownReadout.IconWell(b, display.Compact);
                spriteBatch.Draw(_pixel, well, new Color(8, 10, 17, 235));
                Vector2 iconCenter = well.Center.ToVector2();
                bool showSeconds = charging && display.CooldownTotal >= display.ShowSecondsAbove;
                // While recharging the icon is a dim silhouette under the veil; the number never sits on top of it
                // (full cards put it at the end of the name line; compact cards hide the icon while it shows).
                if (!(showSeconds && display.Compact))
                    DrawPreviewShape(spriteBatch, iconCenter, display.Shape, charging ? Color.Lerp(display.Accent, new Color(40, 44, 56), .7f) : display.Accent, display.Compact ? .78f : 1.12f);
                if (charging)
                {
                    // The veil drains from the top as the slot recharges.
                    int veil = (int)MathF.Round(well.Height * remaining);
                    spriteBatch.Draw(_pixel, new Rectangle(well.X, well.Y, well.Width, veil), new Color(5, 7, 12, 215));
                    spriteBatch.Draw(_pixel, new Rectangle(well.X, well.Y + veil, well.Width, 1), display.Accent * .9f);
                    float charged = 1f - remaining;
                    spriteBatch.Draw(_pixel, new Rectangle(b.X + 1, b.Bottom - 4, (int)((b.Width - 2) * charged), 3), display.Accent * .85f);
                }
                if (showSeconds)
                {
                    var box = UICooldownReadout.SecondsBox(b, display.Compact);
                    string seconds = UICooldownReadout.SecondsText(display.CooldownRemaining);
                    float scale = display.Compact ? .72f : .92f;
                    float lineHeight = UIFonts.Measure(font, "0", scale).Y;
                    DrawText(spriteBatch, font, seconds, new Vector2(display.Compact ? box.Center.X : box.Right, box.Center.Y - lineHeight / 2f),
                        Color.Lerp(display.Accent, Color.White, .65f), scale, display.Compact ? TextAlignment.Center : TextAlignment.Right);
                }

                if (display.Compact)
                {
                    if (!string.IsNullOrEmpty(display.KeyLabel))
                        DrawKeycapAt(spriteBatch, font, new Vector2(b.Center.X, b.Y + 4), display.KeyLabel, 15, TextAlignment.Center, b.Width - 6);
                }
                else
                {
                    int textX = well.Right + 9;
                    float x = textX;
                    if (!string.IsNullOrEmpty(display.KeyLabel)) x += DrawKeycapAt(spriteBatch, font, new Vector2(x, b.Y + 8), display.KeyLabel, 16, TextAlignment.Left) + 6;
                    // The READY tag shares this line (right-aligned): while it shows, the hint steps aside if they would touch.
                    bool readyCollides = font != null && pulse > 0f && !string.IsNullOrEmpty(display.Hint)
                        && x + UIFonts.Measure(font, display.Hint, .68f).X + 6f > b.Right - 8 - UIFonts.Measure(font, "READY", .68f).X;
                    if (!readyCollides) DrawText(spriteBatch, font, display.Hint, new Vector2(x, b.Y + 9), HudLabel, .68f);
                    float nameRight = showSeconds ? UICooldownReadout.SecondsBox(b, false).X - 6 : b.Right - 8;
                    DrawFittedText(spriteBatch, font, display.Label, new Vector2(textX, b.Y + 30), nameRight - textX, charging ? new Color(150, 158, 174) : Color.White, .86f);
                }

                if (pulse > 0f)
                {
                    var tag = display.Compact ? new Vector2(b.Center.X, b.Y - 16) : new Vector2(b.Right - 8, b.Y + 9);
                    DrawText(spriteBatch, font, "READY", tag, Color.Lerp(display.Accent, Color.White, .5f) * Math.Min(1f, pulse * 1.6f), .68f, display.Compact ? TextAlignment.Center : TextAlignment.Right);
                }
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        /// <summary>Title card: kicker, title, subtitle, divider and an icon row (kept clear of the text).</summary>
        private void DrawTitleCards(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UITitleCardComponent>())
            {
                var card = world.GetComponent<UITitleCardComponent>(entity);
                if (!card.Visible || card.Alpha <= 0f) continue;
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(card.Bounds.Center.ToVector2())); scaled = true; }
                float a = MathHelper.Clamp(card.Alpha, 0f, 1f);
                var b = card.Bounds;
                spriteBatch.Draw(_pixel, b, new Color(10, 16, 27) * (.88f * a));
                spriteBatch.Draw(_pixel, new Rectangle(b.X, b.Y, b.Width, 2), card.Accent * a);
                spriteBatch.Draw(_pixel, new Rectangle(b.X, b.Bottom - 1, b.Width, 1), card.Accent * (.35f * a));
                DrawText(spriteBatch, font, card.Kicker, new Vector2(b.Center.X, b.Y + 14), Color.Lerp(card.Accent, HudLabel, .55f) * a, .72f, TextAlignment.Center);
                DrawFittedText(spriteBatch, font, card.Title, new Vector2(b.Center.X, b.Y + 32), b.Width - 40, card.Accent * a, 1.6f, TextAlignment.Center);
                DrawFittedText(spriteBatch, font, card.Subtitle, new Vector2(b.Center.X, b.Y + 76), b.Width - 40, new Color(214, 226, 240) * a, .86f, TextAlignment.Center);
                int icons = card.Icons?.Length ?? 0;
                if (icons > 0)
                {
                    spriteBatch.Draw(_pixel, new Rectangle(b.Center.X - 110, b.Y + 104, 220, 1), card.Accent * (.4f * a));
                    const int step = 44;
                    float startX = b.Center.X - (icons - 1) * step / 2f;
                    for (int i = 0; i < icons; i++)
                    {
                        var center = new Vector2(startX + i * step, b.Y + 128);
                        spriteBatch.Draw(_pixel, new Rectangle((int)center.X - 16, (int)center.Y - 16, 32, 32), new Color(5, 9, 15) * (.9f * a));
                        Color tint = card.IconColors != null && i < card.IconColors.Length ? card.IconColors[i] : Color.White;
                        DrawPreviewShape(spriteBatch, center, card.Icons[i], tint * a, .82f);
                    }
                }
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        /// <summary>Objective panel: header + lives, the objective, then up to three progress lines (bars or counters).</summary>
        private void DrawObjectivePanels(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UIObjectivePanelComponent>())
            {
                var panel = world.GetComponent<UIObjectivePanelComponent>(entity);
                if (!panel.Visible || font == null) continue;
                int itemCount = Math.Min(UIObjectivePanelComponent.MaxItems, panel.Items?.Length ?? 0);
                const float titleScale = .86f;
                var titleLines = WrapLines(font, panel.Title, panel.Bounds.Width - 24, titleScale, 2);
                float titleLine = font.LineSpacing * titleScale + 2f;
                int height = UIMenuGeometry.ObjectivePanelHeight(titleLines.Count, itemCount, titleLine);
                var b = new Rectangle(panel.Bounds.X, panel.Bounds.Y, panel.Bounds.Width, height);
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(b.Center.ToVector2())); scaled = true; }
                spriteBatch.Draw(_pixel, b, new Color(10, 15, 24, 212));
                spriteBatch.Draw(_pixel, new Rectangle(b.X, b.Y, 3, b.Height), panel.Accent);
                DrawText(spriteBatch, font, panel.Header, new Vector2(b.X + 13, b.Y + 8), Color.Lerp(panel.Accent, HudLabel, .5f), .68f);
                if (panel.MaxLives > 0)
                {
                    // Lives as ship glyphs, right-aligned in the header row (lost ones hollow).
                    for (int i = 0; i < panel.MaxLives; i++)
                    {
                        var at = new Vector2(b.Right - 14 - (panel.MaxLives - 1 - i) * 17, b.Y + 15);
                        DrawShipGlyph(spriteBatch, at, i < panel.Lives ? panel.Accent : new Color(58, 68, 84), i < panel.Lives);
                    }
                }
                float y = b.Y + 26;
                foreach (var line in titleLines)
                {
                    DrawText(spriteBatch, font, line, new Vector2(b.X + 13, y), Color.White, titleScale);
                    y += titleLine;
                }
                y += 4;
                for (int i = 0; i < itemCount; i++)
                {
                    var item = panel.Items[i];
                    Color color = item.Done ? new Color(117, 240, 160) : item.Color;
                    float labelX = b.X + 13;
                    if (item.Done) { DrawTick(spriteBatch, new Rectangle((int)labelX, (int)y + 1, 12, 12), color); labelX += 17; }
                    DrawText(spriteBatch, font, item.Label, new Vector2(labelX, y), item.Done ? color : HudLabel, .68f);
                    DrawText(spriteBatch, font, item.Value, new Vector2(b.Right - 12, y - 1), item.Done ? color : Color.White, .76f, TextAlignment.Right);
                    if (item.Fraction >= 0f)
                    {
                        var track = new Rectangle(b.X + 13, (int)y + 16, b.Width - 25, 3);
                        spriteBatch.Draw(_pixel, track, new Color(32, 42, 56));
                        spriteBatch.Draw(_pixel, new Rectangle(track.X, track.Y, (int)(track.Width * MathHelper.Clamp(item.Fraction, 0f, 1f)), track.Height), color);
                    }
                    y += UIMenuGeometry.ObjectiveItemHeight;
                }
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        private void DrawShipGlyph(SpriteBatch spriteBatch, Vector2 center, Color color, bool filled)
        {
            // A small arrowhead ship pointing up.
            var nose = center + new Vector2(0f, -7f);
            var left = center + new Vector2(-6f, 6f);
            var right = center + new Vector2(6f, 6f);
            var tail = center + new Vector2(0f, 2f);
            float thickness = filled ? 3f : 1.6f;
            DrawLine(spriteBatch, nose, left, color, thickness);
            DrawLine(spriteBatch, nose, right, color, thickness);
            DrawLine(spriteBatch, left, tail, color, thickness);
            DrawLine(spriteBatch, right, tail, color, thickness);
            if (filled) DrawLine(spriteBatch, nose + new Vector2(0f, 2f), tail, color, 4f);
        }

        /// <summary>Radio box: portrait, speaker label above a wrapped, typewriter-revealed line.</summary>
        private void DrawDialogueBoxes(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UIDialogueBoxComponent>())
            {
                var box = world.GetComponent<UIDialogueBoxComponent>(entity);
                if (!box.Visible || font == null) continue;
                var b = box.Bounds;
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(b.Center.ToVector2())); scaled = true; }
                spriteBatch.Draw(_pixel, b, new Color(10, 18, 29, 230));
                spriteBatch.Draw(_pixel, new Rectangle(b.X, b.Y, 4, b.Height), box.Accent);
                spriteBatch.Draw(_pixel, new Rectangle(b.X + 12, b.Bottom - 2, b.Width - 24, 1), box.Accent * .55f);
                DrawPreviewShape(spriteBatch, new Vector2(b.X + 30, b.Y + 30), UIPreviewShape.Diamond, box.Accent, .85f);
                int right = b.Right - 18;
                if (box.ShowRightPortrait)
                {
                    DrawPreviewShape(spriteBatch, new Vector2(b.Right - 30, b.Y + 30), UIPreviewShape.Octagon, box.RightPortraitColor, .9f);
                    right -= 34;
                }
                int textX = b.X + 56;
                DrawText(spriteBatch, font, box.Speaker, new Vector2(textX, b.Y + 9), Color.Lerp(box.Accent, Color.White, .2f), .76f);
                if (!string.IsNullOrEmpty(box.SpeakerRole))
                    DrawText(spriteBatch, font, box.SpeakerRole, new Vector2(textX + UIFonts.Measure(font, box.Speaker ?? string.Empty, .76f).X + 12, b.Y + 10), Color.Lerp(box.Accent, HudLabel, .6f) * .85f, .68f);
                const float scale = .84f;
                float lineHeight = font.LineSpacing * scale + 2f;
                int maxLines = Math.Max(1, (int)((b.Bottom - 6 - (b.Y + 29)) / lineHeight));
                var lines = WrapLines(font, box.Text, right - textX, scale, maxLines);
                int budget = box.Revealed < 0 ? int.MaxValue : box.Revealed;
                float y = b.Y + 29;
                foreach (var line in lines)
                {
                    if (budget <= 0) break;
                    string shown = line.Length <= budget ? line : line.Substring(0, budget);
                    budget -= line.Length + 1; // the space the wrap removed
                    DrawText(spriteBatch, font, shown, new Vector2(textX, y), new Color(226, 236, 248), scale);
                    y += lineHeight;
                }
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        private void DrawAlertTags(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UIAlertTagComponent>())
            {
                var tag = world.GetComponent<UIAlertTagComponent>(entity);
                if (!tag.Visible || font == null || string.IsNullOrEmpty(tag.Text)) continue;
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(tag.Position)); scaled = true; }
                float a = tag.Calm ? 1f : MathHelper.Clamp(tag.Intensity, .25f, 1f);
                var size = UIFonts.Measure(font, tag.Text, .72f);
                var box = new Rectangle((int)tag.Position.X, (int)tag.Position.Y, (int)size.X + 16, 20);
                spriteBatch.Draw(_pixel, box, new Color(40, 8, 14) * (.85f * a));
                DrawOutline(spriteBatch, box, tag.Color * a, 1);
                DrawText(spriteBatch, font, tag.Text, new Vector2(box.X + 8, box.Y + 3), tag.Color * a, .72f);
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        /// <summary>Steady chips (no pulse): what is on right now. Layout from <see cref="UIMenuGeometry.StatusTag"/>.</summary>
        private void DrawStatusTagRows(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            bool scaled = false;
            foreach (var entity in world.Query<UIStatusTagRowComponent>())
            {
                var row = world.GetComponent<UIStatusTagRowComponent>(entity);
                if (!row.Visible || font == null) continue;
                if (UIScaling.IsActive) { UIScaling.Restart(spriteBatch, UIScaling.HudMatrix(row.Position)); scaled = true; }
                int count = row.Tags?.Length ?? 0;
                string[] labels = string.IsNullOrEmpty(row.Note) ? row.Tags ?? System.Array.Empty<string>() : (row.Tags ?? System.Array.Empty<string>()).Append(row.Note).ToArray();
                var boxes = UIMenuGeometry.StatusTags(row.Position, labels, w => UIFonts.Measure(font, w, TextScale(.72f)).X, row.MaxWidth > 0f ? row.MaxWidth : float.MaxValue);
                for (int i = 0; i < labels.Length; i++)
                {
                    var box = boxes[i];
                    bool note = i >= count;
                    Color color = note ? new Color(170, 182, 200) : row.Colors != null && i < row.Colors.Length ? row.Colors[i] : new Color(220, 228, 240);
                    spriteBatch.Draw(_pixel, box, new Color(12, 16, 24) * .86f);
                    DrawOutline(spriteBatch, box, note ? color * .5f : color, 1);
                    DrawText(spriteBatch, font, labels[i], new Vector2(box.X + 8, box.Y + 3), color, .72f);
                }
                if (row.Hints != null && row.Hints.Length > 0)
                {
                    float hintY = boxes.Length > 0 ? boxes[boxes.Length - 1].Bottom + 6 : row.Position.Y;
                    DrawHintRow(spriteBatch, font, row.Hints, new Vector2(row.Position.X, hintY), TextAlignment.Left, new Color(170, 182, 200), 16);
                }
            }
            if (scaled) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        private void DrawOutline(SpriteBatch spriteBatch, Rectangle bounds, Color color, int thickness)
        {
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, thickness), color);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Bottom - thickness, bounds.Width, thickness), color);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y + thickness, thickness, bounds.Height - thickness * 2), color);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.Right - thickness, bounds.Y + thickness, thickness, bounds.Height - thickness * 2), color);
        }

        /// <summary>
        /// A key drawn as a small keycap: dark face, light rim, a darker bottom edge. Arrow tokens (UIKeyHints.UpDown etc.)
        /// are drawn as glyphs. <paramref name="position"/> is the top-left (Left), top-centre (Center) or top-right (Right).
        /// Returns the cap width.
        /// </summary>
        private float DrawKeycapAt(SpriteBatch spriteBatch, SpriteFont font, Vector2 position, string key, int height, TextAlignment alignment, float maxWidth = float.MaxValue)
        {
            if (string.IsNullOrEmpty(key)) return 0f;
            float textScale = height >= 20 ? .76f : .68f;
            bool glyph = UIKeyHints.IsGlyph(key);
            float textWidth = glyph ? (key == UIKeyHints.Arrows ? height * 1.9f : height * 1.25f) : (font != null ? UIFonts.Measure(font, key, textScale).X : 0f);
            float width = Math.Min(maxWidth, Math.Max(height, textWidth + 10f));
            float x = alignment == TextAlignment.Center ? position.X - width / 2f : alignment == TextAlignment.Right ? position.X - width : position.X;
            var cap = new Rectangle((int)MathF.Round(x), (int)MathF.Round(position.Y), (int)MathF.Round(width), height);
            spriteBatch.Draw(_pixel, cap, new Color(32, 38, 52, 250));
            DrawOutline(spriteBatch, cap, new Color(150, 166, 192), 1);
            spriteBatch.Draw(_pixel, new Rectangle(cap.X + 1, cap.Bottom - 3, cap.Width - 2, 2), new Color(18, 22, 32));
            Vector2 c = new Vector2(cap.Center.X, cap.Y + (height - 2) / 2f);
            Color ink = new Color(236, 242, 250);
            if (glyph)
            {
                float s = height * .2f;
                if (key == UIKeyHints.UpDown) { DrawArrowGlyph(spriteBatch, c + new Vector2(-s * 1.3f, 0f), -Vector2.UnitY, s, ink); DrawArrowGlyph(spriteBatch, c + new Vector2(s * 1.3f, 0f), Vector2.UnitY, s, ink); }
                else if (key == UIKeyHints.LeftRight) { DrawArrowGlyph(spriteBatch, c + new Vector2(-s * 1.3f, 0f), -Vector2.UnitX, s, ink); DrawArrowGlyph(spriteBatch, c + new Vector2(s * 1.3f, 0f), Vector2.UnitX, s, ink); }
                else
                {
                    DrawArrowGlyph(spriteBatch, c + new Vector2(-s * 3.4f, 0f), -Vector2.UnitX, s, ink); DrawArrowGlyph(spriteBatch, c + new Vector2(-s * 1.1f, 0f), -Vector2.UnitY, s, ink);
                    DrawArrowGlyph(spriteBatch, c + new Vector2(s * 1.1f, 0f), Vector2.UnitY, s, ink); DrawArrowGlyph(spriteBatch, c + new Vector2(s * 3.4f, 0f), Vector2.UnitX, s, ink);
                }
            }
            else if (font != null)
            {
                DrawText(spriteBatch, font, key, new Vector2(c.X, c.Y - font.LineSpacing * textScale / 2f), ink, textScale, TextAlignment.Center);
            }
            return width;
        }

        /// <summary>A small filled chevron pointing along <paramref name="direction"/>.</summary>
        private void DrawArrowGlyph(SpriteBatch spriteBatch, Vector2 center, Vector2 direction, float size, Color color)
        {
            Vector2 side = new Vector2(-direction.Y, direction.X);
            Vector2 tip = center + direction * size;
            Vector2 a = center - direction * size * .7f + side * size;
            Vector2 b = center - direction * size * .7f - side * size;
            DrawLine(spriteBatch, a, tip, color, 2f);
            DrawLine(spriteBatch, b, tip, color, 2f);
        }

        /// <summary>
        /// The shared prompt row: [key] ACTION   [key] ACTION. <paramref name="anchor"/> is the row's left, centre or right
        /// edge at the keycaps' top. Returns the row width.
        /// </summary>
        private float DrawHintRow(SpriteBatch spriteBatch, SpriteFont font, UIKeyHint[] hints, Vector2 anchor, TextAlignment alignment, Color? textColor = null, int keyHeight = 18)
        {
            if (hints == null || hints.Length == 0 || font == null) return 0f;
            const float actionScale = .72f, gap = 26f, keyGap = 7f;
            float total = 0f;
            for (int i = 0; i < hints.Length; i++)
            {
                total += KeycapWidth(font, hints[i].Key, keyHeight) + (string.IsNullOrEmpty(hints[i].Key) ? 0f : keyGap) + UIFonts.Measure(font, hints[i].Action, actionScale).X;
                if (i < hints.Length - 1) total += gap;
            }
            float x = alignment == TextAlignment.Center ? anchor.X - total / 2f : alignment == TextAlignment.Right ? anchor.X - total : anchor.X;
            Color color = textColor ?? new Color(160, 178, 202);
            foreach (var hint in hints)
            {
                if (!string.IsNullOrEmpty(hint.Key)) x += DrawKeycapAt(spriteBatch, font, new Vector2(x, anchor.Y), hint.Key, keyHeight, TextAlignment.Left) + keyGap;
                DrawText(spriteBatch, font, hint.Action, new Vector2(x, anchor.Y + (keyHeight - font.LineSpacing * actionScale) / 2f - 1f), color, actionScale);
                x += UIFonts.Measure(font, hint.Action, actionScale).X + gap;
            }
            return total;
        }

        private static float KeycapWidth(SpriteFont font, string key, int height)
        {
            if (string.IsNullOrEmpty(key)) return 0f;
            float textScale = height >= 20 ? .76f : .68f;
            float textWidth = UIKeyHints.IsGlyph(key) ? (key == UIKeyHints.Arrows ? height * 1.9f : height * 1.25f) : UIFonts.Measure(font, key, textScale).X;
            return Math.Max(height, textWidth + 10f);
        }

        /// <summary>The standard bottom hint row of a full-screen menu: the menu's own Hints, or <paramref name="fallback"/>.</summary>
        private void DrawMenuHints(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, params UIKeyHint[] fallback)
        {
            var hints = menu.Hints != null && menu.Hints.Length > 0 ? menu.Hints : fallback;
            DrawHintRow(spriteBatch, font, hints, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 44), TextAlignment.Center);
        }

        /// <summary>
        /// The scale text is really drawn at (eighth steps, never below .68). Everything that measures text for layout
        /// (wrapping, fitting) must use it too: measuring at .82 and drawing at .875 made copy overflow its box.
        /// </summary>
        internal static float TextScale(float scale) => Math.Max(.68f, (float)Math.Round(scale * 8f) / 8f);

        /// <summary>One line that shrinks (down to the smallest readable size) to fit <paramref name="maxWidth"/>, then ellipsizes.</summary>
        private static void DrawFittedText(SpriteBatch spriteBatch, SpriteFont font, string text, Vector2 position, float maxWidth, Color color, float scale, TextAlignment alignment = TextAlignment.Left)
        {
            if (font == null || string.IsNullOrEmpty(text)) return;
            scale = TextScale(scale);
            float width = UIFonts.Measure(font, text, scale).X;
            if (width > maxWidth) scale = Math.Max(.68f, MathF.Floor(scale * maxWidth / width * 8f) / 8f);
            while (text.Length > 3 && UIFonts.Measure(font, text, scale).X > maxWidth) text = text.Substring(0, text.Length - 4).TrimEnd() + "...";
            DrawText(spriteBatch, font, text, position, color, scale, alignment);
        }

        /// <summary>Greedy word wrap (honours \n); the last allowed line is ellipsized if text remains.</summary>
        internal static System.Collections.Generic.List<string> WrapLines(SpriteFont font, string text, float width, float scale, int maxLines = int.MaxValue)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (font == null || string.IsNullOrWhiteSpace(text)) return lines;
            scale = TextScale(scale);
            foreach (var paragraph in text.Split('\n'))
            {
                string line = string.Empty;
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && UIFonts.Measure(font, candidate, scale).X > width) { lines.Add(line); line = word; }
                    else line = candidate;
                }
                lines.Add(line);
            }
            if (lines.Count > maxLines)
            {
                lines.RemoveRange(maxLines, lines.Count - maxLines);
                string last = lines[maxLines - 1];
                while (last.Length > 3 && UIFonts.Measure(font, last + "...", scale).X > width) last = last.Substring(0, last.Length - 1);
                lines[maxLines - 1] = last.TrimEnd() + "...";
            }
            return lines;
        }

        private void DrawResourceDisplays(World world, SpriteBatch spriteBatch, SpriteFont font)
        {
            foreach (var entity in world.Query<UIResourceDisplayComponent>())
            {
                var display = world.GetComponent<UIResourceDisplayComponent>(entity);
                if (!display.Visible || world.HasComponent<UICustomDrawnComponent>(entity))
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
                if (!palette.Visible || world.HasComponent<UICustomDrawnComponent>(entity) || palette.Icons == null || palette.Icons.Length == 0)
                    continue;

                DrawPanel(spriteBatch, palette.Bounds, new Color(16, 18, 24, 220), new Color(82, 92, 110));
                DrawKeycapAt(spriteBatch, font, new Vector2(palette.Bounds.X + 8, palette.Bounds.Y + 16), palette.LeftHint, 18, TextAlignment.Left, 18);
                DrawKeycapAt(spriteBatch, font, new Vector2(palette.Bounds.Right - 26, palette.Bounds.Y + 16), palette.RightHint, 18, TextAlignment.Left, 18);

                int slotX = palette.Bounds.X + 34;
                int slotY = palette.Bounds.Y + 8;
                for (int i = 0; i < palette.Icons.Length; i++)
                {
                    var slot = new Rectangle(slotX + (i * 28), slotY, 24, 24);
                    bool selected = i == palette.SelectedIndex;
                    DrawPanel(spriteBatch, slot, selected ? new Color(44, 60, 86, 255) : new Color(24, 28, 36, 210), selected ? new Color(178, 205, 255) : new Color(68, 74, 84));
                    _iconSystem.DrawSingle(spriteBatch, palette.Icons[i], new Vector2(slot.X + 4, slot.Y + 4), selected ? Color.White : new Color(165, 170, 184, 150), 2);
                    if (palette.Badges != null && i < palette.Badges.Length && !string.IsNullOrEmpty(palette.Badges[i]))
                        DrawText(spriteBatch, font, palette.Badges[i], new Vector2(slot.Right + 1, slot.Bottom - 11), new Color(255, 214, 120), 0.6f, TextAlignment.Right);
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
                if (!prompt.Visible || world.HasComponent<UICustomDrawnComponent>(entity))
                    continue;

                DrawPanel(spriteBatch, prompt.Bounds, new Color(18, 18, 24, 232), new Color(124, 138, 160));
                DrawKeycapAt(spriteBatch, font, new Vector2(prompt.Bounds.X + 10, prompt.Bounds.Y + 10), prompt.KeyText, 20, TextAlignment.Left);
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
                if (!menu.Visible || world.HasComponent<UICustomDrawnComponent>(entity))
                    continue;

                // Menus are laid out edge to edge, so the UI scale can only shrink them (about the centre).
                if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, UIScaling.MenuMatrix());

                if (menu.UseBindingsLayout)
                {
                    DrawBindingsLayout(spriteBatch, font, menu);
                    continue;
                }
                if (menu.UseSettingsLayout)
                {
                    DrawSettingsLayout(spriteBatch, font, menu);
                    continue;
                }
                if (menu.UseMissionSelectLayout)
                {
                    DrawMissionSelectLayout(spriteBatch, font, menu);
                    continue;
                }
                if (menu.UseLadderLayout)
                {
                    DrawLadderLayout(spriteBatch, font, menu);
                    continue;
                }

                // (Full-screen layouts draw their own frame; the level-up cards used to show this title faintly behind theirs.)
                if (!menu.UseHomeLayout && !menu.UseLoadoutLayout && !menu.UseShopLayout && !menu.UseRunCompleteLayout && !menu.UseStoryLayout && !menu.UseFirmwareLayout && !menu.UsePrinterLayout && !menu.UsePauseLayout && !menu.UseResultsLayout && !menu.UseLargeCardLayout)
                {
                    DrawPanel(spriteBatch, menu.Bounds, new Color(14, 16, 22, 238), new Color(118, 126, 142));
                    float titleX = menu.Bounds.X + 14;
                    if (!string.IsNullOrEmpty(menu.Kicker))
                    {
                        DrawText(spriteBatch, font, menu.Kicker, new Vector2(titleX, menu.Bounds.Y + 13), SettingsMuted, .72f);
                        titleX += UIFonts.Measure(font, menu.Kicker, .72f).X + 12;
                        spriteBatch.Draw(_pixel, new Rectangle((int)titleX, menu.Bounds.Y + 12, 1, 16), new Color(70, 82, 104));
                        titleX += 12;
                    }
                    DrawText(spriteBatch, font, menu.Title, new Vector2(titleX, menu.Bounds.Y + 10), Color.White, 1.0f);
                    if (menu.Hints != null && menu.Hints.Length > 0)
                        DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.Right - 16, menu.Bounds.Y + 10), TextAlignment.Right);
                }

                if (menu.UseHomeLayout)
                {
                    DrawHomeLayout(spriteBatch, font, menu);
                }
                else if (menu.UsePauseLayout)
                {
                    DrawPauseLayout(spriteBatch, font, menu);
                }
                else if (menu.UseResultsLayout)
                {
                    DrawResultsLayout(spriteBatch, font, menu);
                }
                else if (menu.UseFirmwareLayout)
                {
                    DrawFirmwareLayout(spriteBatch, font, menu);
                }
                else if (menu.UsePrinterLayout)
                {
                    DrawPrinterLayout(spriteBatch, font, menu);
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
                    for (int i = 0; i < menu.Entries.Length; i++)
                    {
                        var row = UIMenuGeometry.ListRow(menu.Bounds, i);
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

                if (!string.IsNullOrEmpty(menu.StatusText))
                    DrawText(spriteBatch, font, menu.StatusText, new Vector2(menu.Bounds.X + 22, menu.Bounds.Bottom - 104), new Color(255, 214, 120), 0.85f);

                // The generic hint row belongs to the plain framed layouts only; full-screen layouts draw their own hints.
                if (menu.ShowControls && !menu.UsePauseLayout && !menu.UseResultsLayout && !menu.UseFirmwareLayout && !menu.UsePrinterLayout &&
                    !menu.UseRunCompleteLayout && !menu.UseStoryLayout && !menu.UseLargeCardLayout && !menu.UseHomeLayout && !menu.UseLoadoutLayout && !menu.UseShopLayout)
                    DrawHintRow(spriteBatch, font, new[] { new UIKeyHint(UIKeyHints.Gamepad ? "X" : "F", "SELECT"), UIKeyHints.Back("CLOSE") }, new Vector2(menu.Bounds.X + 14, menu.Bounds.Bottom - 24), TextAlignment.Left);
            }
            if (UIScaling.IsActive) UIScaling.Restart(spriteBatch, Matrix.Identity);
        }

        private void DrawBindingsLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 34), new Color(225, 238, 255), 1.5f, TextAlignment.Center);
            int rows = menu.Entries?.Length ?? 0;
            const int slotsPerRow = 2;
            if (rows > 0)
            {
                var header = UIMenuGeometry.BindingRow(menu.Bounds, 0);
                DrawText(spriteBatch, font, "ACTION", new Vector2(header.X + 18, header.Y - 26), new Color(140, 165, 195), .72f);
                DrawText(spriteBatch, font, "PRIMARY", new Vector2(UIMenuGeometry.BindingSlot(menu.Bounds, 0, 0).Center.X, header.Y - 26), new Color(140, 165, 195), .72f, TextAlignment.Center);
                DrawText(spriteBatch, font, "ALTERNATE", new Vector2(UIMenuGeometry.BindingSlot(menu.Bounds, 0, 1).Center.X, header.Y - 26), new Color(140, 165, 195), .72f, TextAlignment.Center);
            }
            for (int row = 0; row < rows; row++)
            {
                var line = UIMenuGeometry.BindingRow(menu.Bounds, row);
                bool rowSelected = menu.SelectedIndex / slotsPerRow == row && menu.SelectedIndex < rows * slotsPerRow;
                DrawPanel(spriteBatch, line, rowSelected ? new Color(30, 38, 56, 240) : new Color(20, 24, 34, 220), rowSelected ? new Color(110, 140, 180) : new Color(48, 56, 72));
                DrawText(spriteBatch, font, menu.Entries[row], new Vector2(line.X + 18, line.Y + 10), rowSelected ? Color.White : new Color(205, 216, 232), .85f);
                for (int slot = 0; slot < slotsPerRow; slot++)
                {
                    int index = row * slotsPerRow + slot;
                    var cell = UIMenuGeometry.BindingSlot(menu.Bounds, row, slot);
                    bool selected = index == menu.SelectedIndex;
                    bool capturing = index == menu.BindingCaptureIndex;
                    bool warning = menu.BindingSlotWarnings != null && index < menu.BindingSlotWarnings.Length && menu.BindingSlotWarnings[index];
                    Color border = capturing ? new Color(255, 214, 120) : warning ? new Color(240, 96, 110) : selected ? new Color(137, 218, 255) : new Color(75, 88, 108);
                    DrawPanel(spriteBatch, cell, capturing ? new Color(70, 56, 24, 250) : selected ? new Color(42, 65, 96, 250) : new Color(26, 31, 44, 240), border);
                    string label = capturing ? "PRESS A KEY..." : menu.BindingSlots != null && index < menu.BindingSlots.Length ? menu.BindingSlots[index] : "-";
                    Color textColor = capturing ? new Color(255, 232, 170) : warning ? new Color(255, 150, 158) : selected ? Color.White : new Color(205, 216, 232);
                    DrawText(spriteBatch, font, label, new Vector2(cell.Center.X, cell.Y + 8), textColor, .85f, TextAlignment.Center);
                }
            }
            var reset = UIMenuGeometry.BindingReset(menu.Bounds, rows);
            bool resetSelected = menu.SelectedIndex == rows * slotsPerRow;
            DrawPanel(spriteBatch, reset, resetSelected ? new Color(42, 65, 96, 250) : new Color(26, 31, 44, 240), resetSelected ? new Color(137, 218, 255) : new Color(75, 88, 108));
            DrawText(spriteBatch, font, "RESET TO DEFAULTS", new Vector2(reset.Center.X, reset.Y + 11), resetSelected ? Color.White : new Color(205, 216, 232), .85f, TextAlignment.Center);
            if (!string.IsNullOrEmpty(menu.StatusText))
                DrawText(spriteBatch, font, menu.StatusText, new Vector2(menu.Bounds.Center.X, reset.Bottom + 20), new Color(255, 214, 120), .8f, TextAlignment.Center);
            // The gamepad layout is fixed, so this screen always shows keyboard keys.
            var help = menu.BindingCaptureIndex >= 0
                ? new[] { new UIKeyHint(string.Empty, "PRESS A KEY OR MOUSE BUTTON"), new UIKeyHint("ESC", "CANCEL") }
                : new[] { new UIKeyHint(UIKeyHints.UpDown, "SELECT"), new UIKeyHint("ENTER", "REBIND"), new UIKeyHint("DEL", "CLEAR"), new UIKeyHint("ESC", "BACK") };
            DrawHintRow(spriteBatch, font, help, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 50), TextAlignment.Center);
        }

        private static readonly Color SettingsAccent = new Color(137, 218, 255);
        private static readonly Color SettingsMuted = new Color(140, 165, 195);

        /// <summary>Settings panel: section headings, rows with sliders / toggles / choices, a description box and key hints.</summary>
        private void DrawSettingsLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 30), new Color(225, 238, 255), 1.5f, TextAlignment.Center);
            int count = menu.Entries?.Length ?? 0;
            var sections = menu.SettingSections;
            for (int i = 0; i < count; i++)
            {
                if (sections != null && i < sections.Length && !string.IsNullOrEmpty(sections[i]))
                {
                    var strip = UIMenuGeometry.SettingsSection(menu.Bounds, sections, i);
                    DrawText(spriteBatch, font, sections[i], new Vector2(strip.X + 2, strip.Y + 5), SettingsMuted, .72f);
                    float textWidth = UIFonts.Measure(font, sections[i], .75f).X;
                    int lineX = strip.X + (int)textWidth + 14;
                    spriteBatch.Draw(_pixel, new Rectangle(lineX, strip.Y + 12, strip.Right - lineX, 1), new Color(58, 68, 88));
                }

                var row = UIMenuGeometry.SettingsRow(menu.Bounds, sections, i);
                bool selected = i == menu.SelectedIndex;
                bool disabled = menu.SettingDisabled != null && i < menu.SettingDisabled.Length && menu.SettingDisabled[i];
                DrawPanel(spriteBatch, row, selected ? new Color(30, 38, 56, 240) : new Color(20, 24, 34, 220), selected ? new Color(110, 140, 180) : new Color(44, 52, 68));
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 3, row.Height), SettingsAccent);
                Color label = disabled ? new Color(105, 114, 132) : selected ? Color.White : new Color(205, 216, 232);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 18, row.Y + 5), label, .85f);

                var kind = menu.SettingKinds != null && i < menu.SettingKinds.Length ? menu.SettingKinds[i] : UISettingKind.Link;
                float value = menu.SettingValues != null && i < menu.SettingValues.Length ? menu.SettingValues[i] : 0f;
                string valueText = menu.SettingValueLabels != null && i < menu.SettingValueLabels.Length ? menu.SettingValueLabels[i] : string.Empty;
                DrawSettingControl(spriteBatch, font, row, kind, value, valueText, selected, disabled);
            }

            if (menu.SelectedIndex >= 0 && menu.Details != null && menu.SelectedIndex < menu.Details.Length && count > 0)
            {
                var box = UIMenuGeometry.SettingsDescription(menu.Bounds, sections, count);
                DrawPanel(spriteBatch, box, new Color(18, 20, 30, 230), new Color(44, 52, 68));
                DrawWrappedText(spriteBatch, font, menu.Details[menu.SelectedIndex], new Rectangle(box.X + 16, box.Y + 6, box.Width - 32, box.Height - 8), new Color(190, 202, 220), .72f);
            }
            if (!string.IsNullOrEmpty(menu.StatusText))
                DrawText(spriteBatch, font, menu.StatusText, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 70), new Color(255, 214, 120), .75f, TextAlignment.Center);
            DrawHintRow(spriteBatch, font, menu.Hints != null && menu.Hints.Length > 0 ? menu.Hints
                : new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Horizontal("ADJUST"), UIKeyHints.Confirm("CHANGE"), UIKeyHints.Back() },
                new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 44), TextAlignment.Center);
        }

        private void DrawSettingControl(SpriteBatch spriteBatch, SpriteFont font, Rectangle row, UISettingKind kind, float value, string valueText, bool selected, bool disabled)
        {
            var control = UIMenuGeometry.SettingsControl(row);
            Color accent = disabled ? new Color(80, 92, 112) : SettingsAccent;
            Color text = disabled ? new Color(105, 114, 132) : selected ? Color.White : new Color(205, 216, 232);
            switch (kind)
            {
                case UISettingKind.Slider:
                {
                    var track = UIMenuGeometry.SettingsSliderTrack(row);
                    int filled = (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 10f);
                    const int gap = 3;
                    float segment = (track.Width - gap * 9) / 10f;
                    for (int s = 0; s < 10; s++)
                    {
                        var cell = new Rectangle(track.X + (int)MathF.Round(s * (segment + gap)), track.Y, (int)MathF.Round(segment), track.Height);
                        spriteBatch.Draw(_pixel, cell, s < filled ? accent * (selected ? 1f : .8f) : new Color(38, 46, 62));
                    }
                    DrawText(spriteBatch, font, valueText, new Vector2(control.Right, row.Y + 5), text, .85f, TextAlignment.Right);
                    break;
                }
                case UISettingKind.Toggle:
                {
                    bool on = value >= .5f;
                    var pill = new Rectangle(control.Right - 44, control.Center.Y - 8, 44, 16);
                    DrawPanel(spriteBatch, pill, on ? accent * .55f : new Color(32, 38, 52), on ? accent : new Color(84, 96, 118));
                    var knob = on ? new Rectangle(pill.Right - 15, pill.Y + 3, 12, 10) : new Rectangle(pill.X + 3, pill.Y + 3, 12, 10);
                    spriteBatch.Draw(_pixel, knob, on ? Color.White : new Color(130, 142, 162));
                    DrawText(spriteBatch, font, valueText, new Vector2(pill.X - 12, row.Y + 5), on ? text : new Color(150, 160, 178), .85f, TextAlignment.Right);
                    break;
                }
                case UISettingKind.Choice:
                {
                    var left = UIMenuGeometry.SettingsArrow(row, -1);
                    var right = UIMenuGeometry.SettingsArrow(row, 1);
                    Color arrow = selected ? accent : new Color(84, 96, 118);
                    DrawText(spriteBatch, font, "<", new Vector2(left.Center.X, row.Y + 5), arrow, .85f, TextAlignment.Center);
                    DrawText(spriteBatch, font, ">", new Vector2(right.Center.X, row.Y + 5), arrow, .85f, TextAlignment.Center);
                    DrawText(spriteBatch, font, valueText, new Vector2((left.Right + right.X) / 2f, row.Y + 5), text, .85f, TextAlignment.Center);
                    break;
                }
                default:
                    DrawText(spriteBatch, font, string.IsNullOrEmpty(valueText) ? "OPEN  >" : valueText, new Vector2(control.Right, row.Y + 5), selected ? accent : text, .85f, TextAlignment.Right);
                    break;
            }
        }

        private void DrawUpgradeTable(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            const int rowHeight = UIMenuGeometry.UpgradeTableRowHeight;
            const int headerHeight = UIMenuGeometry.UpgradeTableHeader;
            int visibleRows = UIMenuGeometry.UpgradeTableVisibleRows(menu.Bounds);
            int maxStart = Math.Max(0, menu.Entries.Length - visibleRows);
            int first = UIMenuGeometry.UpgradeTableFirst(menu.Bounds, menu.SelectedIndex, menu.Entries.Length);
            int nameX = menu.Bounds.X + 62;
            // Kickers ("FIRST RUNS · WEAPON") need a wider name column.
            int descriptionX = menu.Bounds.X + (menu.EntryKickers != null && menu.EntryKickers.Length > 0 ? 330 : 220);
            int barX = menu.Bounds.Right - 155;

            for (int local = 0; local < visibleRows; local++)
            {
                int i = first + local;
                if (i >= menu.Entries.Length) break;
                var row = UIMenuGeometry.UpgradeTableRow(menu.Bounds, local);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, row, selected ? new Color(39, 58, 86, 245) : new Color(21, 25, 34, 230), selected ? new Color(206, 232, 255) : new Color(76, 84, 98));
                DrawEntryPreview(spriteBatch, menu, i, new Vector2(row.X + 27, row.Center.Y), menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White, 1.25f);

                // Name and description are centred vertically in the row (they used to hug its top edge).
                int VerticalOffset(string text, int width, float scale)
                {
                    int lines = Math.Max(1, Math.Min(2, WrapLines(font, text, width, scale).Count));
                    float height = lines * (font.LineSpacing * TextScale(scale) + 3f) - 3f;
                    return Math.Max(4, (int)((row.Height - height) / 2f));
                }
                string tableKicker = menu.EntryKickers != null && i < menu.EntryKickers.Length ? menu.EntryKickers[i] : null;
                if (!string.IsNullOrEmpty(tableKicker))
                {
                    // Kicker over a one-line name (e.g. "FIRST RUNS · WEAPON" over "SPREAD SHOT").
                    DrawFittedText(spriteBatch, font, tableKicker, new Vector2(nameX, row.Y + 9), descriptionX - nameX - 10, SettingsMuted, .6f);
                    DrawFittedText(spriteBatch, font, menu.Entries[i], new Vector2(nameX, row.Y + 28), descriptionX - nameX - 10, selected ? Color.White : new Color(220, 225, 233), .78f);
                }
                else
                    DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(nameX, row.Y + VerticalOffset(menu.Entries[i], 145, .70f), 145, row.Height - 8), selected ? Color.White : new Color(220, 225, 233), .70f);
                if (menu.Details != null && i < menu.Details.Length)
                {
                    int descriptionWidth = barX - descriptionX - 12;
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(descriptionX, row.Y + VerticalOffset(menu.Details[i], descriptionWidth, .58f), descriptionWidth, row.Height - 8), selected ? new Color(222, 228, 239) : new Color(170, 178, 192), .58f);
                }

                Color pipColor = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : new Color(164, 211, 246);
                string tableBadge = menu.EntryBadges != null && i < menu.EntryBadges.Length ? menu.EntryBadges[i] : null;
                bool evolvedRow = menu.EntryEvolved != null && i < menu.EntryEvolved.Length && menu.EntryEvolved[i];
                if (evolvedRow)
                {
                    // Evolution rows: an accent edge; the tag is solid when owned, outlined when not.
                    spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 4, row.Height), menu.EvolvedAccent);
                    bool owned = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length && menu.EntryCurrentRanks[i] > 0;
                    if (owned) DrawEvolvedTag(spriteBatch, font, new Point(barX + 66, row.Center.Y), menu.EvolvedAccent, 16);
                    else DrawEvolvedTag(spriteBatch, font, new Point(barX + 66, row.Center.Y), menu.EvolvedAccent * .35f, 16);
                }
                else if (!string.IsNullOrEmpty(tableBadge))
                {
                    // Status pill on top, the pips under it (a lock beside a LOCKED pill).
                    float pill = DrawBadge(spriteBatch, font, new Vector2(barX + 66, row.Y + 7), tableBadge, TextAlignment.Center);
                    if (tableBadge == "LOCKED") DrawLock(spriteBatch, new Vector2(barX + 66 - pill / 2f - 14, row.Y + 16), new Color(150, 158, 176));
                    DrawRankPips(spriteBatch, font, menu, i, new Point(barX + 66, row.Y + 38), 18, 12, 4, pipColor);
                }
                else DrawRankPips(spriteBatch, font, menu, i, new Point(barX + 66, row.Center.Y), 20, 16, 4, pipColor);
            }

            if (menu.Entries.Length > visibleRows)
            {
                float fill = visibleRows / (float)menu.Entries.Length;
                int trackHeight = visibleRows * rowHeight - 5;
                int thumbHeight = Math.Max(18, (int)(trackHeight * fill));
                int thumbY = menu.Bounds.Y + headerHeight + (int)((trackHeight - thumbHeight) * (first / (float)Math.Max(1, maxStart)));
                spriteBatch.Draw(_pixel, new Rectangle(menu.Bounds.Right - 7, thumbY, 3, thumbHeight), new Color(166, 194, 225, 190));
            }
            // A footnote (e.g. how challenges count) replaces the rank hints; the header row already shows the menu's own hints.
            if (!string.IsNullOrEmpty(menu.Footnote))
                DrawFittedText(spriteBatch, font, menu.Footnote, new Vector2(menu.Bounds.X + 14, menu.Bounds.Bottom - 22), menu.Bounds.Width - 28, SettingsMuted, .66f);
            else
                DrawHintRow(spriteBatch, font, new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Horizontal("CHANGE RANK") }, new Vector2(menu.Bounds.X + 14, menu.Bounds.Bottom - 22), TextAlignment.Left);
        }

        private void DrawLoadoutLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            if (menu.LayoutVariant > 0) { DrawLoadoutVariant(spriteBatch, font, menu); return; }
            // Dimmed backdrop between UI and background
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(11, 10, 20, 232));

            bool isStory = menu.Title != null && menu.Title.StartsWith("STORY");
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 30), new Color(225, 237, 255), 2.3f, TextAlignment.Center);
            DrawText(spriteBatch, font, menu.Kicker, new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 92), isStory ? SettingsMuted : new Color(246, 220, 146), .82f, TextAlignment.Center);
            Vector2 playerCenter = new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 178);
            if (menu.LoadoutHero && menu.Entries != null && menu.Entries.Length > 0) DrawLoadoutHero(spriteBatch, font, menu, menu.Entries.Length - 1);
            else DrawPreviewShape(spriteBatch, playerCenter, UIPreviewShape.RoundedSquare, Color.White, 3.1f);

            for (int i = 0; i < 3; i++)
                DrawLoadoutCard(spriteBatch, font, menu, i, UIMenuGeometry.LoadoutSlot(menu.Bounds, i), 1.1f, .72f);

            if (isStory)
            {
                string[] titles = { "FIRMWARE UPDATER", "UNIT PRINTER" };
                string[] lines = { $"HULL LV {menu.HullLevel}   WEAPON LV {menu.PrimaryLevel}   ABILITY LV {menu.AbilityLevel}", "WEAPONS, ABILITIES, ATTACHMENTS" };
                UIPreviewShape[] shapes = { UIPreviewShape.Hexagon, UIPreviewShape.Diamond };
                Color[] colors = { new Color(126, 225, 246), new Color(255, 214, 114) };
                for (int b = 0; b < 2; b++)
                {
                    var rect = UIMenuGeometry.LoadoutStoryButton(menu.Bounds, b);
                    bool selected = menu.SelectedIndex == 3 + b;
                    DrawPanel(spriteBatch, rect, selected ? new Color(42, 65, 96, 250) : new Color(24, 29, 42, 235), selected ? new Color(137, 218, 255) : new Color(85, 96, 114));
                    DrawPreviewShape(spriteBatch, new Vector2(rect.X + 40, rect.Center.Y), shapes[b], colors[b], 1.5f);
                    DrawText(spriteBatch, font, titles[b], new Vector2(rect.X + 76, rect.Y + 18), selected ? Color.White : new Color(220, 232, 248), 1.05f);
                    DrawText(spriteBatch, font, lines[b], new Vector2(rect.X + 76, rect.Y + 48), SettingsMuted, .7f);
                    // SP balance as a gold tag on the right of each button.
                    DrawText(spriteBatch, font, $"{menu.StorySP} SP", new Vector2(rect.Right - 16, rect.Y + 18), new Color(255, 215, 115), .8f, TextAlignment.Right);
                }
                DrawLaunchButton(spriteBatch, font, UIMenuGeometry.LoadoutLaunch(menu.Bounds), menu.Entries != null && menu.Entries.Length > 5 ? menu.Entries[5] : "LAUNCH MISSION", menu.SelectedIndex == 5);
            }
            else
            {
                // Shop: the balance under the label, with a drawn core glyph.
                var shop = UIMenuGeometry.LoadoutShop(menu.Bounds);
                bool shopSelected = menu.SelectedIndex == 8;
                DrawPanel(spriteBatch, shop, shopSelected ? new Color(46, 66, 97, 250) : new Color(25, 28, 39, 232), shopSelected ? new Color(211, 235, 255) : new Color(90, 100, 116));
                DrawText(spriteBatch, font, menu.Entries != null && menu.Entries.Length > 8 ? menu.Entries[8] : "SHOP", new Vector2(shop.Center.X, shop.Y + 14), Color.White, .95f, TextAlignment.Center);
                string balance = menu.Details != null && menu.Details.Length > 8 ? menu.Details[8] : string.Empty;
                DrawCurrency(spriteBatch, font, new Vector2(shop.Center.X, shop.Y + 46), balance, TextAlignment.Center);
                for (int i = 0; i < 5; i++)
                    DrawLoadoutCard(spriteBatch, font, menu, i + 3, UIMenuGeometry.LoadoutMeta(menu.Bounds, i), .76f, .5f);

                DrawLaunchButton(spriteBatch, font, UIMenuGeometry.LoadoutLaunch(menu.Bounds), menu.Entries != null && menu.Entries.Length > 9 ? menu.Entries[9] : "BEGIN ENDLESS RUN", menu.SelectedIndex == 9);

                // Optional 11th entry: a stepper centred above the launch button (Vector: VOLTAGE tier).
                if (menu.Entries != null && menu.Entries.Length > 10)
                    DrawLoadoutStepper(spriteBatch, font, menu, 10, UIMenuGeometry.LoadoutStepper(menu.Bounds));
                if (!string.IsNullOrEmpty(menu.LoadoutCornerLabel)) DrawLoadoutCorner(spriteBatch, font, menu);
                if (menu.LoadoutSideStepperIndex >= 0)
                    DrawStepperCard(spriteBatch, font, UIMenuGeometry.LoadoutSideStepper(menu.Bounds), menu.SelectedIndex == menu.LoadoutSideStepperIndex,
                        menu.LoadoutSideStepperLabel, menu.LoadoutSideStepperDetail, menu.LoadoutSideStepperAccent, menu.LoadoutSideStepper);
            }
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 32), TextAlignment.Center);
        }

        /// <summary>The loadout's hero card (the ship): its outline on the left, a kicker, the name and a one-line rule.</summary>
        private void DrawLoadoutHero(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int index)
        {
            var rect = UIMenuGeometry.LoadoutHero(menu.Bounds);
            bool selected = menu.SelectedIndex == index;
            bool hover = rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            Color accent = menu.EntryPreviewColors != null && index < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[index] : Color.White;
            DrawPanel(spriteBatch, rect, selected || hover ? new Color(42, 65, 96, 250) : new Color(24, 29, 42, 235), selected ? new Color(206, 232, 255) : new Color(85, 96, 114));
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 3, rect.Height), new Color(137, 218, 255));
            var outline = menu.EntryOutlines != null && index < menu.EntryOutlines.Length ? menu.EntryOutlines[index] : null;
            Vector2 icon = new Vector2(rect.X + 64, rect.Center.Y);
            if (outline != null && outline.Length > 2) DrawOutline(spriteBatch, icon, outline, 40f, accent, 3f);
            else DrawPreviewShape(spriteBatch, icon, UIPreviewShape.RoundedSquare, Color.White, 2.2f);
            int textX = rect.X + 124;
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.LoadoutHeroKicker) ? "SHIP" : menu.LoadoutHeroKicker, new Vector2(textX, rect.Y + 16), SettingsMuted, .7f);
            DrawText(spriteBatch, font, menu.Entries[index], new Vector2(textX, rect.Y + 34), selected ? Color.White : accent, 1.15f);
            if (menu.Details != null && index < menu.Details.Length)
                DrawWrappedText(spriteBatch, font, menu.Details[index], new Rectangle(textX, rect.Y + 70, rect.Right - 14 - textX, rect.Height - 74), new Color(176, 186, 204), .64f);
        }

        /// <summary>A closed outline (points in a [-1, 1] box, fitted by UIOutlineFit: aspect kept) centred on <paramref name="center"/>, <paramref name="half"/> px to each side, with an ink shadow.</summary>
        private void DrawOutline(SpriteBatch spriteBatch, Vector2 center, Microsoft.Xna.Framework.Vector2[] points, float half, Color color, float thickness)
        {
            points = UIOutlineFit.Fit(points); // one scale for both axes, centred on its own bounds
            for (int pass = 0; pass < 2; pass++)
            {
                Vector2 offset = pass == 0 ? new Vector2(2f, 3f) : Vector2.Zero;
                Color tint = pass == 0 ? new Color(8, 7, 13, 210) : color;
                for (int i = 0; i < points.Length; i++)
                    DrawLine(spriteBatch, center + offset + points[i] * half, center + offset + points[(i + 1) % points.Length] * half, tint, thickness);
            }
        }

        /// <summary>A left/right stepper card: arrows at both ends (a lock instead of the right arrow when the next value is locked).</summary>
        private void DrawLoadoutStepper(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int index, Rectangle rect)
        {
            Color accent = menu.EntryPreviewColors != null && menu.EntryPreviewColors.Length > index ? menu.EntryPreviewColors[index] : new Color(255, 176, 84);
            string detail = menu.Details != null && menu.Details.Length > index ? menu.Details[index] : null;
            DrawStepperCard(spriteBatch, font, rect, menu.SelectedIndex == index, menu.Entries[index], detail, accent, menu.Stepper);
        }

        private void DrawStepperCard(SpriteBatch spriteBatch, SpriteFont font, Rectangle rect, bool selected, string label, string detail, Color accent, UIStepperState state)
        {
            bool hover = rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            DrawPanel(spriteBatch, rect, selected || hover ? new Color(46, 66, 97, 250) : new Color(25, 28, 39, 232), selected ? Color.White : hover ? new Color(211, 235, 255) : new Color(90, 100, 116));
            int arrow = UIMenuGeometry.StepperArrowWidth;
            Color on = selected ? Color.White : new Color(200, 208, 223), off = new Color(70, 78, 94);
            DrawText(spriteBatch, font, "<", new Vector2(rect.X + arrow / 2, rect.Center.Y - (font?.LineSpacing ?? 16) * 1.1f / 2f), state.CanDecrease ? on : off, 1.1f, TextAlignment.Center);
            if (state.NextLocked) DrawLock(spriteBatch, new Vector2(rect.Right - arrow / 2, rect.Center.Y), new Color(150, 158, 176));
            else DrawText(spriteBatch, font, ">", new Vector2(rect.Right - arrow / 2, rect.Center.Y - (font?.LineSpacing ?? 16) * 1.1f / 2f), state.CanIncrease ? on : off, 1.1f, TextAlignment.Center);
            DrawFittedText(spriteBatch, font, label ?? string.Empty, new Vector2(rect.Center.X, rect.Y + 8), rect.Width - arrow * 2, selected ? Color.White : accent, .9f, TextAlignment.Center);
            if (!string.IsNullOrEmpty(detail))
            {
                float scale = .64f, width = UIFonts.Measure(font, detail, scale).X, room = rect.Width - arrow * 2;
                if (width > room && width > 0f) scale *= room / width;
                DrawText(spriteBatch, font, detail, new Vector2(rect.Center.X, rect.Y + 34), new Color(176, 186, 204), scale, TextAlignment.Center);
            }
        }

        /// <summary>The loadout's corner button (e.g. CHALLENGES): a label and a dim line under it.</summary>
        private void DrawLoadoutCorner(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var rect = UIMenuGeometry.LoadoutCorner(menu.Bounds);
            bool selected = menu.SelectedIndex == menu.LoadoutCornerIndex;
            bool hover = rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            DrawPanel(spriteBatch, rect, selected || hover ? new Color(46, 66, 97, 250) : new Color(25, 28, 39, 232), selected ? Color.White : hover ? new Color(211, 235, 255) : new Color(90, 100, 116));
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 3, rect.Height), new Color(137, 218, 255));
            DrawFittedText(spriteBatch, font, menu.LoadoutCornerLabel, new Vector2(rect.Center.X, rect.Y + 8), rect.Width - 16, selected ? Color.White : new Color(220, 232, 248), .9f, TextAlignment.Center);
            if (!string.IsNullOrEmpty(menu.LoadoutCornerDetail))
                DrawFittedText(spriteBatch, font, menu.LoadoutCornerDetail, new Vector2(rect.Center.X, rect.Y + 33), rect.Width - 16, new Color(255, 204, 92), .64f, TextAlignment.Center);
        }

        /// <summary>A small padlock glyph centred on <paramref name="center"/>.</summary>
        private void DrawLock(SpriteBatch spriteBatch, Vector2 center, Color color)
        {
            int x = (int)center.X, y = (int)center.Y;
            spriteBatch.Draw(_pixel, new Rectangle(x - 7, y - 2, 14, 10), color);          // body
            spriteBatch.Draw(_pixel, new Rectangle(x - 5, y - 9, 2, 7), color);            // shackle sides
            spriteBatch.Draw(_pixel, new Rectangle(x + 3, y - 9, 2, 7), color);
            spriteBatch.Draw(_pixel, new Rectangle(x - 5, y - 10, 10, 2), color);          // shackle top
            spriteBatch.Draw(_pixel, new Rectangle(x - 1, y + 1, 2, 4), new Color(20, 22, 30)); // keyhole
        }

        /// <summary>Ladder list (difficulty tiers): numbered rows with name and one-line text, locked rows dimmed with a lock.</summary>
        private void DrawLadderLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(14, 12, 23, 246));
            Color gold = new Color(255, 176, 84);
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.X + 72, menu.Bounds.Y + 40), gold, 2.3f);
            if (!string.IsNullOrEmpty(menu.Kicker))
                DrawFittedText(spriteBatch, font, menu.Kicker, new Vector2(menu.Bounds.X + 74, menu.Bounds.Y + 100), menu.Bounds.Width - 150, SettingsMuted, .74f);
            for (int i = 0; i < menu.Entries.Length; i++)
            {
                var row = UIMenuGeometry.LadderRow(menu.Bounds, i);
                bool selected = i == menu.SelectedIndex;
                string badge = menu.EntryBadges != null && i < menu.EntryBadges.Length ? menu.EntryBadges[i] : string.Empty;
                bool locked = badge == "LOCKED", picked = badge == "SELECTED", active = badge == "ACTIVE" || picked;
                Color fill = selected ? new Color(43, 61, 90, 250) : active ? new Color(52, 38, 22, 240) : new Color(23, 26, 37, 244);
                Color border = selected ? new Color(210, 238, 255) : picked ? gold : active ? gold * .55f : new Color(70, 78, 96);
                DrawPanel(spriteBatch, row, fill, border);
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 4, row.Height), new Color(210, 238, 255));
                Color text = locked ? new Color(112, 120, 138) : selected ? Color.White : new Color(221, 226, 235);
                string number = menu.EntryKickers != null && i < menu.EntryKickers.Length ? menu.EntryKickers[i] : (i).ToString();
                DrawText(spriteBatch, font, number, new Vector2(row.X + 30, row.Y + 8), locked ? text : active ? gold : new Color(160, 196, 222), .95f, TextAlignment.Center);
                if (locked) DrawLock(spriteBatch, new Vector2(row.X + 70, row.Center.Y), new Color(120, 128, 146));
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 92, row.Y + 9), text, .82f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawFittedText(spriteBatch, font, menu.Details[i], new Vector2(row.X + 300, row.Y + 11), row.Width - 300 - (picked ? 110 : 20), locked ? new Color(100, 108, 124) : new Color(177, 186, 202), .7f);
                if (picked) DrawBadge(spriteBatch, font, new Vector2(row.Right - 14, row.Y + 11), "SELECTED", TextAlignment.Right);
            }
            var side = UIMenuGeometry.LadderSide(menu.Bounds);
            DrawPanel(spriteBatch, side, new Color(20, 23, 33, 246), new Color(79, 91, 112));
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(side.Center.X, side.Y + 30), gold, 1.3f, TextAlignment.Center);
            DrawWrappedText(spriteBatch, font, menu.SideDetails, new Rectangle(side.X + 24, side.Y + 90, side.Width - 48, side.Height - 110), new Color(200, 210, 226), .86f);
            DrawBackButton(spriteBatch, font, UIMenuGeometry.BackButton(menu.Bounds), menu.SelectedIndex == 999);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.X + 72, menu.Bounds.Bottom - 54), TextAlignment.Left);
        }

        /// <summary>A primary action button: filled panel, bright border when selected or hovered, centred label.</summary>
        private void DrawLaunchButton(SpriteBatch spriteBatch, SpriteFont font, Rectangle rect, string label, bool selected)
        {
            bool hover = rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            bool hot = selected || hover;
            DrawPanel(spriteBatch, rect, hot ? new Color(48, 100, 119) : new Color(31, 66, 83), hot ? new Color(225, 252, 255) : new Color(137, 214, 237));
            if (hot) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 4, rect.Height), new Color(225, 252, 255));
            DrawText(spriteBatch, font, label, new Vector2(rect.Center.X, rect.Center.Y - (font?.LineSpacing ?? 16) * 1.15f / 2f), Color.White, 1.15f, TextAlignment.Center);
            if (selected) DrawKeycapAt(spriteBatch, font, new Vector2(rect.Right - 12, rect.Center.Y - 9), UIKeyHints.ConfirmKey, 18, TextAlignment.Right);
        }

        /// <summary>A status pill ("OWNED", "EQUIPPED", "LOCKED", "ON").</summary>
        private float DrawBadge(SpriteBatch spriteBatch, SpriteFont font, Vector2 anchor, string text, TextAlignment alignment = TextAlignment.Left)
        {
            if (string.IsNullOrEmpty(text) || font == null) return 0f;
            Color color = text switch
            {
                "EQUIPPED" or "ON" or "SECONDARY" or "UNLOCKED" => new Color(117, 240, 160),
                "OWNED" or "PRINTED" => new Color(126, 225, 246),
                "LOCKED" => new Color(120, 128, 146),
                _ => new Color(255, 215, 115)
            };
            float width = UIFonts.Measure(font, text, .68f).X + 12f;
            float x = alignment == TextAlignment.Right ? anchor.X - width : alignment == TextAlignment.Center ? anchor.X - width / 2f : anchor.X;
            var pill = new Rectangle((int)x, (int)anchor.Y, (int)width, 16);
            spriteBatch.Draw(_pixel, pill, color * .16f);
            DrawOutline(spriteBatch, pill, color * .8f, 1);
            DrawText(spriteBatch, font, text, new Vector2(pill.Center.X, pill.Y + 1), color, .68f, TextAlignment.Center);
            return width;
        }

        /// <summary>"120 CORE" with a small drawn core glyph in front.</summary>
        private void DrawCurrency(SpriteBatch spriteBatch, SpriteFont font, Vector2 anchor, string text, TextAlignment alignment, float scale = .86f)
        {
            if (string.IsNullOrEmpty(text) || font == null) return;
            float width = UIFonts.Measure(font, text, scale).X + 18f;
            float x = alignment == TextAlignment.Right ? anchor.X - width : alignment == TextAlignment.Center ? anchor.X - width / 2f : anchor.X;
            float h = font.LineSpacing * scale;
            DrawPreviewShape(spriteBatch, new Vector2(x + 6, anchor.Y + h / 2f), UIPreviewShape.Diamond, new Color(246, 220, 146), .42f);
            DrawText(spriteBatch, font, text, new Vector2(x + 18, anchor.Y), new Color(246, 220, 146), scale);
        }

        private void DrawHomeLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(13, 11, 24, 228));
            DrawText(spriteBatch, font, "VECTOR", new Vector2(menu.Bounds.Center.X, menu.Bounds.Y + 115), new Color(210, 234, 255), 3.75f, TextAlignment.Center);
            // Every entry the same size: the selection is a panel and an accent bar, not a bigger font.
            for (int i = 0; i < Math.Min(5, menu.Entries.Length); i++)
            {
                var row = UIMenuGeometry.HomeEntry(menu.Bounds, i);
                bool selected = i == menu.SelectedIndex;
                if (selected)
                {
                    DrawPanel(spriteBatch, row, new Color(30, 40, 62, 210), new Color(82, 108, 146));
                    spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 4, row.Height), new Color(138, 222, 250));
                }
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.Center.X, row.Center.Y - (font?.LineSpacing ?? 16) * 1.25f / 2f),
                    selected ? Color.White : new Color(176, 188, 208), 1.25f, TextAlignment.Center);
            }
            // The selected entry's line (e.g. Story progress) under the list.
            if (menu.SelectedIndex >= 0 && menu.SelectedIndex < Math.Min(5, menu.Entries.Length) && menu.Details != null && menu.SelectedIndex < menu.Details.Length)
                DrawText(spriteBatch, font, menu.Details[menu.SelectedIndex], new Vector2(menu.Bounds.Center.X, UIMenuGeometry.HomeEntry(menu.Bounds, 4).Bottom + 22), SettingsMuted, .8f, TextAlignment.Center);
            if (menu.Entries.Length > 5)
            {
                bool selected = menu.SelectedIndex == 5;
                var sandbox = UIMenuGeometry.HomeSandbox(menu.Bounds);
                if (selected) DrawPanel(spriteBatch, sandbox, new Color(30, 40, 62, 210), new Color(82, 108, 146));
                DrawText(spriteBatch, font, menu.Entries[5], new Vector2(sandbox.Center.X, sandbox.Center.Y - (font?.LineSpacing ?? 16) * .85f / 2f), selected ? Color.White : new Color(140, 156, 180), .85f, TextAlignment.Center);
            }
            DrawHintRow(spriteBatch, font, new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Confirm("OPEN") }, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 44), TextAlignment.Center);
            if (!string.IsNullOrEmpty(menu.Footnote))
                DrawWrappedText(spriteBatch, font, menu.Footnote, new Rectangle(menu.Bounds.X + 46, menu.Bounds.Bottom - 92, menu.Bounds.Width / 2, 70), new Color(255, 196, 110), .68f);
        }

        private void DrawLoadoutCard(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int index, Rectangle card, float titleScale, float detailScale)
        {
            bool selected = menu.SelectedIndex == index;
            DrawPanel(spriteBatch, card, selected ? new Color(38, 56, 82, 245) : new Color(22, 26, 34, 230), selected ? new Color(206, 232, 255) : new Color(88, 94, 108));
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(card.X, card.Y, 3, card.Height), new Color(137, 218, 255));
            bool big = card.Height >= 100;
            int iconX = card.X + (big ? 34 : 24);
            if (menu.EntryPreviewShapes != null && index < menu.EntryPreviewShapes.Length && menu.EntryPreviewShapes[index] != UIPreviewShape.None)
                DrawPreviewShape(spriteBatch, new Vector2(iconX, card.Center.Y), menu.EntryPreviewShapes[index], menu.EntryPreviewColors != null && index < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[index] : Color.White, big ? 1.35f : .95f);

            // Small slot label above the name, both left-aligned beside the icon.
            int textX = card.X + (big ? 68 : 46);
            string kicker = menu.EntryKickers != null && index < menu.EntryKickers.Length ? menu.EntryKickers[index] : null;
            string badge = menu.EntryBadges != null && index < menu.EntryBadges.Length ? menu.EntryBadges[index] : null;
            float nameHeight = (font?.LineSpacing ?? 16) * titleScale;
            float blockHeight = nameHeight + (string.IsNullOrEmpty(kicker) ? 0f : 18f) + (string.IsNullOrEmpty(badge) ? 0f : 20f);
            float y = card.Center.Y - blockHeight / 2f;
            if (!string.IsNullOrEmpty(kicker)) { DrawText(spriteBatch, font, kicker, new Vector2(textX, y), SettingsMuted, .7f); y += 18f; }
            var lines = WrapLines(font, menu.Entries[index], card.Right - 10 - textX, titleScale, 2);
            if (lines.Count > 1) y -= nameHeight / 2f;
            foreach (var line in lines) { DrawText(spriteBatch, font, line, new Vector2(textX, y), selected ? Color.White : new Color(214, 218, 226), titleScale); y += nameHeight; }
            if (!string.IsNullOrEmpty(badge)) DrawBadge(spriteBatch, font, new Vector2(textX, y + 3), badge);
        }

        private void DrawGridMenu(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            int columns = System.Math.Max(1, menu.GridColumns);
            for (int i = 0; i < menu.Entries.Length; i++)
            {
                var card = UIMenuGeometry.GridCard(menu.Bounds, i, menu.Entries.Length, columns);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, card, selected ? new Color(38, 56, 82, 245) : new Color(22, 26, 34, 230), selected ? new Color(206, 232, 255) : new Color(88, 94, 108));
                if (card.Height >= 240)
                {
                    // Tall cards (a single row, e.g. the Codex hub): a big centred icon, name and description, not a strip at the top.
                    Color tint = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White;
                    var tallOutline = menu.EntryOutlines != null && i < menu.EntryOutlines.Length ? menu.EntryOutlines[i] : null;
                    if (tallOutline != null && tallOutline.Length > 2)
                        DrawOutline(spriteBatch, new Vector2(card.Center.X, card.Center.Y - 70), tallOutline, 36f, tint, 3f);
                    else if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length && menu.EntryPreviewShapes[i] != UIPreviewShape.None)
                        DrawPreviewShape(spriteBatch, new Vector2(card.Center.X, card.Center.Y - 70), menu.EntryPreviewShapes[i], tint, 3.2f);
                    string tallBadge = menu.EntryBadges != null && i < menu.EntryBadges.Length ? menu.EntryBadges[i] : null;
                    if (!string.IsNullOrEmpty(tallBadge)) DrawBadge(spriteBatch, font, new Vector2(card.Right - 10, card.Y + 10), tallBadge, TextAlignment.Right);
                    DrawText(spriteBatch, font, menu.Entries[i], new Vector2(card.Center.X, card.Center.Y + 10), selected ? Color.White : new Color(214, 218, 226), 1.4f, TextAlignment.Center);
                    if (menu.Details != null && i < menu.Details.Length)
                        DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(card.X + 30, card.Center.Y + 52, card.Width - 60, 80), selected ? new Color(225, 231, 241) : new Color(166, 174, 188), .85f);
                    if (tallBadge == "LOCKED") DrawLock(spriteBatch, new Vector2(card.X + 22, card.Y + 22), new Color(150, 158, 176));
                    int tallPips = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? menu.EntryMaxRanks[i] : 0;
                    if (tallPips > 0)
                        DrawRankPips(spriteBatch, font, menu, i, new Point(card.Center.X, card.Bottom - 26), 22, 10, 5, Color.Lerp(tint, Color.White, .35f));
                    continue;
                }
                var outline = menu.EntryOutlines != null && i < menu.EntryOutlines.Length ? menu.EntryOutlines[i] : null;
                string badge = menu.EntryBadges != null && i < menu.EntryBadges.Length ? menu.EntryBadges[i] : null;
                bool locked = badge == "LOCKED";
                int pipCount = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? menu.EntryMaxRanks[i] : 0;
                if (locked) DrawLock(spriteBatch, new Vector2(card.X + 18, card.Y + 19), new Color(150, 158, 176));
                if (outline != null && outline.Length > 2)
                    DrawOutline(spriteBatch, new Vector2(card.Center.X, card.Y + 26), outline, 17f, menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White, 2f);
                else if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length && menu.EntryPreviewShapes[i] != UIPreviewShape.None)
                    DrawPreviewShape(spriteBatch, new Vector2(card.Center.X, card.Y + 28), menu.EntryPreviewShapes[i], menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White);
                else if (menu.EntryIcons != null && i < menu.EntryIcons.Length)
                    _iconSystem.DrawSingle(spriteBatch, menu.EntryIcons[i], new Vector2(card.Center.X - 14, card.Y + 8), selected ? Color.White : new Color(205, 210, 220), 3);
                DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(card.X + 6, card.Y + 43, card.Width - 12, 20), locked && !selected ? new Color(150, 156, 170) : selected ? Color.White : new Color(214, 218, 226), .72f);
                if (!string.IsNullOrEmpty(badge)) DrawBadge(spriteBatch, font, new Vector2(card.Right - 8, card.Y + 8), badge, TextAlignment.Right);
                // Progress pips along the bottom (e.g. a locked item's challenge); the description keeps clear of them.
                int pipRoom = pipCount > 0 ? 18 : 0;
                if (menu.Details != null && i < menu.Details.Length && card.Height - 70 - pipRoom >= 14)
                    DrawFittedLines(spriteBatch, font, menu.Details[i], new Rectangle(card.X + 7, card.Y + 64, card.Width - 14, card.Height - 70 - pipRoom), selected ? new Color(225, 231, 241) : new Color(166, 174, 188), .68f);
                if (pipCount > 0)
                {
                    Color pipColor = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : new Color(164, 211, 246);
                    DrawRankPips(spriteBatch, font, menu, i, new Point(card.Center.X, card.Bottom - 13), 16, 8, 4, Color.Lerp(pipColor, Color.White, .35f));
                }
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
                        _ => _extraPreviewMasks.TryGetValue(shape, out var extraMask) ? extraMask : _octagonPreviewMask
                    };
                    spriteBatch.Draw(mask, new Rectangle((int)(at.X - 14 * size), (int)(at.Y - 14 * size), (int)(28 * size), (int)(28 * size)), tint);
                }
            };
            draw(center + new Vector2(2, 3), shadow); draw(center, color);
        }

        /// <summary>
        /// Draws a rank-aware icon centred on <paramref name="center"/> in the same box <see cref="DrawPreviewShape"/> uses
        /// (28 px x <paramref name="size"/>), with the same ink shadow.
        /// </summary>
        private void DrawPreviewIcon(SpriteBatch spriteBatch, Vector2 center, UIPreviewIcon icon, Color color, float size = 1f)
        {
            var glyphs = UIPreviewIconLayout.Glyphs(icon);
            float half = 14f * size;
            var shadow = new Color(8, 7, 13, 210);
            var halo = UIPreviewIconLayout.HaloGlyphs(icon);
            for (int h = 0; h < halo.Count; h++) DrawIconGlyph(spriteBatch, center, halo[h], color * (h == 0 ? .15f : .6f), half, false);
            foreach (var glyph in glyphs) DrawIconGlyph(spriteBatch, center + new Vector2(2, 3), glyph, shadow, half, false);
            foreach (var glyph in glyphs) DrawIconGlyph(spriteBatch, center, glyph, color, half, true);
        }

        private void DrawIconGlyph(SpriteBatch spriteBatch, Vector2 center, UIPreviewGlyph glyph, Color color, float half, bool showFill)
        {
            Texture2D mask = MaskFor(glyph.Shape);
            int maskSize = mask.Width;
            Vector2 position = center + glyph.Offset * half;
            Vector2 scale = glyph.Size * half / maskSize;
            var origin = new Vector2(maskSize / 2f);
            bool partial = showFill && glyph.Fill > 0f && glyph.Fill < 1f;
            if (!partial)
            {
                spriteBatch.Draw(mask, position, null, color, glyph.Rotation, origin, scale, SpriteEffects.None, 0f);
                return;
            }
            // Partial fill: the whole glyph dim, then its bottom part bright.
            spriteBatch.Draw(mask, position, null, color * .28f, glyph.Rotation, origin, scale, SpriteEffects.None, 0f);
            int top = (int)(maskSize * (1f - glyph.Fill));
            var source = new Rectangle(0, top, maskSize, maskSize - top);
            spriteBatch.Draw(mask, position, source, color, glyph.Rotation, new Vector2(origin.X, origin.Y - top), scale, SpriteEffects.None, 0f);
        }

        private Texture2D MaskFor(UIPreviewShape shape) => shape switch
        {
            UIPreviewShape.Triangle => _trianglePreviewMask,
            UIPreviewShape.Diamond => _diamondPreviewMask,
            UIPreviewShape.Circle => _circlePreviewMask,
            UIPreviewShape.Pentagon => _pentagonPreviewMask,
            UIPreviewShape.Hexagon => _hexagonPreviewMask,
            UIPreviewShape.Plus => _plusPreviewMask,
            _ => _extraPreviewMasks.TryGetValue(shape, out var extraMask) ? extraMask : _octagonPreviewMask
        };

        /// <summary>An entry's rank icon when the menu supplies one, otherwise its plain preview shape.</summary>
        private void DrawEntryPreview(SpriteBatch spriteBatch, UISelectionMenuComponent menu, int index, Vector2 center, Color color, float size, UIPreviewShape fallback = UIPreviewShape.None)
        {
            if (menu.EntryPreviewIcons != null && index < menu.EntryPreviewIcons.Length && menu.EntryPreviewIcons[index].IsSet)
            {
                DrawPreviewIcon(spriteBatch, center, menu.EntryPreviewIcons[index], color, size);
                return;
            }
            var outline = menu.EntryOutlines != null && index < menu.EntryOutlines.Length ? menu.EntryOutlines[index] : null;
            if (outline != null && outline.Length > 2) { DrawOutline(spriteBatch, center, outline, 13f * size, color, 2f); return; }
            UIPreviewShape shape = menu.EntryPreviewShapes != null && index < menu.EntryPreviewShapes.Length ? menu.EntryPreviewShapes[index] : fallback;
            if (shape != UIPreviewShape.None) DrawPreviewShape(spriteBatch, center, shape, color, size);
        }

        private static Texture2D CreateTrianglePreviewMask(GraphicsDevice graphicsDevice)
        {
            Vector2 center = new Vector2(0f, .16f);
            Vector2[] triangle =
            {
                Vector2.Lerp(new Vector2(0f, -.64f), center, .13f),
                Vector2.Lerp(new Vector2(.705f, .58f), center, .13f),
                Vector2.Lerp(new Vector2(-.705f, .58f), center, .13f)
            };
            return CachedMask(graphicsDevice, "triangle", point => IsRoundedPolygon(point, triangle, .105f));
        }

        // Generated masks survive world restarts (each restart builds a new UI; regenerating ~20 masks cost seconds).
        private static readonly System.Collections.Generic.Dictionary<(GraphicsDevice, string), Texture2D> _maskCache = new();

        /// <summary>256px anti-aliased mask (3x3 samples per pixel), rows rendered in parallel, mipmapped, cached per device.</summary>
        private static Texture2D CachedMask(GraphicsDevice graphicsDevice, string key, Func<Vector2, bool> inside)
        {
            if (_maskCache.TryGetValue((graphicsDevice, key), out var cached) && !cached.IsDisposed) return cached;
            const int size = 256, samples = 3; // big: card icons are drawn up to ~350 px on a 1440p screen
            var pixels = new Color[size * size];
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    int covered = 0;
                    for (int sy = 0; sy < samples; sy++) for (int sx = 0; sx < samples; sx++)
                    {
                        float px = ((x + (sx + .5f) / samples) / size) * 2f - 1f;
                        float py = ((y + (sy + .5f) / samples) / size) * 2f - 1f;
                        if (inside(new Vector2(px, py))) covered++;
                    }
                    byte alpha = (byte)(covered * 255 / (samples * samples));
                    pixels[y * size + x] = new Color(alpha, alpha, alpha, alpha);
                }
            });
            // Mipmapped: drawn from ~28 px (HUD) to a few hundred (cards, native resolution).
            var texture = Rendering.RenderResolution.CreateMipmappedTexture(graphicsDevice, size, pixels);
            _maskCache[(graphicsDevice, key)] = texture;
            return texture;
        }

        private static Texture2D CreatePreviewMask(GraphicsDevice graphicsDevice, UIPreviewShape shape) =>
            CachedMask(graphicsDevice, shape.ToString(), point => IsInsidePreviewShape(point, shape));

        private static bool IsInsidePreviewShape(Vector2 point, UIPreviewShape shape)
        {
            if (shape == UIPreviewShape.Circle) return point.LengthSquared() <= .82f * .82f;
            if (shape == UIPreviewShape.Plus)
                return DistanceToSegment(point, new Vector2(-.52f, 0f), new Vector2(.52f, 0f)) <= .31f || DistanceToSegment(point, new Vector2(0f, -.52f), new Vector2(0f, .52f)) <= .31f;
            if (shape == UIPreviewShape.Diamond) return IsRoundedPolygon(point, new[] { new Vector2(0f, -.69f), new Vector2(.69f, 0f), new Vector2(0f, .69f), new Vector2(-.69f, 0f) }, .12f);
            if (shape == UIPreviewShape.Pentagon) return IsRoundedRegularPolygon(point, 5, -MathF.PI / 2f);
            if (shape == UIPreviewShape.Hexagon) return IsRoundedRegularPolygon(point, 6, MathF.PI / 6f);
            if (shape == UIPreviewShape.TripleDot)
                return (point - new Vector2(-.58f, 0f)).LengthSquared() <= .25f * .25f || point.LengthSquared() <= .25f * .25f || (point - new Vector2(.58f, 0f)).LengthSquared() <= .25f * .25f;
            if (shape == UIPreviewShape.Ring || shape == UIPreviewShape.Bullseye)
            {
                float length = point.Length();
                return (length <= .82f && length >= .56f) || (shape == UIPreviewShape.Bullseye && length <= .32f);
            }
            if (shape == UIPreviewShape.RoundedSquare) return IsRoundedPolygon(point, new[] { new Vector2(-.62f, -.62f), new Vector2(.62f, -.62f), new Vector2(.62f, .62f), new Vector2(-.62f, .62f) }, .14f);
            if (shape == UIPreviewShape.Capsule) return DistanceToSegment(point, new Vector2(0f, -.56f), new Vector2(0f, .56f)) <= .3f;
            if (shape == UIPreviewShape.Chevron)
                return DistanceToSegment(point, new Vector2(-.6f, .26f), new Vector2(0f, -.3f)) <= .17f || DistanceToSegment(point, new Vector2(0f, -.3f), new Vector2(.6f, .26f)) <= .17f;
            if (shape == UIPreviewShape.Slash) return DistanceToSegment(point, new Vector2(-.3f, .62f), new Vector2(.3f, -.62f)) <= .15f;
            // Full-width bar: drawn stretched (UIPreviewGlyph.Size), so it is a plain rectangle that scales without distortion.
            if (shape == UIPreviewShape.Bar) return MathF.Abs(point.Y) <= .9f && MathF.Abs(point.X) <= .97f;
            if (shape == UIPreviewShape.Arc)
            {
                // One quarter of a ring (top-right), with a small gap at each end so rotated copies read as segments.
                float length = point.Length();
                float angle = MathF.Atan2(point.Y, point.X);
                return length >= .56f && length <= .86f && angle >= -MathF.PI / 2f + .2f && angle <= -.2f;
            }
            if (shape == UIPreviewShape.Fork)
                return DistanceToSegment(point, new Vector2(-.55f, 0f), new Vector2(.55f, -.55f)) <= .14f || DistanceToSegment(point, new Vector2(-.55f, 0f), new Vector2(.55f, .55f)) <= .14f;
            if (shape == UIPreviewShape.Hook)
            {
                // A ")" curve: part of a big circle left of the glyph.
                Vector2 c = new Vector2(-1.17f, 0f);
                float angle = MathF.Atan2(point.Y - c.Y, point.X - c.X);
                return MathF.Abs(angle) <= .66f && MathF.Abs(Vector2.Distance(point, c) - 1.3f) <= .14f;
            }
            if (shape == UIPreviewShape.ThinRing)
            {
                float length = point.Length();
                return length >= .76f && length <= .92f;
            }
            if (shape == UIPreviewShape.Star)
                return MathF.Pow(MathF.Abs(point.X), .55f) + MathF.Pow(MathF.Abs(point.Y), .55f) <= MathF.Pow(.86f, .55f);
            if (shape == UIPreviewShape.Burst)
            {
                if (point.LengthSquared() <= .4f * .4f) return true;
                for (int i = 0; i < 6; i++)
                {
                    Vector2 dot = new Vector2(MathF.Cos(i * MathF.Tau / 6f), MathF.Sin(i * MathF.Tau / 6f)) * .7f;
                    if ((point - dot).LengthSquared() <= .13f * .13f) return true;
                }
                return false;
            }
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
            DrawText(spriteBatch, font, menu.Title, new Vector2(menu.Bounds.X + 72, menu.Bounds.Y + 46), new Color(239, 228, 198), 2.25f);
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(menu.Bounds.X + 74, menu.Bounds.Y + 100), SettingsMuted, .86f);
            int count = Math.Max(1, menu.Entries.Length);
            for (int i = 0; i < menu.Entries.Length; i++)
            {
                var card = UIMenuGeometry.LevelUpCard(menu.Bounds, i, count);
                bool selected = menu.SelectedIndex == i;
                bool evolved = menu.EntryEvolved != null && i < menu.EntryEvolved.Length && menu.EntryEvolved[i];
                if (evolved) DrawEvolvedCardFrame(spriteBatch, card, menu.EvolvedAccent, selected, menu.AnimationTime, menu.CalmMotion);
                else
                {
                    DrawPanel(spriteBatch, card, selected ? new Color(42, 61, 90, 250) : new Color(23, 26, 37, 244), selected ? new Color(210, 238, 255) : new Color(83, 91, 109));
                    if (selected) spriteBatch.Draw(_pixel, new Rectangle(card.X, card.Y, card.Width, 3), new Color(210, 238, 255));
                }
                Color color = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White;
                DrawEntryPreview(spriteBatch, menu, i, new Vector2(card.Center.X, card.Y + 105), color, 4.8f, UIPreviewShape.RoundedSquare);
                DrawWrappedText(spriteBatch, font, menu.Entries[i], new Rectangle(card.X + 18, card.Y + 185, card.Width - 36, 65), selected ? Color.White : new Color(219, 224, 233), 1.1f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedText(spriteBatch, font, menu.Details[i], new Rectangle(card.X + 28, card.Y + 262, card.Width - 56, 105), selected ? new Color(225, 233, 245) : new Color(177, 185, 199), .8f);
                if (evolved) DrawEvolvedTag(spriteBatch, font, new Point(card.Center.X, card.Bottom - 36), menu.EvolvedAccent, 14);
                else DrawRankPips(spriteBatch, font, menu, i, new Point(card.Center.X, card.Bottom - 36), 34, 14, 10, color);
            }
            DrawMenuHints(spriteBatch, font, menu, UIKeyHints.Horizontal("BROWSE"), UIKeyHints.Confirm("SELECT"));
        }

        /// <summary>
        /// An EVOLVED card: a darker teal-tinted body, a double outline in the accent with corner brackets, and a top band.
        /// The outer line breathes gently (steady with Reduced Flashing); it never flashes.
        /// </summary>
        private void DrawEvolvedCardFrame(SpriteBatch spriteBatch, Rectangle card, Color accent, bool selected, float time, bool calm)
        {
            float glow = UIRankPips.OfferedGlow(time, calm);
            Color body = Color.Lerp(new Color(16, 30, 34, 250), accent, selected ? .16f : .08f);
            DrawPanel(spriteBatch, card, body, Color.Lerp(accent, Color.White, selected ? .35f : 0f));
            DrawOutline(spriteBatch, new Rectangle(card.X - 6, card.Y - 6, card.Width + 12, card.Height + 12), accent * ((selected ? .85f : .55f) * glow), 2);
            DrawOutline(spriteBatch, new Rectangle(card.X + 6, card.Y + 6, card.Width - 12, card.Height - 12), accent * .35f, 1);
            spriteBatch.Draw(_pixel, new Rectangle(card.X, card.Y, card.Width, 5), accent);
            const int arm = 22, thick = 4;
            foreach (var (x, y, dx, dy) in new[] { (card.X - 6, card.Y - 6, 1, 1), (card.Right + 6, card.Y - 6, -1, 1), (card.X - 6, card.Bottom + 6, 1, -1), (card.Right + 6, card.Bottom + 6, -1, -1) })
            {
                spriteBatch.Draw(_pixel, new Rectangle(dx > 0 ? x : x - arm, dy > 0 ? y : y - thick, arm, thick), accent);
                spriteBatch.Draw(_pixel, new Rectangle(dx > 0 ? x : x - thick, dy > 0 ? y : y - arm, thick, arm), accent);
            }
        }

        /// <summary>The EVOLVED tag where rank pips would be.</summary>
        private void DrawEvolvedTag(SpriteBatch spriteBatch, SpriteFont font, Point center, Color accent, int height)
        {
            const string label = "EVOLVED";
            float scale = height >= 14 ? .66f : .58f;
            var size = UIFonts.Measure(font, label, scale);
            var tag = new Rectangle(center.X - (int)(size.X / 2f) - 12, center.Y - height / 2 - 2, (int)size.X + 24, height + 4);
            DrawPanel(spriteBatch, tag, accent * .9f, Color.White);
            DrawText(spriteBatch, font, label, new Vector2(tag.Center.X, tag.Center.Y - size.Y / 2f), new Color(10, 30, 26), scale, TextAlignment.Center);
        }

        /// <summary>
        /// Rank pips for entry <paramref name="i"/>: owned filled, the offered rank highlighted (gentle pulse, steady with
        /// Reduced Flashing), the rest empty. Single-rank rare entries draw a RARE tag instead.
        /// </summary>
        private void DrawRankPips(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int i, Point center, int width, int height, int gap, Color color)
        {
            int maxRank = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? Math.Max(1, menu.EntryMaxRanks[i]) : 1;
            int rank = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length ? Math.Clamp(menu.EntryCurrentRanks[i], 0, maxRank) : 0;
            int offered = menu.EntryOfferedRanks != null && i < menu.EntryOfferedRanks.Length ? Math.Clamp(menu.EntryOfferedRanks[i], 0, maxRank) : 0;
            bool rare = menu.EntryRare != null && i < menu.EntryRare.Length && menu.EntryRare[i];
            float glow = UIRankPips.OfferedGlow(menu.AnimationTime, menu.CalmMotion);
            if (UIRankPips.UseRareTag(maxRank, rare))
            {
                // Owned: solid gold tag. Offered or not owned: outlined (the offered one breathes).
                bool owned = rank >= 1;
                string label = "RARE";
                float scale = height >= 14 ? .66f : .58f;
                var size = UIFonts.Measure(font, label, scale);
                var tag = new Rectangle(center.X - (int)(size.X / 2f) - 10, center.Y - height / 2 - 2, (int)size.X + 20, height + 4);
                Color gold = new Color(255, 204, 92);
                bool offering = offered > rank;
                DrawPanel(spriteBatch, tag, owned ? gold * .85f : offering ? gold * (.28f * glow) : new Color(40, 34, 22, 230), offering ? Color.Lerp(gold, Color.White, .35f) * glow : gold);
                DrawText(spriteBatch, font, label, new Vector2(tag.Center.X, tag.Center.Y - size.Y / 2f), owned ? new Color(30, 24, 10) : gold, scale, TextAlignment.Center);
                return;
            }
            for (int pip = 0; pip < maxRank; pip++)
            {
                var part = UIMenuGeometry.RankPip(center, pip, maxRank, width, height, gap);
                switch (UIRankPips.State(pip, rank, offered))
                {
                    case UIRankPipState.Owned:
                        DrawPanel(spriteBatch, part, color, Color.White);
                        break;
                    case UIRankPipState.Offered:
                        // The rank this card gives: a bright accent pip with a glow ring, breathing gently (steady with Reduced Flashing).
                        DrawPanel(spriteBatch, part, Color.Lerp(new Color(46, 52, 65), Color.Lerp(color, Color.White, .25f), .45f + .45f * glow), Color.White * glow);
                        DrawOutline(spriteBatch, new Rectangle(part.X - 3, part.Y - 3, part.Width + 6, part.Height + 6), color * (.75f * glow), 2);
                        break;
                    default:
                        DrawPanel(spriteBatch, part, new Color(46, 52, 65), new Color(89, 99, 117));
                        break;
                }
            }
        }

        private void DrawRunCompleteLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            if (menu.LayoutVariant > 0) { DrawRunCompleteVariant(spriteBatch, font, menu); return; }
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(10, 11, 20, 250));
            var board = new Rectangle(menu.Bounds.Center.X - 390, 42, 780, 636);
            DrawPanel(spriteBatch, board, new Color(19, 29, 43, 250), new Color(123, 181, 207));
            DrawText(spriteBatch, font, menu.Title, new Vector2(board.Center.X, 66), new Color(238, 91, 81), 3.45f, TextAlignment.Center);
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.Footnote) ? "ENDLESS ARCADE" : menu.Footnote, new Vector2(board.Center.X, 144), new Color(156, 192, 212), .76f, TextAlignment.Center);
            var best = new Rectangle(board.X + 38, 174, board.Width - 76, 60);
            DrawPanel(spriteBatch, best, new Color(39, 58, 77), new Color(145, 207, 226));
            DrawText(spriteBatch, font, "FINAL SCORE", new Vector2(best.X + 18, best.Y + 9), new Color(204, 235, 245), .95f);
            if (menu.Details != null && menu.Details.Length > 0)
                DrawText(spriteBatch, font, menu.Details[0], new Vector2(best.X + 18, best.Y + 34), new Color(255, 232, 143), .72f);
            string score = menu.Entries.Length > 0 ? menu.Entries[0] : "0";
            DrawText(spriteBatch, font, score, new Vector2(best.Right - 24, best.Y + 9), new Color(255, 213, 111), 2.0f, TextAlignment.Right);
            for (int i = 1; i < Math.Min(6, menu.Entries.Length); i++)
            {
                int local = i - 1;
                var stat = new Rectangle(board.X + 38 + (local % 2) * 237, 256 + (local / 2) * 57, 220, 47);
                DrawPanel(spriteBatch, stat, new Color(33, 46, 64), new Color(87, 123, 149));
                DrawText(spriteBatch, font, menu.Details[i], new Vector2(stat.X + 10, stat.Y + 7), new Color(157, 195, 217), .68f);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(stat.Right - 10, stat.Y + 20), i == 5 ? new Color(153, 235, 205) : new Color(236, 242, 250), .95f, TextAlignment.Right);
            }
            if (!string.IsNullOrEmpty(menu.Banner))
            {
                // The free sixth stat slot: a gold line (e.g. a difficulty tier unlocked this run).
                var banner = new Rectangle(board.X + 38 + 237, 256 + 2 * 57, 220, 47);
                Color gold = new Color(255, 204, 92);
                DrawPanel(spriteBatch, banner, new Color(70, 54, 22), gold);
                DrawFittedText(spriteBatch, font, menu.Banner, new Vector2(banner.X + 10, banner.Y + 13), banner.Width - 20, gold, .8f);
            }
            var defeat = new Rectangle(board.X + 528, 256, 214, 172);
            DrawPanel(spriteBatch, defeat, new Color(25, 35, 51), new Color(105, 138, 163));
            DrawText(spriteBatch, font, menu.SideDetails, new Vector2(defeat.Center.X, defeat.Y + 10), new Color(157, 195, 217), .68f, TextAlignment.Center);
            UIPreviewShape shape = menu.SidePreviewShapes != null && menu.SidePreviewShapes.Length > 0 ? menu.SidePreviewShapes[0] : UIPreviewShape.Circle;
            Color color = menu.SidePreviewColors != null && menu.SidePreviewColors.Length > 0 ? menu.SidePreviewColors[0] : new Color(235, 90, 105);
            DrawPreviewShape(spriteBatch, new Vector2(defeat.Center.X, defeat.Y + 83), shape, color, 2.8f);
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(defeat.Center.X, defeat.Bottom - 38), new Color(231, 236, 246), .76f, TextAlignment.Center);
            // Buttons carry their key on a keycap (R / START, ESC / B), not as a text suffix.
            var newRun = UIMenuGeometry.RunCompleteButton(menu.Bounds, 0);
            bool newRunHover = newRun.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            DrawPanel(spriteBatch, newRun, newRunHover ? new Color(184, 59, 63) : new Color(139, 45, 51), newRunHover ? new Color(255, 232, 193) : new Color(255, 150, 135));
            DrawText(spriteBatch, font, menu.Entries.Length > 6 ? menu.Entries[6] : "NEW RUN", new Vector2(newRun.Center.X, newRun.Y + 10), new Color(255, 245, 237), 1.15f, TextAlignment.Center);
            if (menu.Details != null && menu.Details.Length > 6) DrawKeycapAt(spriteBatch, font, new Vector2(newRun.Right - 14, newRun.Y + 12), menu.Details[6], 20, TextAlignment.Right);
            var mainMenu = UIMenuGeometry.RunCompleteButton(menu.Bounds, 1);
            bool mainMenuHover = mainMenu.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            DrawPanel(spriteBatch, mainMenu, mainMenuHover ? new Color(51, 101, 121) : new Color(40, 74, 91), mainMenuHover ? new Color(212, 251, 255) : new Color(140, 216, 234));
            DrawText(spriteBatch, font, menu.Entries.Length > 7 ? menu.Entries[7] : "MAIN MENU", new Vector2(mainMenu.Center.X, mainMenu.Y + 10), new Color(237, 252, 255), 1.15f, TextAlignment.Center);
            if (menu.Details != null && menu.Details.Length > 7) DrawKeycapAt(spriteBatch, font, new Vector2(mainMenu.Right - 14, mainMenu.Y + 12), menu.Details[7], 20, TextAlignment.Right);
        }

        /// <summary>
        /// Briefing / card screen. SideTitle is the line under the logo. With EntryMaxRanks[0] = n it draws an n-node route
        /// map (EntryCurrentRanks[0] = current node) and the briefing panel; without, a centred card (Title + Details[0]).
        /// With several entries, the panel shows Details[SelectedIndex] (one description per choice).
        /// </summary>
        private void DrawStoryLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(11, 14, 25, 246));
            DrawText(spriteBatch, font, "VECTOR", new Vector2(menu.Bounds.Center.X, 72), new Color(215, 236, 255), 3.25f, TextAlignment.Center);
            if (!string.IsNullOrEmpty(menu.SideTitle))
                DrawText(spriteBatch, font, menu.SideTitle, new Vector2(menu.Bounds.Center.X, 138), new Color(130, 192, 222), .78f, TextAlignment.Center);
            int nodes = menu.EntryMaxRanks != null && menu.EntryMaxRanks.Length > 0 ? menu.EntryMaxRanks[0] : 0;
            var panel = UIMenuGeometry.StoryPanel;
            DrawPanel(spriteBatch, panel, new Color(24, 37, 55, 248), new Color(119, 190, 219));
            int detail = menu.Entries.Length > 1 && menu.Details != null && menu.SelectedIndex >= 0 && menu.SelectedIndex < menu.Details.Length ? menu.SelectedIndex : 0;
            string body = menu.Details != null && menu.Details.Length > detail ? menu.Details[detail] : string.Empty;
            if (nodes > 0)
            {
                // Briefing: MISSION 06 (small) over the mission name, then the text; a big glyph on the right.
                DrawText(spriteBatch, font, menu.Kicker, new Vector2(panel.X + 44, panel.Y + 28), new Color(130, 192, 222), .82f);
                DrawFittedText(spriteBatch, font, menu.Title, new Vector2(panel.X + 42, panel.Y + 48), 560, new Color(255, 213, 116), 2.0f);
                spriteBatch.Draw(_pixel, new Rectangle(panel.X + 44, panel.Y + 96, 120, 1), new Color(119, 190, 219) * .7f);
                DrawWrappedTextLeft(spriteBatch, font, body, new Rectangle(panel.X + 44, panel.Y + 112, 540, 200), new Color(218, 232, 245), .95f);
                DrawPreviewShape(spriteBatch, new Vector2(panel.Right - 176, panel.Center.Y), UIPreviewShape.Diamond, new Color(135, 215, 244), 6.2f);
                int current = menu.EntryCurrentRanks != null && menu.EntryCurrentRanks.Length > 0 ? Math.Clamp(menu.EntryCurrentRanks[0], 0, nodes - 1) : 0;
                int mapY = 524, mapLeft = 355, mapWidth = 570; // clear of the panel's bottom edge (504) and the buttons (545)
                float step = nodes > 1 ? mapWidth / (float)(nodes - 1) : 0f;
                spriteBatch.Draw(_pixel, new Rectangle(mapLeft, mapY, mapWidth, 2), new Color(67, 117, 143));
                for (int node = 0; node < nodes; node++)
                {
                    Color nodeColor = node < current ? new Color(105, 195, 208) : node == current ? new Color(255, 216, 119) : new Color(57, 76, 96);
                    var center = new Vector2(nodes > 1 ? mapLeft + node * step : mapLeft + mapWidth / 2f, mapY + 1);
                    DrawPreviewShape(spriteBatch, center, node == nodes - 1 ? UIPreviewShape.Octagon : UIPreviewShape.Diamond, nodeColor, node == current ? 1.35f : 1.0f);
                }
            }
            else
            {
                // Card: kicker (ACT II), big centred title, divider, then the body (credits use one line per \n).
                DrawText(spriteBatch, font, menu.Kicker, new Vector2(panel.Center.X, panel.Y + 36), new Color(130, 192, 222), .9f, TextAlignment.Center);
                DrawWrappedText(spriteBatch, font, menu.Title, new Rectangle(panel.X + 40, panel.Y + (string.IsNullOrEmpty(menu.Kicker) ? 44 : 62), panel.Width - 80, 96), new Color(255, 213, 116), 1.9f);
                spriteBatch.Draw(_pixel, new Rectangle(panel.Center.X - 120, panel.Y + 158, 240, 1), new Color(119, 190, 219));
                DrawWrappedText(spriteBatch, font, body, new Rectangle(panel.X + 60, panel.Y + 178, panel.Width - 120, panel.Height - 192), new Color(218, 232, 245), 1.0f);
            }
            bool routeChoice = menu.Entries.Length > 1;
            for (int i = 0; i < Math.Max(1, menu.Entries.Length); i++)
            {
                var launch = UIMenuGeometry.StoryButton(menu.Entries.Length, i);
                bool hover = launch.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
                bool selected = menu.SelectedIndex == i;
                DrawPanel(spriteBatch, launch, hover || selected ? new Color(48, 100, 119) : new Color(31, 66, 83), hover || selected ? new Color(225, 252, 255) : new Color(137, 214, 237));
                if (hover || selected) spriteBatch.Draw(_pixel, new Rectangle(launch.X, launch.Y, 4, launch.Height), new Color(225, 252, 255));
                if (i < menu.Entries.Length)
                    DrawText(spriteBatch, font, menu.Entries[i], new Vector2(launch.Center.X, launch.Y + 13), Color.White, routeChoice ? 1.0f : 1.35f, TextAlignment.Center);
            }
            DrawMenuHints(spriteBatch, font, menu, routeChoice
                ? new[] { UIKeyHints.Horizontal("CHOOSE"), UIKeyHints.Confirm("CONFIRM"), UIKeyHints.Back() }
                : new[] { UIKeyHints.Confirm("CONTINUE"), UIKeyHints.Back() });
        }

        /// <summary>Sectioned list with completion ticks (see UISelectionMenuComponent.UseMissionSelectLayout).</summary>
        private void DrawMissionSelectLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            spriteBatch.Draw(_pixel, b, new Color(11, 14, 25, 248));
            DrawText(spriteBatch, font, menu.Title, new Vector2(b.X + 80, b.Y + 30), SettingsMuted, .78f);
            if (!string.IsNullOrEmpty(menu.StatusText))
            {
                DrawText(spriteBatch, font, menu.StatusText, new Vector2(b.Right - 80, b.Y + 24), new Color(255, 215, 115), 1.2f, TextAlignment.Right);
                DrawText(spriteBatch, font, "SKILL POINTS", new Vector2(b.Right - 80 - UIFonts.Measure(font, menu.StatusText, 1.2f).X - 12, b.Y + 31), SettingsMuted, .72f, TextAlignment.Right);
            }
            // Act header: ACT III (small) over the act name, page arrows either side when there is a page that way.
            DrawText(spriteBatch, font, menu.Kicker, new Vector2(b.Center.X, b.Y + 50), new Color(130, 192, 222), .8f, TextAlignment.Center);
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(b.Center.X, b.Y + 70), new Color(255, 213, 116), 1.5f, TextAlignment.Center);
            for (int dir = -1; dir <= 1; dir += 2)
            {
                bool available = (menu.ScrollOffset & (dir < 0 ? 1 : 2)) != 0;
                if (!available) continue;
                var arrow = UIMenuGeometry.MissionPageArrow(b, dir);
                bool hover = arrow.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
                DrawPanel(spriteBatch, arrow, hover ? new Color(42, 65, 96, 250) : new Color(20, 26, 40, 230), hover ? new Color(137, 218, 255) : new Color(70, 84, 108));
                DrawArrowGlyph(spriteBatch, arrow.Center.ToVector2(), new Vector2(dir, 0f), 7f, new Color(200, 225, 245));
            }

            int count = menu.Entries?.Length ?? 0;
            for (int i = 0; i < count; i++)
            {
                var row = UIMenuGeometry.MissionRow(b, i);
                bool selected = i == menu.SelectedIndex;
                bool locked = menu.SettingDisabled != null && i < menu.SettingDisabled.Length && menu.SettingDisabled[i];
                bool done = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length && menu.EntryCurrentRanks[i] > 0;
                DrawPanel(spriteBatch, row, selected ? new Color(30, 40, 60, 245) : new Color(19, 23, 34, 225), selected ? (locked ? new Color(90, 96, 112) : new Color(120, 160, 205)) : new Color(42, 50, 66));
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 4, row.Height), locked ? new Color(90, 96, 112) : SettingsAccent);
                // Number tile: ticked when cleared.
                var tile = new Rectangle(row.X + 14, row.Y + 10, 36, 36);
                DrawPanel(spriteBatch, tile, new Color(12, 16, 25), done ? new Color(117, 240, 160) * .8f : locked ? new Color(56, 62, 76) : new Color(96, 124, 160));
                string number = menu.EntryKickers != null && i < menu.EntryKickers.Length ? menu.EntryKickers[i] : (i + 1).ToString("00");
                DrawText(spriteBatch, font, number, new Vector2(tile.Center.X, tile.Y + 9), locked ? new Color(90, 98, 116) : done ? new Color(170, 240, 200) : Color.White, .8f, TextAlignment.Center);
                Color label = locked ? new Color(90, 98, 116) : selected ? Color.White : new Color(205, 216, 232);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 64, row.Y + 10), label, 1.0f);
                string value = menu.SettingValueLabels != null && i < menu.SettingValueLabels.Length ? menu.SettingValueLabels[i] : string.Empty;
                string status = locked ? "LOCKED" : done ? "CLEARED" : "NOT CLEARED";
                DrawText(spriteBatch, font, status, new Vector2(row.X + 64, row.Y + 33), locked ? new Color(80, 88, 104) : done ? new Color(117, 220, 160) : SettingsMuted, .68f);
                // Right side: best time over the SP bonus pips.
                if (!locked)
                {
                    bool fresh = value == "NEW";
                    DrawText(spriteBatch, font, fresh ? "NEW" : value, new Vector2(row.Right - 16, row.Y + 9), fresh ? new Color(255, 215, 115) : new Color(220, 232, 245), .86f, TextAlignment.Right);
                    int maxSp = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? menu.EntryMaxRanks[i] : 0;
                    int sp = menu.EntryCosts != null && i < menu.EntryCosts.Length ? menu.EntryCosts[i] : 0;
                    for (int p = 0; p < maxSp; p++)
                    {
                        var pip = new Rectangle(row.Right - 16 - (maxSp - p) * 14 + 4, row.Y + 36, 10, 8);
                        spriteBatch.Draw(_pixel, pip, p < sp ? new Color(255, 215, 115) : new Color(48, 56, 72));
                    }
                }
            }
            if (!string.IsNullOrEmpty(menu.Footnote) && count > 0)
                DrawText(spriteBatch, font, menu.Footnote, new Vector2(UIMenuGeometry.MissionRow(b, 0).X + 2, UIMenuGeometry.MissionRow(b, count - 1).Bottom + 12), SettingsMuted, .72f);

            // Preview of the selected mission: number, name, status, briefing, best time and SP bonuses.
            var panel = UIMenuGeometry.MissionPreview(b);
            DrawPanel(spriteBatch, panel, new Color(18, 26, 40, 240), new Color(70, 110, 150));
            int sel = Math.Clamp(menu.SelectedIndex, 0, Math.Max(0, count - 1));
            if (count > 0)
            {
                bool locked = menu.SettingDisabled != null && sel < menu.SettingDisabled.Length && menu.SettingDisabled[sel];
                string number = menu.EntryKickers != null && sel < menu.EntryKickers.Length ? menu.EntryKickers[sel] : string.Empty;
                DrawText(spriteBatch, font, string.IsNullOrEmpty(number) ? string.Empty : "MISSION " + number, new Vector2(panel.X + 28, panel.Y + 24), new Color(130, 192, 222), .8f);
                DrawFittedText(spriteBatch, font, menu.Entries[sel], new Vector2(panel.X + 28, panel.Y + 44), panel.Width - 56, locked ? new Color(120, 128, 146) : new Color(255, 213, 116), 1.6f);
                spriteBatch.Draw(_pixel, new Rectangle(panel.X + 28, panel.Y + 88, 100, 1), new Color(119, 190, 219) * .7f);
                if (menu.Details != null && sel < menu.Details.Length)
                    DrawWrappedTextLeft(spriteBatch, font, menu.Details[sel], new Rectangle(panel.X + 28, panel.Y + 104, panel.Width - 56, 170), new Color(208, 220, 236), .88f);
                if (!locked)
                {
                    int statsY = panel.Bottom - 74;
                    spriteBatch.Draw(_pixel, new Rectangle(panel.X + 28, statsY - 10, panel.Width - 56, 1), new Color(48, 62, 84));
                    string value = menu.SettingValueLabels != null && sel < menu.SettingValueLabels.Length ? menu.SettingValueLabels[sel] : string.Empty;
                    DrawText(spriteBatch, font, "BEST TIME", new Vector2(panel.X + 28, statsY), SettingsMuted, .7f);
                    DrawText(spriteBatch, font, value == "NEW" ? "--:--" : value, new Vector2(panel.X + 28, statsY + 18), Color.White, 1.1f);
                    int maxSp = menu.EntryMaxRanks != null && sel < menu.EntryMaxRanks.Length ? menu.EntryMaxRanks[sel] : 0;
                    int sp = menu.EntryCosts != null && sel < menu.EntryCosts.Length ? menu.EntryCosts[sel] : 0;
                    DrawText(spriteBatch, font, "SP BONUSES", new Vector2(panel.X + 220, statsY), SettingsMuted, .7f);
                    for (int p = 0; p < maxSp; p++)
                        DrawPanel(spriteBatch, new Rectangle(panel.X + 220 + p * 30, statsY + 22, 24, 14), p < sp ? new Color(255, 215, 115) : new Color(40, 48, 64), p < sp ? Color.White : new Color(80, 92, 112));
                    DrawText(spriteBatch, font, $"{sp} / {maxSp}", new Vector2(panel.X + 220 + maxSp * 30 + 6, statsY + 20), new Color(255, 215, 115), .8f);
                }
            }
            DrawMenuHints(spriteBatch, font, menu, UIKeyHints.Vertical("SELECT"), UIKeyHints.Confirm("BRIEFING"), UIKeyHints.Back());
        }

        private void DrawTick(SpriteBatch spriteBatch, Rectangle box, Color color)
        {
            // Two short strokes drawn as rotated pixels (the font has no check mark).
            var a = new Vector2(box.X + 3, box.Y + 8);
            var b = new Vector2(box.X + 7, box.Bottom - 3);
            var c = new Vector2(box.Right - 2, box.Y + 3);
            DrawSegment(spriteBatch, a, b, color, 2.5f);
            DrawSegment(spriteBatch, b, c, color, 2.5f);
        }

        private void DrawSegment(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color, float thickness)
        {
            Vector2 delta = to - from;
            spriteBatch.Draw(_pixel, from, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }

        private void DrawShopLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            if (menu.LayoutVariant > 0) { DrawShopVariant(spriteBatch, font, menu); return; }
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, "SHOP", new Vector2(menu.Bounds.X + 72, menu.Bounds.Y + 46), new Color(242, 222, 157), 2.5f);
            DrawCurrency(spriteBatch, font, new Vector2(menu.Bounds.X + 74, menu.Bounds.Y + 104), menu.Title, TextAlignment.Left, .82f);
            int rowHeight = 86;
            int visibleRows = Math.Min(5, menu.Entries.Length);
            int first = Math.Clamp(menu.ScrollOffset, 0, Math.Max(0, menu.Entries.Length - visibleRows));
            for (int local = 0; local < visibleRows; local++)
            {
                int i = first + local;
                if (i >= menu.Entries.Length) break;
                var row = UIMenuGeometry.ShopRow(menu.Bounds, local);
                bool selected = i == menu.SelectedIndex;
                Color accent = menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White;
                DrawPanel(spriteBatch, row, selected ? new Color(43, 61, 90, 250) : new Color(23, 26, 37, 244), selected ? new Color(210, 238, 255) : new Color(82, 91, 108));
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 4, row.Height), new Color(210, 238, 255));
                if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length)
                    DrawPreviewShape(spriteBatch, new Vector2(row.X + 42, row.Center.Y), menu.EntryPreviewShapes[i], accent, 1.8f);
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 88, row.Y + 15), selected ? Color.White : new Color(221, 226, 235), .95f);
                if (menu.Details != null && i < menu.Details.Length)
                    DrawWrappedTextLeft(spriteBatch, font, menu.Details[i], new Rectangle(row.X + 88, row.Y + 42, 420, 38), new Color(177, 186, 202), .7f);
                int ownedRank = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length ? menu.EntryCurrentRanks[i] : 0;
                int maxRank = menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? Math.Max(1, menu.EntryMaxRanks[i]) : 1;
                string cost = $"{(menu.EntryCosts != null && i < menu.EntryCosts.Length ? menu.EntryCosts[i] : 0)} CORE";
                if (maxRank > 1)
                {
                    // Ranked: pips under the price of the next rank (MAX once every rank is bought).
                    if (ownedRank >= maxRank) DrawBadge(spriteBatch, font, new Vector2(row.Right - 20, row.Y + 16), "MAX", TextAlignment.Right);
                    else DrawCurrency(spriteBatch, font, new Vector2(row.Right - 20, row.Y + 14), cost, TextAlignment.Right, .9f);
                    int pipsWidth = maxRank * 26 + (maxRank - 1) * 8;
                    DrawRankPips(spriteBatch, font, menu, i, new Point(row.Right - 20 - pipsWidth / 2, row.Y + 58), 26, 10, 8, accent);
                }
                else if (ownedRank > 0) DrawBadge(spriteBatch, font, new Vector2(row.Right - 20, row.Y + 16), "OWNED", TextAlignment.Right);
                else DrawCurrency(spriteBatch, font, new Vector2(row.Right - 20, row.Y + 14), cost, TextAlignment.Right, .9f);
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
            DrawBackButton(spriteBatch, font, UIMenuGeometry.BackButton(menu.Bounds), menu.SelectedIndex == 999);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.X + 72, menu.Bounds.Bottom - 54), TextAlignment.Left);
        }

        /// <summary>BACK with its key on a keycap.</summary>
        private void DrawBackButton(SpriteBatch spriteBatch, SpriteFont font, Rectangle rect, bool selected)
        {
            bool hot = selected || rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));
            DrawPanel(spriteBatch, rect, hot ? new Color(48, 70, 100, 250) : new Color(24, 28, 38, 240), hot ? new Color(137, 218, 255) : new Color(85, 96, 114));
            float cap = KeycapWidth(font, UIKeyHints.BackKey, 18);
            float label = UIFonts.Measure(font, "BACK", .86f).X;
            float x = rect.Center.X - (cap + 8 + label) / 2f;
            DrawKeycapAt(spriteBatch, font, new Vector2(x, rect.Center.Y - 9), UIKeyHints.BackKey, 18, TextAlignment.Left);
            DrawText(spriteBatch, font, "BACK", new Vector2(x + cap + 8, rect.Center.Y - (font?.LineSpacing ?? 16) * .86f / 2f), hot ? Color.White : new Color(200, 212, 230), .86f);
        }

        private void DrawPauseLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(8, 10, 16, 215));
            var box = new Rectangle(menu.Bounds.Center.X - 190, menu.Bounds.Center.Y - 170, 380, 340);
            DrawPanel(spriteBatch, box, new Color(18, 22, 32, 250), new Color(110, 140, 180));
            DrawText(spriteBatch, font, "PAUSED", new Vector2(box.Center.X, box.Y + 30), new Color(225, 238, 255), 1.6f, TextAlignment.Center);

            string[] options = { "RESUME", "SETTINGS", "MAIN MENU" };
            for (int i = 0; i < options.Length; i++)
            {
                var btnRect = UIMenuGeometry.PauseButton(menu.Bounds, i);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, btnRect, selected ? new Color(42, 65, 96, 250) : new Color(26, 31, 44, 240), selected ? new Color(137, 218, 255) : new Color(75, 88, 108));
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(btnRect.X, btnRect.Y, 4, btnRect.Height), new Color(137, 218, 255));
                DrawText(spriteBatch, font, options[i], new Vector2(btnRect.Center.X, btnRect.Y + 14), selected ? Color.White : new Color(205, 216, 232), .95f, TextAlignment.Center);
            }
            DrawHintRow(spriteBatch, font, new[] { UIKeyHints.Confirm("SELECT"), new UIKeyHint(UIKeyHints.Gamepad ? "START" : "ESC", "RESUME") }, new Vector2(box.Center.X, box.Bottom - 34), TextAlignment.Center);
        }

        private void DrawResultsLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(10, 11, 20, 246));
            var box = new Rectangle(menu.Bounds.Center.X - 320, menu.Bounds.Center.Y - 250, 640, 500);
            DrawPanel(spriteBatch, box, new Color(17, 21, 31, 252), new Color(115, 165, 215));

            // DEBRIEF (small) / MISSION COMPLETE (big) / MISSION 06 · DARK SECTOR (the mission).
            DrawText(spriteBatch, font, "DEBRIEF", new Vector2(box.Center.X, box.Y + 20), SettingsMuted, .76f, TextAlignment.Center);
            DrawText(spriteBatch, font, menu.Title, new Vector2(box.Center.X, box.Y + 38), new Color(245, 225, 145), 1.65f, TextAlignment.Center);
            string mission = string.IsNullOrEmpty(menu.Kicker) ? menu.MissionDebriefName : $"{menu.Kicker}  \u00B7  {menu.MissionDebriefName}";
            DrawText(spriteBatch, font, mission, new Vector2(box.Center.X, box.Y + 80), new Color(137, 218, 255), 1.0f, TextAlignment.Center);

            int panelY = box.Y + 118;
            int rowH = 42;
            int minutes = (int)(menu.MissionDebriefTime / 60f);
            int seconds = (int)(menu.MissionDebriefTime % 60f);

            string[] labels = { "OPERATIONAL TIME", "THREATS NEUTRALIZED", "SHIPS REMAINING", "SKILL POINTS EARNED" };
            int startShips = menu.EntryMaxRanks != null && menu.EntryMaxRanks.Length > 0 && menu.EntryMaxRanks[0] > 0 ? menu.EntryMaxRanks[0] : 3;
            string time = $"{minutes:D2}:{seconds:D2}";
            string[] values = { time, $"{menu.MissionDebriefKills}", $"{menu.MissionDebriefShips} / {startShips}", $"+{menu.MissionDebriefSP} SP" };
            Color[] valColors = { Color.White, Color.White, menu.MissionDebriefShips >= startShips ? new Color(117, 240, 160) : Color.White, new Color(255, 215, 115) };

            for (int i = 0; i < labels.Length; i++)
            {
                var rowRect = new Rectangle(box.X + 45, panelY + i * rowH, box.Width - 90, 36);
                DrawPanel(spriteBatch, rowRect, new Color(24, 29, 42, 220), new Color(60, 72, 92));
                DrawText(spriteBatch, font, labels[i], new Vector2(rowRect.X + 16, rowRect.Y + 10), new Color(180, 195, 215), .78f);
                DrawText(spriteBatch, font, values[i], new Vector2(rowRect.Right - 16, rowRect.Y + 8), valColors[i], .95f, TextAlignment.Right);
                if (i == 0 && !string.IsNullOrEmpty(menu.SideDetails))
                    DrawText(spriteBatch, font, menu.SideDetails, new Vector2(rowRect.Right - 16 - UIFonts.Measure(font, values[i], .95f).X - 14, rowRect.Y + 11), SettingsMuted, .7f, TextAlignment.Right);
            }

            // SP bonuses: one chip per bonus (hit, missed, or earned on an earlier clear).
            string breakdown = !string.IsNullOrEmpty(menu.Footnote) ? menu.Footnote
                : "CLEAR  +1 SP" + (menu.MissionDebriefShips >= startShips ? "|NO SHIP LOST  +1 SP" : string.Empty);
            var chips = breakdown.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(c => c.Trim()).ToArray();
            var breakdownRect = new Rectangle(box.X + 45, panelY + 4 * rowH + 8, box.Width - 90, 62);
            // Chips flow onto a second row when they do not fit (long par times, "EARNED BEFORE").
            var chipRects = new Rectangle[chips.Length];
            float chipX = breakdownRect.X + 16;
            int chipY = breakdownRect.Y + 30;
            for (int c = 0; c < chips.Length; c++)
            {
                float w = UIFonts.Measure(font, chips[c], .72f).X + 16;
                if (c > 0 && chipX + w > breakdownRect.Right - 16) { chipX = breakdownRect.X + 16; chipY += 26; }
                chipRects[c] = new Rectangle((int)chipX, chipY, (int)w, 20);
                chipX += w + 10;
            }
            breakdownRect.Height = chipY + 20 + 12 - breakdownRect.Y;
            DrawPanel(spriteBatch, breakdownRect, new Color(18, 22, 33, 240), new Color(75, 95, 125));
            DrawText(spriteBatch, font, "SP BONUSES", new Vector2(breakdownRect.X + 16, breakdownRect.Y + 8), SettingsMuted, .7f);
            for (int c = 0; c < chips.Length; c++)
            {
                string chip = chips[c];
                Color color = chip.EndsWith("+1 SP") ? new Color(255, 215, 115) : chip.EndsWith("EARNED BEFORE") ? new Color(126, 225, 246) : new Color(138, 146, 164);
                var r = chipRects[c];
                spriteBatch.Draw(_pixel, r, color * .14f);
                DrawOutline(spriteBatch, r, color * .7f, 1);
                DrawText(spriteBatch, font, chip, new Vector2(r.X + 8, r.Y + 2), color, .72f);
            }

            // Continue button
            var continueBtn = UIMenuGeometry.ResultsContinue(menu.Bounds);
            bool selected = menu.SelectedIndex == 0;
            DrawPanel(spriteBatch, continueBtn, selected ? new Color(45, 75, 115, 255) : new Color(26, 32, 46, 245), selected ? new Color(140, 225, 255) : new Color(85, 105, 130));
            DrawText(spriteBatch, font, menu.Entries != null && menu.Entries.Length > 0 ? menu.Entries[0] : "CONTINUE", new Vector2(continueBtn.Center.X, continueBtn.Y + 11), selected ? Color.White : new Color(210, 225, 242), .95f, TextAlignment.Center);
            DrawKeycapAt(spriteBatch, font, new Vector2(continueBtn.Right - 12, continueBtn.Y + 12), UIKeyHints.ConfirmKey, 18, TextAlignment.Right);
        }

        private void DrawFirmwareLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(11, 10, 20, 246));

            DrawText(spriteBatch, font, "FIRMWARE UPDATER", new Vector2(menu.Bounds.X + 80, menu.Bounds.Y + 45), new Color(225, 238, 255), 2.2f);
            DrawText(spriteBatch, font, "HARDWARE UPGRADES  \u00B7  1 SP PER LEVEL", new Vector2(menu.Bounds.X + 82, menu.Bounds.Y + 92), new Color(135, 160, 190), .76f);
            DrawText(spriteBatch, font, $"{menu.StorySP}", new Vector2(menu.Bounds.Right - 95, menu.Bounds.Y + 48), new Color(255, 215, 115), 1.5f, TextAlignment.Right);
            DrawText(spriteBatch, font, "SKILL POINTS", new Vector2(menu.Bounds.Right - 95 - UIFonts.Measure(font, $"{menu.StorySP}", 1.5f).X - 12, menu.Bounds.Y + 58), SettingsMuted, .72f, TextAlignment.Right);

            string[] titles = { "SHIP HULL", "PRIMARY WEAPON", "ABILITY UNIT" };
            string[] subtitles = { "INTEGRITY AND DRIVE", "WEAPONS FIRMWARE", "RECHARGE AND OVERDRIVE" };
            UIPreviewShape[] shapes = { UIPreviewShape.RoundedSquare, UIPreviewShape.Hexagon, UIPreviewShape.Diamond };
            Color[] glyphColors = { Color.White, new Color(255, 214, 114), new Color(126, 225, 246) };
            int[] levels = { menu.HullLevel, menu.PrimaryLevel, menu.AbilityLevel };

            for (int i = 0; i < 3; i++)
            {
                var card = UIMenuGeometry.FirmwareCard(menu.Bounds, i);
                bool selected = i == menu.SelectedIndex;
                DrawPanel(spriteBatch, card, selected ? new Color(36, 54, 80, 250) : new Color(20, 24, 35, 240), selected ? new Color(137, 218, 255) : new Color(75, 86, 104));
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(card.X, card.Y, 4, card.Height), new Color(137, 218, 255));

                var iconBox = new Rectangle(card.X + 22, card.Y + 16, 88, 88);
                DrawPanel(spriteBatch, iconBox, new Color(14, 17, 26, 250), new Color(60, 72, 90));
                DrawPreviewShape(spriteBatch, new Vector2(iconBox.Center.X, iconBox.Center.Y), shapes[i], glyphColors[i], 2.2f);

                int curLv = levels[i];
                int nextLv = Math.Min(3, curLv + 1);
                DrawText(spriteBatch, font, titles[i], new Vector2(card.X + 130, card.Y + 16), selected ? Color.White : new Color(220, 230, 245), 1.05f);
                DrawText(spriteBatch, font, subtitles[i], new Vector2(card.X + 132 + UIFonts.Measure(font, titles[i], 1.05f).X + 12, card.Y + 21), SettingsMuted, .72f);
                // Level: LV 1 > LV 2 with a drawn arrow (or MAX), then pips.
                Color levelColor = curLv >= 3 ? new Color(126, 225, 246) : new Color(255, 215, 115);
                if (curLv >= 3) DrawText(spriteBatch, font, "LV 3  MAX", new Vector2(card.X + 130, card.Y + 44), levelColor, .82f);
                else
                {
                    DrawText(spriteBatch, font, $"LV {curLv}", new Vector2(card.X + 130, card.Y + 44), new Color(200, 210, 225), .82f);
                    float ax = card.X + 130 + UIFonts.Measure(font, $"LV {curLv}", .82f).X + 14;
                    DrawArrowGlyph(spriteBatch, new Vector2(ax, card.Y + 52), Vector2.UnitX, 5f, levelColor);
                    DrawText(spriteBatch, font, $"LV {nextLv}", new Vector2(ax + 12, card.Y + 44), levelColor, .82f);
                }
                for (int p = 0; p < 3; p++)
                {
                    var pip = new Rectangle(card.X + 130 + p * 34, card.Y + 74, 28, 12);
                    DrawPanel(spriteBatch, pip, p < curLv ? glyphColors[i] : new Color(42, 48, 62), p < curLv ? Color.White : new Color(80, 90, 105));
                }

                // Stat changes: label, current value, next value (one column each, no inline separators).
                (string label, string now, string next)[] stats = i switch
                {
                    0 => new[] { ("HULL", $"{6 + curLv * 2} HP", $"{6 + nextLv * 2} HP"), ("THRUST", $"{155 + curLv * 6}", $"{155 + nextLv * 6}") },
                    1 => new[] { ("DAMAGE", $"+{curLv * 20}%", $"+{nextLv * 20}%"), ("FIRE RATE", $"+{curLv * 15}%", $"+{nextLv * 15}%") },
                    _ => new[] { ("RECHARGE", $"-{curLv * 15}%", $"-{nextLv * 15}%"), ("BURST FORCE", $"+{curLv * 20}%", $"+{nextLv * 20}%") }
                };
                for (int st = 0; st < stats.Length; st++)
                {
                    float sx = card.X + 290 + st * 230, sy = card.Y + 46;
                    DrawText(spriteBatch, font, stats[st].label, new Vector2(sx, sy), SettingsMuted, .7f);
                    DrawText(spriteBatch, font, stats[st].now, new Vector2(sx, sy + 18), new Color(210, 222, 238), .86f);
                    if (curLv < 3)
                    {
                        float nx = sx + UIFonts.Measure(font, stats[st].now, .86f).X + 14;
                        DrawArrowGlyph(spriteBatch, new Vector2(nx, sy + 26), Vector2.UnitX, 4.5f, new Color(255, 215, 115));
                        DrawText(spriteBatch, font, stats[st].next, new Vector2(nx + 11, sy + 18), new Color(255, 215, 115), .86f);
                    }
                }

                var actionBtn = new Rectangle(card.Right - 200, card.Center.Y - 24, 175, 48);
                bool canUpgrade = curLv < 3 && menu.StorySP >= 1;
                Color btnBorder = curLv >= 3 ? new Color(65, 75, 90) : canUpgrade ? new Color(255, 215, 115) : new Color(100, 110, 125);
                DrawPanel(spriteBatch, actionBtn, selected ? new Color(45, 70, 100, 255) : new Color(24, 30, 42, 240), btnBorder);
                string btnText = curLv >= 3 ? "MAXED" : canUpgrade ? "UPGRADE  1 SP" : "NEED 1 SP";
                Color btnColor = curLv >= 3 ? new Color(130, 145, 165) : canUpgrade ? new Color(255, 230, 150) : new Color(160, 170, 185);
                if (selected && canUpgrade)
                {
                    float cap = KeycapWidth(font, UIKeyHints.ConfirmKey, 18);
                    float w = cap + 8 + UIFonts.Measure(font, btnText, .76f).X;
                    float x = actionBtn.Center.X - w / 2f;
                    DrawKeycapAt(spriteBatch, font, new Vector2(x, actionBtn.Center.Y - 9), UIKeyHints.ConfirmKey, 18, TextAlignment.Left);
                    DrawText(spriteBatch, font, btnText, new Vector2(x + cap + 8, actionBtn.Center.Y - (font?.LineSpacing ?? 16) * .76f / 2f), btnColor, .76f);
                }
                else DrawText(spriteBatch, font, btnText, new Vector2(actionBtn.Center.X, actionBtn.Center.Y - (font?.LineSpacing ?? 16) * .76f / 2f), btnColor, .76f, TextAlignment.Center);
            }

            DrawBackButton(spriteBatch, font, UIMenuGeometry.StoryBackButton(menu.Bounds), menu.SelectedIndex == 999);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.X + 80, menu.Bounds.Bottom - 52), TextAlignment.Left);
        }

        private void DrawPrinterLayout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(10, 10, 19, 246));

            DrawText(spriteBatch, font, "UNIT PRINTER", new Vector2(menu.Bounds.X + 70, menu.Bounds.Y + 34), new Color(225, 238, 255), 2.2f);
            DrawText(spriteBatch, font, $"{menu.StorySP}", new Vector2(menu.Bounds.Right - 85, menu.Bounds.Y + 38), new Color(255, 215, 115), 1.5f, TextAlignment.Right);
            DrawText(spriteBatch, font, "SKILL POINTS", new Vector2(menu.Bounds.Right - 85 - UIFonts.Measure(font, $"{menu.StorySP}", 1.5f).X - 12, menu.Bounds.Y + 48), SettingsMuted, .72f, TextAlignment.Right);

            string[] tabNames = { "WEAPONS", "ABILITIES", "ATTACHMENTS" };
            for (int t = 0; t < 3; t++)
            {
                var tabRect = UIMenuGeometry.PrinterTab(menu.Bounds, t);
                bool activeTab = t == menu.PrinterTab;
                DrawPanel(spriteBatch, tabRect, activeTab ? new Color(38, 62, 92, 255) : new Color(18, 22, 32, 230), activeTab ? new Color(137, 218, 255) : new Color(65, 75, 90));
                if (activeTab) spriteBatch.Draw(_pixel, new Rectangle(tabRect.X, tabRect.Bottom - 3, tabRect.Width, 3), new Color(137, 218, 255));
                DrawText(spriteBatch, font, tabNames[t], new Vector2(tabRect.Center.X, tabRect.Y + 8), activeTab ? Color.White : new Color(165, 180, 200), .8f, TextAlignment.Center);
            }

            // Module cards (scrolls by rows: ScrollOffset is the first visible row).
            int gridY = UIMenuGeometry.PrinterTab(menu.Bounds, 0).Bottom + 14;
            int itemCount = menu.Entries != null ? menu.Entries.Length : 0;
            int firstRow = UIMenuGeometry.PrinterFirstRow(menu.SelectedIndex, itemCount, menu.ScrollOffset);
            int totalRows = (itemCount + UIMenuGeometry.PrinterColumns - 1) / UIMenuGeometry.PrinterColumns;
            var moreColor = new Color(140, 160, 185);
            if (firstRow > 0)
            {
                DrawArrowGlyph(spriteBatch, new Vector2(menu.Bounds.X + 70 + 240, gridY - 6), -Vector2.UnitY, 5f, moreColor);
                DrawText(spriteBatch, font, "MORE", new Vector2(menu.Bounds.X + 70 + 252, gridY - 14), moreColor, .68f);
            }
            if (firstRow + UIMenuGeometry.PrinterVisibleRows < totalRows)
            {
                float y = gridY + UIMenuGeometry.PrinterVisibleRows * 107 + 8;
                DrawArrowGlyph(spriteBatch, new Vector2(menu.Bounds.X + 70 + 240, y), Vector2.UnitY, 5f, moreColor);
                DrawText(spriteBatch, font, "MORE", new Vector2(menu.Bounds.X + 70 + 252, y - 8), moreColor, .68f);
            }
            for (int i = 0; i < itemCount; i++)
            {
                if (!UIMenuGeometry.PrinterCardVisible(i, firstRow)) continue;
                var card = UIMenuGeometry.PrinterCard(menu.Bounds, i, firstRow);
                bool selected = i == menu.SelectedIndex;
                bool isUnlocked = menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length && menu.EntryCurrentRanks[i] > 0;
                bool locked = menu.Entries[i] == "LOCKED";
                DrawPanel(spriteBatch, card, selected ? new Color(42, 65, 98, 250) : new Color(22, 26, 38, 235), selected ? new Color(137, 218, 255) : new Color(75, 86, 104));

                if (menu.EntryPreviewShapes != null && i < menu.EntryPreviewShapes.Length)
                    DrawPreviewShape(spriteBatch, new Vector2(card.Center.X, card.Y + 28), menu.EntryPreviewShapes[i], locked ? new Color(70, 78, 92) : menu.EntryPreviewColors != null && i < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[i] : Color.White, 1.4f);
                DrawFittedText(spriteBatch, font, menu.Entries[i], new Vector2(card.Center.X, card.Y + 50), card.Width - 12, locked ? new Color(110, 118, 134) : selected ? Color.White : new Color(215, 225, 240), .76f, TextAlignment.Center);
                string badge = menu.EntryBadges != null && i < menu.EntryBadges.Length && !string.IsNullOrEmpty(menu.EntryBadges[i]) ? menu.EntryBadges[i]
                    : locked ? "LOCKED" : isUnlocked ? "PRINTED" : "1 SP";
                DrawBadge(spriteBatch, font, new Vector2(card.Center.X, card.Y + 72), badge, TextAlignment.Center);
            }

            var inspector = UIMenuGeometry.PrinterInspector(menu.Bounds);
            DrawPanel(spriteBatch, inspector, new Color(18, 22, 33, 245), new Color(85, 115, 150));
            if (menu.SelectedIndex >= 0 && menu.SelectedIndex < itemCount)
            {
                int sel = menu.SelectedIndex;
                bool isUnlocked = menu.EntryCurrentRanks != null && sel < menu.EntryCurrentRanks.Length && menu.EntryCurrentRanks[sel] > 0;
                bool locked = menu.Entries[sel] == "LOCKED";

                var previewBox = new Rectangle(inspector.X + 24, inspector.Y + 24, 80, 80);
                DrawPanel(spriteBatch, previewBox, new Color(12, 15, 24, 250), new Color(70, 85, 105));
                if (menu.EntryPreviewShapes != null && sel < menu.EntryPreviewShapes.Length)
                    DrawPreviewShape(spriteBatch, new Vector2(previewBox.Center.X, previewBox.Center.Y), menu.EntryPreviewShapes[sel], locked ? new Color(70, 78, 92) : menu.EntryPreviewColors != null && sel < menu.EntryPreviewColors.Length ? menu.EntryPreviewColors[sel] : Color.White, 2.2f);

                DrawFittedText(spriteBatch, font, menu.Entries[sel], new Vector2(inspector.X + 120, inspector.Y + 30), inspector.Width - 140, Color.White, 1.2f);
                DrawText(spriteBatch, font, "STATUS", new Vector2(inspector.X + 120, inspector.Y + 66), SettingsMuted, .7f);
                string selBadge = menu.EntryBadges != null && sel < menu.EntryBadges.Length ? menu.EntryBadges[sel] : null;
                bool equipped = isUnlocked && selBadge == "EQUIPPED";
                string status = locked ? "BLUEPRINT MISSING" : equipped ? "EQUIPPED" : isUnlocked ? "PRINTED AND READY" : "BLUEPRINT FOUND, NOT PRINTED";
                DrawText(spriteBatch, font, status, new Vector2(inspector.X + 120 + UIFonts.Measure(font, "STATUS", .7f).X + 10, inspector.Y + 65), locked ? new Color(140, 148, 166) : isUnlocked ? new Color(126, 225, 246) : new Color(255, 215, 115), .74f);

                spriteBatch.Draw(_pixel, new Rectangle(inspector.X + 24, inspector.Y + 120, inspector.Width - 48, 1), new Color(48, 62, 84));
                if (menu.Details != null && sel < menu.Details.Length)
                    DrawWrappedTextLeft(spriteBatch, font, menu.Details[sel], new Rectangle(inspector.X + 24, inspector.Y + 134, inspector.Width - 48, 180), new Color(190, 205, 225), .82f);

                var printBtn = UIMenuGeometry.PrinterAction(menu.Bounds);
                bool canPrint = !isUnlocked && !locked && menu.StorySP >= 1;
                DrawPanel(spriteBatch, printBtn, new Color(38, 62, 94, 250), isUnlocked ? new Color(126, 225, 246) : canPrint ? new Color(255, 215, 115) : new Color(75, 85, 100));
                string btnLabel = locked ? "NOT AVAILABLE YET" : equipped ? "EQUIPPED" : isUnlocked ? "EQUIP TO LOADOUT" : canPrint ? "PRINT MODULE  1 SP" : "NEED 1 SP";
                Color btnColor = equipped ? new Color(126, 225, 246) : isUnlocked ? new Color(160, 235, 255) : canPrint ? new Color(255, 235, 140) : new Color(140, 150, 165);
                bool actionable = (isUnlocked && !equipped) || canPrint;
                float cap = actionable ? KeycapWidth(font, UIKeyHints.ConfirmKey, 18) + 8 : 0f;
                float w = cap + UIFonts.Measure(font, btnLabel, .86f).X;
                float bx = printBtn.Center.X - w / 2f;
                if (actionable) DrawKeycapAt(spriteBatch, font, new Vector2(bx, printBtn.Center.Y - 9), UIKeyHints.ConfirmKey, 18, TextAlignment.Left);
                DrawText(spriteBatch, font, btnLabel, new Vector2(bx + cap, printBtn.Center.Y - (font?.LineSpacing ?? 16) * .86f / 2f), btnColor, .86f);
            }

            DrawBackButton(spriteBatch, font, UIMenuGeometry.StoryBackButton(menu.Bounds), menu.SelectedIndex == 999);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.X + 70, menu.Bounds.Bottom - 52), TextAlignment.Left);
        }

        private void DrawPanel(SpriteBatch spriteBatch, Rectangle bounds, Color fill, Color border)
        {
            spriteBatch.Draw(_pixel, bounds, fill);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 1), border);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Bottom - 1, bounds.Width, 1), border);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, 1, bounds.Height), border);
            spriteBatch.Draw(_pixel, new Rectangle(bounds.Right - 1, bounds.Y, 1, bounds.Height), border);
        }



        private static void DrawText(SpriteBatch spriteBatch, SpriteFont font, string text, Vector2 position, Color color, float scale, TextAlignment alignment = TextAlignment.Left)
        {
            if (font == null || string.IsNullOrEmpty(text))
                return;

            // Avoid coarse quarter-step quantization: it made small menu copy collapse to
            // a visibly tiny, inconsistent raster size.  Eighth steps keep text crisp while
            // preserving intended hierarchy.
            scale = TextScale(scale);
            if (alignment != TextAlignment.Left)
            {
                Vector2 size = UIFonts.Measure(font, text, scale);
                if (alignment == TextAlignment.Center)
                    position.X -= size.X / 2f;
                else if (alignment == TextAlignment.Right)
                    position.X -= size.X;
            }

            // Snap to whole output pixels (not virtual ones) so native-resolution text is not blurred by half pixels.
            float snap = Rendering.RenderResolution.Scale;
            position.X = (float)Math.Round(position.X * snap) / snap;
            position.Y = (float)Math.Round(position.Y * snap) / snap;
            UIFonts.DrawString(spriteBatch, font, text, position + new Vector2(1f, 1f), new Color((byte)0, (byte)0, (byte)0, (byte)color.A), scale);
            UIFonts.DrawString(spriteBatch, font, text, position, color, scale);
        }

        /// <summary>Left-aligned wrapped text (body copy in panels).</summary>
        private static void DrawWrappedTextLeft(SpriteBatch spriteBatch, SpriteFont font, string text, Rectangle bounds, Color color, float scale)
        {
            if (font == null) return;
            scale = TextScale(scale);
            float lineHeight = font.LineSpacing * scale + 3f;
            int maxLines = Math.Max(1, (int)((bounds.Height + 3f) / lineHeight));
            float y = bounds.Y;
            foreach (var line in WrapLines(font, text, bounds.Width, scale, maxLines)) { DrawText(spriteBatch, font, line, new Vector2(bounds.X, y), color, scale); y += lineHeight; }
        }

        /// <summary>Centred wrapped text that never leaves <paramref name="bounds"/>: as many lines as fit, the last one ellipsized.</summary>
        private static void DrawFittedLines(SpriteBatch spriteBatch, SpriteFont font, string text, Rectangle bounds, Color color, float scale)
        {
            if (font == null || string.IsNullOrWhiteSpace(text)) return;
            float lineHeight = font.LineSpacing * TextScale(scale) + 3f;
            int maxLines = UIMenuGeometry.LinesThatFit(bounds.Height, font.LineSpacing * TextScale(scale));
            if (maxLines < 1) return;
            float y = bounds.Y;
            foreach (var line in WrapLines(font, text, bounds.Width, scale, maxLines))
            {
                DrawText(spriteBatch, font, line, new Vector2(bounds.Center.X, y), color, scale, TextAlignment.Center);
                y += lineHeight;
            }
        }

        private static void DrawWrappedText(SpriteBatch spriteBatch, SpriteFont font, string text, Rectangle bounds, Color color, float scale)
        {
            if (font == null || string.IsNullOrWhiteSpace(text)) return;
            scale = TextScale(scale);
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
                if (!string.IsNullOrEmpty(line) && UIFonts.Measure(font, candidate, scale).X > bounds.Width)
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
