using System.Collections.Generic;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Vector's rebindable keyboard/mouse actions. Gameplay reads them through <see cref="Map"/>;
    /// the gamepad layout is fixed and handled by each system. Menu navigation keys are fixed too.
    /// </summary>
    public static class VectorControls
    {
        public const string MoveUp = "MoveUp", MoveDown = "MoveDown", MoveLeft = "MoveLeft", MoveRight = "MoveRight";
        public const string Fire = "Fire", Secondary = "Secondary", Ability = "Ability", Dash = "Dash", Pause = "Pause";
        /// <summary>PROTOTYPE hook REWRITE: hold next to an enemy to switch it to your side (only does anything while REWRITE is on).</summary>
        public const string Rewrite = "Rewrite";

        private static InputBindingMap _map;

        /// <summary>The live bindings, loaded from <see cref="VectorSaveService.Settings"/> on first use.</summary>
        public static InputBindingMap Map
        {
            get
            {
                if (_map == null)
                {
                    _map = CreateDefaults();
                    _map.LoadSaveData(VectorSaveService.Settings?.Bindings);
                }
                return _map;
            }
        }

        public static InputBindingMap CreateDefaults() => new InputBindingMap()
            .Define(MoveUp, InputBinding.FromKey(Keys.W), InputBinding.FromKey(Keys.Up))
            .Define(MoveDown, InputBinding.FromKey(Keys.S), InputBinding.FromKey(Keys.Down))
            .Define(MoveLeft, InputBinding.FromKey(Keys.A), InputBinding.FromKey(Keys.Left))
            .Define(MoveRight, InputBinding.FromKey(Keys.D), InputBinding.FromKey(Keys.Right))
            .Define(Fire, InputBinding.FromMouse(InputMouseButton.Left), InputBinding.FromKey(Keys.Space))
            .Define(Secondary, InputBinding.FromMouse(InputMouseButton.Right), InputBinding.FromKey(Keys.E))
            .Define(Ability, InputBinding.FromKey(Keys.Q))
            .Define(Dash, InputBinding.FromKey(Keys.LeftShift))
            .Define(Pause, InputBinding.FromKey(Keys.Escape), InputBinding.FromKey(Keys.P))
            .Define(Rewrite, InputBinding.FromKey(Keys.R));

        /// <summary>Called after the settings file is (re)loaded (a map not built yet loads lazily).</summary>
        public static void LoadFrom(VectorSettingsData settings) => _map?.LoadSaveData(settings?.Bindings);

        /// <summary>Writes the live bindings into the settings object (the caller saves the file).</summary>
        public static void SaveTo(VectorSettingsData settings)
        {
            if (settings != null) settings.Bindings = Map.ToSaveData();
        }

        private static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            [MoveUp] = "MOVE UP", [MoveDown] = "MOVE DOWN", [MoveLeft] = "MOVE LEFT", [MoveRight] = "MOVE RIGHT",
            [Fire] = "FIRE PRIMARY", [Secondary] = "FIRE SECONDARY", [Ability] = "ABILITY", [Dash] = "DASH", [Pause] = "PAUSE", [Rewrite] = "REWRITE"
        };

        public static string Label(string action) => Labels.TryGetValue(action, out var label) ? label : action.ToUpperInvariant();
    }
}
