using System.Collections.Generic;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Data
{
    /// <summary>How a tile blocks bodies.</summary>
    public enum TileCollision : byte
    {
        Empty = 0,
        Solid = 1,
        /// <summary>Only its top pixel row blocks, and only bodies whose feet start above it while not rising or dropping.</summary>
        OneWay = 2,
    }

    /// <summary>A solid (or one-way) rectangle that is not part of the tile grid: moving platforms, doors, boss walls.</summary>
    public struct SolidRect
    {
        public Rectangle Bounds;
        public bool OneWay;
        public SolidRect(Rectangle bounds, bool oneWay = false) { Bounds = bounds; OneWay = oneWay; }
    }

    /// <summary>
    /// The collision side of a tile level: a grid of <see cref="TileCollision"/> plus a list of extra solid rectangles
    /// (rebuilt every frame by whoever owns moving solids). Game code owns the visual tiles; it only tells this map how
    /// each cell blocks. Outside the map: the left and right edges are walls, above is open, below is open (a pit).
    /// </summary>
    public sealed class TileCollisionMap
    {
        public int Width { get; }
        public int Height { get; }
        public int TileSize { get; }
        private readonly TileCollision[] _cells;

        /// <summary>Extra solids for this frame (moving platforms...). Cleared and refilled by the owner.</summary>
        public List<SolidRect> Solids { get; } = new List<SolidRect>();

        /// <summary>Optional per-pixel collision (slopes, carved terrain) checked before the tiles. Null = tiles only.</summary>
        public IPixelCollisionLayer PixelLayer { get; set; }

        public TileCollisionMap(int width, int height, int tileSize)
        {
            Width = width;
            Height = height;
            TileSize = tileSize;
            _cells = new TileCollision[width * height];
        }

        public int PixelWidth => Width * TileSize;
        public int PixelHeight => Height * TileSize;

        public bool InBounds(int tx, int ty) => tx >= 0 && ty >= 0 && tx < Width && ty < Height;

        public TileCollision Get(int tx, int ty)
        {
            if (tx < 0 || tx >= Width) return TileCollision.Solid;
            if (ty < 0 || ty >= Height) return TileCollision.Empty;
            return _cells[ty * Width + tx];
        }

        public void Set(int tx, int ty, TileCollision kind)
        {
            if (InBounds(tx, ty)) _cells[ty * Width + tx] = kind;
        }

        public Point TileAt(Vector2 pixel) => new Point((int)System.MathF.Floor(pixel.X / TileSize), (int)System.MathF.Floor(pixel.Y / TileSize));

        /// <summary>A pixel query view for <see cref="PixelTerrain.Systems.PixelMover"/> (all one-way surfaces count as floors).</summary>
        public SideScrollerGrid Grid() => new SideScrollerGrid(this, int.MinValue, ignoreOneWay: false);
    }

    /// <summary>
    /// Pixel view of a <see cref="TileCollisionMap"/> for one move. One-way pixels (a one-way tile's top row, a one-way
    /// rect's top row) only block below <see cref="OneWayBelow"/>: pass the body's bottom pixel row at the start of the move,
    /// so bodies land on one-ways from above but jump up through them and never get stopped sideways.
    /// </summary>
    public readonly struct SideScrollerGrid : IPixelSolidGrid
    {
        public readonly TileCollisionMap Map;
        public readonly int OneWayBelow;
        public readonly bool IgnoreOneWay;

        public SideScrollerGrid(TileCollisionMap map, int oneWayBelow, bool ignoreOneWay)
        {
            Map = map;
            OneWayBelow = oneWayBelow;
            IgnoreOneWay = ignoreOneWay;
        }

        public bool IsSolid(int x, int y)
        {
            var layer = Map.PixelLayer;
            if (layer != null)
            {
                if (layer.IsSolidPixel(x, y)) return true;
                if (!IgnoreOneWay && y > OneWayBelow && layer.IsOneWayPixel(x, y)) return true;
            }
            int size = Map.TileSize;
            int tx = x >= 0 ? x / size : (x - size + 1) / size;
            int ty = y >= 0 ? y / size : (y - size + 1) / size;
            var kind = Map.Get(tx, ty);
            if (kind == TileCollision.Solid) return true;
            if (kind == TileCollision.OneWay && !IgnoreOneWay && y == ty * size && y > OneWayBelow) return true;
            var solids = Map.Solids;
            for (int i = 0; i < solids.Count; i++)
            {
                var r = solids[i].Bounds;
                if (x < r.Left || x >= r.Right || y < r.Top || y >= r.Bottom) continue;
                if (!solids[i].OneWay) return true;
                if (!IgnoreOneWay && y == r.Top && y > OneWayBelow) return true;
            }
            return false;
        }

        /// <summary>Only the tiles and full solids (no one-way surfaces at all): for ledge and wall probes.</summary>
        public bool IsWall(int x, int y) => new SideScrollerGrid(Map, int.MaxValue, true).IsSolid(x, y);
    }
}
