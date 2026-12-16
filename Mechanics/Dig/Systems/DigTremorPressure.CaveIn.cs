using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Rockfall D "CAVE-IN" (2026-12-15, the default; numbers in <see cref="DigCaveInRules"/>). B's failing mine runs
    /// ahead of the player (sags, floors, refills between them and the lift, on their own slower clock) and a real
    /// cave-in comes from behind: a straight line across the whole level (a row or a column) that starts slow and
    /// accelerates. Just behind the line rubble pours from the ceilings (new loose rock appearing under each ceiling
    /// and falling as DigRubble bodies, every few pours a real ceiling slab instead), and once the line is
    /// <see cref="DigCaveInRules.CaveSettleDepth"/> px past, every open cell left there is filled with rubble (dirt with
    /// rock clumps) through SetCell, so the band behind the front really is solid again. Dust ahead of the line lowers
    /// visibility (drawn by the HUD from <see cref="DigCaveInRules.Fog"/>). A player behind the settle line is buried:
    /// the fill leaves their body's pocket open, they lose 1 HP every 2 s until they dig out forward.
    /// </summary>
    public sealed partial class DigTremorPressure
    {
        private static readonly StatsSystem CaveStats = new StatsSystem();

        /// <summary>Sets the D front up: a row/column axis from the player toward the lift, the start line behind the player.</summary>
        public static void InitCaveIn(ref DigTremorComponent tremor, in DigWorldComponent map, Vector2 player, Vector2? lift)
        {
            var l = lift ?? new Vector2(player.X, map.Height);
            var axis = DigCaveInRules.Axis(player, l);
            float far = float.MaxValue;
            foreach (var corner in new[] { new Vector2(0, map.SurfaceY), new Vector2(map.Width, map.SurfaceY), new Vector2(0, map.Height), new Vector2(map.Width, map.Height) })
                far = Math.Min(far, DigTremorRules.Along(corner, l, axis));
            float gap = tremor.FrontGap > 0f ? tremor.FrontGap : DigCaveInRules.CaveStartGap;
            tremor.FrontReady = true;
            tremor.FrontAxis = axis;
            tremor.FrontLift = l;
            tremor.FrontAt = Math.Min(-DigCaveInRules.CaveStopShort, DigCaveInRules.Start(DigTremorRules.Along(player, l, axis), far, gap));
            tremor.FillAt = MathF.Floor(tremor.FrontAt - DigCaveInRules.CaveSettleDepth);
            tremor.FrontSpeed = DigCaveInRules.CaveSpeedStart;
        }

        /// <summary>The world line (column x or row y) at <paramref name="along"/> on the front's axis.</summary>
        public static (bool Column, int Coord) CaveLine(in DigTremorComponent tremor, float along)
        {
            bool column = MathF.Abs(tremor.FrontAxis.X) > 0.5f;
            float c = column ? tremor.FrontLift.X + tremor.FrontAxis.X * along : tremor.FrontLift.Y + tremor.FrontAxis.Y * along;
            return (column, (int)MathF.Floor(c));
        }

        private static void StepCaveIn(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, DigCritterSystem.Target target, float since, float dt, Random random)
        {
            if (!tremor.FrontReady)
            {
                InitCaveIn(ref tremor, map, target.Center, TryGetLift(world, out var l) ? l : (Vector2?)null);
                Console.WriteLine($"[dig-tremor] D cave-in starts {DigTremorRules.Along(target.Center, tremor.FrontLift, tremor.FrontAxis) - tremor.FrontAt:0} px behind the player, axis {tremor.FrontAxis.X:0},{tremor.FrontAxis.Y:0}");
            }
            var axis = tremor.FrontAxis;
            var side = new Vector2(-axis.Y, axis.X);
            var liftAt = tremor.FrontLift;
            float playerAlong = DigTremorRules.Along(target.Center, liftAt, axis);
            float playerSide = Vector2.Dot(target.Center - liftAt, side);
            Vector2 Point(float along, float lateral) => liftAt + axis * along + side * lateral;

            float gap = playerAlong - tremor.FrontAt;
            tremor.FrontSpeed = DigCaveInRules.Speed(since, gap);
            tremor.FrontAt = DigCaveInRules.Advance(tremor.FrontAt, since, gap, dt);

            // The settle line: everything still open behind it fills with rubble, a whole line of the level at a time.
            float settle = tremor.FrontAt - DigCaveInRules.CaveSettleDepth;
            if (tremor.FillAt + 1f <= settle)
            {
                var avoid = CaveAvoid(world, target);
                var state = DigCollapse.GetState(world);
                int filled = 0;
                while (tremor.FillAt + 1f <= settle)
                {
                    tremor.FillAt += 1f;
                    var (column, coord) = CaveLine(tremor, tremor.FillAt);
                    filled += FillCaveLine(ref map, state, column, coord, avoid);
                }
                tremor.CellsFilled += filled;
                if (filled > 0 && random.NextDouble() < 0.5)
                    DigFeedbackUtils.TriggerCollapseDust(world, Point(settle, playerSide + (float)(random.NextDouble() * 2 - 1) * 90f), 2);
            }

            // Dust boiling off the line and drifting ahead of it near the player.
            for (int i = 0; i < 3; i++)
            {
                float ahead = (float)random.NextDouble();
                var p = Point(tremor.FrontAt + ahead * ahead * DigCaveInRules.CaveFogAhead * 0.6f, playerSide + (float)(random.NextDouble() * 2 - 1) * 200f);
                DigFeedbackUtils.EmitDust(world, p, new Color(150, 120, 96), 1);
            }
            tremor.FrontShakeTimer -= dt;
            if (tremor.FrontShakeTimer <= 0f)
            {
                tremor.FrontShakeTimer = DigTremorRules.FrontShakeEvery;
                DigCollapse.Shake(ref map, DigCollapse.GetState(world), Point(tremor.FrontAt, playerSide), DigTremorRules.FrontShakeRadius);
                if (gap < DigCaveInRules.CaveCloseDistance) CameraShakeSystem.TriggerShake(world, gap < 0f ? 0.12f : 0.07f);
                Console.WriteLine($"[dig-tremor] D front {gap:0} px behind the player, {tremor.FrontSpeed:0.0} px/s, {tremor.CellsFilled} cells filled, {tremor.Pours} pours");
            }

            // Pours in the band just behind the line.
            tremor.PourTimer -= dt;
            if (tremor.PourTimer <= 0f)
            {
                tremor.PourTimer = DigCaveInRules.CavePourInterval;
                Pour(world, ref tremor, ref map, target, playerSide, Point, random);
            }

            // B's failures between the player and the lift, on their own (slower) clock.
            if (tremor.SinceStart >= tremor.NextFailure)
            {
                tremor.NextFailure = tremor.SinceStart + (tremor.FailEvery > 0f ? tremor.FailEvery : DigTremorRules.FailInterval(since) * DigCaveInRules.CaveFailIntervalScale);
                RunFailure(world, ref tremor, ref map, target, random);
            }

            // Buried behind the settle line.
            if (playerAlong < settle)
            {
                tremor.BuriedTimer -= dt;
                if (tremor.BuriedTimer <= 0f)
                {
                    tremor.BuriedTimer = DigCaveInRules.CaveBuriedEvery;
                    DigCombat.HurtPlayer(world, CaveStats, target.Entity, DigCaveInRules.CaveBuriedDamage, "a cave-in");
                }
            }
            else tremor.BuriedTimer = DigCaveInRules.CaveBuriedEvery * 0.5f;
        }

        /// <summary>One pour: new rubble under a ceiling in the band behind the line, falling (or every few, a real slab).</summary>
        private static void Pour(World world, ref DigTremorComponent tremor, ref DigWorldComponent map, DigCritterSystem.Target target, float playerSide, Func<float, float, Vector2> point, Random random)
        {
            if (DigRubble.BodyCount(world) >= DigStressTable.MaxBodies - DigCaveInRules.CavePourBodyReserve) return;
            bool slab = (tremor.Pours + 1) % DigCaveInRules.CaveSlabEvery == 0;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float along = tremor.FrontAt - (float)random.NextDouble() * DigCaveInRules.CavePourDepth;
                var p = point(along, playerSide + (float)(random.NextDouble() * 2 - 1) * DigCaveInRules.CavePourLateral);
                int x = (int)p.X, y = (int)p.Y;
                if (x < 2 || x >= map.Width - 2 || y <= map.SurfaceY + 2 || y >= map.Height || DigWorldUtils.IsSolid(map, x, y)) continue;
                if (slab)
                {
                    if (!TryPickCeiling(map, x, y, target.Bounds, DigCaveInRules.CaveSlabWidth, DigCaveInRules.CaveSlabHeight, 6, out var slabCells, out _)) continue;
                    if (DigRubble.Detach(world, ref map, DigCollapse.GetState(world), slabCells))
                    {
                        tremor.Pours++;
                        tremor.Drops++;
                    }
                    return;
                }
                if (!TryPourCells(map, x, y, target.Bounds, random.Next(DigCaveInRules.CavePourMinWidth, DigCaveInRules.CavePourMaxWidth + 1),
                        random.Next(DigCaveInRules.CavePourMinHeight, DigCaveInRules.CavePourMaxHeight + 1), out var cells, out var top)) continue;
                var (gravity, maxFall) = DigRubble.FallFor(world);
                world.AddComponent(world.CreateEntity(), PixelBodies.FromCells(cells, gravity, maxFall));
                DigCollapse.GetState(world).BodiesSpawned++;
                DigFeedbackUtils.TriggerCollapseDust(world, top, 2);
                tremor.Pours++;
                return;
            }
        }

        /// <summary>
        /// New rubble for a pour: up through air from (x, y) to the ceiling (at most 160 px), then a
        /// <paramref name="width"/> x <paramref name="height"/> block of the open cells right under it (never inside
        /// <paramref name="avoid"/>). These cells are not in the grid: they fall as a body and land as loose rubble
        /// (public for tests).
        /// </summary>
        public static bool TryPourCells(in DigWorldComponent map, int x, int y, Rectangle avoid, int width, int height, out List<(int X, int Y, byte Value)> cells, out Vector2 top)
        {
            cells = null;
            top = Vector2.Zero;
            int t = y;
            while (t > map.SurfaceY + 1 && !DigWorldUtils.IsSolid(map, x, t - 1) && y - t < 160) t--;
            if (t <= map.SurfaceY + 1 || !DigWorldUtils.IsSolid(map, x, t - 1)) return false;
            var list = new List<(int, int, byte)>();
            for (int yy = t; yy < t + height && yy < map.Height; yy++)
                for (int xx = x - width / 2; xx < x - width / 2 + width; xx++)
                {
                    if (xx < 0 || xx >= map.Width || avoid.Contains(xx, yy)) continue;
                    if (map.Cells[yy * map.Width + xx] != 0) continue;
                    list.Add((xx, yy, DigCaveInRules.FillCell(xx, yy)));
                }
            if (list.Count < 4) return false;
            cells = list;
            top = new Vector2(x, t);
            return true;
        }

        /// <summary>Areas the fill leaves open: the player (a body-sized pocket), enemies, the lift bay.</summary>
        private static List<Rectangle> CaveAvoid(World world, DigCritterSystem.Target target)
        {
            var avoid = new List<Rectangle>();
            if (target.Exists) { var b = target.Bounds; b.Inflate(1, 1); avoid.Add(b); }
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>())
                avoid.Add(DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e)));
            foreach (var e in world.Query<DigLiftComponent, PositionComponent, ColliderComponent>())
            {
                var b = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                b.Inflate(12, 12);
                avoid.Add(b);
            }
            return avoid;
        }

        /// <summary>Fills every open cell of one whole map column (or row) with rubble, except inside <paramref name="avoid"/>
        /// and above the surface. Returns the cells filled (public for tests).</summary>
        public static int FillCaveLine(ref DigWorldComponent map, DigCollapseState state, bool column, int coord, IReadOnlyList<Rectangle> avoid)
        {
            int W = map.Width, H = map.Height, filled = 0;
            int length = column ? H : W;
            if (coord < 0 || coord >= (column ? W : H)) return 0;
            for (int k = 0; k < length; k++)
            {
                int x = column ? coord : k, y = column ? k : coord;
                if (y <= map.SurfaceY) continue;
                int i = y * W + x;
                if (map.Cells[i] != 0) continue;
                bool blocked = false;
                if (avoid != null) foreach (var r in avoid) if (r.Contains(x, y)) { blocked = true; break; }
                if (blocked) continue;
                DigWorldUtils.SetCell(ref map, x, y, (DigCellType)DigCaveInRules.FillCell(x, y));
                if (state?.Flags != null && state.Flags.Length == W * H)
                {
                    state.Flags[i] = DigCollapseState.Loose;
                    state.Baseline[i] = 0;
                }
                filled++;
            }
            return filled;
        }
    }
}
