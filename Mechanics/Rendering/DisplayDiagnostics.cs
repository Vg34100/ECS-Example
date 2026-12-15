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
