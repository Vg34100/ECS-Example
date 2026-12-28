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
            ECS_Base.Mechanics.Audio.AudioOutput.Silent = true; // no sound at all, not just volume 0
            ECS_Base.Mechanics.Input.Rumble.RumbleOutput.Blocked = true; // and never vibrate a real controller
            Environment.SetEnvironmentVariable("SDL_WINDOW_NO_ACTIVATION_WHEN_SHOWN", "1");
        }

        /// <summary>Call from Game1.Initialize once the window and graphics device exist.</summary>
        public void Start(Game game)
        {
            InputDevices.Override = Input;
            SoundEffect.MasterVolume = 0f;
            if (!Options.ShowWindow) TryHideWindow(game.Window.Handle);
            _updatesPerFrame = Math.Max(1, (int)MathF.Round(60f / Options.RecordFps));
            if (Options.RecordSfxPath != null)
            {
                ECS_Base.Mechanics.Audio.SoundEventRecorder.Clear();
                ECS_Base.Mechanics.Audio.SoundEventRecorder.Clock = () => Time;
                ECS_Base.Mechanics.Audio.SoundEventRecorder.Active = true;
            }
            if (Options.RecordPath != null)
            {
                var pp = game.GraphicsDevice.PresentationParameters;
                int width = Options.FrameWidth > 0 ? Options.FrameWidth : pp.BackBufferWidth;
                int height = Options.FrameHeight > 0 ? Options.FrameHeight : pp.BackBufferHeight;
                _frame = new RenderTarget2D(game.GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
                _recorder = new PlaytestRecorder(Options.FfmpegPath, Options.RecordPath, width, height, Options.RecordFps);
            }
        }

        public void BeforeUpdate(World world) => _bot?.Step(world, Time, StepSeconds, Input);

        public void AfterUpdate()
        {
            HideAfterLoopStart();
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
            if (Options.RecordSfxPath != null)
            {
                ECS_Base.Mechanics.Audio.SoundEventRecorder.Active = false;
                ECS_Base.Mechanics.Audio.SoundEventRecorder.Save(Options.RecordSfxPath);
                Log($"sound requests -> {Options.RecordSfxPath}");
            }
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
            // MonoGame shows the window once more when its loop starts (after Initialize). On Windows, make our windows
            // tool windows that never activate: no taskbar button, never brought to the front. Hidden again after the first update.
            if (OperatingSystem.IsWindows()) StealthWindows();
        }

        private bool _hiddenAfterShow;

        /// <summary>Called after the first update: the loop has shown the window by now, hide it for good.</summary>
        private void HideAfterLoopStart()
        {
            if (_hiddenAfterShow || Options.ShowWindow || !OperatingSystem.IsWindows()) return;
            _hiddenAfterShow = true;
            try { foreach (var hwnd in OwnWindows()) ShowWindow(hwnd, SW_HIDE); }
            catch (Exception ex) { Log($"could not hide window: {ex.Message}"); }
        }

        private void StealthWindows()
        {
            try
            {
                foreach (var hwnd in OwnWindows())
                {
                    long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                    style = (style | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE) & ~WS_EX_APPWINDOW;
                    SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
                    SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
                }
            }
            catch (Exception ex) { Log($"could not make window a tool window: {ex.Message}"); }
        }

        private static System.Collections.Generic.List<IntPtr> OwnWindows()
        {
            var found = new System.Collections.Generic.List<IntPtr>();
            uint pid = (uint)Environment.ProcessId;
            EnumWindows((hwnd, _) =>
            {
                GetWindowThreadProcessId(hwnd, out uint owner);
                if (owner == pid) found.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private const int GWL_EXSTYLE = -20, SW_HIDE = 0;
        private const long WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_APPWINDOW = 0x40000;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_FRAMECHANGED = 0x20;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
    }
}
