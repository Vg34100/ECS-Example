using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.AI.Components;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Handles combat - projectile hits, damage dealing, death
    /// </summary>
    public class CombatSystem
    {
        private readonly StatsSystem _statsSystem;

        public CombatSystem(StatsSystem statsSystem = null)
        {
            _statsSystem = statsSystem;
        }

        public void Update(World world, float deltaTime)
        {
            var entitiesToRemove = new List<Entity>();

            // Check projectile collisions
            foreach (var projectileEntity in world.GetEntities())
            {
                if (!world.TryGetComponent<ProjectileComponent>(projectileEntity, out var projectile) ||
                    !world.TryGetComponent<PositionComponent>(projectileEntity, out var projPos) ||
                    !world.TryGetComponent<ColliderComponent>(projectileEntity, out var projCollider))
                    continue;

                Rectangle projBounds = new Rectangle(
                    (int)projPos.Value.X,
                    (int)projPos.Value.Y,
                    projCollider.Bounds.Width,
                    projCollider.Bounds.Height
                );

                // Player projectiles hit enemies
                if (projectile.Owner == ProjectileComponent.ProjectileOwner.Player)
                {
                    foreach (var enemyEntity in world.GetEntities())
                    {
                        if (!world.TryGetComponent<EnemyComponent>(enemyEntity, out _) ||
                            !world.TryGetComponent<StatsComponent>(enemyEntity, out var enemyStats) ||
                            enemyStats.IsDead ||
                            !world.TryGetComponent<PositionComponent>(enemyEntity, out var enemyPos) ||
                            !world.TryGetComponent<ColliderComponent>(enemyEntity, out var enemyCollider))
                            continue;

                        Rectangle enemyBounds = new Rectangle(
                            (int)enemyPos.Value.X,
                            (int)enemyPos.Value.Y,
                            enemyCollider.Bounds.Width,
                            enemyCollider.Bounds.Height
                        );

                        if (projBounds.Intersects(enemyBounds))
                        {
                            if (world.TryGetComponent<ArenaProjectileComponent>(projectileEntity, out var arenaProjectile) && arenaProjectile.HitEntityIds.Contains(enemyEntity.Id))
                                continue;
                            // Deal damage
                            ApplyDamage(world, enemyEntity, projectile.Damage);
                            ResolveChainOnHit(world, projectileEntity, enemyEntity, projectile.Damage);

                            // Knockback enemy
                            var knockDir = projectile.InitialVelocity;
                            if (knockDir.LengthSquared() > 0.01f)
                            {
                                knockDir.Normalize();
                                // Arena enemies own their movement patterns.  The only
                                // deliberately physics-reactive arena role is Spikes; applying
                                // generic projectile knockback to every ArenaEnemy was pushing
                                // bosses out of their authored behavior and even into walls.
                                if (world.TryGetComponent<ArenaEnemyComponent>(enemyEntity, out var arenaEnemy))
                                {
                                    if (arenaEnemy.Role == ArenaEnemyRole.Spikes)
                                        world.AddComponent(enemyEntity, new KnockbackComponent(knockDir * 620f, decay: 1.85f));
                                }
                                else
                                {
                                    world.AddComponent(enemyEntity, new KnockbackComponent(knockDir * 140f, decay: 10f));
                                }
                            }

                            // Arena projectiles can retain a finite number of hits; ordinary shared projectiles retain legacy one-hit behavior.
                            if (world.TryGetComponent<ArenaProjectileComponent>(projectileEntity, out arenaProjectile))
                            {
                                arenaProjectile.HitEntityIds.Add(enemyEntity.Id);
                                if (arenaProjectile.RemainingPierces > 0)
                                {
                                    arenaProjectile.RemainingPierces--;
                                    world.AddComponent(projectileEntity, arenaProjectile);
                                }
                                else if (!entitiesToRemove.Contains(projectileEntity)) entitiesToRemove.Add(projectileEntity);
                            }
                            else if (!entitiesToRemove.Contains(projectileEntity)) entitiesToRemove.Add(projectileEntity);

                            if (world.TryGetComponent<StatsComponent>(enemyEntity, out var updatedStats))
                                System.Console.WriteLine($"Hit enemy! Enemy health: {updatedStats.Health}");
                            if (entitiesToRemove.Contains(projectileEntity)) break;
                        }
                    }
                }
                // Enemy projectiles hit player
                else if (projectile.Owner == ProjectileComponent.ProjectileOwner.Enemy)
                {
                    foreach (var playerEntity in world.GetEntities())
                    {
                        if (!world.TryGetComponent<PlayerComponent>(playerEntity, out _) ||
                            !world.TryGetComponent<StatsComponent>(playerEntity, out _) ||
                            !world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos) ||
                            !world.TryGetComponent<ColliderComponent>(playerEntity, out var playerCollider))
                            continue;

                        Rectangle playerBounds = new Rectangle(
                            (int)playerPos.Value.X,
                            (int)playerPos.Value.Y,
                            playerCollider.Bounds.Width,
                            playerCollider.Bounds.Height
                        );

                        if (projBounds.Intersects(playerBounds))
                        {
                            // Reflect if blocking
                            if (world.TryGetComponent<BlockingComponent>(playerEntity, out var blocking) && blocking.IsBlocking &&
                                world.TryGetComponent<VelocityComponent>(projectileEntity, out var projVel))
                            {
                                projVel.Value *= -1f;
                                world.AddComponent(projectileEntity, projVel);
                                projectile.Owner = ProjectileComponent.ProjectileOwner.Player;
                                world.AddComponent(projectileEntity, projectile);
                                continue;
                            }

                            // Deal damage
                            ApplyDamage(world, playerEntity, projectile.Damage);

                            // Knockback from projectile direction
                            var knockDir = projectile.InitialVelocity;
                            if (knockDir.LengthSquared() > 0.01f)
                            {
                                knockDir.Normalize();
                                world.AddComponent(playerEntity, new KnockbackComponent(knockDir * 160f, decay: 10f));
                            }

                            // Destroy projectile
                            if (!entitiesToRemove.Contains(projectileEntity))
                                entitiesToRemove.Add(projectileEntity);

                            if (world.TryGetComponent<StatsComponent>(playerEntity, out var updatedStats))
                                System.Console.WriteLine($"Hit player! Player health: {updatedStats.Health}");
                            break;
                        }
                    }
                }
            }

            // Remove dead entities (enemies and player)
            foreach (var entity in world.GetEntities())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats))
                {
                    if (stats.IsDead || stats.Health <= 0)
                    {
                        if (world.HasComponent<ECS_Base.Mechanics.Stats.Components.RespawnComponent>(entity))
                            continue;
                        if (world.HasComponent<DeathDespawnComponent>(entity))
                            continue;

                        entitiesToRemove.Add(entity);

                        if (world.HasComponent<PlayerComponent>(entity))
                            System.Console.WriteLine("Player died!");
                        else if (world.HasComponent<EnemyComponent>(entity))
                            System.Console.WriteLine("Enemy died!");
                    }
                }
            }

            foreach (var entity in entitiesToRemove)
            {
                world.RemoveEntity(entity);
            }
        }

        private void ApplyDamage(World world, Entity target, float damage)
        {
            if (_statsSystem != null)
            {
                // StatsSystem.ApplyDamage applies TimedDamageModifierComponent itself; scaling here too
                // made protected targets take Multiplier^2 damage.
                _statsSystem.ApplyDamage(world, target, damage);
                return;
            }

            if (!world.TryGetComponent<StatsComponent>(target, out var stats))
                return;

            if (world.TryGetComponent<TimedDamageModifierComponent>(target, out var shield))
                damage *= shield.Multiplier;

            stats.TakeDamage(damage);
            world.AddComponent(target, stats);
        }

        /// <summary>Generic chain resolution uses faction and stats rather than a prototype enemy type.</summary>
        private void ResolveChainOnHit(World world, Entity projectileEntity, Entity firstTarget, float baseDamage)
        {
            if (!world.TryGetComponent<ChainOnHitComponent>(projectileEntity, out var chain) || chain.RemainingJumps <= 0) return;
            var visited = new HashSet<int> { firstTarget.Id };
            Entity current = firstTarget;
            while (chain.RemainingJumps-- > 0 && world.TryGetComponent<PositionComponent>(current, out var sourcePosition))
            {
                Entity next = null; float bestDistance = chain.Range * chain.Range;
                foreach (var candidate in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                {
                    if (visited.Contains(candidate.Id) || world.GetComponent<FactionComponent>(candidate).Value != chain.TargetFaction || world.GetComponent<StatsComponent>(candidate).IsDead) continue;
                    float distance = Vector2.DistanceSquared(sourcePosition.Value, world.GetComponent<PositionComponent>(candidate).Value);
                    if (distance < bestDistance) { bestDistance = distance; next = candidate; }
                }
                if (next == null) break;
                ApplyDamage(world, next, baseDamage * chain.DamageMultiplier);
                visited.Add(next.Id);
                current = next;
            }
            if (chain.RemainingJumps <= 0) world.RemoveComponent<ChainOnHitComponent>(projectileEntity);
            else world.AddComponent(projectileEntity, chain);
        }
    }
}
