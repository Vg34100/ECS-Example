using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigFeedbackSystem
    {
        private readonly Random _random = new Random();

        public void Update(World world, float deltaTime)
        {
            UpdateFeedbackState(world, deltaTime);
            UpdateParticles(world, deltaTime);
        }

        private void UpdateFeedbackState(World world, float deltaTime)
        {
            foreach (var entity in world.Query<DigFeedbackStateComponent>())
            {
                var feedback = world.GetComponent<DigFeedbackStateComponent>(entity);

                feedback.HitStopTimer = Math.Max(0f, feedback.HitStopTimer - deltaTime);
                feedback.CameraKickTimer = Math.Max(0f, feedback.CameraKickTimer - deltaTime);

                ApplyCameraOffset(world, ref feedback);

                world.AddComponent(entity, feedback);
                break;
            }
        }

        private void ApplyCameraOffset(World world, ref DigFeedbackStateComponent feedback)
        {
            foreach (var entity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(entity);
                if (!camera.IsActive)
                    continue;

                camera.Position -= feedback.PreviousCameraOffset;

                Vector2 nextOffset = Vector2.Zero;
                if (feedback.CameraKickTimer > 0f && feedback.CameraKickDuration > 0f)
                {
                    float t = feedback.CameraKickTimer / feedback.CameraKickDuration;
                    Vector2 dir = feedback.CameraKickDirection;
                    if (dir.LengthSquared() > 0.0001f)
                        dir.Normalize();

                    Vector2 jitter = new Vector2(
                        ((float)_random.NextDouble() - 0.5f) * 0.7f,
                        ((float)_random.NextDouble() - 0.5f) * 0.7f);

                    nextOffset = (dir * feedback.CameraKickStrength * t) + jitter;
                }

                camera.Position += nextOffset;
                feedback.PreviousCameraOffset = nextOffset;
                world.AddComponent(entity, camera);
                break;
            }
        }

        private void UpdateParticles(World world, float deltaTime)
        {
            var expired = new List<Entity>();

            foreach (var entity in world.Query<DigFeedbackParticleComponent, PositionComponent, ShapeComponent>())
            {
                var particle = world.GetComponent<DigFeedbackParticleComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);

                particle.Age += deltaTime;
                if (particle.IsExpired)
                {
                    expired.Add(entity);
                    continue;
                }

                particle.Velocity += particle.Acceleration * deltaTime;
                position.Value += particle.Velocity * deltaTime;

                float t = particle.Lifetime <= 0f ? 1f : MathHelper.Clamp(particle.Age / particle.Lifetime, 0f, 1f);
                float scale = MathHelper.Lerp(particle.StartScale, particle.EndScale, t);
                shape.Size = new Vector2(scale, scale);
                shape.Color = Color.Lerp(particle.StartColor, particle.EndColor, t);

                world.AddComponent(entity, particle);
                world.AddComponent(entity, position);
                world.AddComponent(entity, shape);
            }

            foreach (var entity in expired)
                world.RemoveEntity(entity);
        }
    }
}
