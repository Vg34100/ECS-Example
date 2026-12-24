using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.UI.Pixel
{
    /// <summary>
    /// A bitmap font face as data: glyph rows of '#' (ink) and '.', all glyphs <see cref="Rows"/> tall with the baseline
    /// under row <see cref="Ascent"/> - 1. Proportional faces trim empty columns (digits stay fixed width, so counters
    /// don't wobble). Measuring is pure (no GPU): <see cref="PixelFontRenderer"/> draws it.
    /// </summary>
    public sealed class PixelFace
    {
        public string Name = "pixel";
        /// <summary>Glyph rows (cap height + descender).</summary>
        public int Rows = 9;
        /// <summary>Rows above the baseline (cap height).</summary>
        public int Ascent = 7;
        /// <summary>Blank font pixels above the first row and below the last (so a line looks like a SpriteFont line).</summary>
        public int PadTop = 1, PadBottom = 1;
        /// <summary>Font pixels between glyphs, and the width of a space.</summary>
        public int Spacing = 1, SpaceWidth = 3;
        /// <summary>Draw everything upper case (faces without lower case letters).</summary>
        public bool UpperOnly;
        /// <summary>Trim empty columns per glyph (false = every glyph keeps its full cell width).</summary>
        public bool Proportional = true;
        /// <summary>Characters drawn as another (curly quotes, dashes...).</summary>
        public Dictionary<char, char> Aliases = new Dictionary<char, char>();

        private readonly Dictionary<char, Glyph> _glyphs = new Dictionary<char, Glyph>();

        /// <summary>One glyph: its ink rows (already padded to <see cref="Rows"/>) and its advance width without spacing.</summary>
        public readonly struct Glyph
        {
            public readonly string[] Rows;
            public readonly int Left, Width;
            public Glyph(string[] rows, int left, int width) { Rows = rows; Left = left; Width = width; }
        }

        /// <summary>Line height in font pixels (pads + rows).</summary>
        public int LineHeight => PadTop + Rows + PadBottom;

        public IEnumerable<char> Characters => _glyphs.Keys;

        /// <summary>Adds a glyph; rows shorter than <see cref="Rows"/> are padded with blank rows at the bottom.</summary>
        public PixelFace Add(char c, params string[] rows) => Add(c, false, rows);

        public PixelFace Add(char c, bool fixedWidth, params string[] rows)
        {
            if (rows.Length == 0) throw new ArgumentException("glyph needs rows", nameof(rows));
            int width = 0;
            foreach (var r in rows) width = Math.Max(width, r.Length);
            var padded = new string[Rows];
            for (int y = 0; y < Rows; y++) padded[y] = y < rows.Length ? rows[y].PadRight(width, '.') : new string('.', width);
            int left = 0, right = width - 1;
            if (Proportional && !fixedWidth)
            {
                while (left < width && Column(padded, left) == false) left++;
                while (right >= left && Column(padded, right) == false) right--;
                if (left > right) { left = 0; right = width - 1; }
            }
            _glyphs[c] = new Glyph(padded, left, right - left + 1);
            return this;
        }

        private static bool Column(string[] rows, int x)
        {
            foreach (var r in rows) if (x < r.Length && r[x] == '#') return true;
            return false;
        }

        public bool Has(char c) => _glyphs.ContainsKey(Normalize(c));

        /// <summary>The character actually drawn for <paramref name="c"/> (alias, case, fallback '?').</summary>
        public char Normalize(char c)
        {
            if (Aliases.TryGetValue(c, out var alias)) c = alias;
            if (UpperOnly) c = char.ToUpperInvariant(c);
            if (_glyphs.ContainsKey(c)) return c;
            char upper = char.ToUpperInvariant(c);
            if (_glyphs.ContainsKey(upper)) return upper;
            return _glyphs.ContainsKey('?') ? '?' : c;
        }

        public bool TryGet(char c, out Glyph glyph) => _glyphs.TryGetValue(Normalize(c), out glyph);

        /// <summary>Advance of one character in font pixels (with spacing).</summary>
        public int Advance(char c)
        {
            if (c == ' ') return SpaceWidth + Spacing;
            return TryGet(c, out var g) ? g.Width + Spacing : SpaceWidth + Spacing;
        }

        /// <summary>Width of one line in font pixels (no trailing spacing).</summary>
        public int LineWidth(string line)
        {
            if (string.IsNullOrEmpty(line)) return 0;
            int w = 0;
            foreach (char c in line) w += Advance(c);
            return Math.Max(0, w - Spacing);
        }

        /// <summary>Size of <paramref name="text"/> in font pixels (multi-line aware; height counts whole lines with pads).</summary>
        public Point Measure(string text)
        {
            if (string.IsNullOrEmpty(text)) return Point.Zero;
            int lines = 1, widest = 0, start = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && text[i] != '\n') continue;
                widest = Math.Max(widest, LineWidth(text.Substring(start, i - start)));
                if (i < text.Length) lines++;
                start = i + 1;
            }
            return new Point(widest, lines * LineHeight);
        }
    }
}
