using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Handles combat - projectile hits, damage dealing, death
    /// </summary>
    public class CombatSystem
    {
        private readonly StatsSystem _statsSystem;
        private readonly IProjectileHitPolicy _hitPolicy;
        private readonly Random _random;
        private readonly Collision.Data.SpatialGrid _grid = new Collision.Data.SpatialGrid(64);
        private readonly List<Entity> _enemies = new List<Entity>(), _projectiles = new List<Entity>();
        private readonly List<Rectangle> _enemyBounds = new List<Rectangle>();
        private readonly List<int> _candidates = new List<int>();

        private readonly struct PendingHit
        {
            public readonly Entity Projectile, Target;
            public readonly Vector2 Direction;
            public readonly float Damage;
            public readonly bool Killed, Critical, Blocked;
            public PendingHit(Entity projectile, Entity target, Vector2 direction, float damage, bool killed, bool critical, bool blocked)
            { Projectile = projectile; Target = target; Direction = direction; Damage = damage; Killed = killed; Critical = critical; Blocked = blocked; }
        }

        /// <param name="hitPolicy">Prototype rules for piercing and knockback; defaults to one-hit projectiles with fixed knockback.</param>
        /// <param name="random">Rolls for <see cref="CriticalHitComponent"/>; defaults to <see cref="Random.Shared"/>.</param>
        public CombatSystem(StatsSystem statsSystem = null, IProjectileHitPolicy hitPolicy = null, Random random = null)
        {
            _statsSystem = statsSystem;
            _hitPolicy = hitPolicy ?? DefaultProjectileHitPolicy.Instance;
            _random = random ?? Random.Shared;
        }

        public void Update(World world, float deltaTime)
        {
            // Hit events live for one frame: drop last frame's before producing new ones.
            foreach (var stale in world.Query<ProjectileHitEventComponent>().ToList())
                world.RemoveEntity(stale);

            var entitiesToRemove = new List<Entity>();
            var removing = new HashSet<Entity>();
            // Modifier effects create entities; resolve them after the live-entity loops below.
            var pendingHits = new List<PendingHit>();

            // Broad phase (2026-12-27, bullet-heavy builds dropped frames): the hittable enemies are collected once per frame,
            // in entity order, into a grid; each player projectile only tests the enemies near it, in the same order the
            // old full scan used, so hits resolve exactly as before.
            _enemies.Clear();
            _enemyBounds.Clear();
            _grid.Clear();
            foreach (var enemyEntity in world.GetEntities())
            {
                if (!world.HasComponent<EnemyComponent>(enemyEntity) ||
                    !world.TryGetComponent<StatsComponent>(enemyEntity, out var enemyStats) || enemyStats.IsDead ||
                    !world.TryGetComponent<PositionComponent>(enemyEntity, out var enemyPos) ||
                    !world.TryGetComponent<ColliderComponent>(enemyEntity, out var enemyCollider))
                    continue;
                var bounds = new Rectangle((int)enemyPos.Value.X, (int)enemyPos.Value.Y, enemyCollider.Bounds.Width, enemyCollider.Bounds.Height);
                _grid.Insert(_enemies.Count, bounds);
                _enemies.Add(enemyEntity);
                _enemyBounds.Add(bounds);
            }
            _projectiles.Clear();
            foreach (var entity in world.GetEntities())
                if (world.HasComponent<ProjectileComponent>(entity)) _projectiles.Add(entity);

            // Check projectile collisions
            foreach (var projectileEntity in _projectiles)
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
                    _grid.Query(projBounds, _candidates);
                    foreach (int candidate in _candidates)
                    {
                        var enemyEntity = _enemies[candidate];
                        if (!projBounds.Intersects(_enemyBounds[candidate])) continue;
                        // Killed earlier this frame (by another shot): skipped, as the old scan did.
                        if (!world.TryGetComponent<StatsComponent>(enemyEntity, out var enemyStats) || enemyStats.IsDead) continue;
                        {
                            if (_hitPolicy.ShouldSkipHit(world, projectileEntity, enemyEntity))
                                continue;
                            // Deal damage (opt-in crit / execution / travel modifiers first)
                            float damage = ProjectileHitModifiers.ModifyDamage(world, projectileEntity, enemyEntity, projectile.Damage, _random, out bool critical);
                            float dealt = ApplyDamage(world, enemyEntity, damage, projectileEntity);
                            ResolveChainOnHit(world, projectileEntity, enemyEntity, damage);

                            // Knockback enemy
                            var knockDir = projectile.InitialVelocity;
                            if (knockDir.LengthSquared() > 0.01f)
                            {
                                knockDir.Normalize();
                                _hitPolicy.ApplyKnockback(world, enemyEntity, knockDir);
                            }
                            bool killed = world.TryGetComponent<StatsComponent>(enemyEntity, out var afterHit) && (afterHit.IsDead || afterHit.Health <= 0f);
                            pendingHits.Add(new PendingHit(projectileEntity, enemyEntity, knockDir, damage, killed, critical, damage > 0f && dealt <= 0f && !killed));

                            if (_hitPolicy.ConsumeProjectile(world, projectileEntity, enemyEntity) && removing.Add(projectileEntity))
                                entitiesToRemove.Add(projectileEntity);
                            if (removing.Contains(projectileEntity)) break;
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
                            ApplyDamage(world, playerEntity, projectile.Damage, projectileEntity);

                            // Knockback from projectile direction
                            var knockDir = projectile.InitialVelocity;
                            if (knockDir.LengthSquared() > 0.01f)
                            {
                                knockDir.Normalize();
                                world.AddComponent(playerEntity, new KnockbackComponent(knockDir * 160f, decay: 10f));
                            }

                            // Destroy projectile
                            if (removing.Add(projectileEntity))
                                entitiesToRemove.Add(projectileEntity);

                            if (world.TryGetComponent<StatsComponent>(playerEntity, out var updatedStats))
                                System.Console.WriteLine($"Hit player! Player health: {updatedStats.Health}");
                            break;
                        }
                    }
                }
            }

            foreach (var hit in pendingHits)
            {
                var hitEvent = world.CreateEntity();
                world.AddComponent(hitEvent, new ProjectileHitEventComponent(ProjectileHitModifiers.Center(world, hit.Target), hit.Direction,
                    hit.Target.Id, hit.Damage, hit.Critical, hit.Killed) { Blocked = hit.Blocked });
            }
            foreach (var hit in pendingHits)
                ProjectileHitModifiers.ResolveAfterHit(world, hit.Projectile, hit.Target, hit.Direction, hit.Damage, hit.Killed,
                    _hitPolicy.AllowsModifierKnockback(world, hit.Target), hit.Critical);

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

        /// <returns>The damage actually taken (0 when the target was protected).</returns>
        private float ApplyDamage(World world, Entity target, float damage, Entity source = null)
        {
            if (_statsSystem != null)
            {
                // StatsSystem.ApplyDamage applies TimedDamageModifierComponent itself; scaling here too
                // made protected targets take Multiplier^2 damage.
                return _statsSystem.ApplyDamage(world, target, damage, source);
            }

            if (!world.TryGetComponent<StatsComponent>(target, out var stats))
                return 0f;

            if (world.TryGetComponent<TimedDamageModifierComponent>(target, out var shield))
                damage *= shield.Multiplier;

            float taken = stats.TakeDamage(damage);
            world.AddComponent(target, stats);
            return taken;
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
                ApplyDamage(world, next, baseDamage * chain.DamageMultiplier, projectileEntity);
                visited.Add(next.Id);
                current = next;
            }
            if (chain.RemainingJumps <= 0) world.RemoveComponent<ChainOnHitComponent>(projectileEntity);
            else world.AddComponent(projectileEntity, chain);
        }
    }
}
