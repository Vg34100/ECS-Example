using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Readability audit (Steam Deck readiness): while <see cref="Enabled"/>, every string drawn through
    /// <see cref="UIFonts.DrawString"/> is recorded with its box in the 1280x720 layout and the height of a capital letter
    /// in output pixels. <see cref="Analyze"/> finds text that leaves the frame, text that overlaps other text, and text
    /// under the size rule. The rule: Valve's Steam Deck guidance, a font size of at least 9 pixels at 1280x800, checked as
    /// a capital letter at least <see cref="MinCapHeightPixels"/> (9 x 0.72, the cap height of a 9 px sans font) output
    /// pixels tall. A stricter comfort target, a 9 px CAPITAL (<see cref="ComfortCapHeightPixels"/>), is reported as well
    /// (<see cref="Report.BelowComfort"/>) but is not a failure. Boxes assume UI SCALE 1.0 (menus drawn
    /// with a UI scale are positioned by a batch matrix the audit cannot see). Off by default (autoplay audit bots only).
    /// </summary>
    public static class UITextAudit
    {
        public const float MinFontPixels = 9f, CapPerEm = .72f;
        public const float MinCapHeightPixels = MinFontPixels * CapPerEm; // 6.48
        public const float ComfortCapHeightPixels = 9f;
        public const int LayoutWidth = 1280, LayoutHeight = 720;

        /// <summary>A box in layout pixels (MonoGame 3.8.1 has no RectangleF).</summary>
        public readonly struct Box
        {
            public readonly float X, Y, Width, Height;
            public Box(float x, float y, float width, float height) { X = x; Y = y; Width = width; Height = height; }
            public float Right => X + Width;
            public float Bottom => Y + Height;
            public float Area => Math.Max(0f, Width) * Math.Max(0f, Height);
            public float Overlap(Box other)
            {
                float w = Math.Min(Right, other.Right) - Math.Max(X, other.X);
                float h = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
                return w > 0f && h > 0f ? w * h : 0f;
            }
        }

        public readonly struct Item
        {
            public readonly string Text;
            public readonly Box Bounds;
            /// <summary>Height of a capital letter in output pixels.</summary>
            public readonly float CapPixels;
            public Item(string text, Box bounds, float capPixels) { Text = text ?? ""; Bounds = bounds; CapPixels = capPixels; }
        }

        public sealed class Report
        {
            public readonly List<(string a, string b)> Overlaps = new();
            public readonly List<string> OffFrame = new();
            public readonly List<string> TooSmall = new();
            /// <summary>Strings that pass the rule but have a capital under <see cref="ComfortCapHeightPixels"/>.</summary>
            public readonly List<string> BelowComfort = new();
            public float SmallestCap = float.MaxValue;
            public int Count;
        }

        public static bool Enabled { get; set; }

        private static readonly object Gate = new();
        private static readonly List<Item> _items = new();
        private static readonly Dictionary<SpriteFont, float> _capHeights = new();

        /// <summary>The letterbox scale of the 1280x720 layout in a <paramref name="width"/> x <paramref name="height"/> output.</summary>
        public static float OutputScale(int width, int height) => Math.Min(width / (float)LayoutWidth, height / (float)LayoutHeight);

        public static bool IsReadable(float capHeightAtScale1, float scale, float outputScale) =>
            capHeightAtScale1 * scale * outputScale >= MinCapHeightPixels - .001f;

        /// <summary>The smallest text scale that passes the rule for a font whose capital is <paramref name="capHeightAtScale1"/> px tall.</summary>
        public static float MinScale(float capHeightAtScale1, float outputScale) => MinCapHeightPixels / Math.Max(.001f, capHeightAtScale1 * outputScale);

        /// <summary>Capital height of <paramref name="font"/> at scale 1 (the 'H' glyph; 0.72 of the line spacing as a fallback).</summary>
        public static float CapHeight(SpriteFont font)
        {
            if (font == null) return 0f;
            lock (Gate)
            {
                if (_capHeights.TryGetValue(font, out float cap)) return cap;
                cap = font.LineSpacing * .72f;
                try { if (font.GetGlyphs().TryGetValue('H', out var glyph)) cap = glyph.BoundsInTexture.Height; }
                catch (Exception) { }
                _capHeights[font] = cap;
                return cap;
            }
        }

        /// <summary>Called by UIFonts while enabled.</summary>
        internal static void Record(SpriteFont font, string text, Vector2 position, float scale)
        {
            if (font == null || string.IsNullOrWhiteSpace(text)) return;
            Vector2 size = font.MeasureString(text) * scale;
            float cap = CapHeight(font) * scale * RenderResolution.Scale;
            lock (Gate) _items.Add(new Item(text, new Box(position.X, position.Y, size.X, size.Y), cap));
        }

        /// <summary>Everything recorded since the last call (one drawn frame when called once per update), and clears it.</summary>
        public static List<Item> Flush()
        {
            lock (Gate)
            {
                var list = new List<Item>(_items);
                _items.Clear();
                return list;
            }
        }

        /// <summary>
        /// Checks one frame. Off frame: the box leaves the layout by more than 1 px. Overlap: two different strings share at
        /// least 25% of the smaller box, measured on the letters (each box loses 18% top and bottom: MeasureString's line box
        /// includes the leading, so tightly stacked lines would always "touch"); text drawn twice for a glow or shadow is the
        /// same string and is ignored.
        /// Too small: under <see cref="MinCapHeightPixels"/>.
        /// </summary>
        public static Report Analyze(IReadOnlyList<Item> items, int layoutWidth = LayoutWidth, int layoutHeight = LayoutHeight)
        {
            var report = new Report { Count = items.Count };
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var b = item.Bounds;
                report.SmallestCap = Math.Min(report.SmallestCap, item.CapPixels);
                if (b.X < -1f || b.Y < -1f || b.Right > layoutWidth + 1f || b.Bottom > layoutHeight + 1f) Add(report.OffFrame, item.Text);
                if (item.CapPixels < MinCapHeightPixels - .001f) Add(report.TooSmall, item.Text);
                else if (item.CapPixels < ComfortCapHeightPixels - .001f) Add(report.BelowComfort, item.Text);
                var body = Letters(b);
                for (int j = i + 1; j < items.Count; j++)
                {
                    var other = items[j];
                    if (other.Text == item.Text) continue;
                    var otherBody = Letters(other.Bounds);
                    float smaller = Math.Min(body.Area, otherBody.Area);
                    if (smaller <= 0f) continue;
                    if (body.Overlap(otherBody) >= smaller * .25f && !report.Overlaps.Contains((item.Text, other.Text)) && !report.Overlaps.Contains((other.Text, item.Text)))
                        report.Overlaps.Add((item.Text, other.Text));
                }
            }
            if (report.SmallestCap == float.MaxValue) report.SmallestCap = 0f;
            return report;
        }

        private static Box Letters(Box b) => new Box(b.X, b.Y + b.Height * .18f, b.Width, b.Height * .64f);

        private static void Add(List<string> list, string text) { if (!list.Contains(text)) list.Add(text); }
    }
}
