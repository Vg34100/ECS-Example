using System.Linq;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Movement3D.Systems
{
    public class PlayerInput3DSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();

            // Pause movement if Nest Menu is open
            foreach (var nestEntity in world.Query<MinionNestComponent>())
            {
                var nest = world.GetComponent<MinionNestComponent>(nestEntity);
                if (nest.MenuOpen) return;
            }

            float cameraYaw = 0f;
            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (camera.IsActive)
                {
                    cameraYaw = camera.Yaw;
                    break;
                }
            }

            foreach (var entity in world.Query<PlayerComponent, Transform3DComponent, CharacterController3DComponent>())
            {
                var transform = world.GetComponent<Transform3DComponent>(entity);
                var controller = world.GetComponent<CharacterController3DComponent>(entity);

                Vector3 moveInput = Vector3.Zero;

                // Keyboard WASD
                if (keyboard.IsKeyDown(Keys.W)) moveInput.Z -= 1f;
                if (keyboard.IsKeyDown(Keys.S)) moveInput.Z += 1f;
                if (keyboard.IsKeyDown(Keys.A)) moveInput.X -= 1f;
                if (keyboard.IsKeyDown(Keys.D)) moveInput.X += 1f;

                // GamePad Left Stick Movement
                Vector2 leftStick = gamePad.ThumbSticks.Left;
                if (leftStick.LengthSquared() > 0.04f)
                {
                    moveInput.X += leftStick.X;
                    moveInput.Z -= leftStick.Y;
                }

                // GamePad D-Pad Movement
                if (gamePad.DPad.Up == ButtonState.Pressed) moveInput.Z -= 1f;
                if (gamePad.DPad.Down == ButtonState.Pressed) moveInput.Z += 1f;
                if (gamePad.DPad.Left == ButtonState.Pressed) moveInput.X -= 1f;
                if (gamePad.DPad.Right == ButtonState.Pressed) moveInput.X += 1f;

                if (moveInput.LengthSquared() > 0f)
                {
                    moveInput.Normalize();
                    var worldMove = Vector3.Transform(moveInput, Matrix.CreateRotationY(cameraYaw));
                    worldMove.Y = 0f;
                    transform.Position += worldMove * controller.MoveSpeed * deltaTime;
                    transform.Rotation.Y = (float)System.Math.Atan2(-worldMove.X, -worldMove.Z);
                }

                // Jump with Space or GamePad Y button
                bool jumpPressed = (keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space)) ||
                                   (gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);

                if (jumpPressed && controller.IsGrounded)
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
    }
}
