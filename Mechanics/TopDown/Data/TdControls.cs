using System.Collections.Generic;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>
    /// THORNVALE actions. Keyboard keys go through the shared <see cref="InputBindingMap"/> (two slots, rebindable in
    /// Settings > CONTROLS, saved with the settings); the pad layout is fixed. Movement: WASD / arrows / left stick / d-pad.
    ///   SWORD J, SPACE / X     INTERACT E, ENTER / A     DASH K, SHIFT / B     SEEDS L, Q / Y
    ///   HOOK U, R / RB          MAP TAB, M / BACK          PAUSE ESC, P / START
    ///   TOOL I, F / LB (the equipped dungeon tool; the action id stays "Gimmick" so saved bindings keep working)
    ///   NEXT TOOL O, Z / LT     POWER G, C / RT (world-scale gimmick prototypes, labs only)
    /// </summary>
    public static class TdControls
    {
        public const string Sword = "Sword", Interact = "Interact", Dash = "Dash", Seeds = "Seeds", Hook = "Hook", Map = "Map", Pause = "Pause", Gimmick = "Gimmick",
            NextTool = "NextTool", Power = "Power";
        public static readonly IReadOnlyList<string> Actions = new[] { Sword, Interact, Dash, Seeds, Hook, Gimmick, NextTool, Power, Map, Pause };

        public static InputBindingMap CreateMap() => new InputBindingMap()
            .Define(Sword, InputBinding.FromKey(Keys.J), InputBinding.FromKey(Keys.Space))
            .Define(Interact, InputBinding.FromKey(Keys.E), InputBinding.FromKey(Keys.Enter))
            .Define(Dash, InputBinding.FromKey(Keys.K), InputBinding.FromKey(Keys.LeftShift))
            .Define(Seeds, InputBinding.FromKey(Keys.L), InputBinding.FromKey(Keys.Q))
            .Define(Hook, InputBinding.FromKey(Keys.U), InputBinding.FromKey(Keys.R))
            .Define(Gimmick, InputBinding.FromKey(Keys.I), InputBinding.FromKey(Keys.F))
            .Define(NextTool, InputBinding.FromKey(Keys.O), InputBinding.FromKey(Keys.Z))
            .Define(Power, InputBinding.FromKey(Keys.G), InputBinding.FromKey(Keys.C))
            .Define(Map, InputBinding.FromKey(Keys.Tab), InputBinding.FromKey(Keys.M))
            .Define(Pause, InputBinding.FromKey(Keys.Escape), InputBinding.FromKey(Keys.P));

        /// <summary>The game's bindings (defaults until the settings load).</summary>
        public static InputBindingMap Bindings { get; } = CreateMap();

        public static Buttons PadButton(string action) => action switch
        {
            Sword => Buttons.X,
            Interact => Buttons.A,
            Dash => Buttons.B,
            Seeds => Buttons.Y,
            Hook => Buttons.RightShoulder,
            Gimmick => Buttons.LeftShoulder,
            NextTool => Buttons.LeftTrigger,
            Power => Buttons.RightTrigger,
            Map => Buttons.Back,
            Pause => Buttons.Start,
            _ => 0,
        };

        public static string PadLabel(string action) => action switch
        {
            Sword => "X", Interact => "A", Dash => "B", Seeds => "Y", Hook => "RB", Gimmick => "LB", NextTool => "LT", Power => "RT", Map => "BACK", Pause => "START", _ => "-",
        };

        public static string Label(string action) => action switch
        {
            Sword => "SWORD", Interact => "TALK / OPEN", Dash => "DASH", Seeds => "BLAST SEED", Hook => "VINE HOOK", Gimmick => "TOOL", NextTool => "NEXT TOOL", Power => "POWER", Map => "MAP", Pause => "PAUSE", _ => action.ToUpperInvariant(),
        };

        public static bool IsDown(string action, KeyboardState keyboard, MouseState mouse, GamePadState pad) =>
            Bindings.IsDown(action, keyboard, mouse) || (pad.IsConnected && PadButton(action) != 0 && pad.IsButtonDown(PadButton(action)));

        /// <summary>Key cap for the device in use: pad button or the first bound key ("J").</summary>
        public static string Prompt(string action) => InputDeviceTracker.IsGamepad ? PadLabel(action) : KeyLabel(action);

        public static string KeyLabel(string action)
        {
            for (int i = 0; i < InputBindingMap.SlotsPerAction; i++)
            {
                var b = Bindings.Get(action, i);
                if (!b.IsNone) return Short(b.Label);
            }
            return "-";
        }

        public static string Short(string label) => label switch
        {
            "L SHIFT" => "SHIFT",
            _ => label.ToUpperInvariant(),
        };

        /// <summary>Movement from WASD / arrows / stick / d-pad (screen space, +Y down), length 0..1.</summary>
        public static Vector2 Move(KeyboardState k, GamePadState pad)
        {
            var v = Vector2.Zero;
            if (k.IsKeyDown(Keys.A) || k.IsKeyDown(Keys.Left)) v.X -= 1;
            if (k.IsKeyDown(Keys.D) || k.IsKeyDown(Keys.Right)) v.X += 1;
            if (k.IsKeyDown(Keys.W) || k.IsKeyDown(Keys.Up)) v.Y -= 1;
            if (k.IsKeyDown(Keys.S) || k.IsKeyDown(Keys.Down)) v.Y += 1;
            if (pad.IsConnected)
            {
                var stick = pad.ThumbSticks.Left;
                if (stick.LengthSquared() > 0.09f) v += new Vector2(stick.X, -stick.Y);
                if (pad.IsButtonDown(Buttons.DPadLeft)) v.X -= 1;
                if (pad.IsButtonDown(Buttons.DPadRight)) v.X += 1;
                if (pad.IsButtonDown(Buttons.DPadUp)) v.Y -= 1;
                if (pad.IsButtonDown(Buttons.DPadDown)) v.Y += 1;
            }
            if (v.LengthSquared() > 1f) v.Normalize();
            return v;
        }
    }
}
