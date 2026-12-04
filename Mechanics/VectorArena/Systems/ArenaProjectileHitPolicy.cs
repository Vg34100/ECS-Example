using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Vector Arena's projectile rules for the shared <see cref="CombatSystem"/>:
    /// piercing shots that hit each target once, and knockback only on the Spikes role.
    /// </summary>
    public sealed class ArenaProjectileHitPolicy : IProjectileHitPolicy
    {
        public bool ShouldSkipHit(World world, Entity projectile, Entity target)
        {
            return world.TryGetComponent<ArenaProjectileComponent>(projectile, out var arenaProjectile)
                && arenaProjectile.HitEntityIds.Contains(target.Id);
        }

        public void ApplyKnockback(World world, Entity target, Vector2 direction)
        {
            // Arena enemies own their movement patterns. The only deliberately physics-reactive
            // arena role is Spikes; applying generic projectile knockback to every ArenaEnemy was
            // pushing bosses out of their authored behavior and even into walls.
            if (world.TryGetComponent<ArenaEnemyComponent>(target, out var arenaEnemy))
            {
                if (arenaEnemy.Role == ArenaEnemyRole.Spikes)
                    world.AddComponent(target, new KnockbackComponent(direction * 620f, decay: 1.85f));
            }
            else
            {
                DefaultProjectileHitPolicy.Instance.ApplyKnockback(world, target, direction);
            }
        }

        /// <summary>Knockback upgrades push regular enemies only: bosses and anchored turrets keep their authored movement.</summary>
        public bool AllowsModifierKnockback(World world, Entity target)
        {
            return !world.HasComponent<ArenaBossComponent>(target) && !world.HasComponent<AnchoredComponent>(target);
        }

        public bool ConsumeProjectile(World world, Entity projectile, Entity target)
        {
            // Arena projectiles can retain a finite number of hits; other projectiles are one-hit.
            if (!world.TryGetComponent<ArenaProjectileComponent>(projectile, out var arenaProjectile))
                return true;

            arenaProjectile.HitEntityIds.Add(target.Id);
            if (arenaProjectile.RemainingPierces > 0)
            {
                arenaProjectile.RemainingPierces--;
                world.AddComponent(projectile, arenaProjectile);
                return false;
            }
            return true;
        }
    }
}
