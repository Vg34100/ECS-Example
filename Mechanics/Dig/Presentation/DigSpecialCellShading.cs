using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// MAGMA DEEP cells (Magma hazard, Crystal ore) for the styled renderers. Magma must always read as a hazard
    /// (hot, bright, never like rock); crystal reads as the best ore. Styles pick the palette, this does the pattern.
    /// </summary>
    public static class DigSpecialCellShading
    {
        public static bool IsSpecial(DigCellType cell) => cell == DigCellType.Magma || cell == DigCellType.Crystal || cell == DigCellType.Gem;

        /// <param name="lineLook">SCANNER: outlines only, dark fill.</param>
        public static Color Shade(in DigShadeContext c, DigCellType cell, int x, int y, bool lineLook)
        {
            bool edge = c.Cell(x - 1, y) != cell || c.Cell(x + 1, y) != cell || c.Cell(x, y - 1) != cell || c.Cell(x, y + 1) != cell;
            int h = c.Hash(x, y, 71);

            if (cell == DigCellType.Magma)
            {
                if (lineLook)
                    return edge ? new Color(255, 132, 30) : new Color(60, 18, 4);
                // Molten blobs: slow 1D noise per row and column, hot crust at the edge.
                float n = (DigArtMath.Noise1(x * 0.23f + y * 0.11f, c.Seed + 91) + DigArtMath.Noise1(y * 0.19f - x * 0.07f, c.Seed + 92)) * 0.5f;
                Color hot = DigArtMath.Mix(new Color(170, 30, 16), new Color(255, 150, 40), n);
                if ((h % 23) == 0) hot = new Color(255, 230, 140);
                return edge ? new Color(255, 196, 80) : hot;
            }

            if (cell == DigCellType.Gem)
            {
                // GEM: rose facets (diagonal bands), a dark rim and hard white sparkles, so a pocket reads as treasure.
                if (lineLook)
                    return edge ? new Color(255, 120, 200) : new Color(50, 8, 34);
                if (edge) return new Color(150, 30, 96);
                if ((h % 5) == 0) return new Color(255, 236, 248);
                return ((x + y) & 3) < 2 ? new Color(255, 96, 176) : new Color(214, 60, 140);
            }

            // Crystal
            Color line = new Color(150, 250, 255);
            if (lineLook)
                return edge ? line : new Color(8, 44, 56);
            if (edge) return new Color(40, 150, 190);
            if ((h % 4) == 0) return new Color(230, 255, 255);
            return new Color(90, 220, 240);
        }
    }
}
