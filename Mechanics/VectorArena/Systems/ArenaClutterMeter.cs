using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Data;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// How much of an area the kill effects cover (sparks, shards, death rings, fragments, crit stars), stamped roughly the
    /// way they are drawn onto a <see cref="CoverageGrid"/>. Faint pieces (under ~35% opacity, e.g. sparks faded in the
    /// clear bubble around the ship) don't count: the meter measures what visibly sits over the floor.
    /// </summary>
    public static class ArenaClutterMeter
    {
        public const float VisibleAlpha = .35f;

        /// <summary>Share (0..1) of the circle around <paramref name="center"/> covered by effects.</summary>
        public static float Measure(World world, Vector2 center, float radius, float cellSize = 2f)
        {
            var grid = new CoverageGrid(center, radius, cellSize);
            Vector2? ship = ArenaWorld.TryGetPlayer(world, out _, out var s) ? s : null;
            Stamp(world, grid, ship);
            return grid.Fraction;
        }

        /// <summary>Coverage over most of the arena (a circle around its middle; coarser cells).</summary>
        public static float MeasureScreen(World world)
        {
            var arena = ArenaWorld.NavigationBounds(world);
            return Measure(world, arena.Center.ToVector2(), MathF.Min(arena.Width, arena.Height) * .5f, 4f);
        }

        private static void Stamp(World world, CoverageGrid grid, Vector2? ship)
        {
            float reach = grid.Radius + 40f;
            bool Near(Vector2 p) => Vector2.DistanceSquared(p, grid.Center) <= reach * reach;
            foreach (var entity in world.Query<ArenaSparkComponent, PositionComponent>())
            {
                var spark = world.GetComponent<ArenaSparkComponent>(entity);
                Vector2 head = world.GetComponent<PositionComponent>(entity).Value;
                if (!Near(head)) continue;
                float alpha = SparkAlpha(spark) * (ship.HasValue ? ArenaJuice.BubbleFade(head, ship.Value) : 1f);
                if (alpha < VisibleAlpha) continue;
                grid.StampSegment(SparkTail(head, spark), head, spark.Width);
            }
            foreach (var entity in world.Query<ArenaShardComponent, PositionComponent>())
            {
                var shard = world.GetComponent<ArenaShardComponent>(entity);
                float fade = Math.Clamp(shard.Lifetime / shard.InitialLifetime, 0f, 1f);
                Vector2 p = world.GetComponent<PositionComponent>(entity).Value;
                if (fade * .86f < VisibleAlpha || !Near(p)) continue;
                grid.StampSegment(p - shard.Direction * shard.Length * (1f - fade), p + shard.Direction * shard.Length * fade, shard.Length >= 10f ? 3.5f : 1.5f);
            }
            foreach (var entity in world.Query<ArenaDeathRingComponent, PositionComponent>())
            {
                var ring = world.GetComponent<ArenaDeathRingComponent>(entity);
                if (Math.Clamp(ring.Lifetime / ring.InitialLifetime, 0f, 1f) < VisibleAlpha) continue;
                grid.StampRing(world.GetComponent<PositionComponent>(entity).Value, ring.Radius, 2.5f);
            }
            foreach (var entity in world.Query<ArenaDeathFragmentComponent, PositionComponent, ArenaVisualComponent>())
            {
                var fragment = world.GetComponent<ArenaDeathFragmentComponent>(entity);
                if (Math.Clamp(fragment.Lifetime / fragment.InitialLifetime, 0f, 1f) < VisibleAlpha) continue;
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                Vector2 c = world.GetComponent<PositionComponent>(entity).Value + visual.BaseSize * .5f;
                if (Near(c)) grid.StampDisc(c, MathF.Max(visual.BaseSize.X, visual.BaseSize.Y) * .4f);
            }
            foreach (var entity in world.Query<ArenaCritSparkComponent, PositionComponent>())
            {
                Vector2 c = world.GetComponent<PositionComponent>(entity).Value;
                if (Near(c)) grid.StampDisc(c, 8f);
            }
            foreach (var entity in world.Query<ArenaHitCueComponent, PositionComponent>())
            {
                Vector2 c = world.GetComponent<PositionComponent>(entity).Value;
                if (Near(c)) grid.StampDisc(c, 6f);
            }
        }

        /// <summary>Spark opacity from its remaining life (fades over the last 70%).</summary>
        public static float SparkAlpha(ArenaSparkComponent spark) =>
            spark.InitialLife <= 0f ? 0f : Math.Clamp(spark.Life / (spark.InitialLife * .7f), 0f, 1f);

        /// <summary>The tail end of a spark's line (it trails behind the head along its velocity).</summary>
        public static Vector2 SparkTail(Vector2 head, ArenaSparkComponent spark)
        {
            float speed = spark.Velocity.Length();
            if (speed < .01f) return head;
            float length = Math.Clamp(speed * ArenaJuiceTuning.SparkStretch, ArenaJuiceTuning.SparkMinLength, ArenaJuiceTuning.SparkMaxLength);
            return head - spark.Velocity / speed * length;
        }
    }
}
