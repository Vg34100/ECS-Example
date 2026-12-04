using System;

namespace ECS_Base.Mechanics.Core
{
    /// <summary>
    /// Developer-only tools (debug overlays, cheats). On in Debug builds, off in Release builds,
    /// which is what players get. Override at launch with --dev / --no-dev.
    /// </summary>
    public static class DevMode
    {
#if DEBUG
        public static bool Enabled { get; set; } = true;
#else
        public static bool Enabled { get; set; } = false;
#endif

        public static void ApplyArgs(string[] args)
        {
            if (Array.IndexOf(args, "--dev") >= 0) Enabled = true;
            if (Array.IndexOf(args, "--no-dev") >= 0) Enabled = false;
        }
    }
}
