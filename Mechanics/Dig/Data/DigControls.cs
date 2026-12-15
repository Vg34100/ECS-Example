using System.Collections.Generic;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Dig's tool actions (2026-12-15: every tool on its own key, no tool switching). Keyboard/mouse go through the
    /// shared <see cref="InputBindingMap"/> (two slots per action, rebindable, saved in <see cref="DigMetaState.Bindings"/>);
    /// the gamepad layout is fixed (<see cref="PadButton"/>).
    ///
    /// Defaults (keyboard + mouse / pad):
    ///   DIG      LMB, J        / RT   pickaxe, hold to keep swinging
    ///   DRILL    L SHIFT, L    / RB   hold; needs the drill license and fuel in a shift
    ///   GRAPPLE  RMB, K        / LT   press to fire, hold to hang, let go to drop
    ///   BOMB     Q, U          / LB
    ///   PROP     R             / Y
    ///   SCAN     C             / D-PAD UP
    /// Aim: the first slot aims at the mouse cursor (LMB, RMB, SHIFT, Q: play with the mouse); the second slot is the
    /// keyboard-only set (J, K, L, U), which aims where the movement keys point (nothing = facing) until the mouse moves.
    /// </summary>
    public static class DigControls
    {
        public const string Dig = "Dig", Drill = "Drill", Grapple = "Grapple", Bomb = "Bomb", Prop = "Prop", Scan = "Scan";

        public static readonly IReadOnlyList<string> Actions = new[] { Dig, Drill, Grapple, Bomb, Prop, Scan };

        /// <summary>Pad triggers count as down past this.</summary>
        public const float TriggerThreshold = 0.45f;

        public static InputBindingMap CreateMap() => new InputBindingMap()
            .Define(Dig, InputBinding.FromMouse(InputMouseButton.Left), InputBinding.FromKey(Keys.J))
            .Define(Drill, InputBinding.FromKey(Keys.LeftShift), InputBinding.FromKey(Keys.L))
            .Define(Grapple, InputBinding.FromMouse(InputMouseButton.Right), InputBinding.FromKey(Keys.K))
            .Define(Bomb, InputBinding.FromKey(Keys.Q), InputBinding.FromKey(Keys.U))
            .Define(Prop, InputBinding.FromKey(Keys.R))
            .Define(Scan, InputBinding.FromKey(Keys.C));

        /// <summary>The game's bindings (defaults until <see cref="Load"/>).</summary>
        public static InputBindingMap Map { get; } = CreateMap();

        /// <summary>Applies the save's rebinds (missing / unreadable = defaults).</summary>
        public static void Load(DigMetaState meta) => Map.LoadSaveData(meta?.Bindings);

        /// <summary>Writes the current bindings into the save (the caller saves the file).</summary>
        public static void Store(DigMetaState meta)
        {
            if (meta != null) meta.Bindings = Map.ToSaveData();
        }

        /// <summary>The fixed pad button of an action.</summary>
        public static Buttons PadButton(string action) => action switch
        {
            Dig => Buttons.RightTrigger,
            Drill => Buttons.RightShoulder,
            Grapple => Buttons.LeftTrigger,
            Bomb => Buttons.LeftShoulder,
            Prop => Buttons.Y,
            Scan => Buttons.DPadUp,
            _ => 0,
        };

        public static string PadLabel(string action) => action switch
        {
            Dig => "RT",
            Drill => "RB",
            Grapple => "LT",
            Bomb => "LB",
            Prop => "Y",
            Scan => "UP",
            _ => "-",
        };

        public static bool PadDown(GamePadState pad, string action)
        {
            if (!pad.IsConnected) return false;
            return PadButton(action) switch
            {
                Buttons.RightTrigger => pad.Triggers.Right > TriggerThreshold,
                Buttons.LeftTrigger => pad.Triggers.Left > TriggerThreshold,
                Buttons b when b != 0 => pad.IsButtonDown(b),
                _ => false,
            };
        }

        /// <summary>Any binding (key, mouse button or pad) of the action is down.</summary>
        public static bool IsDown(string action, KeyboardState keyboard, MouseState mouse, GamePadState pad) =>
            Map.IsDown(action, keyboard, mouse) || PadDown(pad, action);

        /// <summary>The slot whose keys aim with the movement keys (the keyboard-only set); the other slot aims at the cursor.</summary>
        public const int KeyAimSlot = 1;

        /// <summary>The action's keyboard-only key (<see cref="KeyAimSlot"/>) is down: aim with the movement keys.</summary>
        public static bool KeyAimDown(string action, KeyboardState keyboard)
        {
            var b = Map.Get(action, KeyAimSlot);
            return b.Device == InputBindingDevice.Key && keyboard.IsKeyDown(b.Key);
        }

        /// <summary>One of the action's mouse buttons is down (aims at the cursor).</summary>
        public static bool MouseDown(string action, MouseState mouse)
        {
            for (int i = 0; i < InputBindingMap.SlotsPerAction; i++)
            {
                var b = Map.Get(action, i);
                if (b.Device == InputBindingDevice.Mouse && InputBinding.MouseButtonState(mouse, b.Button) == ButtonState.Pressed) return true;
            }
            return false;
        }

        /// <summary>The key cap to show for an action on the device in use (<see cref="InputDeviceTracker"/>):
        /// the pad button, else the first bound key / mouse button ("SHIFT", "LMB"), "-" when unbound.</summary>
        public static string Prompt(string action) => InputDeviceTracker.IsGamepad ? PadLabel(action) : KeyLabel(action);

        public static string KeyLabel(string action)
        {
            for (int i = 0; i < InputBindingMap.SlotsPerAction; i++)
            {
                var b = Map.Get(action, i);
                if (!b.IsNone) return Short(b.Label);
            }
            return "-";
        }

        /// <summary>Keycaps are small: "L SHIFT" reads as "SHIFT".</summary>
        private static string Short(string label) => label switch
        {
            "L SHIFT" or "R SHIFT" => "SHIFT",
            "L CTRL" or "R CTRL" => "CTRL",
            "L ALT" or "R ALT" => "ALT",
            _ => label,
        };
    }
}
