using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// Distance-to-border field over the Dig cell grid: for every solid cell the chamfer distance to the nearest
    /// air, for every air cell the distance to the nearest solid (orthogonal step 2, diagonal 3, capped).
    /// Styles use it for rims (2-3 = touching the border), bands and glows, so tunnel edges follow the carved
    /// shape instead of being drawn per cell. Outside the map counts as solid.
    /// Edits only recompute a window around the changed cells (see <see cref="UpdateRegion"/>).
    /// </summary>
    public sealed class DigTerrainField
    {
        public const int Cap = 24;
        /// <summary>How far (in cells) an edit can change the field: Cap / orthogonal step.</summary>
        public const int Reach = Cap / 2;

        private const int Inf = 1 << 20;
        private int[] _toAir = Array.Empty<int>();
        private int[] _toSolid = Array.Empty<int>();

        public byte[] Values { get; private set; } = Array.Empty<byte>();
        public int Width { get; private set; }
        public int Height { get; private set; }

        public void RebuildAll(byte[] cells, int width, int height)
        {
            if (Values.Length != width * height)
                Values = new byte[width * height];
            Width = width;
            Height = height;
            Compute(cells, new Rectangle(0, 0, width, height));
        }

        /// <summary>Recomputes the field after the cells inside <paramref name="changed"/> were edited.
        /// Returns the region whose values may have changed (changed area grown by <see cref="Reach"/>).</summary>
        public Rectangle UpdateRegion(byte[] cells, Rectangle changed)
        {
            var affected = Inflate(changed, Reach);
            affected = Rectangle.Intersect(affected, new Rectangle(0, 0, Width, Height));
            if (affected.Width <= 0 || affected.Height <= 0)
                return Rectangle.Empty;
            Compute(cells, affected);
            return affected;
        }

        private void Compute(byte[] cells, Rectangle writeBack)
        {
            // Work over the write-back area grown by Reach (every seed within Cap of a written cell lies inside),
            // allowed to poke one cell outside the map, where cells are solid.
            var window = Rectangle.Intersect(Inflate(writeBack, Reach), new Rectangle(-1, -1, Width + 2, Height + 2));
            int ww = window.Width;
            int wh = window.Height;
            int size = ww * wh;
            if (_toAir.Length < size)
            {
                _toAir = new int[size];
                _toSolid = new int[size];
            }

            for (int wy = 0; wy < wh; wy++)
            {
                int y = window.Y + wy;
                for (int wx = 0; wx < ww; wx++)
                {
                    int x = window.X + wx;
                    bool solid = x < 0 || y < 0 || x >= Width || y >= Height || cells[(y * Width) + x] != 0;
                    int i = (wy * ww) + wx;
                    _toAir[i] = solid ? Inf : 0;
                    _toSolid[i] = solid ? 0 : Inf;
                }
            }

            Pass(_toAir, ww, wh);
            Pass(_toSolid, ww, wh);

            for (int y = writeBack.Top; y < writeBack.Bottom; y++)
            {
                int wy = y - window.Y;
                for (int x = writeBack.Left; x < writeBack.Right; x++)
                {
                    int i = (wy * ww) + (x - window.X);
                    bool solid = cells[(y * Width) + x] != 0;
                    int d = solid ? _toAir[i] : _toSolid[i];
                    Values[(y * Width) + x] = (byte)Math.Min(d, Cap);
                }
            }
        }

        private static void Pass(int[] d, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x;
                    int v = d[i];
                    if (v == 0) continue;
                    if (x > 0) v = Math.Min(v, d[i - 1] + 2);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - w] + 2);
                        if (x > 0) v = Math.Min(v, d[i - w - 1] + 3);
                        if (x < w - 1) v = Math.Min(v, d[i - w + 1] + 3);
                    }
                    d[i] = v;
                }
            }

            for (int y = h - 1; y >= 0; y--)
            {
                int row = y * w;
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = row + x;
                    int v = d[i];
                    if (v == 0) continue;
                    if (x < w - 1) v = Math.Min(v, d[i + 1] + 2);
                    if (y < h - 1)
                    {
                        v = Math.Min(v, d[i + w] + 2);
                        if (x < w - 1) v = Math.Min(v, d[i + w + 1] + 3);
                        if (x > 0) v = Math.Min(v, d[i + w - 1] + 3);
                    }
                    d[i] = v;
                }
            }
        }

        private static Rectangle Inflate(Rectangle r, int amount)
        {
            return new Rectangle(r.X - amount, r.Y - amount, r.Width + (amount * 2), r.Height + (amount * 2));
        }
    }
}
