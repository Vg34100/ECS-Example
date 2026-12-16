using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// Dig's own bitmap font: chunky 5x7 capitals drawn from data (no system font, no content pipeline), baked once
    /// into a small atlas. Text is upper-cased; whole-number scales keep every font pixel square. Advance 6, line 9
    /// (font pixels). The look: stamped/stencilled prison-issue lettering with a hard 1 px drop shadow.
    /// </summary>
    public sealed class DigPixelFont : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            _atlas?.Dispose();
        }

        public const int GlyphWidth = 5;
        public const int GlyphHeight = 7;
        public const int Advance = 6;
        public const int LineHeight = 9;

        private static readonly Dictionary<char, string[]> Glyphs = BuildGlyphs();
        private readonly Texture2D _atlas;
        private readonly Dictionary<char, Rectangle> _source = new Dictionary<char, Rectangle>();

        public DigPixelFont(GraphicsDevice device)
        {
            var chars = new List<char>(Glyphs.Keys);
            int columns = 16;
            int rows = (chars.Count + columns - 1) / columns;
            int width = columns * (GlyphWidth + 1), height = rows * (GlyphHeight + 1);
            var data = new Color[width * height];
            for (int i = 0; i < chars.Count; i++)
            {
                int ox = (i % columns) * (GlyphWidth + 1), oy = (i / columns) * (GlyphHeight + 1);
                var rows7 = Glyphs[chars[i]];
                for (int y = 0; y < GlyphHeight; y++)
                    for (int x = 0; x < GlyphWidth; x++)
                        if (rows7[y][x] != '.')
                            data[(oy + y) * width + ox + x] = Color.White;
                _source[chars[i]] = new Rectangle(ox, oy, GlyphWidth, GlyphHeight);
            }
            _atlas = new Texture2D(device, width, height);
            _atlas.SetData(data);
        }

        /// <summary>The 7 rows of a glyph ('#' = ink). Unknown characters map to '?'; lower case to upper case.</summary>
        public static string[] GlyphRows(char c)
        {
            c = char.ToUpperInvariant(c);
            return Glyphs.TryGetValue(c, out var rows) ? rows : Glyphs['?'];
        }

        public static bool HasGlyph(char c) => Glyphs.ContainsKey(char.ToUpperInvariant(c));

        /// <summary>Size in virtual pixels of <paramref name="text"/> at an integer <paramref name="scale"/> (multi-line aware).</summary>
        public static Vector2 Measure(string text, int scale)
        {
            if (string.IsNullOrEmpty(text)) return Vector2.Zero;
            int longest = 0, lines = 1, current = 0;
            foreach (char c in text)
            {
                if (c == '\n') { lines++; longest = Math.Max(longest, current); current = 0; continue; }
                current++;
            }
            longest = Math.Max(longest, current);
            int width = longest == 0 ? 0 : (longest * Advance - 1) * scale;
            int height = ((lines - 1) * LineHeight + GlyphHeight) * scale;
            return new Vector2(width, height);
        }

        /// <summary>Greedy word wrap to <paramref name="maxWidth"/> virtual pixels (honours \n).</summary>
        public static List<string> Wrap(string text, float maxWidth, int scale)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text)) return lines;
            int maxChars = Math.Max(1, (int)((maxWidth / scale + 1) / Advance));
            foreach (var paragraph in text.Split('\n'))
            {
                string line = string.Empty;
                foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    if (candidate.Length > maxChars && line.Length > 0) { lines.Add(line); line = word; }
                    else line = candidate;
                }
                lines.Add(line);
            }
            return lines;
        }

        public void Draw(SpriteBatch batch, string text, Vector2 position, Color color, int scale, Color? shadow = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            scale = Math.Max(1, scale);
            if (shadow.HasValue && shadow.Value.A > 0)
                DrawRaw(batch, text, position + new Vector2(scale, scale), shadow.Value, scale);
            DrawRaw(batch, text, position, color, scale);
        }

        public void DrawCentered(SpriteBatch batch, string text, Vector2 center, Color color, int scale, Color? shadow = null)
        {
            var size = Measure(text, scale);
            Draw(batch, text, new Vector2(MathF.Round(center.X - size.X / 2f), MathF.Round(center.Y - size.Y / 2f)), color, scale, shadow);
        }

        public void DrawRight(SpriteBatch batch, string text, Vector2 topRight, Color color, int scale, Color? shadow = null)
        {
            var size = Measure(text, scale);
            Draw(batch, text, new Vector2(MathF.Round(topRight.X - size.X), topRight.Y), color, scale, shadow);
        }

        private void DrawRaw(SpriteBatch batch, string text, Vector2 position, Color color, int scale)
        {
            float x = MathF.Round(position.X), y = MathF.Round(position.Y);
            float startX = x;
            foreach (char raw in text)
            {
                if (raw == '\n') { x = startX; y += LineHeight * scale; continue; }
                char c = char.ToUpperInvariant(raw);
                if (c != ' ')
                {
                    if (!_source.TryGetValue(c, out var src)) src = _source['?'];
                    batch.Draw(_atlas, new Rectangle((int)x, (int)y, GlyphWidth * scale, GlyphHeight * scale), src, color);
                }
                x += Advance * scale;
            }
        }

        private static Dictionary<char, string[]> BuildGlyphs()
        {
            // 5x7, '#' = ink. Squared-off shapes, flat terminals: reads like stamped plate lettering.
            var g = new Dictionary<char, string[]>
            {
                [' '] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "....." },
                ['A'] = new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
                ['B'] = new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." },
                ['C'] = new[] { ".####", "#....", "#....", "#....", "#....", "#....", ".####" },
                ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
                ['E'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" },
                ['F'] = new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#...." },
                ['G'] = new[] { ".####", "#....", "#....", "#.###", "#...#", "#...#", ".###." },
                ['H'] = new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
                ['I'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" },
                ['J'] = new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." },
                ['K'] = new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" },
                ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
                ['M'] = new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" },
                ['N'] = new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" },
                ['O'] = new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
                ['P'] = new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." },
                ['Q'] = new[] { ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" },
                ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
                ['S'] = new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." },
                ['T'] = new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
                ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
                ['V'] = new[] { "#...#", "#...#", "#...#", "#...#", ".#.#.", ".#.#.", "..#.." },
                ['W'] = new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" },
                ['X'] = new[] { "#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#" },
                ['Y'] = new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
                ['Z'] = new[] { "#####", "....#", "...#.", "..#..", ".#...", "#....", "#####" },
                ['0'] = new[] { ".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###." },
                ['1'] = new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." },
                ['2'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" },
                ['3'] = new[] { "####.", "....#", "....#", ".###.", "....#", "....#", "####." },
                ['4'] = new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." },
                ['5'] = new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." },
                ['6'] = new[] { ".###.", "#....", "#....", "####.", "#...#", "#...#", ".###." },
                ['7'] = new[] { "#####", "....#", "...#.", "..#..", "..#..", "..#..", "..#.." },
                ['8'] = new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." },
                ['9'] = new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." },
                ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", ".##..", ".##.." },
                [','] = new[] { ".....", ".....", ".....", ".....", ".##..", "..#..", ".#..." },
                [':'] = new[] { ".....", ".##..", ".##..", ".....", ".##..", ".##..", "....." },
                [';'] = new[] { ".....", ".##..", ".##..", ".....", ".##..", "..#..", ".#..." },
                ['!'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", ".....", "..#.." },
                ['?'] = new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#.." },
                ['-'] = new[] { ".....", ".....", ".....", ".###.", ".....", ".....", "....." },
                ['+'] = new[] { ".....", "..#..", "..#..", "#####", "..#..", "..#..", "....." },
                ['='] = new[] { ".....", ".....", "#####", ".....", "#####", ".....", "....." },
                ['_'] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "#####" },
                ['/'] = new[] { "....#", "....#", "...#.", "..#..", ".#...", "#....", "#...." },
                ['\\'] = new[] { "#....", "#....", ".#...", "..#..", "...#.", "....#", "....#" },
                ['%'] = new[] { "##..#", "##..#", "...#.", "..#..", ".#...", "#..##", "#..##" },
                ['('] = new[] { "...#.", "..#..", ".#...", ".#...", ".#...", "..#..", "...#." },
                [')'] = new[] { ".#...", "..#..", "...#.", "...#.", "...#.", "..#..", ".#..." },
                ['['] = new[] { ".###.", ".#...", ".#...", ".#...", ".#...", ".#...", ".###." },
                [']'] = new[] { ".###.", "...#.", "...#.", "...#.", "...#.", "...#.", ".###." },
                ['<'] = new[] { "...#.", "..#..", ".#...", "#....", ".#...", "..#..", "...#." },
                ['>'] = new[] { ".#...", "..#..", "...#.", "....#", "...#.", "..#..", ".#..." },
                ['\''] = new[] { "..#..", "..#..", ".#...", ".....", ".....", ".....", "....." },
                ['"'] = new[] { ".#.#.", ".#.#.", ".....", ".....", ".....", ".....", "....." },
                ['#'] = new[] { ".#.#.", "#####", ".#.#.", ".#.#.", ".#.#.", "#####", ".#.#." },
                ['*'] = new[] { ".....", "#.#.#", ".###.", "#####", ".###.", "#.#.#", "....." },
                ['&'] = new[] { ".##..", "#..#.", "#.#..", ".#...", "#.#.#", "#..#.", ".##.#" },
                ['|'] = new[] { "..#..", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." },
                ['^'] = new[] { "..#..", ".#.#.", "#...#", ".....", ".....", ".....", "....." },
                ['~'] = new[] { ".....", ".....", ".##.#", "#..#.", ".....", ".....", "....." },
            };
            return g;
        }
    }
}
