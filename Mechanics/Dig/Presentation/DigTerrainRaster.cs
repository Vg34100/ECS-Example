using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// CPU side of the styled terrain: keeps the distance field and one colour buffer per 64x64 chunk in sync with
    /// the cell grid. For every dirty chunk (DigWorldComponent.DirtyChunks) it diffs the cells against a shadow copy
    /// to find the exact edited box, recomputes the field in a window around it and re-shades only the pixels the
    /// field change can reach (box + <see cref="DigTerrainField.Reach"/>). Nothing rebuilds the whole map unless the
    /// map, its arrays or the style change. A rolling one-chunk-per-sync diff catches writes that skipped the flags.
    /// No GPU types: the render system uploads <see cref="TakePendingUploads"/> to textures.
    /// </summary>
    public sealed class DigTerrainRaster
    {
        public const int ChunkSize = DigWorldComponent.ChunkSize;
        /// <summary>How far from its own cell a style may read the field or cells (see DigShadeContext.MaxAirDistanceNear).</summary>
        public const int StyleReadRadius = DigCarvedProps.ReadRadius; // CARVED props look up to 7 cells away (MaxAirDistanceNear: 3)

        private readonly DigTerrainField _field = new DigTerrainField();
        private readonly List<int> _pending = new List<int>();
        private Rectangle[] _shadeRects = Array.Empty<Rectangle>();
        private Color[][] _buffers = Array.Empty<Color[]>();
        private byte[] _shadow = Array.Empty<byte>();
        private byte[] _cellsRef;
        private byte[] _wallsRef;
        private int _width;
        private int _height;
        private int _verifyCursor;
        private DigArtStyleKind? _style;
        private DigBackWallVariant _backWall;

        public int ChunkColumns { get; private set; }
        public int ChunkRows { get; private set; }
        public DigTerrainField Field => _field;
        /// <summary>The shading context of the last sync (live cell and field arrays): the sprite pass reads props from it.</summary>
        public DigShadeContext LastContext { get; private set; }
        public bool HasContext => LastContext.Cells != null;

        /// <summary>Milliseconds the last <see cref="Sync"/> took, how many chunks and pixels it re-shaded.</summary>
        public double LastSyncMs { get; private set; }
        public int LastShadedChunks { get; private set; }
        public int LastShadedPixels { get; private set; }
        public bool LastWasFullRebuild { get; private set; }
        /// <summary>Split of the last full rebuild (alloc / field), for the dev perf log.</summary>
        public string LastPhases { get; private set; } = string.Empty;

        public Color[] GetChunkBuffer(int chunkIndex) => _buffers[chunkIndex];

        public Rectangle GetChunkRect(int chunkIndex)
        {
            int cx = chunkIndex % ChunkColumns;
            int cy = chunkIndex / ChunkColumns;
            int x = cx * ChunkSize;
            int y = cy * ChunkSize;
            return new Rectangle(x, y, Math.Min(ChunkSize, _width - x), Math.Min(ChunkSize, _height - y));
        }

        /// <summary>Chunks shaded since the last call (to upload), cleared by this call.</summary>
        public List<int> TakePendingUploads()
        {
            var copy = new List<int>(_pending);
            _pending.Clear();
            return copy;
        }

        /// <summary>Brings the buffers up to date and clears the world's dirty flags (caller writes the component back).
        /// Returns true if anything was re-shaded.</summary>
        public bool Sync(ref DigWorldComponent world, IDigArtStyle style, DigBackWallVariant backWall = DigPresentation.DefaultBackWall)
        {
            var timer = Stopwatch.StartNew();
            world.EnsureDirtyChunks();
            LastWasFullRebuild = false;

            bool layoutChanged = _cellsRef != world.Cells || _wallsRef != world.WallCells ||
                                 _width != world.Width || _height != world.Height || _style != style.Kind || _backWall != backWall;
            LastPhases = string.Empty;
            if (layoutChanged)
            {
                _pending.Clear(); // a recycled raster: every chunk is queued again below
                Allocate(world);
                Buffer.BlockCopy(world.Cells, 0, _shadow, 0, world.Cells.Length);
                double allocMs = timer.Elapsed.TotalMilliseconds;
                _field.RebuildAll(world.Cells, world.Width, world.Height);
                LastPhases = $"alloc {allocMs:0.0}, field {timer.Elapsed.TotalMilliseconds - allocMs:0.0}";
                for (int i = 0; i < _shadeRects.Length; i++)
                    _shadeRects[i] = GetChunkRect(i);
                _style = style.Kind;
                _backWall = backWall;
                LastWasFullRebuild = true;
            }
            else
            {
                if (world.TextureDirty && world.DirtyChunks != null)
                {
                    for (int i = 0; i < world.DirtyChunks.Length && i < _shadeRects.Length; i++)
                        if (world.DirtyChunks[i])
                            MarkEdited(world, GetChunkRect(i));
                }

                // Safety net: diff one more chunk per sync, flagged or not.
                if (_shadeRects.Length > 0)
                {
                    _verifyCursor = (_verifyCursor + 1) % _shadeRects.Length;
                    MarkEdited(world, GetChunkRect(_verifyCursor));
                }
            }

            var context = new DigShadeContext(world.Cells, world.WallCells, _field.Values, world.Width, world.Height, world.SurfaceY, world.Seed, world.FixedBiome, backWall);
            LastContext = context;
            int chunks = 0, pixels = 0;
            for (int i = 0; i < _shadeRects.Length; i++)
            {
                var rect = _shadeRects[i];
                if (rect.Width <= 0 || rect.Height <= 0) continue;
                ShadeRect(style, context, i, rect);
                _shadeRects[i] = Rectangle.Empty;
                _pending.Add(i);
                chunks++;
                pixels += rect.Width * rect.Height;
            }

            if (world.TextureDirty)
                world.ClearDirtyChunks();

            LastShadedChunks = chunks;
            LastShadedPixels = pixels;
            LastSyncMs = timer.Elapsed.TotalMilliseconds;
            return chunks > 0;
        }

        /// <summary>True if the last full build was for exactly this map (same arrays), style and back wall: a renderer
        /// can adopt this raster without a rebuild (see <see cref="DigPrebuiltRasterComponent"/>).</summary>
        public bool Matches(in DigWorldComponent world, DigArtStyleKind style, DigBackWallVariant backWall) =>
            _cellsRef != null && _cellsRef == world.Cells && _wallsRef == world.WallCells &&
            _width == world.Width && _height == world.Height && _style == style && _backWall == backWall;

        /// <summary>Diffs the whole map against the shadow copy (about 1 ms): catches cell writes made after this raster
        /// was shaded somewhere else (a prefetched level, see DigLevelPrefetcher).</summary>
        public void VerifyAll(in DigWorldComponent world) => MarkEdited(world, new Rectangle(0, 0, _width, _height));

        /// <summary>Cells inside <paramref name="area"/> may have changed: diff them against the shadow copy, refresh the
        /// field around the exact edited box and queue the pixels it reaches.</summary>
        public void MarkEdited(in DigWorldComponent world, Rectangle area)
        {
            area = Rectangle.Intersect(area, new Rectangle(0, 0, _width, _height));
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                int row = y * _width;
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = row + x;
                    byte v = world.Cells[i];
                    if (_shadow[i] == v) continue;
                    _shadow[i] = v;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < 0)
                return;

            var affected = _field.UpdateRegion(world.Cells, new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
            if (affected.IsEmpty)
                return;
            // Styles may read the field a few cells around the pixel they shade.
            affected.Inflate(StyleReadRadius, StyleReadRadius);
            affected = Rectangle.Intersect(affected, new Rectangle(0, 0, _width, _height));

            int x0 = affected.Left / ChunkSize;
            int y0 = affected.Top / ChunkSize;
            int x1 = (affected.Right - 1) / ChunkSize;
            int y1 = (affected.Bottom - 1) / ChunkSize;
            for (int cy = y0; cy <= y1; cy++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    int index = (cy * ChunkColumns) + cx;
                    var part = Rectangle.Intersect(affected, GetChunkRect(index));
                    var current = _shadeRects[index];
                    _shadeRects[index] = current.Width <= 0 || current.Height <= 0 ? part : Rectangle.Union(current, part);
                }
        }

        private void Allocate(in DigWorldComponent world)
        {
            _cellsRef = world.Cells;
            _wallsRef = world.WallCells;
            _width = world.Width;
            _height = world.Height;
            if (_shadow.Length != world.Cells.Length)
                _shadow = new byte[world.Cells.Length];

            int columns = (world.Width + ChunkSize - 1) / ChunkSize;
            int rows = (world.Height + ChunkSize - 1) / ChunkSize;
            bool sameLayout = columns == ChunkColumns && rows == ChunkRows && _buffers.Length == columns * rows;
            ChunkColumns = columns;
            ChunkRows = rows;
            _verifyCursor = 0;
            if (sameLayout)
            {
                // Same chunk grid but the last chunks may differ in size if the map changed.
                bool sizesMatch = true;
                for (int i = 0; i < _buffers.Length && sizesMatch; i++)
                {
                    var r = GetChunkRect(i);
                    sizesMatch = _buffers[i].Length == r.Width * r.Height;
                }
                if (sizesMatch)
                    return;
            }

            int count = columns * rows;
            _shadeRects = new Rectangle[count];
            _buffers = new Color[count][];
            for (int i = 0; i < count; i++)
            {
                var rect = GetChunkRect(i);
                _buffers[i] = new Color[rect.Width * rect.Height];
            }
        }

        private void ShadeRect(IDigArtStyle style, in DigShadeContext context, int chunkIndex, Rectangle rect)
        {
            var chunk = GetChunkRect(chunkIndex);
            var buffer = _buffers[chunkIndex];
            for (int y = rect.Top; y < rect.Bottom; y++)
            {
                int write = ((y - chunk.Y) * chunk.Width) + (rect.Left - chunk.X);
                for (int x = rect.Left; x < rect.Right; x++)
                    buffer[write++] = style.ShadeCell(context, x, y);
            }
        }
    }

    /// <summary>On the terrain entity of a freshly built level: a raster already shaded off the game thread
    /// (DigLevelPrefetcher). The styled renderer adopts it on its first sync if it matches the map, style and back
    /// wall, and removes the component either way.</summary>
    public struct DigPrebuiltRasterComponent
    {
        public DigTerrainRaster Raster;
    }
}
