using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Input
{
    /// <summary>Which device family the player used last (drives on-screen prompts: "Q" vs "RB").</summary>
    public enum InputDeviceKind { KeyboardMouse, Gamepad }

    /// <summary>
    /// Tracks the device the player last touched, so prompts can show the key they would actually press.
    /// Reads through <see cref="InputDevices"/> (autoplay bots count as keyboard/mouse). A connected pad with no
    /// input yet does not switch prompts on its own; the first real stick, trigger or button press does.
    /// </summary>
    public static class InputDeviceTracker
    {
        public static InputDeviceKind Current { get; set; } = InputDeviceKind.KeyboardMouse;
        public static bool IsGamepad => Current == InputDeviceKind.Gamepad;

        private static KeyboardState _previousKeyboard;
        private static MouseState _previousMouse;
        private static GamePadState _previousPad;
        private static bool _hasPrevious;

        /// <summary>Samples the devices once (call once per frame).</summary>
        public static void Update()
        {
            var keyboard = InputDevices.Keyboard();
            var mouse = InputDevices.Mouse();
            var pad = InputDevices.GamePad();
            if (_hasPrevious) Current = Detect(Current, _previousKeyboard, keyboard, _previousMouse, mouse, _previousPad, pad);
            _previousKeyboard = keyboard; _previousMouse = mouse; _previousPad = pad; _hasPrevious = true;
        }

        /// <summary>The device after one frame: unchanged unless one side shows new activity (the pad wins a tie).</summary>
        public static InputDeviceKind Detect(InputDeviceKind current, KeyboardState previousKeyboard, KeyboardState keyboard,
            MouseState previousMouse, MouseState mouse, GamePadState previousPad, GamePadState pad)
        {
            if (PadActive(previousPad, pad)) return InputDeviceKind.Gamepad;
            if (KeyboardMouseActive(previousKeyboard, keyboard, previousMouse, mouse)) return InputDeviceKind.KeyboardMouse;
            return current;
        }

        private const float StickDeadZone = .35f, TriggerDeadZone = .3f, MouseMoveThreshold = 6f;

        public static bool PadActive(GamePadState previous, GamePadState pad)
        {
            if (!pad.IsConnected) return false;
            if (pad.ThumbSticks.Left.Length() > StickDeadZone || pad.ThumbSticks.Right.Length() > StickDeadZone) return true;
            if (pad.Triggers.Left > TriggerDeadZone || pad.Triggers.Right > TriggerDeadZone) return true;
            return pad.Buttons != previous.Buttons && AnyButton(pad) || pad.DPad != previous.DPad && AnyDPad(pad);
        }

        private static bool AnyButton(GamePadState pad)
        {
            var b = pad.Buttons;
            return b.A == ButtonState.Pressed || b.B == ButtonState.Pressed || b.X == ButtonState.Pressed || b.Y == ButtonState.Pressed ||
                   b.LeftShoulder == ButtonState.Pressed || b.RightShoulder == ButtonState.Pressed || b.Start == ButtonState.Pressed ||
                   b.Back == ButtonState.Pressed || b.LeftStick == ButtonState.Pressed || b.RightStick == ButtonState.Pressed;
        }

        private static bool AnyDPad(GamePadState pad) =>
            pad.DPad.Up == ButtonState.Pressed || pad.DPad.Down == ButtonState.Pressed || pad.DPad.Left == ButtonState.Pressed || pad.DPad.Right == ButtonState.Pressed;

        public static bool KeyboardMouseActive(KeyboardState previousKeyboard, KeyboardState keyboard, MouseState previousMouse, MouseState mouse)
        {
            foreach (var key in keyboard.GetPressedKeys()) if (!previousKeyboard.IsKeyDown(key)) return true;
            if (mouse.LeftButton == ButtonState.Pressed && previousMouse.LeftButton == ButtonState.Released) return true;
            if (mouse.RightButton == ButtonState.Pressed && previousMouse.RightButton == ButtonState.Released) return true;
            if (mouse.MiddleButton == ButtonState.Pressed && previousMouse.MiddleButton == ButtonState.Released) return true;
            return Vector2.Distance(new Vector2(mouse.X, mouse.Y), new Vector2(previousMouse.X, previousMouse.Y)) > MouseMoveThreshold;
        }
    }

    /// <summary>Updates <see cref="InputDeviceTracker"/> every frame, also while paused or in menus.</summary>
    public class InputDeviceTrackerSystem : IAlwaysUpdateSystem, IRealtimeSystem
    {
        public void Update(World world) => InputDeviceTracker.Update();
    }
}
