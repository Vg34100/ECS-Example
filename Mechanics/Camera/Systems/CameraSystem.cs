using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Movement.Components;
using System.Linq;
using System;
using ECS_Base.Mechanics.Rendering;

namespace ECS_Base.Mechanics.Camera.Systems
{
    public class CameraSystem
    {
        private Vector2 _screenCenter;

        public CameraSystem(Vector2 screenSize)
        {
            _screenCenter = screenSize / 2;
        }

        public void Update(World world, float deltaTime)
        {
            var cameraEntity = world.GetEntities()
                .FirstOrDefault(e => world.TryGetComponent<CameraComponent>(e, out var cam) && cam.IsActive);

            if (cameraEntity == null)
                return;

            if (!world.TryGetComponent<CameraComponent>(cameraEntity, out var camera))
                return;

            var targetEntity = world.GetEntities()
                .FirstOrDefault(e => world.TryGetComponent<CameraTargetComponent>(e, out var target) && target.IsActive);

            if (targetEntity != null && world.TryGetComponent<PositionComponent>(targetEntity, out var targetPos))
            {
                // Dynamic zoom is opt-in (Hike adds CameraAutoZoomComponent); other cameras keep their zoom.
                if (world.TryGetComponent<CameraAutoZoomComponent>(cameraEntity, out var autoZoom))
                {
                    float horizontalSpeed = world.TryGetComponent<VelocityComponent>(targetEntity, out var playerVel) ? MathF.Abs(playerVel.Value.X) : 0f;
                    float targetZoom = autoZoom.TargetFor(targetPos.Value.X, targetPos.Value.Y, horizontalSpeed);
                    camera.Zoom = MathHelper.Lerp(camera.Zoom, targetZoom, deltaTime * autoZoom.Rate);
                }

                // Smooth floaty camera lag tracking
                camera.TargetPosition = targetPos.Value - (_screenCenter / camera.Zoom) + (camera.Offset / camera.Zoom);

                Vector2 difference = camera.TargetPosition - camera.Position;
                float distance = difference.Length();

                if (distance > 4f)
                {
                    camera.Position = Vector2.Lerp(camera.Position, camera.TargetPosition, deltaTime * 4.5f);
                }

                world.AddComponent(cameraEntity, camera);
            }
        }

        /// <summary>
        /// Game-frame point (1280x720 virtual pixels, what <see cref="Input.InputDevices.Mouse"/> returns) to world
        /// coordinates through the active camera's real transform (position, zoom and shake). Use it for mouse aim.
        /// </summary>
        public static Vector2 ScreenToWorld(World world, Vector2 screen)
        {
            if (!TryGetView(world, out var view, out float zoom)) return screen;
            return screen / zoom + view;
        }

        /// <summary>World point to game-frame point (inverse of <see cref="ScreenToWorld"/>).</summary>
        public static Vector2 WorldToScreen(World world, Vector2 point)
        {
            if (!TryGetView(world, out var view, out float zoom)) return point;
            return (point - view) * zoom;
        }

        private static bool TryGetView(World world, out Vector2 view, out float zoom)
        {
            foreach (var entity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(entity);
                if (!camera.IsActive) continue;
                view = camera.Position;
                if (world.TryGetComponent<CameraShakeComponent>(entity, out var shake)) view += shake.Offset;
                zoom = camera.Zoom <= 0.0001f ? 1f : camera.Zoom;
                return true;
            }
            view = Vector2.Zero;
            zoom = 1f;
            return false;
        }

        public Matrix GetViewMatrix(World world)
        {
            var cameraEntity = world.GetEntities()
                .FirstOrDefault(e => world.TryGetComponent<CameraComponent>(e, out var cam) && cam.IsActive);

            if (cameraEntity != null && world.TryGetComponent<CameraComponent>(cameraEntity, out var camera))
            {
                Vector2 view = camera.Position;
                if (world.TryGetComponent<CameraShakeComponent>(cameraEntity, out var shake))
                    view += shake.Offset;
                // RenderResolution.Matrix is the identity outside Draw (see RenderResolution).
                return Matrix.CreateTranslation(-view.X, -view.Y, 0) *
                       Matrix.CreateScale(camera.Zoom, camera.Zoom, 1.0f) * RenderResolution.Matrix;
            }

            return RenderResolution.Matrix;
        }
    }
}
