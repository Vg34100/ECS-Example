using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.PipMote.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// One frame of PIP &amp; MOTE input: keyboard through the rebindable <see cref="InputBindingMap"/>, gamepad fixed
    /// (stick / d-pad move, A jump + confirm, X or Y throw, B or RB dive, B back, Start pause). Everything reads through
    /// <see cref="InputDevices"/>, so autoplay bots drive it.
    /// </summary>
    public sealed class PipInput
    {
        public InputBindingMap Map { get; } = PipControls.CreateMap();
        /// <summary>Player slot this input belongs to (0 = player 1). Slots past 0 read nothing yet (couch co-op later).</summary>
        public int PadIndex;

        private InputSnapshot _previous;
        private GamePadState _previousPad;
        private bool _hasPrevious;

        public Vector2 Move;
        public bool JumpHeld, JumpPressed, ThrowHeld, ThrowPressed, DownHeld, DivePressed;
        public bool UpPressed, DownPressed, LeftPressed, RightPressed, ConfirmPressed, BackPressed, PausePressed;
        /// <summary>The raw snapshot this frame (rebinding reads the first new key from it).</summary>
        public InputSnapshot Now { get; private set; }
        public InputSnapshot Previous => _previous;

        public void Update()
        {
            if (PadIndex > 0) { Move = Vector2.Zero; Swallow(); JumpHeld = ThrowHeld = DownHeld = false; return; }
            var now = InputSnapshot.Capture();
            var pad = InputDevices.GamePad();
            if (!_hasPrevious) { _previous = now; _previousPad = pad; _hasPrevious = true; }
            Now = now;

            bool Down(string a) => Map.IsDown(a, now);
            bool Pressed(string a) => Map.WasPressed(a, now, _previous);
            bool PadDown(Buttons b) => pad.IsConnected && pad.IsButtonDown(b);
            bool PadPressed(Buttons b) => pad.IsConnected && pad.IsButtonDown(b) && !_previousPad.IsButtonDown(b);

            var stick = pad.IsConnected ? pad.ThumbSticks.Left : Vector2.Zero;
            float x = (Down(PipControls.Right) || PadDown(Buttons.DPadRight) ? 1f : 0f) - (Down(PipControls.Left) || PadDown(Buttons.DPadLeft) ? 1f : 0f);
            float y = (Down(PipControls.Down) || PadDown(Buttons.DPadDown) ? 1f : 0f) - (Down(PipControls.Up) || PadDown(Buttons.DPadUp) ? 1f : 0f);
            if (x == 0f && System.Math.Abs(stick.X) > 0.3f) x = stick.X;
            if (y == 0f && System.Math.Abs(stick.Y) > 0.3f) y = -stick.Y;
            Move = new Vector2(x, y);

            JumpHeld = Down(PipControls.Jump) || PadDown(Buttons.A);
            JumpPressed = Pressed(PipControls.Jump) || PadPressed(Buttons.A);
            ThrowHeld = Down(PipControls.Throw) || PadDown(Buttons.X) || PadDown(Buttons.Y);
            ThrowPressed = Pressed(PipControls.Throw) || PadPressed(Buttons.X) || PadPressed(Buttons.Y);
            DivePressed = Pressed(PipControls.Dive) || PadPressed(Buttons.B) || PadPressed(Buttons.RightShoulder);
            DownHeld = y > 0.5f;

            var prevStick = _previousPad.IsConnected ? _previousPad.ThumbSticks.Left : Vector2.Zero;
            bool StickEdge(float now1, float before, bool positive) => positive ? now1 > 0.6f && before <= 0.6f : now1 < -0.6f && before >= -0.6f;
            UpPressed = Pressed(PipControls.Up) || PadPressed(Buttons.DPadUp) || (pad.IsConnected && StickEdge(stick.Y, prevStick.Y, true));
            DownPressed = Pressed(PipControls.Down) || PadPressed(Buttons.DPadDown) || (pad.IsConnected && StickEdge(stick.Y, prevStick.Y, false));
            LeftPressed = Pressed(PipControls.Left) || PadPressed(Buttons.DPadLeft) || (pad.IsConnected && StickEdge(stick.X, prevStick.X, false));
            RightPressed = Pressed(PipControls.Right) || PadPressed(Buttons.DPadRight) || (pad.IsConnected && StickEdge(stick.X, prevStick.X, true));
            ConfirmPressed = Pressed(PipControls.Confirm) || Pressed(PipControls.Jump) || PadPressed(Buttons.A);
            PausePressed = Pressed(PipControls.Pause) || PadPressed(Buttons.Start);
            BackPressed = Pressed(PipControls.Pause) || Pressed(PipControls.Throw) || PadPressed(Buttons.B) || PadPressed(Buttons.Back);

            _previous = now;
            _previousPad = pad;
        }

        /// <summary>Forget held keys (after a screen change, so a held confirm does not fire twice).</summary>
        public void Swallow()
        {
            JumpPressed = ThrowPressed = DivePressed = UpPressed = DownPressed = LeftPressed = RightPressed = ConfirmPressed = BackPressed = PausePressed = false;
        }

        /// <summary>Label of the first key bound to <paramref name="action"/> (or the pad button when a pad is in use).</summary>
        public string Label(string action)
        {
            if (InputDeviceTracker.IsGamepad) return PipControls.PadLabel(action);
            var b = Map.Get(action, 0);
            if (b.IsNone) b = Map.Get(action, 1);
            return b.IsNone ? "-" : b.Label;
        }
    }
}
