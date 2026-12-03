using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;

namespace ECS_Base.Mechanics.Camera.Systems
{
    /// <summary>
    /// Turns trauma into a random per-frame offset. <see cref="CameraSystem.GetViewMatrix"/> adds the offset
    /// to the view, so follow logic (which owns camera.Position) never sees it. Runs on real time so a
    /// shake keeps moving during a hit stop.
    /// </summary>
    public class CameraShakeSystem : IRealtimeSystem
    {
        private readonly Random _random = new Random();

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<CameraShakeComponent>())
            {
                var shake = world.GetComponent<CameraShakeComponent>(entity);
                if (shake.Trauma > 0f)
                {
                    float intensity = shake.Trauma * shake.Trauma; // quadratic trauma curve
                    float angle = (float)(_random.NextDouble() * Math.PI * 2);
                    shake.Offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * shake.MaxOffset * intensity;
                    shake.Trauma = MathHelper.Clamp(shake.Trauma - shake.DecayRate * deltaTime, 0f, 1f);
                    world.AddComponent(entity, shake);
                }
                else if (shake.Offset != Vector2.Zero)
                {
                    shake.Offset = Vector2.Zero;
                    world.AddComponent(entity, shake);
                }
            }
        }

        public static void TriggerShake(World world, float traumaAmount)
        {
            foreach (var entity in world.Query<CameraShakeComponent>())
            {
                var shake = world.GetComponent<CameraShakeComponent>(entity);
                shake.AddTrauma(traumaAmount);
                world.AddComponent(entity, shake);
            }
        }
    }
}
