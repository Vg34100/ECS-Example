using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.CollapsingFloor.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.CollapsingFloor.Systems
{
    /// <summary>
    /// Runs the floor clock, moves tiles Solid -> Warning -> Fallen, and reports walkers standing over a fallen tile
    /// through <c>onFall(world, walker, safePoint)</c> (the owner decides damage and puts the walker back on
    /// <c>safePoint</c>: the solid tile center nearest to where it last stood safely). Ground outside every tile is solid.
    /// </summary>
    public class CollapsingFloorSystem
    {
        /// <summary>Seconds between two falls of the same walker.</summary>
        public const float FallCooldownSeconds = 1f;

        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Vector2> _onFall;
        private readonly Func<World, Entity, bool> _isAirborne;

        /// <param name="isAirborne">Optional: walkers it returns true for cross fallen tiles safely (e.g. mid-dash).</param>
        public CollapsingFloorSystem(Func<World, bool> isSuspended = null, Action<World, Entity, Vector2> onFall = null, Func<World, Entity, bool> isAirborne = null)
        {
            _isSuspended = isSuspended;
            _onFall = onFall;
            _isAirborne = isAirborne;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            float clock = 0f;
            bool hasClock = false;
            foreach (var e in world.Query<CollapsingFloorClockComponent>().ToList())
            {
                var c = world.GetComponent<CollapsingFloorClockComponent>(e);
                if (c.Running) c.Elapsed += deltaTime;
                world.AddComponent(e, c);
                clock = c.Elapsed; hasClock = true;
                break;
            }
            if (!hasClock) return;

            var tiles = new List<CollapsingFloorTileComponent>();
            foreach (var e in world.Query<CollapsingFloorTileComponent>().ToList())
            {
                var tile = world.GetComponent<CollapsingFloorTileComponent>(e);
                tile.State = StateAt(tile, clock);
                world.AddComponent(e, tile);
                tiles.Add(tile);
            }

            foreach (var walker in world.Query<FloorWalkerComponent, PositionComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(walker, out var stats) && stats.IsDead) continue;
                var state = world.GetComponent<FloorWalkerComponent>(walker);
                state.FallCooldown = Math.Max(0f, state.FallCooldown - deltaTime);
                Vector2 center = EntityBounds.Center(world, walker, world.GetComponent<PositionComponent>(walker).Value);
                var under = StateUnder(tiles, center);
                if (under == FloorTileState.Solid) { state.LastSafe = center; state.HasSafe = true; }
                else if (under == FloorTileState.Fallen && state.FallCooldown <= 0f && !(_isAirborne?.Invoke(world, walker) ?? false))
                {
                    state.FallCooldown = FallCooldownSeconds;
                    Vector2 safe = SafePoint(tiles, state.HasSafe ? state.LastSafe : center);
                    world.AddComponent(walker, state);
                    _onFall?.Invoke(world, walker, safe);
                    continue;
                }
                world.AddComponent(walker, state);
            }
        }

        /// <summary>
        /// Stops the sections whose centre is within <paramref name="reach"/> (per axis) of <paramref name="center"/> from
        /// ever falling: a warning one turns solid again; a fallen one stays fallen. Returns how many were held.
        /// </summary>
        public static int Hold(World world, Vector2 center, float reach)
        {
            int held = 0;
            foreach (var entity in world.Query<CollapsingFloorTileComponent>().ToList())
            {
                var tile = world.GetComponent<CollapsingFloorTileComponent>(entity);
                if (tile.State == FloorTileState.Fallen || !tile.Falls) continue;
                Vector2 c = tile.Bounds.Center.ToVector2();
                if (System.Math.Abs(c.X - center.X) > reach || System.Math.Abs(c.Y - center.Y) > reach) continue;
                tile.WarnAt = -1f; tile.FallAt = -1f; tile.Wave = -1; tile.State = FloorTileState.Solid; tile.Held = true;
                world.AddComponent(entity, tile);
                held++;
            }
            return held;
        }

        public static FloorTileState StateAt(CollapsingFloorTileComponent tile, float clock) =>
            !tile.Falls ? FloorTileState.Solid : clock >= tile.FallAt ? FloorTileState.Fallen : clock >= tile.WarnAt ? FloorTileState.Warning : FloorTileState.Solid;

        /// <summary>The state of the floor at a point (Solid when no tile covers it).</summary>
        public static FloorTileState StateUnder(IReadOnlyList<CollapsingFloorTileComponent> tiles, Vector2 point)
        {
            for (int i = 0; i < tiles.Count; i++)
                if (tiles[i].Bounds.Contains(point)) return tiles[i].State;
            return FloorTileState.Solid;
        }

        /// <summary>Center of the solid (not warning, not fallen) tile nearest to <paramref name="near"/>; <paramref name="near"/> itself if none.</summary>
        public static Vector2 SafePoint(IReadOnlyList<CollapsingFloorTileComponent> tiles, Vector2 near)
        {
            Vector2 best = near; float bestDistance = float.MaxValue;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].State != FloorTileState.Solid) continue;
                Vector2 c = tiles[i].Bounds.Center.ToVector2();
                float d = Vector2.DistanceSquared(c, near);
                if (d < bestDistance) { bestDistance = d; best = c; }
            }
            return best;
        }

        /// <summary>
        /// Wave schedule for a grid that collapses from its edges inward: ring = distance (in tiles) from the nearest edge.
        /// Ring r warns at first + r * interval and falls <paramref name="warning"/> seconds later; rings &gt;= stableRing never fall.
        /// </summary>
        public static (float warnAt, float fallAt, int wave) RingSchedule(int column, int row, int columns, int rows, int stableRing, float first, float interval, float warning)
        {
            int ring = Math.Min(Math.Min(column, row), Math.Min(columns - 1 - column, rows - 1 - row));
            if (ring >= stableRing) return (-1f, -1f, -1);
            float warn = first + ring * interval;
            return (warn, warn + warning, ring);
        }
    }
}
