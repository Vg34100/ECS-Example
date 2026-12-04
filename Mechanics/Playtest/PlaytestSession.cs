using System;
using System.IO;
using System.Runtime.InteropServices;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.SaveLoad;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>
    /// One unattended run. Game1 calls <see cref="BeforeUpdate"/>, <see cref="AfterUpdate"/> and
    /// <see cref="AfterDraw"/>; everything else (bot, muted audio, save sandbox, recording, hidden window) lives here.
    /// Game time advances a fixed 1/60 s per update, so recordings and bot behaviour don't depend on machine speed.
    /// </summary>
    public sealed class PlaytestSession : IDisposable
    {
        public const float StepSeconds = 1f / 60f;

        public PlaytestOptions Options { get; }
        public BotInput Input { get; } = new BotInput();
        public float Time { get; private set; }
        public bool IsFinished => Time >= Options.Seconds;
        public bool IsRecording => _recorder != null;

        private readonly IPlaytestBot _bot;
        private PlaytestRecorder _recorder;
        private RenderTarget2D _frame;
        private int _drawCount;
        private int _updatesPerFrame;
        private readonly StreamWriter _log;

        public PlaytestSession(PlaytestOptions options, IPlaytestBot bot)
        {
            Options = options;
            _bot = bot;
            Directory.CreateDirectory(options.OutputDirectory);
            _log = new StreamWriter(Path.Combine(options.OutputDirectory, "playtest-log.txt")) { AutoFlush = true };
            Log($"autoplay bot={options.Bot} seconds={options.Seconds} record={options.RecordPath ?? "-"}");
        }

        /// <summary>Call from Program before the Game is created: sandboxes saves and stops SDL stealing focus.</summary>
        public static void PrepareProcess(PlaytestOptions options)
        {
            // Saves: a fresh copy of the real ones, so the bot sees your unlocks but can never change them.
            string saves = Path.Combine(options.OutputDirectory, "saves");
            if (Directory.Exists(saves)) Directory.Delete(saves, true);
            Directory.CreateDirectory(saves);
            if (Directory.Exists(SaveLocation.Default))
                foreach (var file in Directory.GetFiles(SaveLocation.Default, "*.json"))
                    File.Copy(file, Path.Combine(saves, Path.GetFileName(file)));
            SaveLocation.Root = saves;
            Environment.SetEnvironmentVariable("SDL_WINDOW_NO_ACTIVATION_WHEN_SHOWN", "1");
        }

        /// <summary>Call from Game1.Initialize once the window and graphics device exist.</summary>
        public void Start(Game game)
        {
            InputDevices.Override = Input;
            SoundEffect.MasterVolume = 0f;
            if (!Options.ShowWindow) TryHideWindow(game.Window.Handle);
            _updatesPerFrame = Math.Max(1, (int)MathF.Round(60f / Options.RecordFps));
            if (Options.RecordPath != null)
            {
                var pp = game.GraphicsDevice.PresentationParameters;
                int width = Options.FrameWidth > 0 ? Options.FrameWidth : pp.BackBufferWidth;
                int height = Options.FrameHeight > 0 ? Options.FrameHeight : pp.BackBufferHeight;
                _frame = new RenderTarget2D(game.GraphicsDevice, width, height);
                _recorder = new PlaytestRecorder(Options.FfmpegPath, Options.RecordPath, width, height, Options.RecordFps);
            }
        }

        public void BeforeUpdate(World world) => _bot?.Step(world, Time, StepSeconds, Input);

        public void AfterUpdate()
        {
            Input.EndFrame();
            Time += StepSeconds;
        }

        /// <summary>The render target Game1 should draw the final image into this frame, or null for the back buffer.</summary>
        public RenderTarget2D FrameTarget => _frame;

        /// <summary>Called after the frame is drawn into <see cref="FrameTarget"/>.</summary>
        public void AfterDraw()
        {
            if (_recorder == null) return;
            if (_drawCount++ % _updatesPerFrame == 0) _recorder.Capture(_frame);
        }

        public void Log(string line) => _log.WriteLine($"[{Time,7:0.00}s] {line}");

        public void Dispose()
        {
            if (_recorder != null) Log($"recorded {_recorder.FramesWritten} frames -> {Options.RecordPath}");
            Log("done");
            _recorder?.Dispose();
            _recorder = null;
            _frame?.Dispose();
            InputDevices.Override = null;
            _log.Dispose();
        }

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_HideWindow(IntPtr window);

        private void TryHideWindow(IntPtr handle)
        {
            try { SDL_HideWindow(handle); }
            catch (Exception ex) { Log($"could not hide window: {ex.Message}"); }
        }
    }
}
