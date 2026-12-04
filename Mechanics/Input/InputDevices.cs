using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Input
{
    /// <summary>Something that can stand in for the physical devices (a playtest bot, a replay).</summary>
    public interface IInputSource
    {
        KeyboardState Keyboard();
        MouseState Mouse();
        GamePadState GamePad();
    }

    /// <summary>
    /// The one place game code reads input from. Use these instead of Keyboard/Mouse/GamePad.GetState():
    /// when <see cref="Override"/> is set (autoplay), the real devices are ignored completely.
    /// </summary>
    public static class InputDevices
    {
        public static IInputSource Override { get; set; }

        /// <summary>
        /// Maps a real window pixel to game (virtual) coordinates, e.g. undoing a letterboxed, scaled frame.
        /// Applied to the real mouse only: an <see cref="Override"/> already speaks game coordinates.
        /// </summary>
        public static System.Func<Point, Point> PointerTransform { get; set; }

        public static KeyboardState Keyboard() =>
            Override?.Keyboard() ?? Microsoft.Xna.Framework.Input.Keyboard.GetState();

        public static MouseState Mouse()
        {
            if (Override != null) return Override.Mouse();
            var mouse = Microsoft.Xna.Framework.Input.Mouse.GetState();
            if (PointerTransform == null) return mouse;
            var mapped = PointerTransform(new Point(mouse.X, mouse.Y));
            return new MouseState(mapped.X, mapped.Y, mouse.ScrollWheelValue, mouse.LeftButton, mouse.MiddleButton,
                mouse.RightButton, mouse.XButton1, mouse.XButton2, mouse.HorizontalScrollWheelValue);
        }

        public static GamePadState GamePad() =>
            Override?.GamePad() ?? Microsoft.Xna.Framework.Input.GamePad.GetState(PlayerIndex.One);
    }
}
