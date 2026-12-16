using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>How to pre-shade a prefetched level's terrain (the style and back wall the next world will draw with).
    /// Only ask for it once <see cref="DigArtAssets.Loaded"/> is settled: the shading reads the hand-drawn tiles.</summary>
    public readonly struct DigRasterRequest
    {
        public readonly DigArtStyleKind Style;
        public readonly DigBackWallVariant BackWall;

        public DigRasterRequest(DigArtStyleKind style, DigBackWallVariant backWall)
        {
            Style = style;
            BackWall = backWall;
        }
    }

    /// <summary>A generated level, plus its terrain raster already shaded (null when not asked for or CLASSIC).</summary>
    public sealed class DigPrefetchedLevel
    {
        public DigLevelResult Map;
        public DigTerrainRaster Raster;
        public DigArtStyleKind RasterStyle;
        public DigBackWallVariant RasterBackWall;
    }

    /// <summary>
    /// Builds the next shift level on a background thread while the current one is played, so GO DEEPER does not
    /// freeze for the generator (~220 ms Release, ~540 ms Debug) and the terrain's first full shading (~45 ms).
    /// Generation is deterministic by <see cref="DigLevelSpec"/> (own <c>Random</c>s, no shared mutable state), so a
    /// prefetched level is identical to one generated on the spot. One instance per game (DigDemoConfig), no statics.
    /// <see cref="Take"/> returns the finished job (waiting for it if it is still running) or generates synchronously.
    /// Rasters handed out by an earlier Take are recycled into later jobs (same 4x3 size: no big re-allocations).
    /// </summary>
    public sealed class DigLevelPrefetcher
    {
        /// <summary>Unclaimed jobs kept at most (the player picks GO DEEPER or CLOCK OUT: one next level at a time).</summary>
        public const int MaxJobs = 2;

        private readonly object _gate = new object();
        private readonly List<(string key, Task<DigPrefetchedLevel> job)> _jobs = new List<(string, Task<DigPrefetchedLevel>)>();
        private readonly Stack<DigTerrainRaster> _spareRasters = new Stack<DigTerrainRaster>();
        private DigTerrainRaster _handedOut;

        /// <summary>False runs jobs inline on the calling thread (tests that want no threads).</summary>
        public bool Background { get; set; } = true;

        public static string KeyOf(DigLevelSpec spec) =>
            $"{spec.Seed}/{spec.BiomeIndex}/{spec.Station}/{spec.Richness:R}/{spec.Columns}x{spec.Rows}/{spec.Threat}/{spec.LevelInBiome}/{spec.DiveSegment}";

        /// <summary>Starts building <paramref name="spec"/> unless it is already queued. Returns the job.</summary>
        public Task<DigPrefetchedLevel> Prefetch(DigLevelSpec spec, DigRasterRequest? raster = null)
        {
            string key = KeyOf(spec);
            DigTerrainRaster reuse = null;
            lock (_gate)
            {
                foreach (var (k, existing) in _jobs)
                    if (k == key) return existing;
                while (_jobs.Count >= MaxJobs) _jobs.RemoveAt(0); // an abandoned job just finishes and is dropped
                if (raster.HasValue && DigArtStyles.Get(raster.Value.Style).UsesStyledRenderer && _spareRasters.Count > 0)
                    reuse = _spareRasters.Pop();
            }

            Task<DigPrefetchedLevel> job;
            if (Background)
            {
                var source = new TaskCompletionSource<DigPrefetchedLevel>(TaskCreationOptions.RunContinuationsAsynchronously);
                var thread = new Thread(() =>
                {
                    try { source.SetResult(Build(spec, raster, reuse)); }
                    catch (Exception ex) { source.SetException(ex); }
                })
                {
                    IsBackground = true,
                    Priority = ThreadPriority.BelowNormal, // never steal the game thread's core
                    Name = "Dig level prefetch",
                };
                thread.Start();
                job = source.Task;
            }
            else
            {
                try { job = Task.FromResult(Build(spec, raster, reuse)); }
                catch (Exception ex) { job = Task.FromException<DigPrefetchedLevel>(ex); }
            }

            lock (_gate) _jobs.Add((key, job));
            return job;
        }

        /// <summary>True if a job for <paramref name="spec"/> is queued (finished or not).</summary>
        public bool Has(DigLevelSpec spec)
        {
            string key = KeyOf(spec);
            lock (_gate)
                foreach (var (k, _) in _jobs)
                    if (k == key) return true;
            return false;
        }

        /// <summary>The level for <paramref name="spec"/>: the prefetched one (waits if still running) or a fresh
        /// synchronous build. <paramref name="waitedMs"/> = how long this call blocked on a running job.</summary>
        public DigPrefetchedLevel Take(DigLevelSpec spec, out bool prefetched, out double waitedMs)
        {
            string key = KeyOf(spec);
            Task<DigPrefetchedLevel> job = null;
            lock (_gate)
            {
                for (int i = 0; i < _jobs.Count; i++)
                    if (_jobs[i].key == key) { job = _jobs[i].job; _jobs.RemoveAt(i); break; }
                // The world that drew with the last handed-out raster is gone by now (Take runs while the next world is built).
                if (_handedOut != null) { _spareRasters.Push(_handedOut); _handedOut = null; }
                while (_spareRasters.Count > 2) _spareRasters.Pop();
            }

            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            DigPrefetchedLevel result = null;
            prefetched = false;
            if (job != null)
            {
                try
                {
                    result = job.GetAwaiter().GetResult();
                    prefetched = true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[dig] level prefetch failed ({ex.Message}): generating now");
                }
            }
            waitedMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            result ??= new DigPrefetchedLevel { Map = DigLevelGenerator.Generate(spec) };
            if (result.Raster != null)
                lock (_gate) _handedOut = result.Raster;
            return result;
        }

        private static DigPrefetchedLevel Build(DigLevelSpec spec, DigRasterRequest? raster, DigTerrainRaster reuse)
        {
            long total = DigPerf.Start();
            var result = new DigPrefetchedLevel { Map = DigLevelGenerator.Generate(spec) };
            if (raster is DigRasterRequest wanted)
            {
                var style = DigArtStyles.Get(wanted.Style);
                if (style.UsesStyledRenderer)
                {
                    long perf = DigPerf.Start();
                    result.Raster = reuse ?? new DigTerrainRaster();
                    var map = result.Map;
                    // Same arrays the world will hold (DigShiftFactory wraps map.Cells / map.Walls): the renderer adopts
                    // this raster without a rebuild.
                    var shadeWorld = new DigWorldComponent(map.Width, map.Height, map.SurfaceY, map.Cells, map.Walls, spec.Seed) { FixedBiome = map.Biome };
                    result.Raster.Sync(ref shadeWorld, style, wanted.BackWall);
                    result.RasterStyle = wanted.Style;
                    result.RasterBackWall = wanted.BackWall;
                    DigPerf.Lap(ref perf, "shade");
                }
            }
            DigPerf.Lap(ref total, "total");
            DigPerf.Log($"prefetched level seed {spec.Seed} on a background thread{(reuse != null ? " (recycled raster)" : "")}: {DigPerf.TakePhases()} (ms)");
            return result;
        }
    }
}
