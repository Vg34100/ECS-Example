using System;
using System.Runtime.InteropServices;

namespace ECS_Base.Mechanics.Input
{
    /// <summary>What the confinement rule looks at, sampled once per update.</summary>
    public readonly struct CursorConfinementState
    {
        public CursorConfinementState(bool windowFocused, bool fullscreen, bool windowedSetting, bool gameplayActive, bool simulatedInput)
        {
            WindowFocused = windowFocused;
            Fullscreen = fullscreen;
            WindowedSetting = windowedSetting;
            GameplayActive = gameplayActive;
            SimulatedInput = simulatedInput;
        }

        /// <summary>The game window has keyboard focus (alt-tab away = false).</summary>
        public bool WindowFocused { get; }
        public bool Fullscreen { get; }
        /// <summary>The player's "confine mouse" choice, used in windowed mode only (fullscreen always confines).</summary>
        public bool WindowedSetting { get; }
        /// <summary>Live play: no menu, pause, title or results screen is up.</summary>
        public bool GameplayActive { get; }
        /// <summary>Autoplay / tests: real devices are ignored, so the real cursor must never be touched.</summary>
        public bool SimulatedInput { get; }
    }

    /// <summary>Something that can grab and release the OS cursor for the game window.</summary>
    public interface ICursorGrab
    {
        void SetGrabbed(bool grabbed);
    }

    /// <summary>
    /// Keeps the OS cursor inside the game window while the player is actually playing, so a flick of the mouse
    /// (twin-stick aim, dig direction) never clicks the desktop or a second monitor. Released whenever the window
    /// loses focus, a menu / pause / title screen is up, autoplay drives the input, and on exit, so it never traps
    /// the player. Always on in fullscreen; in a window it follows <see cref="CursorConfinementState.WindowedSetting"/>.
    /// Only the cursor's movement is limited: positions are still absolute window pixels, so the Letterbox /
    /// RenderResolution pointer mapping (InputDevices.PointerTransform) is unchanged.
    /// </summary>
    public sealed class CursorConfinement
    {
        private readonly ICursorGrab _grab;
        private bool? _applied;

        public CursorConfinement(ICursorGrab grab) => _grab = grab;

        /// <summary>The rule, without side effects.</summary>
        public static bool ShouldConfine(in CursorConfinementState state) =>
            !state.SimulatedInput && state.WindowFocused && state.GameplayActive && (state.Fullscreen || state.WindowedSetting);

        /// <summary>Whether the cursor is currently grabbed (as last applied).</summary>
        public bool IsConfined => _applied == true;

        /// <summary>Applies the rule; only calls the backend when the answer changes.</summary>
        public bool Update(in CursorConfinementState state)
        {
            bool want = ShouldConfine(state);
            if (_applied != want)
            {
                // Under autoplay the cursor was never grabbed: do not even send the "release".
                if (!(state.SimulatedInput && _applied == null)) _grab?.SetGrabbed(want);
                _applied = want;
            }
            return want;
        }

        /// <summary>Unconditional release (exit, window deactivated, restart).</summary>
        public void Release()
        {
            if (_applied == true) _grab?.SetGrabbed(false);
            if (_applied != null) _applied = false;
        }
    }

    /// <summary>DesktopGL (SDL2) backend: SDL_SetWindowGrab on the game window handle. Failures disable it quietly.</summary>
    public sealed class SdlCursorGrab : ICursorGrab
    {
        private readonly Func<IntPtr> _window;
        private bool _broken;

        public SdlCursorGrab(Func<IntPtr> window) => _window = window;

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
        private static extern void SDL_SetWindowGrab(IntPtr window, int grabbed);

        public void SetGrabbed(bool grabbed)
        {
            if (_broken) return;
            IntPtr handle = _window();
            if (handle == IntPtr.Zero) return;
            try { SDL_SetWindowGrab(handle, grabbed ? 1 : 0); }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException)
            {
                _broken = true;
                Console.WriteLine($"[cursor] confinement unavailable: {ex.Message}");
            }
        }
    }
}
