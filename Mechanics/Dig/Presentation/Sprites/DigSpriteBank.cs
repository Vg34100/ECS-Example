using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    /// <summary>
    /// Pixel masks (one char per pixel, '.' = empty) baked into textures on first use: once per (key, palette) and once
    /// as a white silhouette for hit flashes. Point-sampled, drawn at whole world pixels, so they stay crisp at any
    /// whole zoom. The pure <see cref="Bake"/> step has no GPU types (tests use it).
    /// </summary>
    public sealed class DigSpriteBank : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            foreach (var texture in _cache.Values) texture?.Dispose();
            _cache.Clear();
        }

        private readonly GraphicsDevice _device;
        private readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();

        public DigSpriteBank(GraphicsDevice device)
        {
            _device = device;
        }

        public int Count => _cache.Count;

        /// <summary>Colours for a mask: one per pixel, row-major. Unmapped chars (palette returns Transparent) stay empty.</summary>
        public static Color[] Bake(string[] mask, Func<char, Color> palette)
        {
            int width = MaskWidth(mask), height = mask.Length;
            var data = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                string row = mask[y];
                for (int x = 0; x < row.Length; x++)
                {
                    char ch = row[x];
                    if (ch == '.' || ch == ' ') continue;
                    data[y * width + x] = palette(ch);
                }
            }
            return data;
        }

        public static int MaskWidth(string[] mask)
        {
            int width = 0;
            foreach (var row in mask) width = Math.Max(width, row.Length);
            return width;
        }

        /// <summary>The texture for <paramref name="mask"/> under <paramref name="paletteKey"/> (palette must be stable per key).</summary>
        public Texture2D Get(string spriteKey, string paletteKey, string[] mask, Func<char, Color> palette)
        {
            string key = spriteKey + "|" + paletteKey;
            if (_cache.TryGetValue(key, out var texture)) return texture;
            texture = Upload(mask, Bake(mask, palette));
            _cache[key] = texture;
            return texture;
        }

        public Texture2D Silhouette(string spriteKey, string[] mask)
        {
            string key = spriteKey + "|#silhouette";
            if (_cache.TryGetValue(key, out var texture)) return texture;
            texture = Upload(mask, Bake(mask, _ => Color.White));
            _cache[key] = texture;
            return texture;
        }

        private Texture2D Upload(string[] mask, Color[] data)
        {
            var texture = new Texture2D(_device, Math.Max(1, MaskWidth(mask)), Math.Max(1, mask.Length));
            texture.SetData(data);
            return texture;
        }
    }

    /// <summary>Mask helpers (pure).</summary>
    public static class DigMask
    {
        /// <summary>Moves rows [0, split) down one row (dropping row <paramref name="split"/>): a 1 px squash/bob.</summary>
        public static string[] ShiftTop(string[] mask, int split)
        {
            var result = (string[])mask.Clone();
            for (int y = split; y > 0; y--) result[y] = mask[y - 1];
            result[0] = new string('.', mask[0].Length);
            return result;
        }

        /// <summary>Rotates a mask 90 degrees clockwise (for heading-aligned sprites).</summary>
        public static string[] RotateClockwise(string[] mask)
        {
            int w = DigSpriteBank.MaskWidth(mask), h = mask.Length;
            var rows = new string[w];
            for (int x = 0; x < w; x++)
            {
                var chars = new char[h];
                for (int y = 0; y < h; y++)
                {
                    string row = mask[h - 1 - y];
                    chars[y] = x < row.Length ? row[x] : '.';
                }
                rows[x] = new string(chars);
            }
            return rows;
        }

        public static string[] FlipHorizontal(string[] mask)
        {
            var rows = new string[mask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                var chars = mask[i].ToCharArray();
                Array.Reverse(chars);
                rows[i] = new string(chars);
            }
            return rows;
        }

        /// <summary>
        /// Doubles a mask with Scale2x (EPX): each pixel becomes 2x2, and corners copy a neighbour where two neighbours
        /// agree, so diagonals stay smooth instead of turning into stair blocks. Same legend, same pixel grid.
        /// </summary>
        public static string[] Scale2x(string[] mask)
        {
            int w = DigSpriteBank.MaskWidth(mask), h = mask.Length;
            char At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h || x >= mask[y].Length ? '.' : mask[y][x];
            var rows = new char[h * 2][];
            for (int i = 0; i < rows.Length; i++) rows[i] = new char[w * 2];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char p = At(x, y), a = At(x, y - 1), b = At(x + 1, y), c = At(x - 1, y), d = At(x, y + 1);
                    rows[y * 2][x * 2] = c == a && c != d && a != b ? a : p;
                    rows[y * 2][x * 2 + 1] = a == b && a != c && b != d ? b : p;
                    rows[y * 2 + 1][x * 2] = d == c && d != b && c != a ? c : p;
                    rows[y * 2 + 1][x * 2 + 1] = b == d && b != a && d != c ? d : p;
                }
            var result = new string[rows.Length];
            for (int i = 0; i < rows.Length; i++) result[i] = new string(rows[i]);
            return result;
        }

        /// <summary>Scales a mask by a whole factor (1 = itself, 2 = <see cref="Scale2x"/>, 4 = twice).</summary>
        public static string[] Scale(string[] mask, int factor)
        {
            var m = mask;
            for (int f = factor; f >= 2; f /= 2) m = Scale2x(m);
            return m;
        }

        /// <summary>The mask grown by one pixel all round (8 neighbours), every filled pixel '#': a rim silhouette to draw
        /// one pixel up-left of the sprite.</summary>
        public static string[] Dilate(string[] mask)
        {
            int w = DigSpriteBank.MaskWidth(mask), h = mask.Length;
            bool Filled(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && x < mask[y].Length && mask[y][x] != '.' && mask[y][x] != ' ';
            var result = new string[h + 2];
            for (int y = -1; y <= h; y++)
            {
                var row = new char[w + 2];
                for (int x = -1; x <= w; x++)
                {
                    bool any = false;
                    for (int dy = -1; dy <= 1 && !any; dy++)
                        for (int dx = -1; dx <= 1 && !any; dx++)
                            any = Filled(x + dx, y + dy);
                    row[x + 1] = any ? '#' : '.';
                }
                result[y + 1] = new string(row);
            }
            return result;
        }

        public static string[] FlipVertical(string[] mask)
        {
            var rows = (string[])mask.Clone();
            Array.Reverse(rows);
            return rows;
        }
    }
}
