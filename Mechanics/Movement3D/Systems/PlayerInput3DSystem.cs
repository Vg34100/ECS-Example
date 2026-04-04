using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Movement3D.Systems
{
    public class PlayerInput3DSystem
    {
        private KeyboardState _previous;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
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
                if (keyboard.IsKeyDown(Keys.W)) moveInput.Z -= 1f;
                if (keyboard.IsKeyDown(Keys.S)) moveInput.Z += 1f;
                if (keyboard.IsKeyDown(Keys.A)) moveInput.X -= 1f;
                if (keyboard.IsKeyDown(Keys.D)) moveInput.X += 1f;

                if (moveInput.LengthSquared() > 0f)
                {
                    moveInput.Normalize();
                    var worldMove = Vector3.Transform(moveInput, Matrix.CreateRotationY(cameraYaw));
                    worldMove.Y = 0f;
                    transform.Position += worldMove * controller.MoveSpeed * deltaTime;
                    transform.Rotation.Y = (float)System.Math.Atan2(-worldMove.X, -worldMove.Z);
                }

                if (keyboard.IsKeyDown(Keys.Space) && !_previous.IsKeyDown(Keys.Space) && controller.IsGrounded)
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

            _previous = keyboard;
        }
    }
}
