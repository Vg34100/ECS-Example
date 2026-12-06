using ECS_Base.Mechanics.Input;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// The key or button to show for a VECTOR action: the bound key/mouse button (<see cref="VectorControls.Map"/>,
    /// first slot that is set) on keyboard and mouse, the fixed pad button on a gamepad.
    /// </summary>
    public static class VectorPrompts
    {
        /// <summary>Fixed gamepad layout (ArenaInputSystem / ArenaWeaponSystem / ArenaDashSystem / ArenaRewriteSystem).</summary>
        public static string GamepadLabel(string action) => action switch
        {
            VectorControls.Fire => "RT",
            VectorControls.Secondary => "LT",
            VectorControls.Ability => "RB",
            VectorControls.Dash => "LB",
            VectorControls.Pause => "START",
            VectorControls.Rewrite => "X",
            VectorControls.MoveUp or VectorControls.MoveDown or VectorControls.MoveLeft or VectorControls.MoveRight => "L STICK",
            _ => "-"
        };

        public static string KeyboardLabel(string action, InputBindingMap map = null)
        {
            map ??= VectorControls.Map;
            for (int slot = 0; slot < InputBindingMap.SlotsPerAction; slot++)
            {
                var binding = map.Get(action, slot);
                if (!binding.IsNone) return binding.Label;
            }
            return "-";
        }

        public static string Label(string action, InputDeviceKind device, InputBindingMap map = null) =>
            device == InputDeviceKind.Gamepad ? GamepadLabel(action) : KeyboardLabel(action, map);

        /// <summary>For the device the player is using right now.</summary>
        public static string Label(string action) => Label(action, InputDeviceTracker.Current);
    }
}
