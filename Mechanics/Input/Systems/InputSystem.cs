using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input.Components;

namespace ECS_Base.Mechanics.Input.Systems
{
    /// <summary>
    /// Fills every <see cref="InputComponent"/> from the keyboard through an <see cref="InputBindingMap"/> (two slots
    /// per action, rebindable). The default map is the old fixed layout: WASD/arrows, SPACE jump/shoot, J attack,
    /// K block, L bomb. Pass your own map to rebind.
    /// </summary>
    public class InputSystem
    {
        public const string Left = "Left", Right = "Right", Up = "Up", Down = "Down", Jump = "Jump", Attack = "Attack",
            Block = "Block", Bomb = "Bomb", Shoot = "Shoot";

        private readonly InputBindingMap _bindings;
        private KeyboardState _previousKeyboardState;
        private MouseState _previousMouseState;

        public InputSystem(InputBindingMap bindings = null) { _bindings = bindings ?? CreateDefaultMap(); }

        public InputBindingMap Bindings => _bindings;

        /// <summary>The classic layout (what this system did before it took bindings).</summary>
        public static InputBindingMap CreateDefaultMap() => new InputBindingMap()
            .Define(Left, InputBinding.FromKey(Keys.Left), InputBinding.FromKey(Keys.A))
            .Define(Right, InputBinding.FromKey(Keys.Right), InputBinding.FromKey(Keys.D))
            .Define(Up, InputBinding.FromKey(Keys.Up), InputBinding.FromKey(Keys.W))
            .Define(Down, InputBinding.FromKey(Keys.Down), InputBinding.FromKey(Keys.S))
            .Define(Jump, InputBinding.FromKey(Keys.Space))
            .Define(Attack, InputBinding.FromKey(Keys.J))
            .Define(Block, InputBinding.FromKey(Keys.K))
            .Define(Bomb, InputBinding.FromKey(Keys.L))
            .Define(Shoot, InputBinding.FromKey(Keys.Space));

        public void Update(World world)
        {
            var keyboardState = InputDevices.Keyboard();
            var mouseState = InputDevices.Mouse();
            bool IsDown(string action) => _bindings.IsDown(action, keyboardState, mouseState);
            bool Pressed(string action) => IsDown(action) && !_bindings.IsDown(action, _previousKeyboardState, _previousMouseState);

            foreach (var entity in world.Query<InputComponent>())
            {
                var input = world.GetComponent<InputComponent>(entity);

                float horizontal = 0f;
                if (IsDown(Left)) horizontal -= 1f;
                if (IsDown(Right)) horizontal += 1f;

                // Vertical movement (top-down; platformers ignore it)
                float vertical = 0f;
                if (IsDown(Up)) vertical -= 1f;
                if (IsDown(Down)) vertical += 1f;

                input.Movement = new Vector2(horizontal, vertical);

                input.Jump = Pressed(Jump);
                input.JumpHeld = IsDown(Jump);

                // Top-down actions
                input.Attack = Pressed(Attack);
                input.BlockHeld = IsDown(Block);
                input.Block = Pressed(Block);
                input.Bomb = Pressed(Bomb);
                input.ShootHeld = IsDown(Shoot);

                world.AddComponent(entity, input);
            }

            _previousKeyboardState = keyboardState;
            _previousMouseState = mouseState;
        }
    }
}
