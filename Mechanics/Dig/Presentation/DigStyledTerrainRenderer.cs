using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Systems;

namespace ECS_Base.Mechanics.Dig.Presentation
{
    /// <summary>
    /// GPU side of the styled terrain (used by DigTerrainRenderSystem when the active style is not CLASSIC):
    /// one texture per 64x64 chunk, re-uploaded only for chunks the raster re-shaded, then the styled actors.
    /// Drawn with point sampling so cells stay crisp at any zoom. Logs timings to stdout every ~10 s.
    /// </summary>
    public sealed class DigStyledTerrainRenderer : System.IDisposable
    {
        /// <summary>World restarts (every Dig screen change) drop this: free the GPU objects it made (the white pixel is shared).</summary>
        public void Dispose()
        {
            foreach (var t in _textures) t?.Dispose();
            _textures = Array.Empty<Texture2D>();
            _actors.Dispose();
        }

        private readonly GraphicsDevice _device;
        private DigTerrainRaster _raster = new DigTerrainRaster();
        private readonly DigActorPainter _actors;
        private Texture2D[] _textures = Array.Empty<Texture2D>();
        private int _columns;
        private int _rows;

        // Perf stats (wall clock, this renderer only).
        private double _syncTotal, _syncMax, _uploadTotal, _drawTotal;
        private int _frames, _shadedTotal;
        private long _pixelsTotal;
        private double _lastFullRebuildMs;

        public DigStyledTerrainRenderer(GraphicsDevice device)
        {
            _device = device;
            _actors = new DigActorPainter(device);
        }

        public void Sync(World world, IDigArtStyle style)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            var backWall = DigPresentation.Get(world).BackWall;
            if (world.TryGetComponent<DigPrebuiltRasterComponent>(worldEntity, out var prebuilt))
            {
                world.RemoveComponent<DigPrebuiltRasterComponent>(worldEntity);
                if (prebuilt.Raster != null && prebuilt.Raster.Matches(digWorld, style.Kind, backWall))
                {
                    var adoptTimer = Stopwatch.StartNew();
                    _raster = prebuilt.Raster;
                    _raster.VerifyAll(digWorld);
                    DigPerf.Log($"adopted the prefetched terrain raster (verify {adoptTimer.Elapsed.TotalMilliseconds:0.0} ms)");
                }
                else DigPerf.Log("prefetched terrain raster does not match (style / back wall changed): full rebuild");
            }

            bool wasDirty = digWorld.TextureDirty;
            _raster.Sync(ref digWorld, style, backWall);
            if (wasDirty)
                world.AddComponent(worldEntity, digWorld);

            _syncTotal += _raster.LastSyncMs;
            _syncMax = Math.Max(_syncMax, _raster.LastWasFullRebuild ? 0 : _raster.LastSyncMs);
            _shadedTotal += _raster.LastShadedChunks;
            _pixelsTotal += _raster.LastWasFullRebuild ? 0 : _raster.LastShadedPixels;
            if (_raster.LastWasFullRebuild)
            {
                _lastFullRebuildMs = _raster.LastSyncMs;
                Console.WriteLine($"[dig-art] {style.Name}: full rebuild {digWorld.Width}x{digWorld.Height} in {_lastFullRebuildMs:0.0} ms");
            }

            var timer = Stopwatch.StartNew();
            Upload();
            _uploadTotal += timer.Elapsed.TotalMilliseconds;
            if (_raster.LastWasFullRebuild)
                DigPerf.Log($"terrain full rebuild {digWorld.Width}x{digWorld.Height}: shade {_raster.LastSyncMs:0.0} ms ({_raster.LastPhases}), upload {timer.Elapsed.TotalMilliseconds:0.0} ms");
        }

        public void Draw(World world, IDigArtStyle style, SpriteBatch batch, Matrix view)
        {
            Sync(world, style);
            var timer = Stopwatch.StartNew();

            var visible = VisibleWorldRect(view);
            batch.Begin(transformMatrix: view, samplerState: SamplerState.PointClamp);
            for (int i = 0; i < _textures.Length; i++)
            {
                var rect = _raster.GetChunkRect(i);
                if (!rect.Intersects(visible)) continue;
                batch.Draw(_textures[i], new Vector2(rect.X, rect.Y), Color.White);
            }
            _actors.Draw(batch, world, style, _raster.LastContext, visible);
            batch.End();

            _drawTotal += timer.Elapsed.TotalMilliseconds;
            if (++_frames >= 600)
            {
                Console.WriteLine($"[dig-art] {style.Name}: per frame sync {_syncTotal / _frames:0.000} ms (max {_syncMax:0.00}), " +
                                  $"upload {_uploadTotal / _frames:0.000} ms, draw {_drawTotal / _frames:0.000} ms, " +
                                  $"{_shadedTotal} chunk updates / {_pixelsTotal} px re-shaded over {_frames} frames, last full rebuild {_lastFullRebuildMs:0.0} ms");
                _syncTotal = _syncMax = _uploadTotal = _drawTotal = 0;
                _frames = _shadedTotal = 0;
                _pixelsTotal = 0;
            }
        }

        /// <summary>World-space rectangle the back buffer shows through <paramref name="view"/> (plus a cell of slack).</summary>
        private Rectangle VisibleWorldRect(Matrix view)
        {
            var viewport = _device.Viewport;
            var inverse = Matrix.Invert(view);
            var a = Vector2.Transform(Vector2.Zero, inverse);
            var b = Vector2.Transform(new Vector2(viewport.Width, viewport.Height), inverse);
            int left = (int)MathF.Floor(MathF.Min(a.X, b.X)) - 1;
            int top = (int)MathF.Floor(MathF.Min(a.Y, b.Y)) - 1;
            int right = (int)MathF.Ceiling(MathF.Max(a.X, b.X)) + 1;
            int bottom = (int)MathF.Ceiling(MathF.Max(a.Y, b.Y)) + 1;
            return new Rectangle(left, top, right - left, bottom - top);
        }

        private void Upload()
        {
            var pending = _raster.TakePendingUploads();
            if (pending.Count == 0)
                return;

            if (_columns != _raster.ChunkColumns || _rows != _raster.ChunkRows || _textures.Length != _columns * _rows)
            {
                foreach (var t in _textures) t?.Dispose();
                _columns = _raster.ChunkColumns;
                _rows = _raster.ChunkRows;
                _textures = new Texture2D[_columns * _rows];
                for (int i = 0; i < _textures.Length; i++)
                {
                    var rect = _raster.GetChunkRect(i);
                    _textures[i] = new Texture2D(_device, rect.Width, rect.Height);
                }
            }

            foreach (int i in pending)
            {
                var rect = _raster.GetChunkRect(i);
                if (_textures[i].Width != rect.Width || _textures[i].Height != rect.Height)
                {
                    _textures[i].Dispose();
                    _textures[i] = new Texture2D(_device, rect.Width, rect.Height);
                }
                _textures[i].SetData(_raster.GetChunkBuffer(i));
            }
        }
    }
}
