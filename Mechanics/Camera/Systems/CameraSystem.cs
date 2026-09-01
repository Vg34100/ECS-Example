using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Movement.Components;
using System.Linq;
using System;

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
                // Dynamic Camera Zoom Calculation
                float targetZoom = 0.95f;
                float playerSpeed = 0f;

                if (world.TryGetComponent<VelocityComponent>(targetEntity, out var playerVel))
                {
                    playerSpeed = playerVel.Value.Length();
                }

                if (playerSpeed > 360f || targetPos.Value.Y < -1000f)
                {
                    // Zoom OUT for panoramic view during high-speed launches and summit lookouts
                    targetZoom = 0.68f;
                }
                else if (targetPos.Value.X < -100f && targetPos.Value.Y > -300f && targetPos.Value.Y < 350f)
                {
                    // Zoom IN inside tight cavern tunnels
                    targetZoom = 1.15f;
                }

                // Smooth zoom transition
                camera.Zoom = MathHelper.Lerp(camera.Zoom, targetZoom, deltaTime * 3.5f);

                // Calculate target camera position (center target on screen)
                camera.TargetPosition = targetPos.Value - (_screenCenter / camera.Zoom) + (camera.Offset / camera.Zoom);

                Vector2 difference = camera.TargetPosition - camera.Position;
                float distance = difference.Length();

                if (distance > camera.DampeningThreshold)
                {
                    Vector2 desiredVelocity = difference * (1.0f - camera.LagFactor) * 60.0f;
                    camera.Velocity = Vector2.Lerp(camera.Velocity, desiredVelocity, 0.8f * deltaTime * 60.0f);
                    camera.Position += camera.Velocity * deltaTime;
                }
                else
                {
                    camera.Velocity = Vector2.Lerp(camera.Velocity, Vector2.Zero, 0.9f * deltaTime * 60.0f);
                    camera.Position += camera.Velocity * deltaTime;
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
                return Matrix.CreateTranslation(-camera.Position.X, -camera.Position.Y, 0) *
                       Matrix.CreateScale(camera.Zoom, camera.Zoom, 1.0f);
            }

            return Matrix.Identity;
        }
    }
}
