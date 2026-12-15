using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dev-only timing for Dig level changes (GO DEEPER / any world rebuild): build phases (<see cref="Lap"/>) and the
    /// frames around the swap (<see cref="DigPerfProbe"/>), written to stdout as <c>[dig-perf] ...</c>. Off unless
    /// <see cref="Enabled"/> (DigDemoConfig turns it on in DevMode and in autoplay); tests never turn it on. Thread-safe:
    /// background level builds lap into their own per-thread list.
    /// </summary>
    public static class DigPerf
    {
        public static volatile bool Enabled;

        /// <summary>Per thread: a background level build laps into its own list, not the game thread's.</summary>
        [ThreadStatic] private static List<(string name, double ms)> _phases;
        private static List<(string name, double ms)> Phases => _phases ??= new List<(string, double)>();

        /// <summary>Start of a timed section (0 when off).</summary>
        public static long Start() => Enabled ? Stopwatch.GetTimestamp() : 0;

        /// <summary>Records the time since <paramref name="started"/> as phase <paramref name="name"/> and restarts the lap.</summary>
        public static void Lap(ref long started, string name)
        {
            if (!Enabled || started == 0) return;
            long now = Stopwatch.GetTimestamp();
            double ms = (now - started) * 1000.0 / Stopwatch.Frequency;
            started = now;
            Phases.Add((name, ms));
        }

        /// <summary>Phases recorded since the last call, as "name 1.2 ms, ...", cleared by this call.</summary>
        public static string TakePhases()
        {
            var text = string.Join(", ", Phases.Select(p => $"{p.name} {p.ms:0.0}"));
            Phases.Clear();
            return text;
        }

        public static void Log(string line)
        {
            if (Enabled) Console.WriteLine("[dig-perf] " + line);
        }

        // ---- frames around a world swap ----

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static double _lastFrameAt = -1;
        private static readonly Queue<double> Steady = new Queue<double>();
        private static int _framesSinceRebuild = int.MaxValue;
        private static double _rebuildAt;
        private static int _gc0, _gc1, _gc2;
        private static readonly Dictionary<string, double> FrameSystems = new Dictionary<string, double>();

        /// <summary>Called from the config when a world is (re)built: the next frames are reported.</summary>
        public static void NoteRebuild(string what)
        {
            if (!Enabled) return;
            _rebuildAt = Clock.Elapsed.TotalMilliseconds;
            _framesSinceRebuild = 0;
            _gc0 = GC.CollectionCount(0); _gc1 = GC.CollectionCount(1); _gc2 = GC.CollectionCount(2);
            Log($"rebuild {what}: since last frame start {(_lastFrameAt < 0 ? 0 : _rebuildAt - _lastFrameAt):0.0} ms");
        }

        /// <summary>Hook for <see cref="SystemManager.Timing"/>: sums per-system time for the frames being reported.</summary>
        public static void OnSystemTimed(object system, bool draw, double ms)
        {
            if (_framesSinceRebuild > FramesReported) return;
            string key = (draw ? "D:" : "U:") + system.GetType().Name;
            FrameSystems[key] = FrameSystems.TryGetValue(key, out var sum) ? sum + ms : ms;
        }

        public const int FramesReported = 4;

        /// <summary>Called at the very start of each Update (first system of the pipeline).</summary>
        public static void FrameStart()
        {
            if (!Enabled) return;
            double now = Clock.Elapsed.TotalMilliseconds;
            double interval = _lastFrameAt < 0 ? 0 : now - _lastFrameAt;
            _lastFrameAt = now;
            if (_framesSinceRebuild <= FramesReported)
            {
                double median = Median();
                var top = FrameSystems.OrderByDescending(p => p.Value).Take(6).Select(p => $"{p.Key} {p.Value:0.0}");
                string label = _framesSinceRebuild == 0
                    ? $"swap (old frame start -> first new update, 2 frames; rebuild start -> here {now - _rebuildAt:0.0} ms)"
                    : $"frame +{_framesSinceRebuild}";
                Log($"{label}: {interval:0.0} ms (steady median {median:0.0}); systems: {string.Join(", ", top)}" +
                    (_framesSinceRebuild == 0 ? $"; GC since rebuild g0 {GC.CollectionCount(0) - _gc0} g1 {GC.CollectionCount(1) - _gc1} g2 {GC.CollectionCount(2) - _gc2}" : ""));
                FrameSystems.Clear();
                _framesSinceRebuild++;
                return;
            }
            if (interval > 0)
            {
                Steady.Enqueue(interval);
                while (Steady.Count > 240) Steady.Dequeue();
            }
        }

        private static double Median()
        {
            if (Steady.Count == 0) return 0;
            var sorted = Steady.OrderBy(v => v).ToList();
            return sorted[sorted.Count / 2];
        }
    }

    /// <summary>First system of Dig's pipeline when <see cref="DigPerf.Enabled"/>: marks frame starts.</summary>
    public sealed class DigPerfProbe
    {
        public void Update(World world) => DigPerf.FrameStart();
    }
}
