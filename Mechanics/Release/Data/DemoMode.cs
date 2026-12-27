using System;
using System.IO;

namespace ECS_Base.Mechanics.Release.Data
{
    /// <summary>
    /// A demo build switch, off by default. On with the launch flag <c>--demo</c>, or when a file named
    /// <see cref="FlagFile"/> sits next to the executable (a release script drops it into a demo zip), so a player's
    /// shortcut needs no flags. <c>--no-demo</c> wins over both. Each game decides what the demo limits.
    /// </summary>
    public static class DemoMode
    {
        public const string FlagFile = "demo.txt";
        private static bool _enabled;
        private static readonly System.Threading.AsyncLocal<bool?> _override = new();

        /// <summary>The process-wide switch (set at launch), unless a <see cref="Scope"/> overrides it on this async flow.</summary>
        public static bool Enabled { get => _override.Value ?? _enabled; set => _enabled = value; }

        /// <summary>Tests: demo on/off for the current async flow only (parallel tests never see it). Dispose to restore.</summary>
        public static IDisposable Scope(bool enabled)
        {
            var previous = _override.Value;
            _override.Value = enabled;
            return new Restore(previous);
        }

        private sealed class Restore : IDisposable
        {
            private readonly bool? _previous;
            public Restore(bool? previous) { _previous = previous; }
            public void Dispose() => _override.Value = _previous;
        }

        public static bool Detect(string[] args, string baseDirectory)
        {
            args ??= Array.Empty<string>();
            if (Array.IndexOf(args, "--no-demo") >= 0) return false;
            if (Array.IndexOf(args, "--demo") >= 0) return true;
            try { return !string.IsNullOrEmpty(baseDirectory) && File.Exists(Path.Combine(baseDirectory, FlagFile)); }
            catch (Exception) { return false; }
        }

        public static void ApplyArgs(string[] args, string baseDirectory) => Enabled = Detect(args, baseDirectory);
    }
}
