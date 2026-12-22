using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// Named actions of GARDEN CREW. Keyboard / mouse slots are rebindable (saved in garden_settings.json); the gamepad
    /// layout is fixed: left stick move, right stick cursor, A throw (pull when next to a cocoon), B whistle, Y swap type,
    /// X dismiss, LB / RB turn camera, D-pad up interact, Start pause.
    /// </summary>
    public static class GardenControls
    {
        public const string MoveUp = "MOVE UP", MoveDown = "MOVE DOWN", MoveLeft = "MOVE LEFT", MoveRight = "MOVE RIGHT";
        public const string Throw = "THROW", Whistle = "WHISTLE", Swap = "SWAP TYPE", Dismiss = "DISMISS";
        public const string Interact = "PULL / USE", TurnLeft = "TURN CAMERA LEFT", TurnRight = "TURN CAMERA RIGHT";

        public static InputBindingMap Map { get; private set; } = CreateMap();

        public static InputBindingMap CreateMap() => new InputBindingMap()
            .Define(MoveUp, InputBinding.FromKey(Keys.W), InputBinding.FromKey(Keys.Up))
            .Define(MoveDown, InputBinding.FromKey(Keys.S), InputBinding.FromKey(Keys.Down))
            .Define(MoveLeft, InputBinding.FromKey(Keys.A), InputBinding.FromKey(Keys.Left))
            .Define(MoveRight, InputBinding.FromKey(Keys.D), InputBinding.FromKey(Keys.Right))
            .Define(Throw, InputBinding.FromMouse(InputMouseButton.Left), InputBinding.FromKey(Keys.Space))
            .Define(Whistle, InputBinding.FromMouse(InputMouseButton.Right), InputBinding.FromKey(Keys.LeftShift))
            .Define(Swap, InputBinding.FromKey(Keys.Tab), InputBinding.FromMouse(InputMouseButton.Middle))
            .Define(Dismiss, InputBinding.FromKey(Keys.X))
            .Define(Interact, InputBinding.FromKey(Keys.F), InputBinding.FromKey(Keys.Enter))
            .Define(TurnLeft, InputBinding.FromKey(Keys.Q))
            .Define(TurnRight, InputBinding.FromKey(Keys.E));

        public static void Load(GardenSettings settings)
        {
            Map = CreateMap();
            Map.LoadSaveData(settings?.Bindings);
        }

        public static void Store(GardenSettings settings) => settings.Bindings = Map.ToSaveData();

        /// <summary>Fixed pad button of an action (for prompts).</summary>
        public static string PadLabel(string action) => action switch
        {
            Throw => "A",
            Whistle => "B",
            Swap => "Y",
            Dismiss => "X",
            Interact => "A",
            TurnLeft => "LB",
            TurnRight => "RB",
            MoveUp or MoveDown or MoveLeft or MoveRight => "L-STICK",
            _ => "?",
        };

        /// <summary>The prompt label of an action for the device used last.</summary>
        public static string Label(string action)
        {
            if (InputDeviceTracker.IsGamepad) return PadLabel(action);
            var b = Map.Get(action, 0);
            if (b.IsNone) b = Map.Get(action, 1);
            return b.IsNone ? "-" : b.Label;
        }

        public static string MoveLabel => InputDeviceTracker.IsGamepad ? "L-STICK"
            : $"{Map.Get(MoveUp, 0).Label}{Map.Get(MoveLeft, 0).Label}{Map.Get(MoveDown, 0).Label}{Map.Get(MoveRight, 0).Label}";

        public static string CursorLabel => InputDeviceTracker.IsGamepad ? "R-STICK" : "MOUSE";
        public static string PauseLabel => InputDeviceTracker.IsGamepad ? "START" : "ESC";
        public static string ConfirmLabel => InputDeviceTracker.IsGamepad ? "A" : "ENTER";
        public static string BackLabel => InputDeviceTracker.IsGamepad ? "B" : "ESC";
    }
}
