using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// PROTOTYPE REWRITE, drawn after the world: allies as a cyan outline of their shape round a dark core (enemies are
    /// solid colour), with life pips underneath; the channel as one straight link and a segmented ring round the target
    /// that lights segment by segment (plus the rewrite slots in use); the nearest rewritable enemy in range gets a faint
    /// ring; rings when a rewrite lands or an ally breaks down. Outlines and straight lines only.
    /// </summary>
    public class ArenaRewritePresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;

        public ArenaRewritePresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Update(World world, float deltaTime) => Tick(world, deltaTime);

        internal static void Tick(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaRewriteBurstComponent>().ToList())
            {
                var burst = world.GetComponent<ArenaRewriteBurstComponent>(entity);
                burst.Time += deltaTime;
                if (burst.Time >= burst.Duration) world.RemoveEntity(entity); else world.AddComponent(entity, burst);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool any = world.Query<ArenaRewrittenComponent>().Any() || world.Query<ArenaRewriteBurstComponent>().Any() || world.Query<ChannelComponent>().Any();
            if (!any) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            // A rewritten Sweeper lane is redrawn in your colour over the red one (the world draws every lane red).
            foreach (var emitter in world.Query<LinkedBeamComponent, ArenaRewrittenComponent>())
            {
                if (!LinkedBeamSystem.TryGetEnds(world, emitter, out Vector2 a, out Vector2 b)) continue;
                var beam = world.GetComponent<LinkedBeamComponent>(emitter);
                float strength = beam.IsLive ? 1f : MathHelper.Lerp(.25f, .8f, beam.WarmupProgress);
                DrawLine(a, b, ArenaRewriteTuning.AllyCore, beam.HalfWidth * 2f + 5f);
                DrawLine(a, b, ArenaRewriteTuning.AllyColor * (.85f * strength), beam.IsLive ? beam.HalfWidth * 2f - 3f : 2f);
                if (beam.IsLive) DrawLine(a, b, Color.White * .8f, 1.2f);
            }

            foreach (var ally in world.Query<ArenaRewrittenComponent, PositionComponent, ArenaVisualComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(ally, out var stats) && stats.IsDead) continue;
                var rewritten = world.GetComponent<ArenaRewrittenComponent>(ally);
                var visual = world.GetComponent<ArenaVisualComponent>(ally);
                Vector2 center = world.GetComponent<PositionComponent>(ally).Value + visual.BaseSize * .5f;
                // The first moment after the rewrite: the outline fades in from the enemy's colour.
                float settle = Math.Clamp(rewritten.Age / .35f, 0f, 1f);
                Color outline = Color.Lerp(rewritten.EnemyColor, ArenaRewriteTuning.AllyColor, settle);
                DrawOutline(center, visual.DisplaySize, visual.Rotation, visual.Glyph, outline, 2f);
                // Life pips: what is left before it wears out.
                float life = stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 0f;
                int lit = (int)MathF.Ceiling(life * ArenaRewriteTuning.LifePips - 1e-3f);
                float pipY = center.Y + visual.BaseSize.Y * .5f + 7f;
                const float pipWidth = 5f, pipGap = 2f;
                float left = center.X - (ArenaRewriteTuning.LifePips * (pipWidth + pipGap) - pipGap) * .5f;
                for (int i = 0; i < ArenaRewriteTuning.LifePips; i++)
                {
                    Vector2 a = new Vector2(left + i * (pipWidth + pipGap), pipY);
                    DrawLine(a, a + new Vector2(pipWidth, 0f), ArenaRewriteTuning.AllyColor * (i < lit ? .85f : .18f), 2f);
                }
            }

            foreach (var player in world.Query<PlayerComponent, ChannelComponent, PositionComponent>())
            {
                var channel = world.GetComponent<ChannelComponent>(player);
                Vector2 self = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value);
                if (channel.IsChanneling)
                {
                    var target = EntityLookup.Find(world, channel.TargetId);
                    if (target == null || !world.HasComponent<PositionComponent>(target)) continue;
                    Vector2 center = ArenaWorld.GetCenter(world, target, world.GetComponent<PositionComponent>(target).Value);
                    float radius = Radius(world, target) + ArenaRewriteTuning.ChannelRingRadiusPad;
                    Vector2 toTarget = center - self;
                    if (toTarget.LengthSquared() > radius * radius)
                    {
                        Vector2 dir = Vector2.Normalize(toTarget);
                        DrawLine(self + dir * 18f, center - dir * radius, ArenaRewriteTuning.AllyColor * .55f, 1.5f);
                    }
                    int segments = ArenaRewriteTuning.ChannelSegments;
                    int done = (int)MathF.Floor(channel.Fraction * segments + 1e-4f);
                    for (int i = 0; i < segments; i++)
                    {
                        bool on = i < done;
                        // The segment filling now pulses softly (steady with Reduced Flashing).
                        float alpha = on ? .95f : i == done && !steady ? .3f + .25f * MathF.Sin(channel.Progress * 18f) : .22f;
                        DrawSegment(center, radius, i, segments, ArenaRewriteTuning.AllyColor * alpha, on ? 3f : 1.5f);
                    }
                    // Rewrite slots: filled = in use. The next one replaces the oldest when all are full.
                    int used = ArenaRewrite.RewriteCount(world, player);
                    for (int i = 0; i < ArenaRewriteTuning.MaxAllies; i++)
                    {
                        Vector2 pip = center + new Vector2((i - (ArenaRewriteTuning.MaxAllies - 1) * .5f) * 9f, -radius - 9f);
                        DrawDiamond(pip, 3f, ArenaRewriteTuning.AllyColor * (i < used ? .9f : .25f), i < used);
                    }
                }
                else if (!channel.AwaitRelease && TryNearestRewritable(world, self, out var hint))
                {
                    Vector2 center = ArenaWorld.GetCenter(world, hint, world.GetComponent<PositionComponent>(hint).Value);
                    float radius = Radius(world, hint) + ArenaRewriteTuning.ChannelRingRadiusPad;
                    for (int i = 0; i < ArenaRewriteTuning.ChannelSegments; i++)
                        DrawSegment(center, radius, i, ArenaRewriteTuning.ChannelSegments, ArenaRewriteTuning.AllyColor * .2f, 1f);
                }
            }

            foreach (var entity in world.Query<ArenaRewriteBurstComponent>())
            {
                var burst = world.GetComponent<ArenaRewriteBurstComponent>(entity);
                float t = burst.Duration > 0f ? Math.Clamp(burst.Time / burst.Duration, 0f, 1f) : 1f;
                float alpha = (1f - t) * (steady ? .5f : .9f);
                if (burst.Expired)
                {
                    // Breaking down: the ring falls apart into its segments, drifting out.
                    for (int i = 0; i < 8; i++) DrawSegment(burst.Center, burst.Radius + 4f + 18f * t, i, 8, ArenaRewriteTuning.AllyColor * (alpha * .7f), 1.5f, .45f);
                }
                else
                {
                    DrawRing(burst.Center, burst.Radius + 6f + 26f * t, ArenaRewriteTuning.AllyColor * alpha, 2.5f);
                    DrawRing(burst.Center, burst.Radius + 2f + 10f * t, Color.White * (alpha * .6f), 1.5f);
                }
            }
            _spriteBatch.End();
        }

        private static bool TryNearestRewritable(World world, Vector2 self, out Entity nearest)
        {
            nearest = null;
            float best = ArenaRewriteTuning.Range * ArenaRewriteTuning.Range;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
            {
                if (!ArenaRewrite.IsRewritable(world, enemy)) continue;
                float distance = Vector2.DistanceSquared(self, ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value));
                if (distance <= best) { best = distance; nearest = enemy; }
            }
            return nearest != null;
        }

        private static float Radius(World world, Entity entity) =>
            world.TryGetComponent<ArenaVisualComponent>(entity, out var visual) ? Math.Max(visual.BaseSize.X, visual.BaseSize.Y) * .5f : 14f;

        /// <summary>The outline of an arena glyph (matching the filled masks closely enough to frame them).</summary>
        private void DrawOutline(Vector2 center, Vector2 size, float rotation, ArenaGlyphType glyph, Color color, float thickness)
        {
            float r = Math.Max(size.X, size.Y) * .5f + 2f;
            Vector2[] points = glyph switch
            {
                ArenaGlyphType.Triangle => Regular(center, r * 1.2f, 3, rotation - MathF.PI / 2f),
                ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => Regular(center, r * 1.05f, 4, rotation - MathF.PI / 2f),
                ArenaGlyphType.Pentagon => Regular(center, r * 1.05f, 5, rotation - MathF.PI / 2f),
                ArenaGlyphType.Hexagon => Regular(center, r * 1.05f, 6, rotation),
                ArenaGlyphType.Octagon => Regular(center, r * 1.05f, 8, rotation + MathF.PI / 8f),
                ArenaGlyphType.Circle => Regular(center, r, 18, rotation),
                ArenaGlyphType.Plus => Plus(center, r, rotation),
                _ => Regular(center, r * 1.3f, 4, rotation + MathF.PI / 4f)
            };
            for (int i = 0; i < points.Length; i++) DrawLine(points[i], points[(i + 1) % points.Length], color, thickness);
        }

        private static Vector2[] Regular(Vector2 center, float radius, int sides, float start)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = start + i * MathF.Tau / sides;
                points[i] = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }
            return points;
        }

        private static Vector2[] Plus(Vector2 center, float r, float rotation)
        {
            float a = r * .36f;
            Vector2[] local =
            {
                new(-a, -r), new(a, -r), new(a, -a), new(r, -a), new(r, a), new(a, a),
                new(a, r), new(-a, r), new(-a, a), new(-r, a), new(-r, -a), new(-a, -a)
            };
            float c = MathF.Cos(rotation), s = MathF.Sin(rotation);
            return local.Select(p => center + new Vector2(p.X * c - p.Y * s, p.X * s + p.Y * c)).ToArray();
        }

        /// <summary>Segment <paramref name="index"/> of a ring cut into <paramref name="count"/> pieces, starting at the top.</summary>
        private void DrawSegment(Vector2 center, float radius, int index, int count, Color color, float thickness, float gapShare = .22f)
        {
            float step = MathF.Tau / count;
            float a0 = -MathF.PI / 2f + index * step + step * gapShare * .5f;
            float a1 = a0 + step * (1f - gapShare);
            const int pieces = 4;
            for (int i = 0; i < pieces; i++)
            {
                float s0 = MathHelper.Lerp(a0, a1, i / (float)pieces), s1 = MathHelper.Lerp(a0, a1, (i + 1) / (float)pieces);
                DrawLine(center + new Vector2(MathF.Cos(s0), MathF.Sin(s0)) * radius, center + new Vector2(MathF.Cos(s1), MathF.Sin(s1)) * radius, color, thickness);
            }
        }

        private void DrawRing(Vector2 center, float radius, Color color, float thickness)
        {
            const int pieces = 32;
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * MathF.Tau / pieces, a1 = (i + 1) * MathF.Tau / pieces;
                DrawLine(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, thickness);
            }
        }

        private void DrawDiamond(Vector2 center, float r, Color color, bool filled)
        {
            Vector2[] p = { center + new Vector2(0, -r), center + new Vector2(r, 0), center + new Vector2(0, r), center + new Vector2(-r, 0) };
            for (int i = 0; i < 4; i++) DrawLine(p[i], p[(i + 1) % 4], color, 1.5f);
            if (filled) DrawLine(center - new Vector2(r * .5f, 0), center + new Vector2(r * .5f, 0), color, r);
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
