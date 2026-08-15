using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.Combat.Systems
{
    public class TargetedAttackSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world)) return;
            // Requests create entities; snapshot first so the World's live entity list is never mutated mid-enumeration.
            foreach (var entity in world.Query<TimedTargetedFireComponent, SeekTargetComponent, PositionComponent>().ToList())
            {
                // Death cleanup may occur later in the update; dead emitters must never create another request.
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                if (world.TryGetComponent<ArenaFrozenComponent>(entity, out var frozen) && frozen.Remaining > 0f)
                    continue;
                var fire = world.GetComponent<TimedTargetedFireComponent>(entity);
                fire.Cooldown -= deltaTime;
                Entity target = null;
                foreach (var candidate in world.GetEntities()) if (candidate.Id == world.GetComponent<SeekTargetComponent>(entity).TargetId) { target = candidate; break; }
                if (target == null || !world.TryGetComponent<PositionComponent>(target, out var targetPosition) || fire.Cooldown > 0f) { world.AddComponent(entity, fire); continue; }
                Vector2 source = Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                Vector2 targetCenter = Center(world, target, targetPosition.Value);
                Vector2 direction = targetCenter - source;
                if (direction.LengthSquared() > fire.Range * fire.Range || direction.LengthSquared() < .001f) { world.AddComponent(entity, fire); continue; }
                direction.Normalize();
                for (int i = -fire.SpreadCount; i <= fire.SpreadCount; i++)
                {
                    float angle = i * fire.SpreadAngle;
                    Vector2 shot = new Vector2(direction.X * MathF.Cos(angle) - direction.Y * MathF.Sin(angle), direction.X * MathF.Sin(angle) + direction.Y * MathF.Cos(angle));
                    var request = world.CreateEntity();
                    world.AddComponent(request, new PositionComponent(source.X, source.Y));
                    world.AddComponent(request, new ProjectileSpawnRequestComponent(shot, fire.Damage, fire.Speed, Faction.Enemy));
                }
                fire.Cooldown = fire.Interval;
                world.AddComponent(entity, fire);
            }
        }

        private static Vector2 Center(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f;
            return position;
        }
    }
}
