using System;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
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

            if (_game != null)
            {
                _game.IsMouseVisible = !_isMouseCaptured;
            }

            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (!camera.IsActive)
                    continue;

                // Standard 3D Game Mouse Pointer Capture
                if (_isMouseCaptured)
                {
                    int centerX = 400;
                    int centerY = 300;

                    Point currentMousePos = mouse.Position;
                    float dx = currentMousePos.X - centerX;
                    float dy = currentMousePos.Y - centerY;

                    if (MathF.Abs(dx) > 0.01f || MathF.Abs(dy) > 0.01f)
                    {
                        camera.Yaw -= dx * 0.003f;
                        camera.Pitch = MathHelper.Clamp(camera.Pitch - dy * 0.003f, -1.1f, -0.15f);

                        try
                        {
                            Mouse.SetPosition(centerX, centerY);
                        }
                        catch
                        {
                            // Ignore if headless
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
                    Vector3 focusPoint = targetTransform.Position + camera.TargetOffset;

                    // (20) DYNAMIC LOCK-ON CAMERA FRAMING (Midpoint between Player & Target)
                    if (world.TryGetComponent<SquadLeaderComponent>(playerTarget, out var leaderComp) && leaderComp.LockedTargetEntityId != -1)
                    {
                        var lockedEnt = world.GetEntities().FirstOrDefault(e => e.Id == leaderComp.LockedTargetEntityId);
                        if (lockedEnt != null && world.TryGetComponent<Transform3DComponent>(lockedEnt, out var lockTrans))
                        {
                            focusPoint = Vector3.Lerp(targetTransform.Position, lockTrans.Position, 0.4f) + camera.TargetOffset;
                        }
                    }

                    camera.Target = focusPoint;

                    float actualDist = camera.Distance;

                    // (20) SMART OBSTACLE COLLISION AVOIDANCE (Pull camera closer if wall blocks view)
                    Vector3 desiredPos = camera.Target + Vector3.Transform(new Vector3(0f, 0f, actualDist), Matrix.CreateFromYawPitchRoll(camera.Yaw, camera.Pitch, 0f));

                    foreach (var wallEnt in world.Query<Collider3DComponent, Transform3DComponent>())
                    {
                        var collider = world.GetComponent<Collider3DComponent>(wallEnt);
                        if (collider.IsStatic)
                        {
                            var wallTrans = world.GetComponent<Transform3DComponent>(wallEnt);
                            if (Vector3.Distance(desiredPos, wallTrans.Position) <= collider.HalfExtents.X + 1.2f)
                            {
                                actualDist = MathF.Max(6.0f, actualDist * 0.65f);
                                break;
                            }
                        }
                    }

                    var offset = Vector3.Transform(
                        new Vector3(0f, 0f, actualDist),
                        Matrix.CreateFromYawPitchRoll(camera.Yaw, camera.Pitch, 0f));
                    camera.Position = camera.Target + offset;
                }

                world.AddComponent(entity, camera);
            }

            _prevKeyboard = keyboard;
        }
    }
}
