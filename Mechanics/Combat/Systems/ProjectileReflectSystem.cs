using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Reverses hostile projectiles that come within a <see cref="ProjectileReflectorComponent"/>'s radius while it is active.
    /// The game supplies when a reflector is active, which projectiles are hostile to it, and how ownership flips
    /// (its projectile components are its own); this system owns the geometry, the chance roll and the velocity.
    /// </summary>
    public class ProjectileReflectSystem
    {
        private readonly Func<World, Entity, bool> _isActive;
        private readonly Func<World, Entity, IEnumerable<Entity>> _hostileProjectiles;
        private readonly Action<World, Entity, Entity, Vector2> _onReflected;
        private readonly Random _random;

        /// <param name="isActive">(world, reflector) => is the reflector on this frame.</param>
        /// <param name="hostileProjectiles">(world, reflector) => projectiles that would hurt it.</param>
        /// <param name="onReflected">(world, projectile, reflector, newDirection): flip ownership, play a sound...</param>
        public ProjectileReflectSystem(Func<World, Entity, bool> isActive, Func<World, Entity, IEnumerable<Entity>> hostileProjectiles,
            Action<World, Entity, Entity, Vector2> onReflected, Random random = null)
        {
            _isActive = isActive;
            _hostileProjectiles = hostileProjectiles;
            _onReflected = onReflected;
            _random = random ?? new Random();
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var reflector in world.Query<ProjectileReflectorComponent, PositionComponent>().ToList())
            {
                if (!_isActive(world, reflector)) continue;
                var data = world.GetComponent<ProjectileReflectorComponent>(reflector);
                Vector2 center = world.GetComponent<PositionComponent>(reflector).Value;
                foreach (var projectile in _hostileProjectiles(world, reflector).ToList())
                {
                    if (world.HasComponent<ReflectorCheckedComponent>(projectile)) continue;
                    if (!world.TryGetComponent<PositionComponent>(projectile, out var position) ||
                        !world.TryGetComponent<VelocityComponent>(projectile, out var velocity)) continue;
                    if (Vector2.DistanceSquared(position.Value, center) > data.Radius * data.Radius) continue;
                    world.AddComponent(projectile, new ReflectorCheckedComponent());
                    if (data.Chance < 1f && _random.NextDouble() >= data.Chance) continue;
                    Reflect(world, projectile, reflector, velocity, data.SpeedMultiplier);
                }
            }
        }

        private void Reflect(World world, Entity projectile, Entity reflector, VelocityComponent velocity, float speedMultiplier)
        {
            velocity.Value = -velocity.Value * speedMultiplier;
            world.AddComponent(projectile, velocity);
            Vector2 direction = velocity.Value.LengthSquared() > .0001f ? Vector2.Normalize(velocity.Value) : Vector2.UnitX;
            _onReflected?.Invoke(world, projectile, reflector, direction);
        }
    }
}
