using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>How "fullscreen" is made on DesktopGL.</summary>
    public enum FullscreenStyle
    {
        /// <summary>SDL fullscreen-desktop (topmost popup the size of the monitor). The default until 2026-12-24; now --sdl-fullscreen.</summary>
        Desktop,
        /// <summary>
        /// A plain borderless window placed over the monitor (no SDL fullscreen flag, not topmost, no mode switch). The default
        /// since 2026-12-24. With <see cref="WindowDisplay.BorderlessOverscan"/> it is a little taller than the monitor so the
        /// compositor keeps presenting it like any window instead of handing the driver a direct (fullscreen) flip.
        /// </summary>
        BorderlessWindow,
        /// <summary>Exclusive fullscreen with a hardware mode switch at the monitor's resolution. --exclusive-fullscreen</summary>
        Exclusive
    }

    /// <summary>
    /// Window/monitor sizing rules for the fullscreen and resize paths (pure functions, tested) plus the SDL lookups
    /// they need on DesktopGL. MonoGame's CurrentDisplayMode is always the primary monitor; SDL fullscreen uses the
    /// monitor the window is on, so the back buffer must follow the window, not the primary display.
    /// </summary>
    public static class WindowDisplay
    {
        /// <summary>
        /// Extra rows below the monitor for <see cref="FullscreenStyle.BorderlessWindow"/> (0 = exactly the monitor:
        /// --borderless-exact). A window that exactly covers the monitor is promoted by the compositor/driver to a direct
        /// flip, the path the "diagonal half-black, fractured blocks" fullscreen glitch was seen on.
        /// </summary>
        public static int BorderlessOverscan { get; set; } = 1;

        /// <summary>Reads the display launch flags (--sdl-fullscreen, --exclusive-fullscreen, --borderless-window, --borderless-exact).</summary>
        public static FullscreenStyle StyleFromArgs(string[] args, out int overscan)
        {
            overscan = Array.IndexOf(args, "--borderless-exact") >= 0 ? 0 : 1;
            if (Array.IndexOf(args, "--exclusive-fullscreen") >= 0) return FullscreenStyle.Exclusive;
            if (Array.IndexOf(args, "--sdl-fullscreen") >= 0) return FullscreenStyle.Desktop;
            return FullscreenStyle.BorderlessWindow;
        }

        /// <summary>The window rectangle for borderless fullscreen over <paramref name="monitor"/>.</summary>
        public static Rectangle BorderlessWindowBounds(Rectangle monitor, int overscan) =>
            new Rectangle(monitor.X, monitor.Y, monitor.Width, monitor.Height + Math.Max(0, overscan));

        /// <summary>
        /// True when the back buffer no longer matches the window's client area (e.g. fullscreen on a second monitor
        /// of another size, or a DPI / taskbar change while fullscreen). Drawing then goes to a back buffer of the wrong
        /// size: the image is cropped or stretched by the driver. Minimised (empty) client areas never ask for a resync.
        /// </summary>
        public static bool NeedsBackBufferResync(Point backBuffer, Rectangle client) =>
            client.Width > 0 && client.Height > 0 && (client.Width != backBuffer.X || client.Height != backBuffer.Y);

        /// <summary>The monitor rectangle to cover: the window's own display when known, else the primary display mode.</summary>
        public static Rectangle ChooseFullscreenBounds(Rectangle? windowDisplay, Point primaryMode)
        {
            if (windowDisplay is Rectangle d && d.Width > 0 && d.Height > 0) return d;
            return new Rectangle(0, 0, Math.Max(1, primaryMode.X), Math.Max(1, primaryMode.Y));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SdlRect { public int X, Y, W, H; }

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetWindowDisplayIndex(IntPtr window);

        [DllImport("SDL2", CallingConvention = CallingConvention.Cdecl)]
        private static extern int SDL_GetDisplayBounds(int displayIndex, out SdlRect rect);

        /// <summary>Bounds (desktop coordinates) of the monitor the SDL window is on, or null if SDL can't say.</summary>
        public static Rectangle? DisplayBoundsOf(IntPtr sdlWindow)
        {
            if (sdlWindow == IntPtr.Zero) return null;
            try
            {
                int index = SDL_GetWindowDisplayIndex(sdlWindow);
                if (index < 0 || SDL_GetDisplayBounds(index, out var r) != 0) return null;
                return new Rectangle(r.X, r.Y, r.W, r.H);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException)
            {
                return null;
            }
        }
    }
}
