using System;

namespace ECS_Base.Mechanics.PixelTerrain.Data
{
    /// <summary>Shapes a square tile can rasterize to (side view). Slopes are named by the way the floor rises left to right.</summary>
    public enum PixelTileShape : byte
    {
        Empty,
        Full,
        /// <summary>45 degree floor rising to the right (solid lower-right half).</summary>
        SlopeUp,
        /// <summary>45 degree floor falling to the right (solid lower-left half).</summary>
        SlopeDown,
        /// <summary>Gentle rise, first tile: floor height 0 to half.</summary>
        GentleUpLow,
        /// <summary>Gentle rise, second tile: floor height half to full.</summary>
        GentleUpHigh,
        /// <summary>Gentle fall, first tile: floor height full to half.</summary>
        GentleDownHigh,
        /// <summary>Gentle fall, second tile: floor height half to 0.</summary>
        GentleDownLow,
        /// <summary>Thin slab along the top of the tile (one-way platforms).</summary>
        TopSlab,
    }

    /// <summary>Rasterizes <see cref="PixelTileShape"/>s into a 1 px grid and rounds convex corners for organic outlines.</summary>
    public static class PixelTileShapes
    {
        /// <summary>Is local pixel (lx, ly) of a <paramref name="size"/> px tile solid? (0, 0) is the top-left pixel.</summary>
        public static bool IsSolid(PixelTileShape shape, int lx, int ly, int size, int slabThickness = 6)
        {
            int fromBottom = size - 1 - ly; // 0 = bottom row
            float x = lx + .5f;
            switch (shape)
            {
                case PixelTileShape.Full: return true;
                case PixelTileShape.SlopeUp: return fromBottom < x;
                case PixelTileShape.SlopeDown: return fromBottom < size - x;
                case PixelTileShape.GentleUpLow: return fromBottom < x * .5f;
                case PixelTileShape.GentleUpHigh: return fromBottom < size * .5f + x * .5f;
                case PixelTileShape.GentleDownHigh: return fromBottom < size - x * .5f;
                case PixelTileShape.GentleDownLow: return fromBottom < size * .5f - x * .5f;
                case PixelTileShape.TopSlab: return ly < slabThickness;
                default: return false;
            }
        }

        /// <summary>
        /// Rounds the convex corners of full tiles: where a full tile has empty tiles on two adjacent sides (and the
        /// diagonal), the pixels outside a quarter circle of <paramref name="radius"/> px in that corner become empty.
        /// <paramref name="isOpen"/>(tx, ty) says whether a neighbouring tile counts as open; <paramref name="clear"/>(x, y)
        /// empties one pixel of the output.
        /// </summary>
        public static void RoundCorners(int tilesWide, int tilesHigh, int size, int radius,
            Func<int, int, bool> isFull, Func<int, int, bool> isOpen, Action<int, int> clear)
        {
            if (radius <= 0) return;
            for (int ty = 0; ty < tilesHigh; ty++)
                for (int tx = 0; tx < tilesWide; tx++)
                {
                    if (!isFull(tx, ty)) continue;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int dx = corner == 0 || corner == 2 ? -1 : 1; // 0 top-left, 1 top-right, 2 bottom-left, 3 bottom-right
                        int dy = corner < 2 ? -1 : 1;
                        if (!isOpen(tx + dx, ty) || !isOpen(tx, ty + dy) || !isOpen(tx + dx, ty + dy)) continue;
                        int cx = dx < 0 ? radius : size - 1 - radius;
                        int cy = dy < 0 ? radius : size - 1 - radius;
                        for (int ly = 0; ly < size; ly++)
                            for (int lx = 0; lx < size; lx++)
                            {
                                bool inCornerBox = (dx < 0 ? lx < radius : lx > size - 1 - radius) && (dy < 0 ? ly < radius : ly > size - 1 - radius);
                                if (!inCornerBox) continue;
                                float ex = lx - cx, ey = ly - cy;
                                if (ex * ex + ey * ey > radius * radius + .5f) clear(tx * size + lx, ty * size + ly);
                            }
                    }
                }
        }
    }
}
