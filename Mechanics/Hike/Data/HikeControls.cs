using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// Highpine's actions. Keyboard/mouse through the shared <see cref="InputBindingMap"/> (two slots, rebindable in
    /// Settings, saved in <see cref="HikeSettings.Bindings"/>); the gamepad layout is fixed:
    ///   move: left stick / d-pad, JUMP A (hold to glide), BONK X, DASH RB / B, TALK Y, MAP Back, PAUSE Start, JOURNAL LB.
    ///   POUND = hold down + JUMP in the air (no extra key). Up / down also climb.
    /// The map lives on the game (<see cref="HikeGame.Controls"/>), not in a static.
    /// </summary>
    public sealed class HikeControls
    {
        public const string Left = "Left", Right = "Right", Up = "Up", Down = "Down", Jump = "Jump", Bonk = "Bonk",
            Dash = "Dash", Talk = "Talk", Map = "Map", Pause = "Pause", Snack = "Snack";
        /// <summary>Round 4: opens the journal (quests, gear, collections, key items, creatures and fish).</summary>
        public const string Journal = "Journal";
        public static readonly string[] Actions = { Left, Right, Up, Down, Jump, Bonk, Dash, Talk, Snack, Map, Pause, Journal };

        public InputBindingMap Bindings { get; } = CreateMap();

        public static InputBindingMap CreateMap() => new InputBindingMap()
            .Define(Left, InputBinding.FromKey(Keys.A), InputBinding.FromKey(Keys.Left))
            .Define(Right, InputBinding.FromKey(Keys.D), InputBinding.FromKey(Keys.Right))
            .Define(Up, InputBinding.FromKey(Keys.W), InputBinding.FromKey(Keys.Up))
            .Define(Down, InputBinding.FromKey(Keys.S), InputBinding.FromKey(Keys.Down))
            .Define(Jump, InputBinding.FromKey(Keys.Space), InputBinding.FromKey(Keys.K))
            .Define(Bonk, InputBinding.FromKey(Keys.J), InputBinding.FromMouse(InputMouseButton.Left))
            .Define(Dash, InputBinding.FromKey(Keys.LeftShift), InputBinding.FromKey(Keys.L))
            .Define(Talk, InputBinding.FromKey(Keys.E), InputBinding.FromKey(Keys.Enter))
            .Define(Snack, InputBinding.FromKey(Keys.Q), InputBinding.FromKey(Keys.F))
            .Define(Map, InputBinding.FromKey(Keys.M), InputBinding.FromKey(Keys.Tab))
            .Define(Pause, InputBinding.FromKey(Keys.Escape), InputBinding.FromKey(Keys.P))
            .Define(Journal, InputBinding.FromKey(Keys.I), InputBinding.FromKey(Keys.O));

        public const float StickDeadzone = .35f;

        public static bool PadDown(GamePadState pad, string action)
        {
            if (!pad.IsConnected) return false;
            var stick = pad.ThumbSticks.Left;
            return action switch
            {
                Left => pad.IsButtonDown(Buttons.DPadLeft) || stick.X < -StickDeadzone,
                Right => pad.IsButtonDown(Buttons.DPadRight) || stick.X > StickDeadzone,
                Up => pad.IsButtonDown(Buttons.DPadUp) || stick.Y > StickDeadzone,
                Down => pad.IsButtonDown(Buttons.DPadDown) || stick.Y < -StickDeadzone,
                Jump => pad.IsButtonDown(Buttons.A),
                Bonk => pad.IsButtonDown(Buttons.X),
                Dash => pad.IsButtonDown(Buttons.RightShoulder) || pad.IsButtonDown(Buttons.B) || pad.Triggers.Right > .45f,
                Talk => pad.IsButtonDown(Buttons.Y),
                Map => pad.IsButtonDown(Buttons.Back),
                Pause => pad.IsButtonDown(Buttons.Start),
                Snack => pad.Triggers.Left > .45f,
                Journal => pad.IsButtonDown(Buttons.LeftShoulder),
                _ => false,
            };
        }

        public static string PadLabel(string action) => action switch
        {
            Left or Right => "STICK", Up => "UP", Down => "DOWN", Jump => "A", Bonk => "X", Dash => "RB",
            Talk => "Y", Map => "BACK", Pause => "START", Snack => "LT", Journal => "LB", _ => "-",
        };

        public bool IsDown(string action, in HikeInputFrame frame) => Bindings.IsDown(action, frame.Keyboard, frame.Mouse) || PadDown(frame.Pad, action);

        /// <summary>Key cap for prompts on the device in use.</summary>
        public string Prompt(string action)
        {
            if (InputDeviceTracker.IsGamepad) return PadLabel(action);
            for (int i = 0; i < InputBindingMap.SlotsPerAction; i++)
            {
                var b = Bindings.Get(action, i);
                if (!b.IsNone) return b.Label switch { "L SHIFT" or "R SHIFT" => "SHIFT", var l => l };
            }
            return "-";
        }

        public void Load(HikeSettings settings) => Bindings.LoadSaveData(settings?.Bindings);
        public void Store(HikeSettings settings) { if (settings != null) settings.Bindings = Bindings.ToSaveData(); }
    }

    /// <summary>All devices at one moment (read through InputDevices, so autoplay bots drive it).</summary>
    public readonly struct HikeInputFrame
    {
        public readonly KeyboardState Keyboard;
        public readonly MouseState Mouse;
        public readonly GamePadState Pad;
        public HikeInputFrame(KeyboardState k, MouseState m, GamePadState p) { Keyboard = k; Mouse = m; Pad = p; }
        public static HikeInputFrame Capture() => new HikeInputFrame(InputDevices.Keyboard(), InputDevices.Mouse(), InputDevices.GamePad());
    }
}
