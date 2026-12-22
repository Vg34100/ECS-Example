using System;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Movement3D.Systems
{
    /// <summary>
    /// Camera-relative walking (and optional jumping) for <see cref="PlayerComponent"/> characters on a flat ground plane.
    /// The game supplies input (<c>moveInput</c>: x = right, y = forward; <c>jumpPressed</c>) and a suspend gate (pause,
    /// menus); without them the legacy test-bed keys apply (WASD / left stick / D-pad, Space / Y to jump).
    /// Acceleration smooths starts and stops when <see cref="CharacterController3DComponent.Acceleration"/> is set.
    /// </summary>
    public class PlayerInput3DSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, Vector2> _moveInput;
        private readonly Func<World, bool> _jumpPressed;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public PlayerInput3DSystem(Func<World, bool> isSuspended = null, Func<World, Vector2> moveInput = null, Func<World, bool> jumpPressed = null)
        {
            _isSuspended = isSuspended;
            _moveInput = moveInput;
            _jumpPressed = jumpPressed;
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            bool suspended = _isSuspended?.Invoke(world) ?? false;

            float cameraYaw = 0f;
            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (camera.IsActive) { cameraYaw = camera.Yaw; break; }
            }

            Vector2 input = Vector2.Zero;
            bool jump = false;
            if (!suspended)
            {
                input = _moveInput != null ? _moveInput(world) : LegacyMove(keyboard, gamePad);
                jump = _jumpPressed != null ? _jumpPressed(world) : LegacyJump(keyboard, gamePad);
            }
            if (input.LengthSquared() > 1f) input.Normalize();

            foreach (var entity in world.Query<PlayerComponent>())
            {
                if (!world.TryGetComponent<Transform3DComponent>(entity, out var transform) ||
                    !world.TryGetComponent<CharacterController3DComponent>(entity, out var controller)) continue;

                // Screen-up is the camera's forward on the ground.
                Vector3 local = new Vector3(input.X, 0f, -input.Y);
                Vector3 desired = Vector3.Transform(local, Matrix.CreateRotationY(cameraYaw)) * controller.MoveSpeed * controller.SpeedMultiplierOrOne;
                desired.Y = 0f;
                if (controller.Acceleration > 0f)
                {
                    Vector3 delta = desired - controller.Velocity;
                    float maxStep = controller.Acceleration * deltaTime;
                    controller.Velocity = delta.Length() <= maxStep ? desired : controller.Velocity + Vector3.Normalize(delta) * maxStep;
                }
                else controller.Velocity = desired;

                transform.Position += controller.Velocity * deltaTime;
                if (desired.LengthSquared() > 0.01f)
                {
                    float targetYaw = MathF.Atan2(-desired.X, -desired.Z);
                    transform.Rotation.Y = controller.TurnSpeed > 0f
                        ? TurnToward(transform.Rotation.Y, targetYaw, controller.TurnSpeed * deltaTime)
                        : targetYaw;
                }

                if (jump && controller.IsGrounded && controller.JumpSpeed > 0f)
                {
                    controller.VerticalVelocity = controller.JumpSpeed;
                    controller.IsGrounded = false;
                }

                controller.VerticalVelocity -= controller.Gravity * deltaTime;
                transform.Position.Y += controller.VerticalVelocity * deltaTime;
                float groundTop = controller.HalfExtents.Y;
                if (transform.Position.Y < groundTop)
                {
                    transform.Position.Y = groundTop;
                    controller.VerticalVelocity = 0f;
                    controller.IsGrounded = true;
                }

                world.AddComponent(entity, transform);
                world.AddComponent(entity, controller);
            }

            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        /// <summary>Rotates <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxStep"/> radians the short way.</summary>
        public static float TurnToward(float current, float target, float maxStep)
        {
            float diff = MathHelper.WrapAngle(target - current);
            if (MathF.Abs(diff) <= maxStep) return target;
            return MathHelper.WrapAngle(current + MathF.Sign(diff) * maxStep);
        }

        private static Vector2 LegacyMove(KeyboardState keyboard, GamePadState gamePad)
        {
            Vector2 move = Vector2.Zero;
            if (keyboard.IsKeyDown(Keys.W)) move.Y += 1f;
            if (keyboard.IsKeyDown(Keys.S)) move.Y -= 1f;
            if (keyboard.IsKeyDown(Keys.A)) move.X -= 1f;
            if (keyboard.IsKeyDown(Keys.D)) move.X += 1f;
            Vector2 leftStick = gamePad.ThumbSticks.Left;
            if (leftStick.LengthSquared() > 0.04f) move += leftStick;
            if (gamePad.DPad.Up == ButtonState.Pressed) move.Y += 1f;
            if (gamePad.DPad.Down == ButtonState.Pressed) move.Y -= 1f;
            if (gamePad.DPad.Left == ButtonState.Pressed) move.X -= 1f;
            if (gamePad.DPad.Right == ButtonState.Pressed) move.X += 1f;
            return move;
        }

        private bool LegacyJump(KeyboardState keyboard, GamePadState gamePad) =>
            (keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space)) ||
            (gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);
    }
}
