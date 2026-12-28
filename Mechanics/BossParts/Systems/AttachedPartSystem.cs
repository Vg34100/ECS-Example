using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.BossParts.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BossParts.Systems
{
    /// <summary>
    /// Keeps held <see cref="AttachedPartComponent"/>s on their owner (eased, with the bob) and removes parts whose owner is
    /// gone. Writes positions directly (parts are not pushed by physics while held). Skips dead parts.
    /// </summary>
    public class AttachedPartSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public AttachedPartSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            Step(world, deltaTime);
        }

        /// <summary>One step for every part. Exposed for tests.</summary>
        public static void Step(World world, float deltaTime)
        {
            var orphans = new List<Entity>();
            foreach (var entity in world.Query<AttachedPartComponent, PositionComponent>().ToList())
            {
                var part = world.GetComponent<AttachedPartComponent>(entity);
                part.Age += deltaTime;
                Entity owner = EntityLookup.Find(world, part.OwnerId);
                if (owner == null || !world.TryGetComponent<PositionComponent>(owner, out var ownerPosition))
                {
                    if (part.RemoveWithOwner) orphans.Add(entity);
                    else world.AddComponent(entity, part);
                    continue;
                }
                world.AddComponent(entity, part);
                if (!part.Held) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = EntityBounds.Center(world, entity, position.Value);
                Vector2 rest = part.RestPoint(EntityBounds.Center(world, owner, ownerPosition.Value));
                Vector2 next = part.Follow <= 0f ? rest : Vector2.Lerp(center, rest, MathHelper.Clamp(part.Follow * deltaTime, 0f, 1f));
                position.Value += next - center;
                world.AddComponent(entity, position);
                if (world.TryGetComponent<VelocityComponent>(entity, out var velocity) && velocity.Value != Vector2.Zero)
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                }
            }
            foreach (var orphan in orphans) world.RemoveEntity(orphan);
        }

        /// <summary>Living parts of <paramref name="owner"/> (any order).</summary>
        public static List<Entity> PartsOf(World world, Entity owner)
        {
            var parts = new List<Entity>();
            if (owner == null) return parts;
            foreach (var entity in world.Query<AttachedPartComponent>())
            {
                if (world.GetComponent<AttachedPartComponent>(entity).OwnerId != owner.Id) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                parts.Add(entity);
            }
            return parts;
        }
    }
}
