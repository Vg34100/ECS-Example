using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// Glue between THORNVALE enemies and the shared AI: stuns (ActionLock + no movement), burrowers locked while
    /// underground, facing for the art, the shared shooters' ProjectileSpawnRequests turned into seed shots, and the
    /// short death (flash, puff, drop roll). Runs after the shared AI systems and before knockback / movement.
    /// </summary>
    public class TdEnemySystem
    {
        public void Update(World world, float deltaTime)
        {
            var session = TdQuery.Session(world);
            if (session == null) return;
            bool frozen = TdQuery.Frozen(world, session);

            // Shots requested by TimedTargetedFire (the request entity carries the muzzle position).
            foreach (var request in world.Query<ProjectileSpawnRequestComponent, PositionComponent>().ToList())
            {
                var r = world.GetComponent<ProjectileSpawnRequestComponent>(request);
                var at = world.GetComponent<PositionComponent>(request).Value;
                world.RemoveEntity(request);
                if (frozen) continue;
                SpawnShot(world, session, at, r.Direction * r.Speed, (int)MathF.Max(1f, r.Damage), new Color(240, 220, 120), 3f);
                TdSounds.Play(TdSounds.Spit, 0.7f);
            }
            if (frozen) return;

            foreach (var e in world.Query<TdEnemyComponent, VelocityComponent>().ToList())
            {
                var enemy = world.GetComponent<TdEnemyComponent>(e);
                var velocity = world.GetComponent<VelocityComponent>(e);
                enemy.AnimTime += deltaTime;
                enemy.Flash = Math.Max(0f, enemy.Flash - deltaTime);
                var stats = world.GetComponent<StatsComponent>(e);

                if (enemy.Dying)
                {
                    enemy.DeathTimer -= deltaTime;
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(e, velocity);
                    if (enemy.DeathTimer <= 0f && !enemy.Boss) { Die(world, session, e, enemy); continue; }
                    world.AddComponent(e, enemy);
                    continue;
                }
                if (stats.IsDead && !enemy.Boss)
                {
                    enemy.Dying = true;
                    enemy.DeathTimer = 0.22f;
                    enemy.Flash = 0.22f;
                    world.AddComponent(e, enemy);
                    continue;
                }

                // Underground: no shooting, no contact, no hits (SurfaceCycle keeps the invulnerable override).
                if (world.TryGetComponent<SurfaceCycleComponent>(e, out var cycle) && !cycle.CanBeHit)
                    world.AddComponent(e, new ActionLockComponent(0.1f));

                if (world.HasComponent<ActionLockComponent>(e) && !world.HasComponent<SurfaceCycleComponent>(e) && !world.HasComponent<TdBossComponent>(e))
                    velocity.Value = Vector2.Zero; // stunned (knockback still applies after this)

                if (velocity.Value.LengthSquared() > 4f) enemy.Facing = Vector2.Normalize(velocity.Value);
                else if (world.TryGetComponent<AttackWindupComponent>(e, out var windup) && windup.IsWindingUp) enemy.Facing = windup.AimDirection;
                else if (world.TryGetComponent<LeapAttackComponent>(e, out var leap) && (leap.IsWindingUp || leap.IsLeaping)) enemy.Facing = leap.Direction;
                if (world.TryGetComponent<FrontGuardComponent>(e, out var guard)) enemy.Facing = guard.Facing;

                world.AddComponent(e, enemy);
                world.AddComponent(e, velocity);
            }
        }

        public static Entity SpawnShot(World world, TdSession session, Vector2 center, Vector2 velocity, int damage, Color color, float radius)
        {
            var shot = world.CreateEntity();
            world.AddComponent(shot, new PositionComponent(center.X, center.Y));
            world.AddComponent(shot, new VelocityComponent(velocity.X, velocity.Y));
            world.AddComponent(shot, new ProjectileComponent(damage, 3.5f, velocity, ProjectileComponent.ProjectileOwner.Enemy));
            world.AddComponent(shot, new TdShotComponent { Radius = radius, Color = color });
            world.AddComponent(shot, new TdRoomEntityComponent { Room = session.Room });
            return shot;
        }

        private static void Die(World world, TdSession session, Entity e, TdEnemyComponent enemy)
        {
            Vector2 center = TdQuery.Center(world, e);
            var recipe = TdEnemyRecipes.Get(enemy.Kind);
            TdActions.Burst(world, center, TdFxKind.Puff, new Color(235, 235, 225), 9, 60f, 0.45f, 3f);
            TdActions.Burst(world, center, TdFxKind.Spark, recipe.Color, 6, 80f, 0.35f);
            session.LastKillSpot = center;
            world.RemoveEntity(e);
            TdPickupSystem.RollDrop(world, session, center, TdTuning.DropGlint, TdTuning.DropGlintFive, TdTuning.DropHeart, TdTuning.DropSeeds);
        }
    }
}
