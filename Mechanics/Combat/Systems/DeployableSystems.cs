using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Turns generic proximity charges into generic one-shot area attacks.</summary>
    public class TimedProximityChargeSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<TimedProximityChargeComponent, PositionComponent>().ToList())
            {
                var detonation = world.GetComponent<TimedProximityChargeComponent>(entity);
                detonation.ArmRemaining -= deltaTime;
                detonation.Remaining -= deltaTime;
                bool trigger = detonation.Remaining <= 0f;
                Vector2 position = world.GetComponent<PositionComponent>(entity).Value;
                if (!trigger && detonation.ArmRemaining <= 0f)
                {
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != detonation.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                        if (Vector2.DistanceSquared(position, world.GetComponent<PositionComponent>(target).Value) <= detonation.TriggerRadius * detonation.TriggerRadius)
                        { trigger = true; break; }
                    }
                }
                if (trigger)
                {
                    world.AddComponent(entity, new AreaDamageComponent(detonation.TriggerRadius * 1.25f, detonation.Damage, detonation.TargetFaction, 0f, detonation.EffectLifetime));
                    world.AddComponent(entity, new AreaEffectVisualComponent());
                    world.RemoveComponent<TimedProximityChargeComponent>(entity);
                }
                else world.AddComponent(entity, detonation);
            }
        }
    }

    /// <summary>Generic companion fire: tracks an owner and requests shots without knowing a prototype's projectile renderer.</summary>
    public class OwnerAutoFireSystem
    {
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<OwnerAutoFireComponent, PositionComponent>().ToList())
            {
                var companion = world.GetComponent<OwnerAutoFireComponent>(entity);
                companion.Remaining -= deltaTime;
                companion.FireCooldown -= deltaTime;
                var owner = EntityLookup.Find(world, companion.OwnerId);
                if (companion.Remaining <= 0f || owner == null || !world.TryGetComponent<PositionComponent>(owner, out var ownerPosition)) { remove.Add(entity); continue; }
                var position = world.GetComponent<PositionComponent>(entity);
                position.Value = Vector2.Lerp(position.Value, ownerPosition.Value + companion.Offset, MathHelper.Clamp(deltaTime * 7f, 0f, 1f));
                if (companion.FireCooldown <= 0f)
                {
                    Entity best = null; float bestDistance = companion.Range * companion.Range;
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != companion.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                        float distance = Vector2.DistanceSquared(position.Value, world.GetComponent<PositionComponent>(target).Value);
                        if (distance < bestDistance) { bestDistance = distance; best = target; }
                    }
                    if (best != null)
                    {
                        Vector2 direction = world.GetComponent<PositionComponent>(best).Value - position.Value;
                        if (direction.LengthSquared() > .001f)
                        {
                            direction.Normalize();
                            var request = world.CreateEntity();
                            world.AddComponent(request, new PositionComponent(position.Value.X, position.Value.Y));
                            world.AddComponent(request, new ProjectileSpawnRequestComponent(direction, companion.Damage, companion.Speed, companion.OwnerFaction));
                            companion.FireCooldown = companion.FireInterval;
                        }
                    }
                }
                world.AddComponent(entity, position);
                world.AddComponent(entity, companion);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
