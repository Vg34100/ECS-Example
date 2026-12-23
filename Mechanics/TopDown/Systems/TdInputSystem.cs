using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>One frame of THORNVALE input (gameplay actions and menu navigation), read once by <see cref="TdInputSystem"/>.</summary>
    public sealed class TdInput
    {
        public Vector2 Move;
        public bool SwordPressed, InteractPressed, DashPressed, SeedsPressed, HookPressed, MapPressed, PausePressed;
        /// <summary>The prototype verb (round 2) and the dev key that cycles prototypes (F5, DevMode only).</summary>
        public bool GimmickPressed, DevGimmickPressed;
        /// <summary>Round 3: cycle owned tools; the world-scale gimmick prototype (POWER) and its dev cycle key (F6).</summary>
        public bool NextToolPressed, PowerPressed, DevPowerPressed;
        public bool SwordHeld;
        public bool Up, Down, Left, Right, Confirm, Back;
        /// <summary>A new key press this frame (for rebinding), None if none.</summary>
        public InputBinding NewBinding;
        public bool AnyPress;

        internal KeyboardState PrevKeys;
        internal MouseState PrevMouse;
        internal GamePadState PrevPad;
        internal Vector2 PrevMove;
    }

    /// <summary>Reads keyboard / pad through the shared InputDevices (bots and real devices alike) into <see cref="TdInput"/>.</summary>
    public class TdInputSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null) return;
            var input = session.Input;
            var k = InputDevices.Keyboard();
            var m = InputDevices.Mouse();
            var pad = InputDevices.GamePad();
            bool Pressed(string action) => TdControls.IsDown(action, k, m, pad) && !TdControls.IsDown(action, input.PrevKeys, input.PrevMouse, input.PrevPad);
            bool KeyPressed(Keys key) => k.IsKeyDown(key) && !input.PrevKeys.IsKeyDown(key);
            bool PadPressed(Buttons b) => pad.IsConnected && pad.IsButtonDown(b) && !(input.PrevPad.IsConnected && input.PrevPad.IsButtonDown(b));

            input.Move = TdControls.Move(k, pad);
            input.SwordPressed = Pressed(TdControls.Sword);
            input.SwordHeld = TdControls.IsDown(TdControls.Sword, k, m, pad);
            input.InteractPressed = Pressed(TdControls.Interact);
            input.DashPressed = Pressed(TdControls.Dash);
            input.SeedsPressed = Pressed(TdControls.Seeds);
            input.HookPressed = Pressed(TdControls.Hook);
            input.MapPressed = Pressed(TdControls.Map);
            input.GimmickPressed = Pressed(TdControls.Gimmick);
            input.DevGimmickPressed = DevMode.Enabled && KeyPressed(Keys.F5);
            input.NextToolPressed = Pressed(TdControls.NextTool);
            input.PowerPressed = Pressed(TdControls.Power);
            input.DevPowerPressed = DevMode.Enabled && KeyPressed(Keys.F6);
            input.PausePressed = Pressed(TdControls.Pause);

            // Menus: arrows / WASD / stick / d-pad edges; confirm = interact keys, sword keys or pad A; back = pause keys or pad B.
            Vector2 mv = input.Move;
            input.Up = mv.Y < -0.5f && input.PrevMove.Y >= -0.5f;
            input.Down = mv.Y > 0.5f && input.PrevMove.Y <= 0.5f;
            input.Left = mv.X < -0.5f && input.PrevMove.X >= -0.5f;
            input.Right = mv.X > 0.5f && input.PrevMove.X <= 0.5f;
            input.Confirm = input.InteractPressed || input.SwordPressed || KeyPressed(Keys.Enter) || PadPressed(Buttons.A);
            input.Back = KeyPressed(Keys.Escape) || KeyPressed(Keys.Back) || PadPressed(Buttons.B) || PadPressed(Buttons.Start);
            input.NewBinding = new InputSnapshot(k, m).FirstNewPress(new InputSnapshot(input.PrevKeys, input.PrevMouse));
            input.AnyPress = !input.NewBinding.IsNone || PadPressed(Buttons.A) || PadPressed(Buttons.Start);

            input.PrevKeys = k;
            input.PrevMouse = m;
            input.PrevPad = pad;
            input.PrevMove = mv;
        }
    }
}
