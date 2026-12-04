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
                // Dynamic Camera Zoom Calculation:
                // Do NOT zoom on vertical jumps/falls! ONLY zoom during sustained high horizontal speed or summit lookout.
                float targetZoom = 0.95f;
                float horizontalSpeed = 0f;

                if (world.TryGetComponent<VelocityComponent>(targetEntity, out var playerVel))
                {
                    horizontalSpeed = MathF.Abs(playerVel.Value.X);
                }

                if (horizontalSpeed > 460f || targetPos.Value.Y < -1200f)
                {
                    // Gentle Zoom OUT for sustained high horizontal launch or summit lookout
                    targetZoom = 0.78f;
                }
                else if (targetPos.Value.X > 1700f && targetPos.Value.Y > -300f && targetPos.Value.Y < 380f)
                {
                    // Gentle Zoom IN inside crystal cavern
                    targetZoom = 1.10f;
                }

                // Ultra-smooth, slow zoom transition (eliminates jarring jump jerks)
                camera.Zoom = MathHelper.Lerp(camera.Zoom, targetZoom, deltaTime * 0.9f);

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
