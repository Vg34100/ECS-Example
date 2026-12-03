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
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaEnemySystem
    {
        private static int _cachedWallHash = 0;
        private static List<Vector2> _cachedCorners = new();
        private static float[,] _cachedGraphDist = new float[0, 0];

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerPosition)) return;

            Rectangle activeArena = new Rectangle(0, 0, 960, 540);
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

            int wallHash = staticWalls.Count;
            for (int i = 0; i < staticWalls.Count; i++)
            {
                var w = staticWalls[i];
                wallHash = HashCode.Combine(wallHash, w.X, w.Y, w.Width, w.Height);
            }
            wallHash = HashCode.Combine(wallHash, activeArena.X, activeArena.Y, activeArena.Width, activeArena.Height);

            if (wallHash != _cachedWallHash)
            {
                _cachedWallHash = wallHash;
                _cachedCorners = BuildCorners(staticWalls, activeArena);
                _cachedGraphDist = BuildVisibilityGraph(_cachedCorners, staticWalls);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, VelocityComponent>().ToList())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                Vector2 targetPosition = playerPosition;
                if (world.HasComponent<ArenaStoryRelayTargetComponent>(entity) && ArenaAttachedHazardSystem.TryGetStoryRelayCenter(world, out var relayCenter))
                    targetPosition = relayCenter;

                Vector2 enemyCenter = GetCenter(world, entity, position.Value);
                float bodyRadius = 14f;
                if (world.TryGetComponent<ColliderComponent>(entity, out var colComp))
                    bodyRadius = MathF.Max(colComp.Bounds.Width, colComp.Bounds.Height) * 0.5f;

                // Boss phase actions own their action timing, but contact cooldown and obstacle pathfinding must run.
                if (world.HasComponent<ArenaBossComponent>(entity))
                {
                    if (enemy.ContactCooldown > 0f)
                    {
                        enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                        world.AddComponent(entity, enemy);
                    }

                    // If dashing at high speed, apply wall avoidance so the boss slides along walls instead of halting.
                    if (velocity.Value.LengthSquared() > 180f * 180f)
                    {
                        float currentSpeed = velocity.Value.Length();
                        Vector2 avoidDir = ApplyWallAvoidance(enemyCenter, velocity.Value / currentSpeed, staticWalls, activeArena, bodyRadius, targetPosition);
                        velocity.Value = avoidDir * currentSpeed;
                        world.AddComponent(entity, velocity);
                    }
                    // If recovering or maneuvering (low non-zero speed), actively steer around obstacles using visibility graph.
                    else if (velocity.Value.LengthSquared() > 0.01f)
                    {
                        Vector2 steer = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                        velocity.Value = steer * 35f;
                        world.AddComponent(entity, velocity);
                    }
                    continue;
                }

                if (world.HasComponent<ActionLockComponent>(entity))
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }

                enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                enemy.ShotCooldown = Math.Max(0f, enemy.ShotCooldown - deltaTime);

                // Chargers and leap archetypes
                if (world.TryGetComponent<ArenaLeapChargeComponent>(entity, out var leap))
                {
                    leap.Cooldown = Math.Max(0f, leap.Cooldown - deltaTime);
                    Vector2 leapOffset = targetPosition - enemyCenter;
                    float leapDistance = leapOffset.Length();
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);

                    if (leap.IsWindingUp)
                    {
                        leap.WindupRemaining -= deltaTime;
                        velocity.Value = Vector2.Zero;
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var windingVisual)) { windingVisual.FillColor = new Color(255, 224, 178); world.AddComponent(entity, windingVisual); }
                        if (leap.WindupRemaining <= 0f) leap.LeapRemaining = enemy.Role == ArenaEnemyRole.Charger ? .42f : .32f;
                    }
                    else if (leap.IsLeaping)
                    {
                        leap.LeapRemaining -= deltaTime;
                        velocity.Value = leap.Direction * (enemy.Role == ArenaEnemyRole.Charger ? 355f : 300f);
                    }
                    else if (leap.Cooldown <= 0f && hasLos && leapDistance < (enemy.Role == ArenaEnemyRole.Charger ? 285f : 240f) && leapDistance > 38f)
                    {
                        leap.Direction = leapDistance > .01f ? leapOffset / leapDistance : Vector2.UnitX;
                        leap.WindupRemaining = enemy.Role == ArenaEnemyRole.Charger ? .38f : .24f;
                        leap.Cooldown = enemy.Role == ArenaEnemyRole.Charger ? 2.0f : 2.7f;
                        velocity.Value = Vector2.Zero;
                    }
                    else
                    {
                        Vector2 steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                        float moveSpeed = enemy.Speed;
                        if (enemy.Role == ArenaEnemyRole.Charger && leapDistance < 210f && hasLos)
                            moveSpeed *= 2.2f;
                        velocity.Value = steerDir * moveSpeed;
                    }

                    if (!leap.IsWindingUp && world.TryGetComponent<ArenaVisualComponent>(entity, out var recoveredVisual))
                    {
                        recoveredVisual.FillColor = enemy.Role == ArenaEnemyRole.Charger
                            ? new Color(255, 104, 65)
                            : new Color(113, 205, 123);
                        world.AddComponent(entity, recoveredVisual);
                    }
                    world.AddComponent(entity, leap);
                    world.AddComponent(entity, velocity);
                    world.AddComponent(entity, enemy);
                    continue;
                }

                // Bombers
                if (enemy.Role == ArenaEnemyRole.Bomber && world.TryGetComponent<ArenaBomberFuseComponent>(entity, out var fuse))
                {
                    float bomberDistance = Vector2.Distance(targetPosition, enemyCenter);
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    if (!fuse.Armed && bomberDistance < 92f && hasLos) { fuse.Armed = true; fuse.Remaining = .78f; }
                    if (fuse.Armed)
                    {
                        fuse.Remaining -= deltaTime;
                        velocity.Value = Vector2.Zero;
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual)) { visual.FillColor = Color.Lerp(new Color(62, 105, 202), new Color(255, 100, 86), 1f - MathHelper.Clamp(fuse.Remaining / .78f, 0f, 1f)); world.AddComponent(entity, visual); }
                        if (fuse.Remaining <= 0f)
                        {
                            Vector2 origin = enemyCenter;
                            for (int i = 0; i < 8; i++) SpawnProjectile(world, origin, new Vector2(MathF.Cos(i * MathF.Tau / 8f), MathF.Sin(i * MathF.Tau / 8f)), false, new Color(238, 72, 82), 1.2f, 145f, 0, 3f);
                            stats.Health = 0f; stats.IsDead = true; world.AddComponent(entity, stats);
                        }
                        world.AddComponent(entity, fuse);
                        world.AddComponent(entity, velocity);
                        world.AddComponent(entity, enemy);
                        continue;
                    }
                    world.AddComponent(entity, fuse);
                }

                // Stationary roles
                if (enemy.Role == ArenaEnemyRole.Turret || enemy.Role == ArenaEnemyRole.Walls ||
                    (enemy.Role == ArenaEnemyRole.Spikes && !world.HasComponent<KnockbackComponent>(entity)))
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Shooter and Hunter range keeping (only if configured with a MaintainRangeComponent)
                if ((enemy.Role == ArenaEnemyRole.Shooter || enemy.Role == ArenaEnemyRole.Hunter) && world.HasComponent<MaintainRangeComponent>(entity))
                {
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    float dist = Vector2.Distance(enemyCenter, targetPosition);
                    float preferredRange = enemy.PreferredRange > 10f ? enemy.PreferredRange : (enemy.Role == ArenaEnemyRole.Hunter ? 360f : 185f);
                    float tolerance = enemy.Role == ArenaEnemyRole.Hunter ? 42f : 28f;

                    Vector2 steerDir;
                    if (!hasLos)
                    {
                        // Flank around obstacles to gain line of sight
                        steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    }
                    else if (dist > preferredRange + tolerance)
                    {
                        // Advance toward target
                        steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    }
                    else if (dist < preferredRange - tolerance)
                    {
                        // Back away while respecting walls
                        Vector2 backDir = Vector2.Normalize(enemyCenter - targetPosition);
                        steerDir = ApplyWallAvoidance(enemyCenter, backDir, staticWalls, activeArena, bodyRadius, targetPosition);
                    }
                    else
                    {
                        // Gentle strafe in combat range
                        Vector2 toT = Vector2.Normalize(targetPosition - enemyCenter);
                        Vector2 strafe = new Vector2(-toT.Y, toT.X) * 0.45f;
                        steerDir = ApplyWallAvoidance(enemyCenter, strafe, staticWalls, activeArena, bodyRadius, targetPosition);
                    }

                    velocity.Value = steerDir * enemy.Speed;
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Orbiter
                if (enemy.Role == ArenaEnemyRole.Orbiter)
                {
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    Vector2 steerDir;
                    if (!hasLos)
                    {
                        steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    }
                    else
                    {
                        Vector2 toT = targetPosition - enemyCenter;
                        float dist = toT.Length();
                        Vector2 norm = dist > 0.01f ? toT / dist : Vector2.UnitX;
                        Vector2 tangent = new Vector2(-norm.Y, norm.X);
                        float desiredDist = enemy.PreferredRange > 10f ? enemy.PreferredRange : 115f;
                        float radialCorrection = MathHelper.Clamp((dist - desiredDist) / MathF.Max(1f, desiredDist), -0.55f, 0.55f);
                        steerDir = Vector2.Normalize(tangent + norm * radialCorrection);
                        steerDir = ApplyWallAvoidance(enemyCenter, steerDir, staticWalls, activeArena, bodyRadius, targetPosition);
                    }
                    velocity.Value = steerDir * enemy.Speed;
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Rayer
                if (enemy.Role == ArenaEnemyRole.Rayer)
                {
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    Vector2 steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    velocity.Value = steerDir * enemy.Speed;

                    if (enemy.ShotCooldown <= 0f && hasLos)
                    {
                        var beam = world.CreateEntity();
                        Vector2 beamOrigin = enemyCenter;
                        Vector2 toT = targetPosition - enemyCenter;
                        Vector2 fireDir = toT.LengthSquared() > 0.01f ? Vector2.Normalize(toT) : Vector2.UnitX;
                        world.AddComponent(beam, new PositionComponent(beamOrigin.X, beamOrigin.Y));
                        world.AddComponent(beam, new TelegraphedLineHazardComponent(fireDir, 1200f, 13f, 2f, Faction.Player));
                        world.AddComponent(beam, new ArenaAttachedSourceComponent(entity.Id));
                        enemy.ShotCooldown = 2.3f;
                    }
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Core chasing and maneuvering archetypes (Chaser, Seeker, Splitter, Tank, Sprayer, Shielder, Warder)
                Vector2 dir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                velocity.Value = dir * enemy.Speed;
                world.AddComponent(entity, enemy);
                world.AddComponent(entity, velocity);
            }
        }

        private static List<Vector2> BuildCorners(List<Rectangle> walls, Rectangle arena)
        {
            var corners = new List<Vector2>();
            const float clearance = 54f;
            const float safetyMargin = 6f;

            for (int i = 0; i < walls.Count; i++)
            {
                var w = walls[i];

                // Skip full-span perimeter boundary walls of the arena
                if (w.Width >= arena.Width - 10 && (w.Top <= arena.Top + 4 || w.Bottom >= arena.Bottom - 4)) continue;
                if (w.Height >= arena.Height - 10 && (w.Left <= arena.Left + 4 || w.Right >= arena.Right - 4)) continue;

                Vector2[] candidates = new Vector2[4]
                {
                    new Vector2(w.Left - clearance, w.Top - clearance),
                    new Vector2(w.Right + clearance, w.Top - clearance),
                    new Vector2(w.Right + clearance, w.Bottom + clearance),
                    new Vector2(w.Left - clearance, w.Bottom + clearance)
                };

                for (int c = 0; c < 4; c++)
                {
                    var p = candidates[c];

                    // Must be within playable arena bounds
                    if (p.X < arena.Left + 18f || p.X > arena.Right - 18f ||
                        p.Y < arena.Top + 18f || p.Y > arena.Bottom - 18f)
                        continue;

                    // Must not be inside any static wall
                    bool insideSolid = false;
                    for (int j = 0; j < walls.Count; j++)
                    {
                        var other = walls[j];
                        if (p.X >= other.Left - safetyMargin && p.X <= other.Right + safetyMargin &&
                            p.Y >= other.Top - safetyMargin && p.Y <= other.Bottom + safetyMargin)
                        {
                            insideSolid = true;
                            break;
                        }
                    }

                    if (!insideSolid && !corners.Contains(p))
                        corners.Add(p);
                }
            }

            return corners;
        }

        private static float[,] BuildVisibilityGraph(List<Vector2> corners, List<Rectangle> walls)
        {
            int N = corners.Count;
            float[,] dist = new float[N, N];

            for (int i = 0; i < N; i++)
            {
                for (int j = 0; j < N; j++)
                {
                    dist[i, j] = (i == j) ? 0f : float.PositiveInfinity;
                }
            }

            for (int i = 0; i < N; i++)
            {
                for (int j = i + 1; j < N; j++)
                {
                    if (HasClearLineOfSight(corners[i], corners[j], walls))
                    {
                        float d = Vector2.Distance(corners[i], corners[j]);
                        dist[i, j] = d;
                        dist[j, i] = d;
                    }
                }
            }

            // Floyd-Warshall all-pairs shortest paths
            for (int k = 0; k < N; k++)
            {
                for (int i = 0; i < N; i++)
                {
                    float dik = dist[i, k];
                    if (float.IsInfinity(dik)) continue;

                    for (int j = 0; j < N; j++)
                    {
                        float dkj = dist[k, j];
                        if (float.IsInfinity(dkj)) continue;

                        if (dik + dkj < dist[i, j])
                        {
                            dist[i, j] = dik + dkj;
                        }
                    }
                }
            }

            return dist;
        }

        private static Vector2 GetVisibilityGraphSteering(
            Vector2 pos,
            Vector2 target,
            Vector2 currentVel,
            List<Rectangle> walls,
            Rectangle arena,
            List<Vector2> corners,
            float[,] graphDist,
            float bodyRadius)
        {
            Vector2 toTarget = target - pos;
            float distToTarget = toTarget.Length();
            if (distToTarget < 0.001f) return Vector2.Zero;

            Vector2 directDir = toTarget / distToTarget;

            // 1. Direct line of sight to target: if unobstructed by walls, go directly to target!
            if (HasClearLineOfSight(pos, target, walls))
            {
                return ApplyWallAvoidance(pos, directDir, walls, arena, bodyRadius, target);
            }

            if (corners.Count == 0 || graphDist.GetLength(0) != corners.Count)
            {
                return ApplyWallAvoidance(pos, directDir, walls, arena, bodyRadius, target);
            }

            int N = corners.Count;

            // 2. Identify which corners are directly visible from Target
            Span<bool> targetVisible = stackalloc bool[N];
            int targetVisibleCount = 0;
            for (int j = 0; j < N; j++)
            {
                targetVisible[j] = HasClearLineOfSight(corners[j], target, walls);
                if (targetVisible[j]) targetVisibleCount++;
            }

            // 3. Evaluate visible corners from Enemy and pick the one with shortest total path to Target
            Vector2 currentDir = currentVel.LengthSquared() > 1f ? Vector2.Normalize(currentVel) : directDir;
            int bestCornerIndex = -1;
            float bestTotalDist = float.MaxValue;

            for (int i = 0; i < N; i++)
            {
                if (!HasClearLineOfSight(pos, corners[i], walls))
                    continue;

                float distToCornerI = Vector2.Distance(pos, corners[i]);
                float bestDistIToTarget = float.MaxValue;

                if (targetVisible[i])
                {
                    bestDistIToTarget = Vector2.Distance(corners[i], target);
                }
                else if (targetVisibleCount > 0)
                {
                    for (int j = 0; j < N; j++)
                    {
                        if (!targetVisible[j]) continue;
                        float dGraph = graphDist[i, j];
                        if (float.IsInfinity(dGraph)) continue;
                        float dTotal = dGraph + Vector2.Distance(corners[j], target);
                        if (dTotal < bestDistIToTarget)
                            bestDistIToTarget = dTotal;
                    }
                }
                else
                {
                    // Fallback if target is in a pocket with no direct corner LOS
                    for (int j = 0; j < N; j++)
                    {
                        float dGraph = graphDist[i, j];
                        if (float.IsInfinity(dGraph)) continue;
                        float dTotal = dGraph + Vector2.Distance(corners[j], target);
                        if (dTotal < bestDistIToTarget)
                            bestDistIToTarget = dTotal;
                    }
                }

                if (bestDistIToTarget < float.MaxValue)
                {
                    float totalPath = distToCornerI + bestDistIToTarget;

                    // Hysteresis alignment bonus to prevent flip-flopping between symmetric corners
                    Vector2 toCornerDir = (corners[i] - pos) / MathF.Max(0.001f, distToCornerI);
                    float align = Vector2.Dot(currentDir, toCornerDir);
                    totalPath -= align * 30f;

                    if (totalPath < bestTotalDist)
                    {
                        bestTotalDist = totalPath;
                        bestCornerIndex = i;
                    }
                }
            }

            Vector2 chosenDir = directDir;
            if (bestCornerIndex >= 0)
            {
                Vector2 toCorner = corners[bestCornerIndex] - pos;
                float d = toCorner.Length();
                chosenDir = d > 0.001f ? toCorner / d : directDir;
            }

            return ApplyWallAvoidance(pos, chosenDir, walls, arena, bodyRadius, target);
        }

        internal static bool HasClearLineOfSight(Vector2 p0, Vector2 p1, List<Rectangle> walls)
        {
            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;
            if (dx * dx + dy * dy < 1f) return true;

            for (int i = 0; i < walls.Count; i++)
            {
                var wall = walls[i];
                if (LineIntersectsBox(p0, p1, wall, 0.5f, out _))
                    return false;
            }
            return true;
        }

        private static bool LineIntersectsBox(Vector2 p0, Vector2 p1, Rectangle rect, float inflation, out float hitT)
        {
            hitT = 1f;
            float minX = rect.Left - inflation;
            float maxX = rect.Right + inflation;
            float minY = rect.Top - inflation;
            float maxY = rect.Bottom + inflation;

            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;

            float tMin = 0f;
            float tMax = 1f;

            if (MathF.Abs(dx) < 1e-6f)
            {
                if (p0.X < minX || p0.X > maxX) return false;
            }
            else
            {
                float invDx = 1f / dx;
                float t1 = (minX - p0.X) * invDx;
                float t2 = (maxX - p0.X) * invDx;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) return false;
            }

            if (MathF.Abs(dy) < 1e-6f)
            {
                if (p0.Y < minY || p0.Y > maxY) return false;
            }
            else
            {
                float invDy = 1f / dy;
                float t1 = (minY - p0.Y) * invDy;
                float t2 = (maxY - p0.Y) * invDy;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) return false;
            }

            if (tMax < 0.01f || tMin > 0.99f) return false;

            hitT = MathF.Max(0f, tMin);
            return true;
        }

        private static Vector2 ApplyWallAvoidance(
            Vector2 pos,
            Vector2 dir,
            List<Rectangle> walls,
            Rectangle arena,
            float bodyRadius,
            Vector2 target)
        {
            if (dir.LengthSquared() < 0.001f) return dir;
            Vector2 result = dir;

            float touchDist = bodyRadius + 8f;
            for (int i = 0; i < walls.Count; i++)
            {
                var wall = walls[i];
                float nearX = MathHelper.Clamp(pos.X, wall.Left, wall.Right);
                float nearY = MathHelper.Clamp(pos.Y, wall.Top, wall.Bottom);
                Vector2 diff = pos - new Vector2(nearX, nearY);
                float distSq = diff.LengthSquared();

                if (distSq < touchDist * touchDist && distSq > 0.0001f)
                {
                    float dist = MathF.Sqrt(distSq);
                    Vector2 normal = diff / dist;

                    if (pos.X >= wall.Left && pos.X <= wall.Right && pos.Y >= wall.Top && pos.Y <= wall.Bottom)
                    {
                        float dLeft = pos.X - wall.Left;
                        float dRight = wall.Right - pos.X;
                        float dTop = pos.Y - wall.Top;
                        float dBottom = wall.Bottom - pos.Y;
                        float minD = MathF.Min(MathF.Min(dLeft, dRight), MathF.Min(dTop, dBottom));
                        if (minD == dLeft) normal = -Vector2.UnitX;
                        else if (minD == dRight) normal = Vector2.UnitX;
                        else if (minD == dTop) normal = -Vector2.UnitY;
                        else normal = Vector2.UnitY;
                    }

                    float dot = Vector2.Dot(result, normal);
                    if (dot < 0f)
                    {
                        Vector2 tangent = result - normal * dot;
                        if (tangent.LengthSquared() < 0.01f)
                        {
                            Vector2 wallTangent = new Vector2(-normal.Y, normal.X);
                            Vector2 toT = target - pos;
                            if (Vector2.Dot(wallTangent, toT) < 0f) wallTangent = -wallTangent;
                            tangent = wallTangent;
                        }
                        else
                        {
                            tangent = Vector2.Normalize(tangent);
                        }

                        result = Vector2.Normalize(tangent + normal * 0.35f);
                    }
                }
            }

            float arenaMargin = bodyRadius + 6f;
            if (pos.X < arena.Left + arenaMargin && result.X < 0f) result.X = 0.4f;
            if (pos.X > arena.Right - arenaMargin && result.X > 0f) result.X = -0.4f;
            if (pos.Y < arena.Top + arenaMargin && result.Y < 0f) result.Y = 0.4f;
            if (pos.Y > arena.Bottom - arenaMargin && result.Y > 0f) result.Y = -0.4f;

            if (result.LengthSquared() > 0.001f)
                result.Normalize();

            return result;
        }

        internal static bool TryGetPlayer(World world, out Entity player, out Vector2 position)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                position = GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            position = Vector2.Zero;
            return false;
        }

        internal static Vector2 GetCenter(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return position;
        }

        internal static Vector2 GetSmartSteering(World world, Vector2 fromPos, Vector2 targetPos, Vector2 currentVel, float bodyRadius)
        {
            Vector2 direct = targetPos - fromPos;
            if (direct.LengthSquared() < 0.001f) return Vector2.UnitX;
            Vector2 directDir = Vector2.Normalize(direct);

            Rectangle activeArena = new Rectangle(0, 0, 960, 540);
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }

            var staticWalls = new List<Rectangle>();
            foreach (var wEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                var col = world.GetComponent<ColliderComponent>(wEntity);
                if (col.Type != ColliderComponent.ColliderType.Static) continue;
                var pos = world.GetComponent<PositionComponent>(wEntity).Value;
                staticWalls.Add(new Rectangle((int)pos.X + col.Bounds.X, (int)pos.Y + col.Bounds.Y, col.Bounds.Width, col.Bounds.Height));
            }

            if (HasClearLineOfSight(fromPos, targetPos, staticWalls))
            {
                return ApplyWallAvoidance(fromPos, directDir, staticWalls, activeArena, bodyRadius, targetPos);
            }

            if (_cachedCorners.Count == 0 || _cachedGraphDist.GetLength(0) != _cachedCorners.Count)
            {
                _cachedCorners = BuildCorners(staticWalls, activeArena);
                _cachedGraphDist = BuildVisibilityGraph(_cachedCorners, staticWalls);
            }

            return GetVisibilityGraphSteering(fromPos, targetPos, currentVel, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
        }

        /// <summary>Creates an arena presentation for a generic projectile request and returns the created entity.</summary>
        internal static Entity SpawnProjectile(World world, Vector2 center, Vector2 direction, bool playerOwned, Color color, float damage, float speed, int pierces, float lifetime = 2.4f)
        {
            if (direction.LengthSquared() < 0.001f) return null;
            direction.Normalize();
            var projectile = world.CreateEntity();
            int size = playerOwned ? 6 : 10;
            world.AddComponent(projectile, new PositionComponent(center.X - size / 2f, center.Y - size / 2f));
            world.AddComponent(projectile, new VelocityComponent(direction.X * speed, direction.Y * speed));
            world.AddComponent(projectile, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(projectile, new ArenaProjectileComponent(playerOwned, damage, lifetime, pierces, direction));
            if (playerOwned)
                world.AddComponent(projectile, new ProjectileComponent((int)MathF.Ceiling(damage), lifetime, direction * speed, ProjectileComponent.ProjectileOwner.Player));
            return projectile;
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle); float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }
    }
}
