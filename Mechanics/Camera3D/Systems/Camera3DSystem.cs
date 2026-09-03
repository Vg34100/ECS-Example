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
        private readonly Game _game;
        private bool _isMouseCaptured = true;
        private KeyboardState _prevKeyboard;

        public Camera3DSystem(Game game = null)
        {
            _game = game;
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);

            // Toggle Mouse Pointer Lock with Escape / P Key
            bool togglePause = (keyboard.IsKeyDown(Keys.Escape) && !_prevKeyboard.IsKeyDown(Keys.Escape)) ||
                               (keyboard.IsKeyDown(Keys.P) && !_prevKeyboard.IsKeyDown(Keys.P));

            if (togglePause)
            {
                _isMouseCaptured = !_isMouseCaptured;
            }

            // Dynamically show/hide system mouse cursor based on capture state
            if (_game != null)
            {
                _game.IsMouseVisible = !_isMouseCaptured;
            }

            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (!camera.IsActive)
                    continue;

                // Standard 3D Game Mouse Pointer Capture (Center-Screen Relative Delta)
                if (_isMouseCaptured)
                {
                    // Center screen coordinates (400, 300 for 800x600 viewport)
                    int centerX = 400;
                    int centerY = 300;

                    Point currentMousePos = mouse.Position;
                    float dx = currentMousePos.X - centerX;
                    float dy = currentMousePos.Y - centerY;

                    if (MathF.Abs(dx) > 0.01f || MathF.Abs(dy) > 0.01f)
                    {
                        camera.Yaw -= dx * 0.003f; // Smooth mouse horizontal
                        camera.Pitch = MathHelper.Clamp(camera.Pitch - dy * 0.003f, -1.1f, -0.15f);

                        // Reset cursor to center of screen every frame (Standard FPS/3D Game Mouse Capture!)
                        try
                        {
                            Mouse.SetPosition(centerX, centerY);
                        }
                        catch
                        {
                            // Ignore if running headless
                        }
                    }
                }

                // Keyboard Arrow Keys
                if (keyboard.IsKeyDown(Keys.Left)) camera.Yaw -= 1.8f * deltaTime;
                if (keyboard.IsKeyDown(Keys.Right)) camera.Yaw += 1.8f * deltaTime;
                if (keyboard.IsKeyDown(Keys.Up)) camera.Pitch = MathHelper.Clamp(camera.Pitch - 1.2f * deltaTime, -1.1f, -0.15f);
                if (keyboard.IsKeyDown(Keys.Down)) camera.Pitch = MathHelper.Clamp(camera.Pitch + 1.2f * deltaTime, -1.1f, -0.15f);

                // GamePad Right Stick Orbit Controls
                Vector2 rightStick = gamePad.ThumbSticks.Right;
                if (rightStick.LengthSquared() > 0.04f)
                {
                    camera.Yaw += rightStick.X * 2.2f * deltaTime;
                    camera.Pitch = MathHelper.Clamp(camera.Pitch + rightStick.Y * 1.5f * deltaTime, -1.1f, -0.15f);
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

            _prevKeyboard = keyboard;
        }
    }
}
