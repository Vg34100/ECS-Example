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

        public static KeyboardState Keyboard() =>
            Override?.Keyboard() ?? Microsoft.Xna.Framework.Input.Keyboard.GetState();

        public static MouseState Mouse() =>
            Override?.Mouse() ?? Microsoft.Xna.Framework.Input.Mouse.GetState();

        public static GamePadState GamePad() =>
            Override?.GamePad() ?? Microsoft.Xna.Framework.Input.GamePad.GetState(PlayerIndex.One);
    }
}
