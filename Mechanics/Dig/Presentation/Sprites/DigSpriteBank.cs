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
    public sealed class DigSpriteBank
    {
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

        public static string[] FlipVertical(string[] mask)
        {
            var rows = (string[])mask.Clone();
            Array.Reverse(rows);
            return rows;
        }
    }
}
