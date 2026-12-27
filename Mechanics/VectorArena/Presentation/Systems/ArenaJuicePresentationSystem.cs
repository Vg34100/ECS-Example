using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Rumble;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// Draws the round-1 juice. Floor layer (inside the world batch, under shots and ships, so it can never cover a bullet or
    /// a hull): spawn warnings and kill sparks. Overlay (after the bosses): the boss wreck and impact frames (localized,
    /// 2-3 frames). Screen space: the footage-only rumble meter.
    /// </summary>
    public sealed class ArenaJuicePresentationSystem : IDisposable
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly CameraSystem _cameraSystem;
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly Microsoft.Xna.Framework.Content.ContentManager _content;
        private SpriteFont _font;
        private bool _fontTried;
        private SpriteBatch _batch;

        public ArenaJuicePresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem, Microsoft.Xna.Framework.Content.ContentManager content = null)
        {
            _graphicsDevice = graphicsDevice;
            _cameraSystem = cameraSystem;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = WhitePixel.For(graphicsDevice);
            _content = content;
        }

        public void Dispose() => _spriteBatch?.Dispose();

        // ---------------- floor layer (called by ArenaVisualSystem inside its world batch) ----------------

        public void DrawFloor(World world, SpriteBatch batch)
        {
            _batch = batch;
            bool classic = !ArenaJuice.IsOn(world);
            bool reduced = ArenaImpactFeedback.ReducedFlashing(world);
            DrawSpawnWarnings(world, classic);
            Vector2? ship = ArenaWorld.TryGetPlayer(world, out _, out var s) && !ArenaJuice.DeathBeatRunning(world) ? s : null;
            foreach (var entity in world.Query<ArenaSparkComponent, PositionComponent>())
            {
                var spark = world.GetComponent<ArenaSparkComponent>(entity);
                Vector2 head = world.GetComponent<PositionComponent>(entity).Value;
                float alpha = ArenaClutterMeter.SparkAlpha(spark) * (ship.HasValue ? ArenaJuice.BubbleFade(head, ship.Value) : 1f) * (reduced ? .45f : 1f);
                if (alpha <= .01f) continue;
                Line(ArenaClutterMeter.SparkTail(head, spark), head, spark.Color * alpha, spark.Width);
            }
            _batch = null;
        }

        private void DrawSpawnWarnings(World world, bool classic)
        {
            foreach (var entity in world.Query<ArenaSpawnTelegraphComponent, PositionComponent>())
            {
                var telegraph = world.GetComponent<ArenaSpawnTelegraphComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                float progress = telegraph.InitialLifetime > 0f ? 1f - telegraph.Lifetime / telegraph.InitialLifetime : 1f;
                if (classic)
                {
                    // The pre-round-1 marker: grows from a dot and fades out.
                    float radius = MathHelper.Lerp(3f, telegraph.Radius, progress);
                    byte a = (byte)(MathHelper.Clamp(1f - progress, 0f, 1f) * 150f);
                    Polygon(Octagon(center, radius), new Color((byte)220, (byte)228, (byte)235, a), 1.2f);
                    continue;
                }
                Color color = telegraph.Color.A == 0 ? new Color(220, 228, 235) : telegraph.Color;
                var (ringScale, alpha) = ArenaJuice.SpawnMarkerLook(progress);
                float r = telegraph.Radius;
                // Faint fill so the spot reads on a busy floor, the converging ring, four segmented corner brackets and a pip.
                Disc(center, r * .9f, color * (.10f * alpha));
                Polygon(Octagon(center, r * ringScale), color * alpha, 2f);
                float bracket = r * 1.18f, arm = MathF.Max(5f, r * .38f);
                for (int i = 0; i < 4; i++)
                {
                    float angle = MathF.PI * .25f + i * MathF.PI * .5f;
                    Vector2 corner = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * bracket;
                    Vector2 toCenter = Vector2.Normalize(center - corner);
                    Vector2 side = new Vector2(-toCenter.Y, toCenter.X);
                    Vector2 alongA = Vector2.Normalize(toCenter + side), alongB = Vector2.Normalize(toCenter - side);
                    Line(corner, corner + alongA * arm, color * (alpha * .9f), 2f);
                    Line(corner, corner + alongB * arm, color * (alpha * .9f), 2f);
                }
                Line(center - new Vector2(4f, 0f), center + new Vector2(4f, 0f), color * alpha, 1.5f);
                Line(center - new Vector2(0f, 4f), center + new Vector2(0f, 4f), color * alpha, 1.5f);
                if (progress > .85f) Polygon(Octagon(center, r), Color.Lerp(color, Color.White, .45f) * alpha, 3f);
            }
        }

        // ---------------- overlay (world space, after bosses) ----------------

        public void Draw(World world)
        {
            bool any = false;
            foreach (var _ in world.Query<ArenaBossWreckComponent>()) { any = true; break; }
            if (!any) foreach (var _ in world.Query<ArenaImpactFrameComponent>()) { any = true; break; }
            bool meter = ArenaJuice.TryGet(world, out _, out var state) && state.ShowRumbleMeter;
            if (any)
            {
                bool reduced = ArenaImpactFeedback.ReducedFlashing(world);
                _batch = _spriteBatch;
                _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);
                foreach (var entity in world.Query<ArenaBossWreckComponent>()) DrawWreck(world.GetComponent<ArenaBossWreckComponent>(entity), reduced);
                var drawn = new List<Entity>();
                foreach (var entity in world.Query<ArenaImpactFrameComponent>())
                {
                    var frame = world.GetComponent<ArenaImpactFrameComponent>(entity);
                    if (frame.FramesLeft <= 0) continue;
                    DrawImpactFrame(frame, reduced);
                    drawn.Add(entity);
                }
                _spriteBatch.End();
                _batch = null;
                // Impact frames count rendered frames.
                foreach (var entity in drawn)
                {
                    var frame = world.GetComponent<ArenaImpactFrameComponent>(entity);
                    frame.FramesLeft--;
                    world.AddComponent(entity, frame);
                }
            }
            if (meter) DrawRumbleMeter(world);
        }

        private void DrawWreck(ArenaBossWreckComponent wreck, bool reduced)
        {
            float t = MathHelper.Clamp(wreck.Elapsed / MathF.Max(.01f, wreck.Duration), 0f, 1f);
            bool strobe = !reduced && ((int)(wreck.Elapsed * 22f) & 1) == 0;
            Color outline = wreck.FlashLeft > 0f ? (reduced ? Color.Lerp(wreck.Color, Color.White, .35f) : Color.White)
                : strobe ? Color.Lerp(wreck.Color, Color.White, .55f) : wreck.Color;
            var points = GlyphOutline(wreck.Glyph, wreck.Center, wreck.Size * (1f + .06f * t), wreck.Rotation);
            Polygon(points, outline, 3f);
            Polygon(GlyphOutline(wreck.Glyph, wreck.Center, wreck.Size * .62f, wreck.Rotation), wreck.Color * (.7f - .4f * t), 1.5f);
            // Cracks spreading from the core.
            var random = new Random(wreck.Seed);
            for (int i = 0; i < 6; i++)
            {
                float angle = (float)random.NextDouble() * MathF.Tau;
                float length = wreck.Size * .5f * MathHelper.Clamp(t * 1.4f - i * .08f, 0f, 1f);
                if (length <= 1f) continue;
                Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                Line(wreck.Center, wreck.Center + dir * length, Color.Lerp(wreck.Color, Color.White, reduced ? .25f : .7f) * .9f, 1.5f);
            }
        }

        private void DrawImpactFrame(ArenaImpactFrameComponent frame, bool reduced)
        {
            if (reduced)
            {
                Polygon(Octagon(frame.Center, frame.Radius * .8f), frame.Color * .6f, 1.5f);
                return;
            }
            Disc(frame.Center, frame.Radius, new Color(10, 6, 16) * .86f);
            FillConvex(GlyphOutline(frame.Glyph, frame.Center, MathF.Max(10f, frame.Size), frame.Rotation), Color.White);
            for (int i = 0; i < 10; i++)
            {
                float angle = i * MathF.Tau / 10f + frame.Rotation * .5f + .17f;
                Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                float inner = MathF.Max(frame.Size * .7f, frame.Radius * .5f);
                Line(frame.Center + dir * inner, frame.Center + dir * frame.Radius * (i % 2 == 0 ? 1f : .82f), Color.White * .9f, i % 2 == 0 ? 2.5f : 1.5f);
            }
            Polygon(Octagon(frame.Center, frame.Radius), Color.Lerp(frame.Color, Color.White, .5f), 2f);
        }

        // ---------------- footage-only rumble meter ----------------

        private void DrawRumbleMeter(World world)
        {
            var (low, high) = Rumble.Last(world);
            _batch = _spriteBatch;
            _spriteBatch.Begin(transformMatrix: RenderResolution.Matrix, samplerState: SamplerState.LinearClamp);
            var view = RenderResolution.VirtualViewport(_graphicsDevice);
            var panel = new Rectangle(24, view.Y / 2 - 48, 300, 96); // left edge, mid height: clear of the HUD cards
            _spriteBatch.Draw(_pixel, panel, new Color(12, 10, 20) * .85f);
            Outline(panel, new Color(80, 92, 120));
            var font = Font();
            if (font != null) UIFonts.DrawString(_spriteBatch, font, "RUMBLE (FOOTAGE METER)", new Vector2(panel.X + 12, panel.Y + 8), new Color(190, 202, 220), .7f);
            Bar(new Rectangle(panel.X + 56, panel.Y + 40, 228, 16), low, new Color(255, 150, 90));
            Bar(new Rectangle(panel.X + 56, panel.Y + 66, 228, 16), high, new Color(120, 220, 255));
            if (font != null)
            {
                UIFonts.DrawString(_spriteBatch, font, "LOW", new Vector2(panel.X + 12, panel.Y + 38), new Color(255, 190, 150), .65f);
                UIFonts.DrawString(_spriteBatch, font, "HIGH", new Vector2(panel.X + 12, panel.Y + 64), new Color(170, 230, 255), .65f);
            }
            _spriteBatch.End();
            _batch = null;
        }

        private void Bar(Rectangle track, float value, Color color)
        {
            int filled = (int)MathF.Round(MathHelper.Clamp(value, 0f, 1f) * 10f);
            const int gap = 3;
            float segment = (track.Width - gap * 9) / 10f;
            for (int i = 0; i < 10; i++)
            {
                var cell = new Rectangle(track.X + (int)MathF.Round(i * (segment + gap)), track.Y, (int)MathF.Round(segment), track.Height);
                _spriteBatch.Draw(_pixel, cell, i < filled ? color : new Color(38, 46, 62));
            }
        }

        private SpriteFont Font()
        {
            if (_font != null || _fontTried || _content == null) return _font;
            _fontTried = true;
            try { _font = _content.Load<SpriteFont>("Default"); }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException) { _font = null; }
            return _font;
        }

        // ---------------- shapes ----------------

        /// <summary>Outline points of a glyph of width <paramref name="size"/> (matches the arena's glyph shapes closely enough for
        /// effects).</summary>
        internal static Vector2[] GlyphOutline(ArenaGlyphType glyph, Vector2 center, float size, float rotation)
        {
            float r = size * .5f;
            switch (glyph)
            {
                case ArenaGlyphType.Triangle: return Regular(center, r, 3, rotation - MathF.PI * .5f);
                case ArenaGlyphType.Diamond:
                case ArenaGlyphType.Pickup: return Regular(center, r, 4, rotation - MathF.PI * .5f);
                case ArenaGlyphType.Square: return Regular(center, r * 1.3f, 4, rotation + MathF.PI * .25f);
                case ArenaGlyphType.Pentagon: return Regular(center, r, 5, rotation - MathF.PI * .5f);
                case ArenaGlyphType.Hexagon: return Regular(center, r, 6, rotation);
                case ArenaGlyphType.Circle: return Regular(center, r, 18, rotation);
                case ArenaGlyphType.Plus:
                {
                    float a = r, b = r * .36f;
                    var local = new[] { new Vector2(-b, -a), new Vector2(b, -a), new Vector2(b, -b), new Vector2(a, -b), new Vector2(a, b), new Vector2(b, b),
                        new Vector2(b, a), new Vector2(-b, a), new Vector2(-b, b), new Vector2(-a, b), new Vector2(-a, -b), new Vector2(-b, -b) };
                    var rot = Matrix.CreateRotationZ(rotation);
                    for (int i = 0; i < local.Length; i++) local[i] = center + Vector2.Transform(local[i], rot);
                    return local;
                }
                default: return Regular(center, r, 8, rotation + MathF.PI / 8f);
            }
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

        private static Vector2[] Octagon(Vector2 center, float radius) => Regular(center, radius, 8, MathF.PI / 8f);

        private void Line(Vector2 a, Vector2 b, Color color, float thickness)
        {
            if (color.A == 0) return;
            Vector2 d = b - a;
            float length = d.Length();
            if (length < .01f) return;
            _batch.Draw(_pixel, a, null, color, MathF.Atan2(d.Y, d.X), new Vector2(0f, .5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
        }

        private void Polygon(Vector2[] points, Color color, float thickness)
        {
            for (int i = 0; i < points.Length; i++) Line(points[i], points[(i + 1) % points.Length], color, thickness);
        }

        private void Outline(Rectangle r, Color color)
        {
            _batch.Draw(_pixel, new Rectangle(r.X, r.Y, r.Width, 1), color);
            _batch.Draw(_pixel, new Rectangle(r.X, r.Bottom - 1, r.Width, 1), color);
            _batch.Draw(_pixel, new Rectangle(r.X, r.Y, 1, r.Height), color);
            _batch.Draw(_pixel, new Rectangle(r.Right - 1, r.Y, 1, r.Height), color);
        }

        /// <summary>A filled disc from horizontal spans (no texture needed).</summary>
        private void Disc(Vector2 center, float radius, Color color)
        {
            if (color.A == 0 || radius <= 0f) return;
            for (float y = -radius; y < radius; y += 1f)
            {
                float half = MathF.Sqrt(MathF.Max(0f, radius * radius - (y + .5f) * (y + .5f)));
                _batch.Draw(_pixel, new Vector2(center.X - half, center.Y + y), null, color, 0f, Vector2.Zero, new Vector2(half * 2f, 1f), SpriteEffects.None, 0f);
            }
        }

        /// <summary>Fills a convex polygon with horizontal spans.</summary>
        private void FillConvex(Vector2[] points, Color color)
        {
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (var p in points) { top = MathF.Min(top, p.Y); bottom = MathF.Max(bottom, p.Y); }
            for (float y = MathF.Floor(top); y < bottom; y += 1f)
            {
                float scan = y + .5f, left = float.MaxValue, right = float.MinValue;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i], b = points[(i + 1) % points.Length];
                    if ((scan < a.Y) == (scan < b.Y)) continue;
                    float x = a.X + (scan - a.Y) / (b.Y - a.Y) * (b.X - a.X);
                    left = MathF.Min(left, x); right = MathF.Max(right, x);
                }
                if (right > left) _batch.Draw(_pixel, new Vector2(left, y), null, color, 0f, Vector2.Zero, new Vector2(right - left, 1f), SpriteEffects.None, 0f);
            }
        }
    }
}
