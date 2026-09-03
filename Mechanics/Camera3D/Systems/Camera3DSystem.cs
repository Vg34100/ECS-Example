using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Camera3D.Systems
{
    public class Camera3DSystem
    {
        private Point _prevMousePos;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);

            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (!camera.IsActive)
                    continue;

                // Mouse Drag Orbit Controls (Flipped Mouse Horizontal per feedback)
                Point currentMousePos = mouse.Position;
                if (mouse.RightButton == ButtonState.Pressed)
                {
                    float dx = currentMousePos.X - _prevMousePos.X;
                    float dy = currentMousePos.Y - _prevMousePos.Y;

                    camera.Yaw -= dx * 0.005f; // Flipped mouse horizontal
                    camera.Pitch = MathHelper.Clamp(camera.Pitch - dy * 0.005f, -1.1f, -0.15f);
                }

                // Keyboard Arrow Keys
                if (keyboard.IsKeyDown(Keys.Left)) camera.Yaw -= 1.8f * deltaTime;
                if (keyboard.IsKeyDown(Keys.Right)) camera.Yaw += 1.8f * deltaTime;
                if (keyboard.IsKeyDown(Keys.Up)) camera.Pitch = MathHelper.Clamp(camera.Pitch - 1.2f * deltaTime, -1.1f, -0.15f);
                if (keyboard.IsKeyDown(Keys.Down)) camera.Pitch = MathHelper.Clamp(camera.Pitch + 1.2f * deltaTime, -1.1f, -0.15f);

                // GamePad Right Stick Orbit Controls (Flipped Controller Vertical per feedback)
                Vector2 rightStick = gamePad.ThumbSticks.Right;
                if (rightStick.LengthSquared() > 0.04f)
                {
                    camera.Yaw += rightStick.X * 2.2f * deltaTime;
                    camera.Pitch = MathHelper.Clamp(camera.Pitch + rightStick.Y * 1.5f * deltaTime, -1.1f, -0.15f); // Flipped controller vertical
                }

                var playerTarget = world.GetEntities().FirstOrDefault(e => e.Id == camera.TargetEntityId);
                if (playerTarget != null && world.TryGetComponent<Transform3DComponent>(playerTarget, out var targetTransform))
                {
                    camera.Target = targetTransform.Position + camera.TargetOffset;

                    var offset = Vector3.Transform(
                        new Vector3(0f, 0f, camera.Distance),
                        Matrix.CreateFromYawPitchRoll(camera.Yaw, camera.Pitch, 0f));
                    camera.Position = camera.Target + offset;
                }

                world.AddComponent(entity, camera);
            }

            _prevMousePos = mouse.Position;
        }
    }
}
