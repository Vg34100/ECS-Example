using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Spawns <see cref="TelegraphedLineHazardComponent"/> entities for <see cref="TimedLineAttackComponent"/> casters.</summary>
    public class TimedLineAttackSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Entity> _onHazardSpawned;

        /// <param name="onHazardSpawned">(world, caster, hazard): lets a prototype decorate the beam, e.g. pin it to the caster.</param>
        public TimedLineAttackSystem(Func<World, bool> isSuspended = null, Action<World, Entity, Entity> onHazardSpawned = null)
        {
            _isSuspended = isSuspended;
            _onHazardSpawned = onHazardSpawned;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            NavigationFieldSystem.TryGetField(world, out var field);

            // Casting creates hazard entities: snapshot first.
            foreach (var entity in world.Query<TimedLineAttackComponent, PositionComponent>().ToList())
            {
                if (world.HasComponent<ActionLockComponent>(entity)) continue;
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;

                var attack = world.GetComponent<TimedLineAttackComponent>(entity);
                attack.Cooldown = Math.Max(0f, attack.Cooldown - deltaTime);

                Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                if (attack.Cooldown <= 0f && TargetPoint.TryResolve(world, entity, out Vector2 target) &&
                    (!attack.RequiresLineOfSight || field == null || field.HasLineOfSight(self, target)))
                {
                    Vector2 offset = target - self;
                    Vector2 direction = offset.LengthSquared() > .01f ? Vector2.Normalize(offset) : Vector2.UnitX;
                    var hazard = world.CreateEntity();
                    world.AddComponent(hazard, new PositionComponent(self.X, self.Y));
                    world.AddComponent(hazard, new TelegraphedLineHazardComponent(direction, attack.Range, attack.HalfWidth, attack.Damage,
                        attack.TargetFaction, attack.ChargeTime, attack.ActiveTime));
                    _onHazardSpawned?.Invoke(world, entity, hazard);
                    attack.Cooldown = attack.Interval;
                }

                world.AddComponent(entity, attack);
            }
        }
    }
}
