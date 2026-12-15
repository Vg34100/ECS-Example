using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>How "fullscreen" is made on DesktopGL.</summary>
    public enum FullscreenStyle
    {
        /// <summary>SDL fullscreen-desktop (topmost popup the size of the monitor). The default.</summary>
        Desktop,
        /// <summary>A plain borderless window placed over the monitor (no SDL fullscreen flag, not topmost). --borderless-window</summary>
        BorderlessWindow
    }

    /// <summary>
    /// Window/monitor sizing rules for the fullscreen and resize paths (pure functions, tested) plus the SDL lookups
    /// they need on DesktopGL. MonoGame's CurrentDisplayMode is always the primary monitor; SDL fullscreen uses the
    /// monitor the window is on, so the back buffer must follow the window, not the primary display.
    /// </summary>
    public static class WindowDisplay
    {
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
