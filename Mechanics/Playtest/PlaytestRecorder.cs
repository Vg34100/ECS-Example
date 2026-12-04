using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>
    /// Writes rendered frames straight into ffmpeg (raw RGBA over stdin). Works with the window hidden
    /// because frames come from a render target, not the screen. No audio track.
    /// </summary>
    public sealed class PlaytestRecorder : IDisposable
    {
        private readonly Process _ffmpeg;
        private readonly Stream _stdin;
        private readonly int _width, _height;
        private Color[] _pixels;
        private byte[] _bytes;
        public int FramesWritten { get; private set; }

        public PlaytestRecorder(string ffmpegPath, string outputPath, int width, int height, int fps)
        {
            _width = width; _height = height;
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            var info = new ProcessStartInfo(ffmpegPath)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (var arg in new[] {
                "-y", "-hide_banner", "-loglevel", "error",
                "-f", "rawvideo", "-pix_fmt", "rgba", "-s", $"{width}x{height}", "-r", fps.ToString(), "-i", "-",
                // Normal 1280x720 runs are shrunk to keep files small; a bigger --size frame is kept as is (sharpness checks).
                "-vf", width > 1280 ? "null" : "scale=960:-2", "-c:v", "libx264", "-preset", "veryfast", "-crf", width > 1280 ? "16" : "23", "-pix_fmt", "yuv420p",
                "-movflags", "+faststart", outputPath })
                info.ArgumentList.Add(arg);
            _ffmpeg = Process.Start(info) ?? throw new InvalidOperationException("ffmpeg did not start");
            _ffmpeg.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Console.WriteLine($"[ffmpeg] {e.Data}"); };
            _ffmpeg.BeginErrorReadLine();
            _stdin = _ffmpeg.StandardInput.BaseStream;
        }

        public void Capture(RenderTarget2D frame)
        {
            int count = _width * _height;
            _pixels ??= new Color[count];
            _bytes ??= new byte[count * 4];
            frame.GetData(_pixels);
            for (int i = 0, b = 0; i < count; i++, b += 4)
            {
                var c = _pixels[i];
                _bytes[b] = c.R; _bytes[b + 1] = c.G; _bytes[b + 2] = c.B; _bytes[b + 3] = 255;
            }
            _stdin.Write(_bytes, 0, _bytes.Length);
            FramesWritten++;
        }

        public void Dispose()
        {
            try { _stdin.Flush(); _stdin.Dispose(); } catch { }
            if (!_ffmpeg.WaitForExit(30000)) { try { _ffmpeg.Kill(); } catch { } }
            _ffmpeg.Dispose();
        }
    }
}
