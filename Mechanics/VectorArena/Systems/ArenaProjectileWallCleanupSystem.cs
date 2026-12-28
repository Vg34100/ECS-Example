using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Checks projectile trajectories against outer arena bounds and static geometry.
    /// Runs before CollisionSystem so normal projectiles are destroyed upon wall contact without sliding,
    /// and ricochet projectiles reflect their incoming velocity vector cleanly away from the wall.
    /// </summary>
    public class ArenaProjectileWallCleanupSystem
    {
        private readonly Rectangle _arena;
        public ArenaProjectileWallCleanupSystem(Rectangle arena) { _arena = arena; }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;

            var remove = new HashSet<Entity>();
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }

            // Collect all static obstacles in the world
            var staticWalls = new List<Rectangle>();
            foreach (var wEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                var col = world.GetComponent<ColliderComponent>(wEntity);
                if (col.Type != ColliderComponent.ColliderType.Static) continue;
                var pos = world.GetComponent<PositionComponent>(wEntity).Value;
                staticWalls.Add(new Rectangle((int)pos.X + col.Bounds.X, (int)pos.Y + col.Bounds.Y, col.Bounds.Width, col.Bounds.Height));
            }

            float dt = MathF.Max(deltaTime, 0.016f);

            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                if (remove.Contains(entity)) continue;
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                var posComp = world.GetComponent<PositionComponent>(entity);
                var position = posComp.Value;
                var collider = world.GetComponent<ColliderComponent>(entity).Bounds;

                bool hasVelocity = world.TryGetComponent<VelocityComponent>(entity, out var velocity);
                if (!hasVelocity) continue;

                Vector2 vel = velocity.Value;
                if (projectile.PreviousPosition != Vector2.Zero && vel.LengthSquared() < 1f)
                {
                    remove.Add(entity);
                    continue;
                }

                bool hasBounce = world.TryGetComponent<BoundsBounceComponent>(entity, out var bounce) && bounce.RemainingBounces > 0;

                Vector2 nextPos = position + vel * dt;
                Rectangle curBounds = new Rectangle((int)position.X + collider.X, (int)position.Y + collider.Y, collider.Width, collider.Height);
                Rectangle nextBounds = new Rectangle((int)nextPos.X + collider.X, (int)nextPos.Y + collider.Y, collider.Width, collider.Height);
                Rectangle sweptBounds = Rectangle.Union(curBounds, nextBounds);
                sweptBounds.Inflate(2, 2);

                // 1. Check outer active arena boundaries
                bool hitLeft = nextBounds.Left <= activeArena.Left || curBounds.Left <= activeArena.Left;
                bool hitRight = nextBounds.Right >= activeArena.Right || curBounds.Right >= activeArena.Right;
                bool hitTop = nextBounds.Top <= activeArena.Top || curBounds.Top <= activeArena.Top;
                bool hitBottom = nextBounds.Bottom >= activeArena.Bottom || curBounds.Bottom >= activeArena.Bottom;
                bool touchedArenaEdge = hitLeft || hitRight || hitTop || hitBottom;

                if (touchedArenaEdge)
                {
                    if (hasBounce)
                    {
                        float speedX = MathF.Abs(vel.X) > 10f ? MathF.Abs(vel.X) : 450f;
                        float speedY = MathF.Abs(vel.Y) > 10f ? MathF.Abs(vel.Y) : 450f;

                        if (hitLeft)
                        {
                            velocity.Value.X = speedX;
                            posComp.Value.X = activeArena.Left - collider.X + 3f;
                        }
                        else if (hitRight)
                        {
                            velocity.Value.X = -speedX;
                            posComp.Value.X = activeArena.Right - collider.Width - collider.X - 3f;
                        }

                        if (hitTop)
                        {
                            velocity.Value.Y = speedY;
                            posComp.Value.Y = activeArena.Top - collider.Y + 3f;
                        }
                        else if (hitBottom)
                        {
                            velocity.Value.Y = -speedY;
                            posComp.Value.Y = activeArena.Bottom - collider.Height - collider.Y - 3f;
                        }

                        projectile.Direction = velocity.Value.LengthSquared() > 0.001f ? Vector2.Normalize(velocity.Value) : Vector2.UnitX;
                        bounce.RemainingBounces--;
                        if (bounce.RemainingBounces <= 0)
                            world.RemoveComponent<BoundsBounceComponent>(entity);
                        else
                            world.AddComponent(entity, bounce);

                        world.AddComponent(entity, velocity);

                        // Keep the shared projectile's travel direction current so knockback/splits follow the rebound.

                        if (world.TryGetComponent<ProjectileComponent>(entity, out var shared)) { shared.InitialVelocity = velocity.Value; world.AddComponent(entity, shared); }
                        projectile.Damage *= BounceDamageGain.OnBounce(world, entity); // PINBALL evolution (no-op without the component)
                        world.AddComponent(entity, posComp);
                        world.AddComponent(entity, projectile);
                        VectorAudioService.PlayBounce();
                        continue;
                    }
                    else
                    {
                        remove.Add(entity);
                        continue;
                    }
                }

                // 2. Check interior in-room static obstacles
                foreach (var wallBounds in staticWalls)
                {
                    if (sweptBounds.Intersects(wallBounds))
                    {
                        if (hasBounce)
                        {
                            float overlapLeft = curBounds.Right - wallBounds.Left;
                            float overlapRight = wallBounds.Right - curBounds.Left;
                            float overlapTop = curBounds.Bottom - wallBounds.Top;
                            float overlapBottom = wallBounds.Bottom - curBounds.Top;

                            float minOverlapX = MathF.Min(MathF.Abs(overlapLeft), MathF.Abs(overlapRight));
                            float minOverlapY = MathF.Min(MathF.Abs(overlapTop), MathF.Abs(overlapBottom));

                            float speedX = MathF.Abs(vel.X) > 10f ? MathF.Abs(vel.X) : 450f;
                            float speedY = MathF.Abs(vel.Y) > 10f ? MathF.Abs(vel.Y) : 450f;

                            if (minOverlapX < minOverlapY)
                            {
                                if (vel.X > 0f || (vel.X == 0f && overlapLeft < overlapRight))
                                {
                                    velocity.Value.X = -speedX;
                                    posComp.Value.X = wallBounds.Left - collider.Width - collider.X - 3f;
                                }
                                else
                                {
                                    velocity.Value.X = speedX;
                                    posComp.Value.X = wallBounds.Right - collider.X + 3f;
                                }
                            }
                            else
                            {
                                if (vel.Y > 0f || (vel.Y == 0f && overlapTop < overlapBottom))
                                {
                                    velocity.Value.Y = -speedY;
                                    posComp.Value.Y = wallBounds.Top - collider.Height - collider.Y - 3f;
                                }
                                else
                                {
                                    velocity.Value.Y = speedY;
                                    posComp.Value.Y = wallBounds.Bottom - collider.Y + 3f;
                                }
                            }

                            projectile.Direction = velocity.Value.LengthSquared() > 0.001f ? Vector2.Normalize(velocity.Value) : Vector2.UnitX;
                            bounce.RemainingBounces--;
                            if (bounce.RemainingBounces <= 0)
                                world.RemoveComponent<BoundsBounceComponent>(entity);
                            else
                                world.AddComponent(entity, bounce);

                            world.AddComponent(entity, velocity);

                            // Keep the shared projectile's travel direction current so knockback/splits follow the rebound.

                            if (world.TryGetComponent<ProjectileComponent>(entity, out var shared)) { shared.InitialVelocity = velocity.Value; world.AddComponent(entity, shared); }
                            projectile.Damage *= BounceDamageGain.OnBounce(world, entity); // PINBALL evolution (no-op without the component)
                            world.AddComponent(entity, posComp);
                            world.AddComponent(entity, projectile);
                            VectorAudioService.PlayBounce();
                        }
                        else
                        {
                            remove.Add(entity);
                        }
                        break;
                    }
                }
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
