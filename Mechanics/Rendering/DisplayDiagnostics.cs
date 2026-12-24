using System;
using System.IO;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Dev-only display log: back buffer / scene target sizes, fullscreen and window changes, focus, world restarts and
    /// scene darkness on/off, one line per change, appended to debug.txt. Off until Game1 sets <see cref="LogPath"/>
    /// (only with DevMode on; never in tests), so a sighting of a display glitch on a real screen leaves a trail.
    /// </summary>
    public static class DisplayDiagnostics
    {
        private static readonly object Gate = new();
        private static readonly DateTime Start = DateTime.Now;

        /// <summary>File to append to, or null (off).</summary>
        public static string LogPath { get; set; }

        public static bool Enabled => LogPath != null;

        // ------------------------------------------------------------------ frame summary (every SummarySeconds)
        public const double SummarySeconds = 30;
        private static int _frames, _slowFrames, _drawErrors, _targetLeaks;
        private static double _frameMs, _frameMaxMs, _summaryClock;
        private static readonly System.Collections.Generic.HashSet<string> LoggedErrors = new();
        private static double _lastLeakNote = -10;

        /// <summary>One presented frame took <paramref name="ms"/> since the last; a summary line every <see cref="SummarySeconds"/>.</summary>
        public static void NoteFrame(double ms, bool fullscreen)
        {
            if (LogPath == null || ms <= 0) return;
            _frames++;
            _frameMs += ms;
            if (ms > _frameMaxMs) _frameMaxMs = ms;
            if (ms > 50) _slowFrames++;
            _summaryClock += ms / 1000.0;
            _lastFullscreen = fullscreen;
            if (_summaryClock >= SummarySeconds) FlushSummary();
        }

        private static bool _lastFullscreen;

        /// <summary>Writes the frame summary now (also on exit) if any frames were counted.</summary>
        public static void FlushSummary()
        {
            if (LogPath == null || _frames == 0) return;
            bool fullscreen = _lastFullscreen;
            Note($"frames {_frames} in {_summaryClock:0}s (avg {_frameMs / Math.Max(1, _frames):0.0} ms, max {_frameMaxMs:0} ms, {_slowFrames} over 50 ms), " +
                 $"color pass gpu {PostProcess.PostProcessStack.StatGpuColorPasses} / cpu {PostProcess.PostProcessStack.StatReadbacks}" +
                 (PostProcess.PostProcessStack.StatReadbacks > 0 ? $" (readback avg {PostProcess.PostProcessStack.StatReadbackMs / PostProcess.PostProcessStack.StatReadbacks:0.00} ms, max {PostProcess.PostProcessStack.StatReadbackMaxMs:0.0} ms)" : "") +
                 $", scene target rebuilds {PostProcess.PostProcessStack.StatTargetRebuilds}, unbalanced scenes {PostProcess.PostProcessStack.StatUnbalanced}, draw errors {_drawErrors}, target leaks {_targetLeaks}, fullscreen {fullscreen}");
            PostProcess.PostProcessStack.ResetStats();
            _frames = _slowFrames = _drawErrors = _targetLeaks = 0;
            _frameMs = _frameMaxMs = _summaryClock = 0;
        }

        /// <summary>A draw system threw (its pass may have left a target bound): first time per system+message logged in full.</summary>
        public static void NoteDrawError(string system, string message)
        {
            if (LogPath == null) return;
            _drawErrors++;
            string key = system + ": " + message;
            if (LoggedErrors.Count > 200 || !LoggedErrors.Add(key)) return;
            Note($"draw error in {key}");
        }

        /// <summary>A draw system left a render target bound (Game1 put the right one back). At most one line a second.</summary>
        public static void NoteRenderTargetLeak(string bound, string expected)
        {
            if (LogPath == null) return;
            _targetLeaks++;
            double now = (DateTime.Now - Start).TotalSeconds;
            if (now - _lastLeakNote < 1) return;
            _lastLeakNote = now;
            Note($"render target left bound after draw systems: {bound} instead of {expected} (repaired; {_targetLeaks} this period)");
        }

        [System.Runtime.InteropServices.DllImport("opengl32.dll", EntryPoint = "glGetString")]
        private static extern IntPtr GlGetString(uint name);

        /// <summary>GL vendor / renderer / version of the current context (Windows), e.g. to see which GPU of a hybrid PC draws.</summary>
        public static string OpenGlRenderer()
        {
            try
            {
                string Get(uint n) => System.Runtime.InteropServices.Marshal.PtrToStringAnsi(GlGetString(n)) ?? "?";
                return $"{Get(0x1F00)} | {Get(0x1F01)} | GL {Get(0x1F02)}";
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException)
            {
                return "unknown (no opengl32)";
            }
        }

        public static void Note(string line)
        {
            if (LogPath == null) return;
            try
            {
                lock (Gate) File.AppendAllText(LogPath, $"[display {(DateTime.Now - Start).TotalSeconds,8:0.000}s] {line}{Environment.NewLine}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
