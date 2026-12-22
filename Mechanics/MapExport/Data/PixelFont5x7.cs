using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.MapExport.Data
{
    /// <summary>
    /// A tiny 5x7 bitmap font for <see cref="CpuImage"/> (upper case A-Z, digits and basic punctuation; lower case
    /// prints as upper case). Each glyph is 35 bits, top row first, left pixel highest.
    /// </summary>
    public static class PixelFont5x7
    {
        private static readonly Dictionary<char, long> Glyphs = new Dictionary<char, long>
        {
            ['A'] = 0x3A31FC631L,
            ['B'] = 0x7A31F463EL,
            ['C'] = 0x3A308422EL,
            ['D'] = 0x7A318C63EL,
            ['E'] = 0x7E10F421FL,
            ['F'] = 0x7E10F4210L,
            ['G'] = 0x3A30BC62FL,
            ['H'] = 0x4631FC631L,
            ['I'] = 0x38842108EL,
            ['J'] = 0x1C4214A4CL,
            ['K'] = 0x4654C5251L,
            ['L'] = 0x42108421FL,
            ['M'] = 0x4775AC631L,
            ['N'] = 0x47359C631L,
            ['O'] = 0x3A318C62EL,
            ['P'] = 0x7A31F4210L,
            ['Q'] = 0x3A318D64DL,
            ['R'] = 0x7A31F5251L,
            ['S'] = 0x3E107043EL,
            ['T'] = 0x7C8421084L,
            ['U'] = 0x46318C62EL,
            ['V'] = 0x46318C544L,
            ['W'] = 0x4631AD6AAL,
            ['X'] = 0x462A22A31L,
            ['Y'] = 0x462A21084L,
            ['Z'] = 0x7C222221FL,
            ['0'] = 0x3A33AE62EL,
            ['1'] = 0x11842108EL,
            ['2'] = 0x3A211111FL,
            ['3'] = 0x78217043EL,
            ['4'] = 0x08CA97C42L,
            ['5'] = 0x7E1E0862EL,
            ['6'] = 0x3A10F462EL,
            ['7'] = 0x7C2222108L,
            ['8'] = 0x3A317462EL,
            ['9'] = 0x3A317842EL,
            ['.'] = 0x00000018CL,
            [','] = 0x000003088L,
            [':'] = 0x018C03180L,
            ['-'] = 0x0000F8000L,
            ['+'] = 0x0084F9080L,
            ['/'] = 0x042222210L,
            ['('] = 0x088842082L,
            [')'] = 0x208210888L,
            ['\''] = 0x108800000L,
            ['='] = 0x001F07C00L,
            ['%'] = 0x672222273L,
            ['?'] = 0x3A2111004L,
            ['!'] = 0x108421004L,
            ['#'] = 0x295F57D4AL,
            ['x'] = 0x001151151L,
        };

        /// <summary>Advance per character (5 px glyph + 1 px gap), times the scale.</summary>
        public static int Width(string text, int scale) => text.Length == 0 ? 0 : (text.Length * 6 - 1) * scale;

        public static void Draw(CpuImage image, string text, int x, int y, int scale, Color color)
        {
            int cx = x;
            foreach (char raw in text)
            {
                char ch = char.ToUpperInvariant(raw);
                if (Glyphs.TryGetValue(ch, out long bits))
                {
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                        {
                            int bit = 34 - (row * 5 + col);
                            if (((bits >> bit) & 1) == 0) continue;
                            image.FillRect(cx + col * scale, y + row * scale, scale, scale, color);
                        }
                }
                cx += 6 * scale;
            }
        }
    }
}
