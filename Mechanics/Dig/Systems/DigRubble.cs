using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PixelTerrain.Components;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Falling rubble. A failing group leaves the grid (DigWorldUtils.SetCell) and becomes one or a few
    /// <see cref="DetachedPixelBodyComponent"/>s (split into slices at most <see cref="DigStressTable.MaxPieceWidth"/>
    /// wide; 1-3 cells just crumble) that fall with the player's own fall gravity and cap, so you and the rock you
    /// dropped fall the same way. A body is not solid while it moves. Hitting the player (faster than
    /// <see cref="DigStressTable.MinHitSpeed"/> relative to them) hurts by momentum (pebbles nothing, a slab 1-2 HP) and
    /// the columns over them break off as debris; hitting an enemy hurts it by momentum (rock is a weapon) and breaks
    /// unless the hit kills; a falling body snaps any prop it passes. Landing stamps it back through SetCell as loose
    /// rubble (soft dirt slumps up to <see cref="DigStressTable.SlumpDistance"/> px into a heap, stone lands as a slab),
    /// never inside the player or an enemy (those cells crumble instead).
    /// </summary>
    public static class DigRubble
    {
        public static (float Gravity, float MaxFall) FallFor(World world)
        {
            foreach (var e in world.Query<DigPlayerComponent>())
            {
                var p = world.GetComponent<DigPlayerComponent>(e);
                if (p.Gravity > 0f) return (p.Gravity * p.FallGravityMultiplier, p.MaxFallSpeed);
            }
            return (DigStressTable.DefaultGravity, DigStressTable.DefaultMaxFall);
        }

        public static int BodyCount(World world) => world.Query<DetachedPixelBodyComponent>().Count();

        /// <summary>Takes <paramref name="cells"/> (map indices) out of the grid as falling bodies. False (nothing done) when the body budget is full.</summary>
        public static bool Detach(World world, ref DigWorldComponent map, DigCollapseState state, IReadOnlyList<int> cells)
        {
            int W = map.Width;
            var solid = new HashSet<int>();
            foreach (int i in cells) if (i >= 0 && i < map.Cells.Length && map.Cells[i] != 0) solid.Add(i);
            if (solid.Count == 0) return true;

            // Connected parts, then slices.
            var parts = new List<List<(int X, int Y, byte Value)>>();
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            foreach (int start in solid)
            {
                if (!seen.Add(start)) continue;
                var part = new List<(int, int, byte)>();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    part.Add((i % W, i / W, map.Cells[i]));
                    int x = i % W;
                    if (solid.Contains(i - W) && seen.Add(i - W)) queue.Enqueue(i - W);
                    if (solid.Contains(i + W) && seen.Add(i + W)) queue.Enqueue(i + W);
                    if (x > 0 && solid.Contains(i - 1) && seen.Add(i - 1)) queue.Enqueue(i - 1);
                    if (x < W - 1 && solid.Contains(i + 1) && seen.Add(i + 1)) queue.Enqueue(i + 1);
                }
                parts.Add(part);
            }
            var pieces = new List<List<(int X, int Y, byte Value)>>();
            var crumbs = new List<(int X, int Y, byte Value)>();
            foreach (var part in parts)
            {
                if (part.Count <= DigStressTable.ParticleOnlyCells) crumbs.AddRange(part);
                else pieces.AddRange(PixelBodies.SplitByWidth(part, DigStressTable.MaxPieceWidth));
            }
            if (pieces.Count > 0 && BodyCount(world) + pieces.Count > DigStressTable.MaxBodies) return false;

            var (gravity, maxFall) = FallFor(world);
            foreach (var piece in pieces)
            {
                var body = PixelBodies.FromCells(piece, gravity, maxFall);
                world.AddComponent(world.CreateEntity(), body);
                state.BodiesSpawned++;
            }
            int k = 0;
            foreach (var c in crumbs) DigCollapseFeedback.Crumble(world, c.X, c.Y, (DigCellType)c.Value, 0f, k++);
            int minX = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (int i in solid)
            {
                DigWorldUtils.SetCell(ref map, i % W, i / W, DigCellType.Empty);
                minX = Math.Min(minX, i % W); maxX = Math.Max(maxX, i % W); maxY = Math.Max(maxY, i / W);
            }
            var bottom = new Vector2((minX + maxX + 1) / 2f, maxY + 1);
            DigCollapseFeedback.Release(world, bottom, solid.Count, NearPlayer(world, bottom));
            return true;
        }

        private static bool NearPlayer(World world, Vector2 at)
        {
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>())
                return Vector2.DistanceSquared(world.GetComponent<PositionComponent>(e).Value, at) < 180f * 180f;
            return false;
        }

        public struct Actor
        {
            public Entity Entity;
            public Rectangle Bounds;
        }

        /// <summary>One frame for every falling body: fall, hits, props, landing (stamped back into the map).</summary>
        public static void Step(World world, ref DigWorldComponent map, DigCollapseState state, StatsSystem stats, float deltaTime)
        {
            var bodies = world.Query<DetachedPixelBodyComponent>().ToList();
            if (bodies.Count == 0) return;

            Entity player = null;
            Rectangle playerBounds = Rectangle.Empty;
            float playerVelocityY = 0f;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var st) && (st.IsDead || st.Health <= 0f)) break;
                player = e;
                playerBounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                if (world.TryGetComponent<VelocityComponent>(e, out var v)) playerVelocityY = v.Value.Y;
                break;
            }
            var enemies = new List<Actor>();
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>())
                enemies.Add(new Actor { Entity = e, Bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e)) });

            var grid = new DigSolidGrid(map);
            var broken = new List<(int X, int Y, byte Value)>();
            bool anyKilled = false;
            foreach (var entity in bodies)
            {
                var body = world.GetComponent<DetachedPixelBodyComponent>(entity);
                float speed = Math.Min(body.VelocityY + body.Gravity * deltaTime, body.MaxFallSpeed); // this frame's speed (before a landing zeroes it)
                PixelBodies.Fall(ref body, grid, deltaTime, out bool landed);

                // The player: a hit from above hurts by momentum and the columns over them break off.
                if (player != null && PixelBodies.CountInRect(body, playerBounds) > 0)
                {
                    float relative = speed - playerVelocityY;
                    if (relative >= DigStressTable.MinHitSpeed)
                    {
                        float damage = DigStressTable.PlayerDamage(body.Mass, relative);
                        if (damage > 0f && !body.HitPlayer && stats != null)
                        {
                            DigCombat.HurtPlayer(world, stats, player, damage, "a cave-in");
                            body.HitPlayer = true;
                        }
                        broken.Clear();
                        int mass = body.Mass;
                        PixelBodies.RemoveColumns(ref body, playerBounds.Left - 1, playerBounds.Right, broken);
                        for (int i = 0; i < broken.Count; i++) DigCollapseFeedback.Crumble(world, broken[i].X, broken[i].Y, (DigCellType)broken[i].Value, speed, i);
                        DigCollapseFeedback.Hit(world, new Vector2(playerBounds.Center.X, playerBounds.Top), damage > 0f ? mass : mass / 4);
                    }
                }

                // Enemies: rock is a weapon. A kill lets the slab carry on; otherwise it breaks on them.
                foreach (var enemy in enemies)
                {
                    if (body.IsEmpty || PixelBodies.CountInRect(body, enemy.Bounds) == 0) continue;
                    if (!world.HasComponent<DigEnemyComponent>(enemy.Entity)) continue;
                    var stats2 = world.GetComponent<DigEnemyComponent>(enemy.Entity);
                    if (stats2.Health <= 0f) continue;
                    float damage = DigStressTable.EnemyDamage(body.Mass, speed);
                    if (damage > 0f)
                    {
                        stats2.Health -= damage;
                        stats2.HitFlash = 0.15f;
                        world.AddComponent(enemy.Entity, stats2);
                        DigCollapseFeedback.Hit(world, new Vector2(enemy.Bounds.Center.X, enemy.Bounds.Top), body.Mass);
                        if (stats2.Health <= 0f) { anyKilled = true; continue; }
                    }
                    broken.Clear();
                    PixelBodies.RemoveColumns(ref body, enemy.Bounds.Left - 1, enemy.Bounds.Right, broken);
                    for (int i = 0; i < broken.Count; i++) DigCollapseFeedback.Crumble(world, broken[i].X, broken[i].Y, (DigCellType)broken[i].Value, speed, i);
                }

                // Props in the way snap.
                if (!body.IsEmpty)
                    foreach (var prop in world.Query<DigSupportComponent>().ToList())
                    {
                        var s = world.GetComponent<DigSupportComponent>(prop);
                        var rect = new Rectangle(s.X - 1, s.Top, 3, s.Bottom - s.Top + 1);
                        if (PixelBodies.CountInRect(body, rect) > 0) DigSupports.Break(world, ref map, prop, "crushed");
                    }

                if (body.IsEmpty)
                {
                    world.RemoveEntity(entity);
                    continue;
                }
                if (landed)
                {
                    Stamp(world, ref map, state, body, player != null ? playerBounds : Rectangle.Empty, enemies, speed);
                    world.RemoveEntity(entity);
                    continue;
                }
                world.AddComponent(entity, body);
            }
            if (anyKilled) DigCombat.RemoveDead(world);
        }

        /// <summary>Writes a landed body back into the map as loose rubble (SetCell), soft cells slumping, never inside an actor.</summary>
        public static void Stamp(World world, ref DigWorldComponent map, DigCollapseState state, in DetachedPixelBodyComponent body, Rectangle player, List<Actor> enemies, float speed)
        {
            int W = map.Width, H = map.Height, k = 0;
            bool Occupied(int x, int y)
            {
                if (player.Contains(x, y)) return true;
                if (enemies != null) foreach (var e in enemies) if (e.Bounds.Contains(x, y)) return true;
                return false;
            }
            for (int ly = body.Height - 1; ly >= 0; ly--)
                for (int lx = 0; lx < body.Width; lx++)
                {
                    byte value = body.Cells[ly * body.Width + lx];
                    if (value == 0) continue;
                    int x = body.TopLeft.X + lx, y = body.TopLeft.Y + ly;
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    var cell = (DigCellType)value;
                    int ty = y;
                    if (DigStressTable.IsSoft(cell))
                        for (int drop = 0; drop < DigStressTable.SlumpDistance && ty + 1 < H && map.Cells[(ty + 1) * W + x] == 0 && !Occupied(x, ty + 1); drop++) ty++;
                    if (map.Cells[ty * W + x] != 0 || Occupied(x, ty))
                    {
                        DigCollapseFeedback.Crumble(world, x, ty, cell, speed, k++);
                        continue;
                    }
                    DigWorldUtils.SetCell(ref map, x, ty, cell);
                    if (state?.Flags != null && state.Flags.Length == W * H)
                    {
                        state.Flags[ty * W + x] = DigCollapseState.Loose; // re-checks as rubble, no tolerance
                        state.Baseline[ty * W + x] = 0;
                    }
                }
            var foot = new Vector2(body.TopLeft.X + body.Width / 2f, body.TopLeft.Y + body.Height);
            DigCollapseFeedback.Landed(world, foot, body.Width, body.Mass, speed, NearPlayer(world, foot));
        }
    }
}
