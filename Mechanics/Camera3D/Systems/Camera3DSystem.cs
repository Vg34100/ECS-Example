using System;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Camera3D.Systems
{
    /// <summary>
    /// Third-person orbit camera that follows <see cref="Camera3DComponent.TargetEntityId"/> smoothly, can lean toward a
    /// focus entity and shakes on request. Orbit input comes from the game (<c>orbitInput</c>: yaw/pitch rates in rad/s);
    /// without it the legacy controls apply (arrow keys, right stick, optional mouse capture).
    /// </summary>
    public class Camera3DSystem
    {
        private readonly Game _game;
        private readonly bool _captureMouse;
        private readonly Func<World, Vector2> _orbitInput;
        private readonly Func<World, bool> _isSuspended;
        private bool _isMouseCaptured;
        private KeyboardState _prevKeyboard;
        private Vector3 _currentCameraTarget = Vector3.Zero;
        private float _currentCameraDistance = 15f;
        private bool _isFirstFrame = true;
        private float _time;

        /// <param name="captureMouse">Legacy mouse-look (re-centres the OS cursor). Off when <paramref name="orbitInput"/> is given.</param>
        public Camera3DSystem(Game game = null, bool captureMouse = true, Func<World, Vector2> orbitInput = null, Func<World, bool> isSuspended = null)
        {
            _game = game;
            _orbitInput = orbitInput;
            _captureMouse = captureMouse && orbitInput == null;
            _isMouseCaptured = _captureMouse;
            _isSuspended = isSuspended;
        }

        /// <summary>Starts (or strengthens) a shake on every active camera.</summary>
        public static void Shake(World world, float seconds, float strength)
        {
            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                camera.ShakeTime = MathF.Max(camera.ShakeTime, seconds);
                camera.ShakeStrength = MathF.Max(camera.ShakeTime > 0f ? camera.ShakeStrength : 0f, strength);
                world.AddComponent(entity, camera);
            }
        }

        /// <summary>Snaps the smoothing to the current target on the next update (after teleports / restarts).</summary>
        public void Snap() => _isFirstFrame = true;

        public void Update(World world, float deltaTime)
        {
            _time += deltaTime;
            bool suspended = _isSuspended?.Invoke(world) ?? false;
            var keyboard = InputDevices.Keyboard();
            Vector2 orbit = Vector2.Zero;
            if (!suspended) orbit = _orbitInput != null ? _orbitInput(world) : LegacyOrbit(keyboard);
            if (_game != null && _captureMouse) _game.IsMouseVisible = !_isMouseCaptured;

            foreach (var entity in world.Query<Camera3DComponent>())
            {
                var camera = world.GetComponent<Camera3DComponent>(entity);
                if (!camera.IsActive) continue;

                camera.Yaw += orbit.X * deltaTime;
                camera.Pitch = MathHelper.Clamp(camera.Pitch + orbit.Y * deltaTime, camera.MinPitch, camera.MaxPitch);
                if (_captureMouse && _isMouseCaptured && !suspended) ApplyMouseLook(ref camera);

                if (world.TryGetEntity(camera.TargetEntityId, out var playerTarget) &&
                    world.TryGetComponent<Transform3DComponent>(playerTarget, out var targetTransform))
                {
                    Vector3 desiredTarget = targetTransform.Position + camera.TargetOffset;
                    if (camera.FocusEntityId >= 0 && world.TryGetEntity(camera.FocusEntityId, out var focus) &&
                        world.TryGetComponent<Transform3DComponent>(focus, out var focusTransform))
                        desiredTarget = Vector3.Lerp(targetTransform.Position, focusTransform.Position, camera.FocusBlend) + camera.TargetOffset;

                    if (_isFirstFrame)
                    {
                        _currentCameraTarget = desiredTarget;
                        _currentCameraDistance = camera.Distance;
                        _isFirstFrame = false;
                    }
                    else
                    {
                        float t = 1f - MathF.Exp(-camera.FollowSharpness * deltaTime);
                        _currentCameraTarget = Vector3.Lerp(_currentCameraTarget, desiredTarget, t);
                    }

                    float targetDist = camera.Distance;
                    Matrix rotation = Matrix.CreateFromYawPitchRoll(camera.Yaw, camera.Pitch, 0f);
                    if (camera.PullInNearWalls)
                    {
                        Vector3 desiredPos = _currentCameraTarget + Vector3.Transform(new Vector3(0f, 0f, targetDist), rotation);
                        foreach (var wallEnt in world.Query<Collider3DComponent>())
                        {
                            var collider = world.GetComponent<Collider3DComponent>(wallEnt);
                            if (!collider.IsStatic || !world.TryGetComponent<Transform3DComponent>(wallEnt, out var wallTrans)) continue;
                            if (Vector3.Distance(desiredPos, wallTrans.Position) <= collider.HalfExtents.X + 1.2f)
                            {
                                targetDist = MathF.Max(7.0f, targetDist * 0.7f);
                                break;
                            }
                        }
                    }
                    _currentCameraDistance = MathHelper.Lerp(_currentCameraDistance, targetDist, 1f - MathF.Exp(-7f * deltaTime));

                    Vector3 shake = Vector3.Zero;
                    if (camera.ShakeTime > 0f)
                    {
                        camera.ShakeTime = MathF.Max(0f, camera.ShakeTime - deltaTime);
                        float s = camera.ShakeStrength * MathF.Min(1f, camera.ShakeTime * 4f);
                        shake = new Vector3(MathF.Sin(_time * 61f), MathF.Sin(_time * 47f + 1.3f), MathF.Cos(_time * 53f)) * s;
                        if (camera.ShakeTime <= 0f) camera.ShakeStrength = 0f;
                    }

                    camera.Target = _currentCameraTarget + shake;
                    camera.Position = _currentCameraTarget + Vector3.Transform(new Vector3(0f, 0f, _currentCameraDistance), rotation) + shake;
                }

                world.AddComponent(entity, camera);
            }

            _prevKeyboard = keyboard;
        }

        private Vector2 LegacyOrbit(KeyboardState keyboard)
        {
            if (_captureMouse && ((keyboard.IsKeyDown(Keys.Escape) && !_prevKeyboard.IsKeyDown(Keys.Escape)) ||
                                  (keyboard.IsKeyDown(Keys.P) && !_prevKeyboard.IsKeyDown(Keys.P))))
                _isMouseCaptured = !_isMouseCaptured;
            Vector2 orbit = Vector2.Zero;
            if (keyboard.IsKeyDown(Keys.Left)) orbit.X -= 1.8f;
            if (keyboard.IsKeyDown(Keys.Right)) orbit.X += 1.8f;
            if (keyboard.IsKeyDown(Keys.Up)) orbit.Y -= 1.2f;
            if (keyboard.IsKeyDown(Keys.Down)) orbit.Y += 1.2f;
            Vector2 rightStick = InputDevices.GamePad().ThumbSticks.Right;
            if (rightStick.LengthSquared() > 0.04f) orbit += new Vector2(rightStick.X * 2.2f, rightStick.Y * 1.5f);
            return orbit;
        }

        private static void ApplyMouseLook(ref Camera3DComponent camera)
        {
            const int centerX = 400, centerY = 300;
            Point current = InputDevices.Mouse().Position;
            float dx = current.X - centerX, dy = current.Y - centerY;
            if (MathF.Abs(dx) <= 0.01f && MathF.Abs(dy) <= 0.01f) return;
            camera.Yaw -= dx * 0.003f;
            camera.Pitch = MathHelper.Clamp(camera.Pitch - dy * 0.003f, camera.MinPitch, camera.MaxPitch);
            try { Mouse.SetPosition(centerX, centerY); } catch { /* headless */ }
        }
    }
}
