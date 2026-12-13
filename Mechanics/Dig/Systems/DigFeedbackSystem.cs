using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Moves the feel particles (game time: they freeze in a hit stop) and bounces debris off terrain.</summary>
    public class DigFeedbackSystem
    {
        private readonly List<Entity> _expired = new List<Entity>();

        public void Update(World world, float deltaTime)
        {
            bool hasMap = DigWorldUtils.TryGetWorld(world, out _, out var map);
            _expired.Clear();
            int live = 0;
            foreach (var entity in world.Query<DigFxParticleComponent>())
            {
                var p = world.GetComponent<DigFxParticleComponent>(entity);
                live++;
                if (deltaTime <= 0f) continue;
                p.Age += deltaTime;
                if (p.Age >= p.Lifetime)
                {
                    _expired.Add(entity);
                    continue;
                }

                p.Velocity.Y += p.Gravity * deltaTime;
                p.Velocity *= MathF.Max(0f, 1f - p.Drag * deltaTime);
                Vector2 next = p.Position + p.Velocity * deltaTime;
                if (p.Collides && hasMap && DigWorldUtils.IsSolid(map, (int)next.X, (int)next.Y))
                {
                    // Bounce on the axis that hit.
                    bool hitX = DigWorldUtils.IsSolid(map, (int)next.X, (int)p.Position.Y);
                    bool hitY = DigWorldUtils.IsSolid(map, (int)p.Position.X, (int)next.Y);
                    if (hitX) p.Velocity.X *= -0.35f;
                    if (hitY || !hitX) { p.Velocity.Y *= -0.3f; p.Velocity.X *= 0.7f; }
                    p.Spin *= 0.5f;
                    next = p.Position + p.Velocity * deltaTime;
                    if (DigWorldUtils.IsSolid(map, (int)next.X, (int)next.Y)) next = p.Position;
                }
                p.Position = next;
                p.Rotation += p.Spin * deltaTime;
                world.AddComponent(entity, p);
            }

            foreach (var entity in _expired)
                world.RemoveEntity(entity);
            DigFeedbackUtils.SetParticleCount(live - _expired.Count);
        }
    }
}
