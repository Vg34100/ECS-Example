using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Lighting.Systems
{
    /// <summary>One light at a point (a snapshot of a <see cref="LightSourceComponent"/>).</summary>
    public readonly struct LightSample
    {
        public Vector2 Position { get; }
        public float Radius { get; }
        public float Intensity { get; }
        public float InnerFraction { get; }
        public bool IsViewer { get; }

        public LightSample(Vector2 position, float radius, float intensity = 1f, float innerFraction = .45f, bool isViewer = false)
        {
            Position = position; Radius = radius; Intensity = intensity; InnerFraction = innerFraction; IsViewer = isViewer;
        }
    }

    /// <summary>Light / darkness math (no graphics), shared by the overlay and by gameplay or tests that ask "is this lit?".</summary>
    public static class LightField
    {
        /// <summary>How much one light contributes at <paramref name="distance"/>: full inside the inner radius, smooth fade to 0 at the radius.</summary>
        public static float Contribution(float distance, float radius, float intensity, float innerFraction)
        {
            if (radius <= 0f || intensity <= 0f || distance >= radius) return 0f;
            float inner = radius * MathHelper.Clamp(innerFraction, 0f, .999f);
            if (distance <= inner) return MathHelper.Clamp(intensity, 0f, 1f);
            float s = 1f - (distance - inner) / (radius - inner);
            return MathHelper.Clamp(intensity, 0f, 1f) * s * s * (3f - 2f * s);
        }

        /// <summary>Brightest light at a point (lights do not add up past 1).</summary>
        public static float LightAt(Vector2 point, IReadOnlyList<LightSample> lights)
        {
            float light = 0f;
            for (int i = 0; i < lights.Count; i++)
            {
                var l = lights[i];
                float c = Contribution(Vector2.Distance(point, l.Position), l.Radius, l.Intensity, l.InnerFraction);
                if (c > light) light = c;
            }
            return light;
        }

        /// <summary>
        /// Overlay opacity at a point: <see cref="DarknessComponent.Darkness"/> scaled by the missing light, then capped near
        /// viewer lights (at most ViewerMaxDarkness inside ViewerRadius, easing back to full darkness over the next quarter).
        /// </summary>
        public static float DarknessAt(Vector2 point, IReadOnlyList<LightSample> lights, DarknessComponent darkness)
        {
            float full = MathHelper.Clamp(darkness.Darkness, 0f, 1f);
            float alpha = full * (1f - LightAt(point, lights));
            if (darkness.ViewerRadius <= 0f) return alpha;
            float edge = darkness.ViewerRadius * 1.25f;
            for (int i = 0; i < lights.Count; i++)
            {
                if (!lights[i].IsViewer) continue;
                float d = Vector2.Distance(point, lights[i].Position);
                if (d >= edge) continue;
                float cap = d <= darkness.ViewerRadius
                    ? darkness.ViewerMaxDarkness
                    : MathHelper.Lerp(darkness.ViewerMaxDarkness, full, (d - darkness.ViewerRadius) / (edge - darkness.ViewerRadius));
                if (alpha > cap) alpha = cap;
            }
            return Math.Max(0f, alpha);
        }

        /// <summary>The scene's darkness settings, if an enabled <see cref="DarknessComponent"/> exists.</summary>
        public static bool TryGetDarkness(World world, out DarknessComponent darkness)
        {
            foreach (var e in world.Query<DarknessComponent>())
            {
                darkness = world.GetComponent<DarknessComponent>(e);
                if (darkness.Enabled) return true;
            }
            darkness = default;
            return false;
        }

        /// <summary>Snapshots every light in the world (dead entities give no light).</summary>
        public static List<LightSample> Collect(World world, List<LightSample> into = null)
        {
            into ??= new List<LightSample>();
            into.Clear();
            foreach (var e in world.Query<LightSourceComponent, PositionComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(e, out var stats) && stats.IsDead) continue;
                var light = world.GetComponent<LightSourceComponent>(e);
                Vector2 center = EntityBounds.Center(world, e, world.GetComponent<PositionComponent>(e).Value);
                into.Add(new LightSample(center, light.Radius, light.Intensity, light.InnerFraction, light.IsViewer));
            }
            return into;
        }

        /// <summary>Is a world point lit at least <paramref name="threshold"/> right now (false when there is no darkness: everything is lit)?</summary>
        public static bool IsLit(World world, Vector2 point, float threshold = .5f)
        {
            if (!TryGetDarkness(world, out _)) return true;
            return LightAt(point, Collect(world)) >= threshold;
        }
    }
}
