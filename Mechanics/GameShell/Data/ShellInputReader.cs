using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.GameShell.Data
{
    /// <summary>
    /// Reads menu navigation from keyboard (arrows / WASD, Enter / Space, Esc / Backspace) and gamepad (D-pad / left
    /// stick, A, B / Start for back) through <see cref="InputDevices"/>, with key repeat when held.
    /// Also reports a Pause press (Esc / Start) for opening a pause menu during play.
    /// </summary>
    public sealed class ShellInputReader
    {
        private KeyboardState _prevKeys;
        private GamePadState _prevPad;
        private float _repeat;
        private int _heldDir;
        private bool _primed;

        public bool PausePressed { get; private set; }

        public ShellMenuInput Read(float deltaTime)
        {
            var keys = InputDevices.Keyboard();
            var pad = InputDevices.GamePad();
            if (!_primed) { _prevKeys = keys; _prevPad = pad; _primed = true; }

            int dir = 0; // 1 up, 2 down, 3 left, 4 right
            bool up = keys.IsKeyDown(Keys.Up) || keys.IsKeyDown(Keys.W) || pad.DPad.Up == ButtonState.Pressed || pad.ThumbSticks.Left.Y > .55f;
            bool down = keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S) || pad.DPad.Down == ButtonState.Pressed || pad.ThumbSticks.Left.Y < -.55f;
            bool left = keys.IsKeyDown(Keys.Left) || keys.IsKeyDown(Keys.A) || pad.DPad.Left == ButtonState.Pressed || pad.ThumbSticks.Left.X < -.55f;
            bool right = keys.IsKeyDown(Keys.Right) || keys.IsKeyDown(Keys.D) || pad.DPad.Right == ButtonState.Pressed || pad.ThumbSticks.Left.X > .55f;
            if (up) dir = 1; else if (down) dir = 2; else if (left) dir = 3; else if (right) dir = 4;

            bool fire = false;
            if (dir == 0) { _heldDir = 0; _repeat = 0f; }
            else if (dir != _heldDir) { _heldDir = dir; _repeat = .38f; fire = true; }
            else
            {
                _repeat -= deltaTime;
                if (_repeat <= 0f) { _repeat = .09f; fire = true; }
            }

            var input = new ShellMenuInput
            {
                Up = fire && dir == 1,
                Down = fire && dir == 2,
                Left = fire && dir == 3,
                Right = fire && dir == 4,
                Confirm = Pressed(keys, Keys.Enter) || Pressed(keys, Keys.Space) || Pressed(pad, Buttons.A),
                Back = Pressed(keys, Keys.Escape) || Pressed(keys, Keys.Back) || Pressed(pad, Buttons.B),
            };
            PausePressed = Pressed(keys, Keys.Escape) || Pressed(pad, Buttons.Start);
            _prevKeys = keys;
            _prevPad = pad;
            return input;
        }

        /// <summary>Forget held keys (after a screen change, so the key that opened it does not act again).</summary>
        public void Reset() => _primed = false;

        private bool Pressed(KeyboardState keys, Keys key) => keys.IsKeyDown(key) && !_prevKeys.IsKeyDown(key);
        private bool Pressed(GamePadState pad, Buttons b) => pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);
    }
}
