using System;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Settings with categories (round 2, 2026-12-27): category column, the focused category's rows with roomy value
    /// widgets, a description panel with an optional live preview. Geometry in UIMenuGeometry.SettingsTab*.
    /// </summary>
    public partial class UIOverlayPanelSystem
    {
        private static readonly Color SettingsRowFill = new Color(20, 24, 36, 228);
        private static readonly Color SettingsRowFillHot = new Color(32, 44, 66, 245);
        private static readonly Color SettingsRowEdge = new Color(46, 56, 76);
        private static readonly Color SettingsTrack = new Color(36, 44, 60);
        private static readonly Color SettingsText = new Color(208, 218, 234);
        private static readonly Color SettingsDisabled = new Color(100, 110, 128);

        private static bool Flag(bool[] values, int i) => values != null && i < values.Length && values[i];
        private static T At<T>(T[] values, int i, T fallback) => values != null && i >= 0 && i < values.Length ? values[i] : fallback;

        private void DrawCategorizedSettings(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var bounds = menu.Bounds;
            spriteBatch.Draw(_pixel, bounds, new Color(12, 11, 21, 248));
            int count = menu.Entries?.Length ?? 0;
            int categories = menu.SettingCategories.Length;
            int selected = Math.Clamp(menu.SelectedIndex, 0, Math.Max(0, count - 1));
            int current = UISettingsNavigation.CategoryOf(menu.SettingCategoryOf, selected);

            DrawText(spriteBatch, font, menu.Title, new Vector2(bounds.X + UIMenuGeometry.SettingsTabColumnX, bounds.Y + 34), new Color(225, 238, 255), 1.5f);

            // Category column, with the page keys above it.
            var first = UIMenuGeometry.SettingsCategory(bounds, 0);
            string prevKey = UIKeyHints.Gamepad ? "LB" : "Q", nextKey = UIKeyHints.Gamepad ? "RB" : "E";
            DrawKeycapAt(spriteBatch, font, new Vector2(first.X, first.Y - 30), prevKey, 20, TextAlignment.Left);
            DrawKeycapAt(spriteBatch, font, new Vector2(first.Right, first.Y - 30), nextKey, 20, TextAlignment.Right);
            DrawText(spriteBatch, font, "CATEGORY", new Vector2(first.Center.X, first.Y - 28), SettingsMuted, .7f, TextAlignment.Center);
            var pointer = UIScaling.MenuPointer(InputDevices.Mouse().Position);
            for (int c = 0; c < categories; c++)
            {
                var tab = UIMenuGeometry.SettingsCategory(bounds, c);
                bool on = c == current;
                bool hover = !on && tab.Contains(pointer);
                DrawPanel(spriteBatch, tab, on ? SettingsRowFillHot : hover ? new Color(26, 32, 48, 236) : new Color(16, 19, 30, 220), on ? new Color(120, 160, 205) : SettingsRowEdge);
                if (on)
                {
                    spriteBatch.Draw(_pixel, new Rectangle(tab.X, tab.Y, 4, tab.Height), SettingsAccent);
                    // A notch pointing at the rows.
                    for (int k = 0; k < 7; k++) spriteBatch.Draw(_pixel, new Rectangle(tab.Right, tab.Center.Y - 7 + k, 7 - Math.Abs(3 - k) * 2 + 1, 1), new Color(120, 160, 205));
                }
                DrawText(spriteBatch, font, menu.SettingCategories[c], new Vector2(tab.X + 20, tab.Y + 10), on ? Color.White : SettingsText, .95f);
                string detail = At(menu.SettingCategoryDetails, c, null);
                if (!string.IsNullOrEmpty(detail)) DrawFittedText(spriteBatch, font, detail, new Vector2(tab.X + 20, tab.Y + 36), tab.Width - 30, on ? new Color(170, 198, 228) : SettingsMuted, .7f);
            }

            // Rows of the open category.
            for (int i = 0; i < count; i++)
            {
                if (UISettingsNavigation.CategoryOf(menu.SettingCategoryOf, i) != current) continue;
                var row = UIMenuGeometry.SettingsTabRow(bounds, menu.SettingCategoryOf, menu.SettingSections, i);
                if (UIMenuGeometry.SettingsTabHasHeading(menu.SettingCategoryOf, menu.SettingSections, i))
                {
                    var strip = UIMenuGeometry.SettingsTabHeading(row);
                    string heading = menu.SettingSections[i];
                    DrawText(spriteBatch, font, heading, new Vector2(strip.X + 4, strip.Bottom - 20), SettingsMuted, .75f);
                    int lineX = strip.X + (int)UIFonts.Measure(font, heading, .75f).X + 18;
                    spriteBatch.Draw(_pixel, new Rectangle(lineX, strip.Bottom - 11, strip.Right - lineX, 1), new Color(52, 62, 84));
                }
                bool focus = i == selected;
                bool disabled = Flag(menu.SettingDisabled, i);
                DrawPanel(spriteBatch, row, focus ? SettingsRowFillHot : SettingsRowFill, focus ? new Color(126, 168, 214) : SettingsRowEdge);
                if (focus) spriteBatch.Draw(_pixel, new Rectangle(row.X, row.Y, 4, row.Height), SettingsAccent);
                Color label = disabled ? SettingsDisabled : focus ? Color.White : SettingsText;
                DrawText(spriteBatch, font, menu.Entries[i], new Vector2(row.X + 22, row.Center.Y - (font?.LineSpacing ?? 16) * .9f / 2f), label, .9f);
                DrawTabControl(spriteBatch, font, menu, row, i, focus, disabled);
            }

            DrawSettingsDescription(spriteBatch, font, menu, selected);
            if (!string.IsNullOrEmpty(menu.StatusText))
                DrawText(spriteBatch, font, menu.StatusText, new Vector2(bounds.Center.X, bounds.Bottom - 70), new Color(255, 214, 120), .75f, TextAlignment.Center);
            DrawHintRow(spriteBatch, font, menu.Hints != null && menu.Hints.Length > 0 ? menu.Hints
                : new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Horizontal("ADJUST"), UIKeyHints.Confirm("CHANGE"), UIKeyHints.Back() },
                new Vector2(bounds.Center.X, bounds.Bottom - 44), TextAlignment.Center);
        }

        private void DrawTabControl(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, Rectangle row, int i, bool focus, bool disabled)
        {
            var kind = At(menu.SettingKinds, i, UISettingKind.Link);
            float value = At(menu.SettingValues, i, 0f);
            string valueText = At(menu.SettingValueLabels, i, string.Empty);
            var control = UIMenuGeometry.SettingsTabControl(row);
            Color accent = disabled ? new Color(76, 88, 108) : SettingsAccent;
            Color text = disabled ? SettingsDisabled : focus ? Color.White : SettingsText;
            float textY = row.Center.Y - (font?.LineSpacing ?? 16) * .85f / 2f;
            switch (kind)
            {
                case UISettingKind.Slider:
                {
                    var track = UIMenuGeometry.SettingsTabSliderTrack(row);
                    int filled = (int)MathF.Round(Math.Clamp(value, 0f, 1f) * 10f);
                    const int gap = 4;
                    float segment = (track.Width - gap * 9) / 10f;
                    for (int s = 0; s < 10; s++)
                    {
                        var cell = new Rectangle(track.X + (int)MathF.Round(s * (segment + gap)), track.Y, (int)MathF.Round(segment), track.Height);
                        if (s < filled) spriteBatch.Draw(_pixel, cell, accent * (focus ? 1f : .78f));
                        else { spriteBatch.Draw(_pixel, cell, SettingsTrack); DrawOutline(spriteBatch, cell, new Color(52, 62, 84), 1); }
                    }
                    DrawText(spriteBatch, font, valueText, new Vector2(control.Right, textY), text, .85f, TextAlignment.Right);
                    break;
                }
                case UISettingKind.Toggle:
                {
                    bool on = value >= .5f;
                    for (int half = 0; half < 2; half++)
                    {
                        bool isOn = half == 1;
                        var part = UIMenuGeometry.SettingsTabPill(row, isOn);
                        bool active = on == isOn;
                        Color fill = active ? (isOn ? accent * .75f : new Color(70, 80, 100)) : new Color(22, 27, 40);
                        spriteBatch.Draw(_pixel, part, fill);
                        DrawOutline(spriteBatch, part, active ? (isOn ? accent : new Color(130, 142, 162)) : new Color(52, 62, 84), 1);
                        Color ink = active ? (disabled ? SettingsDisabled : Color.White) : new Color(110, 122, 142);
                        DrawText(spriteBatch, font, isOn ? "ON" : "OFF", new Vector2(part.Center.X, part.Center.Y - (font?.LineSpacing ?? 16) * .75f / 2f), ink, .75f, TextAlignment.Center);
                    }
                    // A named state that isn't just ON / OFF (e.g. MUTED) reads left of the pill.
                    if (!string.IsNullOrEmpty(valueText) && valueText != "ON" && valueText != "OFF")
                        DrawText(spriteBatch, font, valueText, new Vector2(UIMenuGeometry.SettingsTabPill(row, false).X - 14, textY), text, .85f, TextAlignment.Right);
                    break;
                }
                case UISettingKind.Choice:
                {
                    var left = UIMenuGeometry.SettingsTabArrow(row, -1);
                    var right = UIMenuGeometry.SettingsTabArrow(row, 1);
                    int options = At(menu.SettingChoiceCounts, i, 0);
                    int index = At(menu.SettingChoiceIndices, i, 0);
                    bool canLeft = options <= 1 || index > 0, canRight = options <= 1 || index < options - 1;
                    DrawChoiceArrow(spriteBatch, left, -1, focus && canLeft ? accent : new Color(70, 82, 102), focus);
                    DrawChoiceArrow(spriteBatch, right, 1, focus && canRight ? accent : new Color(70, 82, 102), focus);
                    float valueY = options > 1 ? textY - 4 : textY;
                    DrawFittedText(spriteBatch, font, valueText, new Vector2((left.Right + right.X) / 2f, valueY), right.X - left.Right - 8, text, .85f, TextAlignment.Center);
                    for (int p = 0; p < options && options > 1; p++)
                        spriteBatch.Draw(_pixel, UIMenuGeometry.SettingsTabChoicePip(row, p, options), p == index ? accent : new Color(56, 66, 88));
                    break;
                }
                default:
                {
                    string label = string.IsNullOrEmpty(valueText) ? "OPEN" : valueText.Replace(">", "").TrimEnd();
                    Color ink = focus ? accent : text;
                    DrawText(spriteBatch, font, label, new Vector2(control.Right - 22, textY), ink, .85f, TextAlignment.Right);
                    DrawArrowGlyph(spriteBatch, new Vector2(control.Right - 6, row.Center.Y), Vector2.UnitX, 5f, ink);
                    break;
                }
            }
        }

        private void DrawChoiceArrow(SpriteBatch spriteBatch, Rectangle box, int direction, Color color, bool focus)
        {
            if (focus) DrawOutline(spriteBatch, box, color * .5f, 1);
            DrawArrowGlyph(spriteBatch, box.Center.ToVector2(), new Vector2(direction, 0f), 6f, color);
        }

        private void DrawSettingsDescription(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int selected)
        {
            int count = menu.Entries?.Length ?? 0;
            if (count == 0) return;
            var box = UIMenuGeometry.SettingsTabDescription(menu.Bounds);
            DrawPanel(spriteBatch, box, new Color(16, 19, 30, 236), SettingsRowEdge);
            spriteBatch.Draw(_pixel, new Rectangle(box.X, box.Y, box.Width, 2), SettingsAccent * .55f);
            var preview = At(menu.SettingPreviews, selected, UISettingPreview.None);
            int textRight = preview != UISettingPreview.None ? UIMenuGeometry.SettingsTabPreview(menu.Bounds).X - 16 : box.Right - 22;
            int x = box.X + 22;
            DrawText(spriteBatch, font, menu.Entries[selected], new Vector2(x, box.Y + 12), SettingsAccent, .85f);
            string details = At(menu.Details, selected, string.Empty);
            bool note = !string.IsNullOrEmpty(menu.SettingNote);
            DrawWrappedTextLeft(spriteBatch, font, details, new Rectangle(x, box.Y + 38, textRight - x, note ? 42 : 64), SettingsText, .78f);
            if (note) DrawFittedText(spriteBatch, font, menu.SettingNote, new Vector2(x, box.Bottom - 26), textRight - x, new Color(255, 214, 120), .75f);
            if (preview != UISettingPreview.None)
            {
                float strength = Math.Clamp(At(menu.SettingPreviewStrengths, selected, 0f), 0f, 1f);
                float age = menu.SettingPreviewRow == selected ? menu.SettingPreviewAge : 99f;
                DrawSettingPreview(spriteBatch, UIMenuGeometry.SettingsTabPreview(menu.Bounds), preview, strength, age, menu.AnimationTime);
            }
        }

        /// <summary>How long a preview pulses after its row changes.</summary>
        public const float SettingPreviewSeconds = .9f;

        private void DrawSettingPreview(SpriteBatch spriteBatch, Rectangle area, UISettingPreview kind, float strength, float age, float time)
        {
            spriteBatch.Draw(_pixel, area, new Color(10, 12, 20, 240));
            DrawOutline(spriteBatch, area, new Color(52, 62, 84), 1);
            float live = age < SettingPreviewSeconds ? 1f - age / SettingPreviewSeconds : 0f;
            Vector2 c = area.Center.ToVector2();
            Color ink = strength <= 0f ? new Color(90, 100, 120) : SettingsAccent;
            if (kind == UISettingPreview.Shake)
            {
                // The ship glyph jitters at the chosen strength (deterministic wobble, decaying), with corner ticks as a still frame.
                float amp = 9f * strength * live * live;
                Vector2 offset = new Vector2(MathF.Sin(age * 71f) + .5f * MathF.Sin(age * 37f), MathF.Cos(age * 63f) + .5f * MathF.Sin(age * 29f)) * amp * .66f;
                var frame = new Rectangle(area.X + 14, area.Y + 10, area.Width - 28, area.Height - 20);
                foreach (var corner in new[] { new Point(frame.X, frame.Y), new Point(frame.Right - 10, frame.Y), new Point(frame.X, frame.Bottom - 1), new Point(frame.Right - 10, frame.Bottom - 1) })
                    spriteBatch.Draw(_pixel, new Rectangle(corner.X, corner.Y, 10, 1), new Color(70, 84, 110));
                Vector2 p = c + offset;
                Vector2 tip = p + new Vector2(0f, -15f), l = p + new Vector2(-12f, 12f), r = p + new Vector2(12f, 12f), notch = p + new Vector2(0f, 5f);
                DrawLine(spriteBatch, tip, r, ink, 2f); DrawLine(spriteBatch, r, notch, ink, 2f); DrawLine(spriteBatch, notch, l, ink, 2f); DrawLine(spriteBatch, l, tip, ink, 2f);
            }
            else if (kind == UISettingPreview.Pulse)
            {
                // A pad outline with three buzz ticks each side; ticks lit by strength, flicking on and off while live.
                var body = new Rectangle((int)c.X - 30, (int)c.Y - 12, 60, 24);
                DrawOutline(spriteBatch, body, ink, 2);
                spriteBatch.Draw(_pixel, new Rectangle(body.X - 8, body.Y + 8, 8, 2), ink);
                spriteBatch.Draw(_pixel, new Rectangle(body.Right, body.Y + 8, 8, 2), ink);
                spriteBatch.Draw(_pixel, new Rectangle(body.X + 10, body.Center.Y - 1, 10, 2), ink);
                spriteBatch.Draw(_pixel, new Rectangle(body.X + 14, body.Center.Y - 5, 2, 10), ink);
                spriteBatch.Draw(_pixel, new Rectangle(body.Right - 16, body.Center.Y - 6, 4, 4), ink);
                spriteBatch.Draw(_pixel, new Rectangle(body.Right - 22, body.Center.Y, 4, 4), ink);
                int lit = strength <= 0f ? 0 : strength < .7f ? 2 : 3;
                bool on = live > 0f && ((int)(age * 18f) % 2 == 0);
                for (int k = 0; k < 3; k++)
                {
                    Color tick = k < lit ? (on ? Color.White : ink * (live > 0f ? .35f : .8f)) : new Color(44, 52, 70);
                    int dx = 46 + k * 9, h = 18 - k * 4;
                    spriteBatch.Draw(_pixel, new Rectangle((int)c.X - dx - 2, (int)c.Y - h / 2, 2, h), tick);
                    spriteBatch.Draw(_pixel, new Rectangle((int)c.X + dx, (int)c.Y - h / 2, 2, h), tick);
                }
            }
        }
    }
}
