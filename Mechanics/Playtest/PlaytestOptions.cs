using System;
using System.Globalization;
using System.IO;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>
    /// Command line for unattended playtests: <c>ECS-Base vector --autoplay [--record clip.mp4] [--seconds 30]
    /// [--bot name] [--out dir] [--ffmpeg path] [--show] [--realtime]</c>.
    /// Autoplay means: the prototype's bot drives input (real devices ignored), sound is off, saves go to a
    /// throwaway copy under the output folder, and the window stays hidden unless --show.
    /// </summary>
    public sealed class PlaytestOptions
    {
        public bool Autoplay;
        public string RecordPath;
        public float Seconds = 30f;
        public string Bot = "default";
        public string Scenario = "";
        public string OutputDirectory;
        public string FfmpegPath;
        public bool ShowWindow;
        public bool Realtime;
        public int RecordFps = 30;
        /// <summary>Recorded frame size (--size 2560x1440). Default: the 1280x720 back buffer.</summary>
        public int FrameWidth, FrameHeight;
        /// <summary>--restart-every S: force a world restart every S seconds (restart-leak measurement; implies --gpu-census).</summary>
        public float RestartEvery;
        /// <summary>--gpu-census: after every world restart, log the live GPU objects (after a GC) to stdout as [gpu] lines.</summary>
        public bool GpuCensus;
        /// <summary>--perf: per-system frame timing, [perf] lines in stdout every 10 game seconds (FrameProfiler).</summary>
        public bool Perf;
        /// <summary>--record-sfx [file]: every sound the game asks for, with the playtest time (SoundEventRecorder), for offline mixes (default file: sfx-events.txt in the output folder).</summary>
        public string RecordSfxPath;

        public static PlaytestOptions Parse(string[] args)
        {
            var o = new PlaytestOptions();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
                switch (a)
                {
                    case "--autoplay": o.Autoplay = true; break;
                    case "--record": o.RecordPath = Next(); o.Autoplay = true; break;
                    case "--seconds": o.Seconds = float.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--bot": o.Bot = Next(); break;
                    case "--scenario": o.Scenario = Next(); break;
                    case "--out": o.OutputDirectory = Next(); break;
                    case "--ffmpeg": o.FfmpegPath = Next(); break;
                    case "--fps": o.RecordFps = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--show": o.ShowWindow = true; break;
                    case "--realtime": o.Realtime = true; break;
                    case "--restart-every": o.RestartEvery = float.Parse(Next(), CultureInfo.InvariantCulture); o.GpuCensus = true; break;
                    case "--gpu-census": o.GpuCensus = true; break;
                    case "--perf": o.Perf = true; break;
                    case "--record-sfx": o.RecordSfxPath = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? Next() : ""; break;
                    case "--size":
                    {
                        string[] size = Next().ToLowerInvariant().Split('x');
                        o.FrameWidth = int.Parse(size[0], CultureInfo.InvariantCulture);
                        o.FrameHeight = int.Parse(size[1], CultureInfo.InvariantCulture);
                        break;
                    }
                }
            }
            if (o.RecordPath != null) o.RecordPath = Path.GetFullPath(o.RecordPath);
            o.OutputDirectory ??= o.RecordPath != null
                ? Path.GetDirectoryName(o.RecordPath)
                : Path.Combine(AppContext.BaseDirectory, "playtest");
            o.OutputDirectory = Path.GetFullPath(o.OutputDirectory);
            if (o.RecordSfxPath != null) o.RecordSfxPath = Path.GetFullPath(o.RecordSfxPath == "" ? Path.Combine(o.OutputDirectory, "sfx-events.txt") : o.RecordSfxPath);
            o.FfmpegPath ??= Environment.GetEnvironmentVariable("ECS_FFMPEG") ?? "ffmpeg";
            return o;
        }
    }
}
