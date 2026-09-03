using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;

namespace ECS_Base.Mechanics.Camera.Systems
{
    public class CameraShakeSystem
    {
        private readonly Random _random = new Random();

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<CameraShakeComponent, CameraComponent>())
            {
                if (!world.TryGetComponent<CameraShakeComponent>(entity, out var shake) ||
                    !world.TryGetComponent<CameraComponent>(entity, out var camera))
                    continue;

                if (shake.Trauma > 0f)
                {
                    float shakeIntensity = shake.Trauma * shake.Trauma; // Quadratic trauma curve
                    float angle = (float)(_random.NextDouble() * Math.PI * 2);

                    shake.Offset = new Vector2(
                        MathF.Cos(angle) * shake.MaxOffset * shakeIntensity,
                        MathF.Sin(angle) * shake.MaxOffset * shakeIntensity
                    );

                    shake.Trauma = MathHelper.Clamp(shake.Trauma - shake.DecayRate * deltaTime, 0f, 1f);

                    // Apply offset to camera position
                    camera.Offset = shake.Offset;

                    world.AddComponent(entity, shake);
                    world.AddComponent(entity, camera);
                }
                else if (shake.Offset != Vector2.Zero)
                {
                    shake.Offset = Vector2.Zero;
                    camera.Offset = Vector2.Zero;
                    world.AddComponent(entity, shake);
                    world.AddComponent(entity, camera);
                }
            }
        }

        public static void TriggerShake(World world, float traumaAmount)
        {
            foreach (var entity in world.Query<CameraShakeComponent>())
            {
                if (world.TryGetComponent<CameraShakeComponent>(entity, out var shake))
                {
                    shake.AddTrauma(traumaAmount);
                    world.AddComponent(entity, shake);
                }
            }
        }
    }
}
