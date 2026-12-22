using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>PIP &amp; MOTE's named actions (keyboard, rebindable; the gamepad layout is fixed, see <see cref="PipInput"/>).</summary>
    public static class PipControls
    {
        public const string Left = "LEFT", Right = "RIGHT", Up = "UP", Down = "DOWN", Jump = "JUMP", Throw = "THROW", Dive = "DIVE", Pause = "PAUSE", Confirm = "CONFIRM";

        public static InputBindingMap CreateMap() => new InputBindingMap()
            .Define(Left, InputBinding.FromKey(Keys.Left), InputBinding.FromKey(Keys.A))
            .Define(Right, InputBinding.FromKey(Keys.Right), InputBinding.FromKey(Keys.D))
            .Define(Up, InputBinding.FromKey(Keys.Up), InputBinding.FromKey(Keys.W))
            .Define(Down, InputBinding.FromKey(Keys.Down), InputBinding.FromKey(Keys.S))
            .Define(Jump, InputBinding.FromKey(Keys.Space), InputBinding.FromKey(Keys.Z))
            .Define(Throw, InputBinding.FromKey(Keys.X), InputBinding.FromKey(Keys.J))
            .Define(Dive, InputBinding.FromKey(Keys.C), InputBinding.FromKey(Keys.K))
            .Define(Pause, InputBinding.FromKey(Keys.Escape), InputBinding.FromKey(Keys.P))
            .Define(Confirm, InputBinding.FromKey(Keys.Enter));

        /// <summary>Actions shown on the controls screen (rebindable), in order.</summary>
        public static readonly string[] Rebindable = { Left, Right, Up, Down, Jump, Throw, Dive, Pause };

        public static string PadLabel(string action) => action switch
        {
            Jump => "A",
            Throw => "X",
            Dive => "B",
            Pause => "START",
            Confirm => "A",
            _ => "STICK",
        };
    }
}
