using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Debris.Components;
using ECS_Base.Mechanics.Graze.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Pickups.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// PROTOTYPE general features, drawn. WRECKS sit on the floor layer (under ships and shots, through
    /// <see cref="DrawFloor"/>, which ArenaVisualSystem calls): the dead enemy's whole outline as a hollow wireframe (a
    /// thin crisp line in its dimmed colour over a faint glow, a barely-there fill), flashing on a shot, dimming with
    /// wear, flickering out crisply at the end. Over the world: shot impacts, a wreck shattering (its edges snap apart and
    /// are gone in ~.3 s), graze sparks, the PULSE ring (snaps out to the damage radius), and the GRAZE meter (a row of
    /// pips under the ship, above it near the bottom HUD cards, that breaks apart when it fires).
    /// </summary>
    public class ArenaFeaturePresentationSystem : System.IDisposable
    {
        /// <summary>World restarts drop this system: free its own GPU objects (masks and the white pixel are shared).</summary>
        public void Dispose() { _spriteBatch?.Dispose(); }

        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private float _clock;

        public ArenaFeaturePresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = ECS_Base.Mechanics.Rendering.WhitePixel.For(graphicsDevice);
        }

        public void Update(World world, float deltaTime)
        {
            _clock += deltaTime;
            Tick(world, deltaTime);
        }

        /// <summary>Ages the presentation-only effects (static for tests).</summary>
        internal static void Tick(World world, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            foreach (var entity in world.Query<ArenaGrazeSparkComponent>().ToList())
            {
                var spark = world.GetComponent<ArenaGrazeSparkComponent>(entity);
                spark.Time += deltaTime;
                if (spark.Time >= ArenaGrazeTuning.SparkSeconds) world.RemoveEntity(entity); else world.AddComponent(entity, spark);
            }
            foreach (var entity in world.Query<ArenaGrazePulseComponent>().ToList())
            {
                var pulse = world.GetComponent<ArenaGrazePulseComponent>(entity);
                pulse.Time += deltaTime;
                if (pulse.Time >= ArenaGrazeTuning.PulseRingSeconds) world.RemoveEntity(entity); else world.AddComponent(entity, pulse);
            }
            foreach (var entity in world.Query<ArenaWreckageBurstComponent>().ToList())
            {
                var burst = world.GetComponent<ArenaWreckageBurstComponent>(entity);
                burst.Time += deltaTime;
                if (burst.Time >= burst.Duration) world.RemoveEntity(entity); else world.AddComponent(entity, burst);
            }
            foreach (var entity in world.Query<ArenaWreckageComponent>().ToList())
            {
                var wreck = world.GetComponent<ArenaWreckageComponent>(entity);
                if (wreck.HitFlash <= 0f) continue;
                wreck.HitFlash = Math.Max(0f, wreck.HitFlash - deltaTime / .15f);
                world.AddComponent(entity, wreck);
            }
        }

        /// <summary>
        /// How visible a piece is at <paramref name="age"/>: fully, then in its last <see cref="ArenaWreckageTuning.FlickerSeconds"/>
        /// a hard on/off flicker that gets faster (Reduced Flashing: a plain fade instead). Also a quick pop-in.
        /// </summary>
        internal static float Visibility(float age, float lifetime, bool steady)
        {
            float popIn = Math.Clamp(age / .08f, 0f, 1f);
            float left = lifetime - age;
            if (left > ArenaWreckageTuning.FlickerSeconds) return popIn;
            float t = 1f - Math.Clamp(left / ArenaWreckageTuning.FlickerSeconds, 0f, 1f); // 0 -> 1 over the flicker
            if (steady) return popIn * (1f - t) * .8f;
            float rate = MathHelper.Lerp(6f, 18f, t);
            float phase = (ArenaWreckageTuning.FlickerSeconds - left) * rate;
            bool on = phase - MathF.Floor(phase) < MathHelper.Lerp(.7f, .35f, t);
            return on ? popIn * (1f - .4f * t) : 0f;
        }

        /// <summary>Wrecks on the floor layer: called by ArenaVisualSystem inside its world batch, before trails and ships.</summary>
        public void DrawFloor(World world, SpriteBatch batch)
        {
            if (_pixel == null) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            foreach (var entity in world.Query<DebrisShapeComponent, ArenaWreckageComponent>())
            {
                var shape = world.GetComponent<DebrisShapeComponent>(entity);
                var wreck = world.GetComponent<ArenaWreckageComponent>(entity);
                float alpha = Visibility(shape.Age, shape.Lifetime, steady);
                if (alpha <= 0f || shape.EdgeCount == 0) continue;
                // A wreck dims a little with each shot it has stopped.
                float worn = shape.Unbreakable || shape.HitsMax <= 0 ? 1f : MathHelper.Lerp(.55f, 1f, Math.Clamp((shape.HitsLeft - 1) / (float)Math.Max(1, shape.HitsMax - 1), 0f, 1f));
                Color core = Color.Lerp(wreck.Color, Color.White, wreck.HitFlash * .7f);
                if (shape.Closed) FillPolygon(batch, shape.Points, wreck.Color * (.07f * alpha));
                for (int i = 0; i < shape.EdgeCount; i++)
                {
                    var (a, b) = shape.Edge(i);
                    DrawLine(batch, a, b, wreck.Color * (.13f * alpha), ArenaWreckageTuning.LineWidth + 4f);
                }
                for (int i = 0; i < shape.EdgeCount; i++)
                {
                    var (a, b) = shape.Edge(i);
                    DrawEdge(batch, a, b, core * (.92f * alpha * worn), ArenaWreckageTuning.LineWidth);
                }
            }
        }

        /// <summary>A faint flat fill (scanline, even-odd), one world pixel row at a time. Only for small shapes.</summary>
        private void FillPolygon(SpriteBatch batch, Vector2[] points, Color color)
        {
            if (points.Length < 3 || color.A == 0) return;
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (var p in points) { top = MathF.Min(top, p.Y); bottom = MathF.Max(bottom, p.Y); }
            Span<float> crossings = stackalloc float[16];
            for (float y = MathF.Floor(top) + .5f; y < bottom; y += 1f)
            {
                int n = 0;
                for (int i = 0, j = points.Length - 1; i < points.Length && n < crossings.Length; j = i++)
                {
                    Vector2 a = points[i], b = points[j];
                    if ((a.Y > y) == (b.Y > y)) continue;
                    crossings[n++] = a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                }
                var row = crossings.Slice(0, n);
                row.Sort();
                for (int k = 0; k + 1 < n; k += 2)
                    batch.Draw(_pixel, new Vector2(row[k], y - .5f), null, color, 0f, Vector2.Zero, new Vector2(row[k + 1] - row[k], 1f), SpriteEffects.None, 0f);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool any = world.Query<ArenaGrazeSparkComponent>().Any() || world.Query<ArenaGrazePulseComponent>().Any() ||
                       world.Query<ArenaWreckageBurstComponent>().Any() || world.Query<GrazerComponent>().Any() ||
                       world.Query<HealPickupComponent>().Any();
            if (!any) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            foreach (var entity in world.Query<ArenaWreckageBurstComponent>())
            {
                var burst = world.GetComponent<ArenaWreckageBurstComponent>(entity);
                float t = burst.Duration > 0f ? burst.Time / burst.Duration : 1f;
                float alpha = (1f - t) * (steady ? .5f : .9f);
                if (burst.Shatter && burst.Points != null && burst.Points.Length >= 2)
                {
                    // The outline snaps: each edge breaks free, kicks outward from the centre and shrinks to nothing.
                    // Bright for the first instant (the crack), then the pieces' own colour, gone by the end.
                    int edges = burst.Closed ? burst.Points.Length : burst.Points.Length - 1;
                    float kick = 1f - (1f - t) * (1f - t);
                    Color color = Color.Lerp(burst.Color, Color.White, t < .15f ? .8f : .35f) * (t < .7f ? (steady ? .6f : 1f) : (1f - t) / .3f * (steady ? .6f : 1f));
                    for (int i = 0; i < edges; i++)
                    {
                        Vector2 a = burst.Points[i], b = burst.Points[(i + 1) % burst.Points.Length];
                        Vector2 mid = (a + b) * .5f;
                        Vector2 out_ = mid - burst.A;
                        out_ = out_.LengthSquared() > .01f ? Vector2.Normalize(out_) : Vector2.UnitY;
                        Vector2 c = mid + out_ * 14f * kick;
                        float turn = (i % 2 == 0 ? 1f : -1f) * .6f * kick;
                        float shrink = 1f - .75f * t;
                        Vector2 h = (b - a) * .5f * shrink;
                        h = new Vector2(h.X * MathF.Cos(turn) - h.Y * MathF.Sin(turn), h.X * MathF.Sin(turn) + h.Y * MathF.Cos(turn));
                        DrawLine(_spriteBatch, c - h, c + h, color, 1.5f);
                    }
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = i * MathF.Tau / 4f + .4f;
                        Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                        DrawLine(_spriteBatch, burst.A + dir * (2f + 7f * t), burst.A + dir * (5f + 9f * t), Color.Lerp(burst.Color, Color.White, .6f) * alpha, 1.5f);
                    }
                }
            }

            foreach (var entity in world.Query<ArenaGrazeSparkComponent>())
            {
                var spark = world.GetComponent<ArenaGrazeSparkComponent>(entity);
                float t = spark.Time / ArenaGrazeTuning.SparkSeconds;
                float alpha = (1f - t) * (spark.Counted ? 1f : .45f);
                Vector2 side = new Vector2(-spark.Away.Y, spark.Away.X);
                if (spark.Phased)
                {
                    // Dashed through it: a crisp four-point star where the shot was, worth two pips.
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = i * MathF.PI / 2f + MathF.PI / 4f;
                        Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                        DrawLine(_spriteBatch, spark.Point + dir * (3f + 9f * t), spark.Point + dir * (9f + 12f * t), Color.Lerp(ArenaGrazeTuning.GrazeColor, Color.White, .5f) * alpha, 2f);
                    }
                    continue;
                }
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 dir = Vector2.Normalize(spark.Away + side * (i * .55f));
                    Vector2 start = spark.Point + dir * (2f + 8f * t);
                    DrawLine(_spriteBatch, start, start + dir * (i == 0 ? 7f : 4.5f) * (1f - .5f * t), ArenaGrazeTuning.GrazeColor * alpha, 1.5f);
                }
            }

            foreach (var entity in world.Query<ArenaGrazePulseComponent>())
            {
                var pulse = world.GetComponent<ArenaGrazePulseComponent>(entity);
                // Snaps out to the damage radius (ease-out), holds there crisp, then flickers off: it shows what it hit.
                float grow = Math.Clamp(pulse.Time / ArenaGrazeTuning.PulseExpandSeconds, 0f, 1f);
                float radius = 24f + (ArenaGrazeTuning.PulseRadius - 24f) * (1f - (1f - grow) * (1f - grow));
                float left = ArenaGrazeTuning.PulseRingSeconds - pulse.Time;
                bool on = left > .16f || steady || ((int)(left / .04f)) % 2 == 0;
                if (!on) continue;
                float alpha = steady ? Math.Clamp(left / .16f, 0f, 1f) * .7f : 1f;
                DrawPolygonRing(pulse.Center, radius, 40, ArenaGrazeTuning.PulseColor * (.18f * alpha), 9f, 0f);
                DrawPolygonRing(pulse.Center, radius, 40, ArenaGrazeTuning.PulseColor * (.95f * alpha), 2.5f, 0f);
                if (grow < 1f) DrawPolygonRing(pulse.Center, radius * .62f, 40, ArenaGrazeTuning.GrazeColor * (.5f * alpha * (1f - grow)), 1.5f, 0f);
            }

            foreach (var player in world.Query<PlayerComponent, GrazerComponent>())
                if (world.GetComponent<GrazerComponent>(player).MeterMax > 0f) DrawMeter(world, player); // score-only grazers have no meter
            foreach (var entity in world.Query<HealPickupComponent, TimedPickupComponent, PositionComponent>())
                DrawHealthCapsule(world.GetComponent<PositionComponent>(entity).Value, world.GetComponent<TimedPickupComponent>(entity), steady, entity.Id);
            _spriteBatch.End();
        }

        /// <summary>
        /// HEALTH DROPS capsule visibility: pops in, steady, then in its warning window blinks on/off faster toward the end
        /// (Reduced Flashing: fades instead). Never fully gone while it can still be collected (a dim "off" frame).
        /// </summary>
        internal static float CapsuleVisibility(in TimedPickupComponent pickup, bool steady)
        {
            float popIn = Math.Clamp(pickup.Age / .12f, 0f, 1f);
            if (!pickup.Warning) return popIn;
            float t = 1f - Math.Clamp(pickup.Left / Math.Max(.01f, pickup.WarnSeconds), 0f, 1f);
            if (steady) return popIn * (1f - .65f * t);
            float phase = pickup.Age * MathHelper.Lerp(4f, 12f, t);
            return phase - MathF.Floor(phase) < .6f ? popIn : popIn * .15f;
        }

        /// <summary>
        /// A repair capsule in the current <see cref="ArenaHealthLooks"/> look: thin mint vector lines over a soft glow, a
        /// white-hot "+" core, a slow bob and breath (none with Reduced Flashing), blinking out in its warning window.
        /// </summary>
        private void DrawHealthCapsule(Vector2 center, TimedPickupComponent pickup, bool steady, int seed)
        {
            float alpha = CapsuleVisibility(pickup, steady);
            if (alpha <= 0f) return;
            float wave = steady ? 0f : MathF.Sin(_clock * 4.5f + seed);
            center.Y += steady ? 0f : MathF.Sin(_clock * 2.6f + seed * .7f) * 1.5f;
            float size = ArenaHealthDropTuning.CapsuleSize * (1f + .05f * wave);
            Color color = ArenaHealthDropTuning.Color;
            Color line = color * (.95f * alpha), glow = color * (.2f * alpha), core = Color.Lerp(color, Color.White, .65f) * alpha;
            switch (ArenaHealthLooks.Current)
            {
                case ArenaHealthLook.HexCell:
                {
                    float r = size * .5f;
                    var hex = Regular(center, r, 6, MathF.PI / 6f);
                    // No outer glow band here: at play size it blurred into a grey disc behind the capsule (user report 2026-12-15).
                    FillPolygon(_spriteBatch, hex, color * (.12f * alpha));
                    Outline(hex, line, 1.8f);
                    DrawPlus(center, r * .5f, 3f, core);
                    break;
                }
                case ArenaHealthLook.CrossBrackets:
                {
                    float r = size * .46f, arm = r * .38f; // arm = half the bar width
                    var cross = Cross(center, r, arm);
                    DrawPolygonRing(center, r + 3f, 16, glow, 3f, 0f);
                    FillPolygon(_spriteBatch, cross, color * (.16f * alpha));
                    Outline(cross, line, 1.6f);
                    DrawPlus(center, r * .48f, 2.6f, core);
                    // Lock-on brackets: breathe in and out (pick me up), never a smooth ring.
                    float reach = r + 6f + (steady ? 1.5f : 1.5f + 1.5f * wave), leg = 4.5f;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        var dir = new Vector2(corner % 2 == 0 ? -1f : 1f, corner < 2 ? -1f : 1f);
                        var tip = center + dir * reach;
                        DrawEdge(_spriteBatch, tip, tip - new Vector2(dir.X * leg, 0f), line, 1.6f);
                        DrawEdge(_spriteBatch, tip, tip - new Vector2(0f, dir.Y * leg), line, 1.6f);
                    }
                    break;
                }
                default: // HullKit
                {
                    float half = size * .4f, round = half * .45f;
                    var hull = RoundedSquare(center, half, round);
                    DrawPolygonRing(center, half + 4f, 16, glow, 3f, 0f);
                    FillPolygon(_spriteBatch, hull, color * (.12f * alpha));
                    Outline(hull, line, 1.6f);
                    DrawPlus(center, half * .55f, 2.6f, core);
                    // Four segment pips orbiting (segmented, the user dislikes smooth loading rings).
                    float spin = steady ? 0f : _clock * 1.6f + seed;
                    for (int i = 0; i < 4; i++)
                    {
                        float a = spin + i * MathF.PI / 2f;
                        var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
                        var side = new Vector2(-dir.Y, dir.X);
                        var at = center + dir * (half + 7f);
                        DrawLine(_spriteBatch, at - side * 2.5f, at + side * 2.5f, line, 2.2f);
                    }
                    break;
                }
            }
        }

        private void Outline(Vector2[] points, Color color, float thickness)
        {
            for (int i = 0; i < points.Length; i++) DrawEdge(_spriteBatch, points[i], points[(i + 1) % points.Length], color, thickness);
        }

        private void DrawPlus(Vector2 center, float arm, float thickness, Color color)
        {
            DrawLine(_spriteBatch, center - new Vector2(arm, 0f), center + new Vector2(arm, 0f), color, thickness);
            DrawLine(_spriteBatch, center - new Vector2(0f, arm), center + new Vector2(0f, arm), color, thickness);
        }

        private static Vector2[] Regular(Vector2 center, float radius, int sides, float turn)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++) { float a = turn + i * MathF.Tau / sides; points[i] = center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius; }
            return points;
        }

        /// <summary>A plus-shaped outline (12 corners): arms reach <paramref name="r"/>, half as wide as <paramref name="arm"/>.</summary>
        internal static Vector2[] Cross(Vector2 c, float r, float arm) => new[]
        {
            c + new Vector2(-arm, -r), c + new Vector2(arm, -r), c + new Vector2(arm, -arm), c + new Vector2(r, -arm),
            c + new Vector2(r, arm), c + new Vector2(arm, arm), c + new Vector2(arm, r), c + new Vector2(-arm, r),
            c + new Vector2(-arm, arm), c + new Vector2(-r, arm), c + new Vector2(-r, -arm), c + new Vector2(-arm, -arm),
        };

        private static Vector2[] RoundedSquare(Vector2 c, float half, float round)
        {
            const int arc = 4;
            var points = new Vector2[4 * (arc + 1)];
            int n = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                float start = MathF.PI + corner * MathF.PI / 2f; // top-left, top-right, bottom-right, bottom-left
                var pivot = c + new Vector2(corner is 1 or 2 ? half - round : -(half - round), corner >= 2 ? half - round : -(half - round));
                for (int i = 0; i <= arc; i++)
                {
                    float a = start + i * (MathF.PI / 2f) / arc;
                    points[n++] = pivot + new Vector2(MathF.Cos(a), MathF.Sin(a)) * round;
                }
            }
            return points;
        }

        /// <summary>
        /// The GRAZE meter: <see cref="ArenaGrazeTuning.MeterPips"/> small pips in a row under the ship, lit one per graze.
        /// It fades out when empty and idle. Full: the pips break apart.
        /// </summary>
        private void DrawMeter(World world, Entity player)
        {
            var grazer = world.GetComponent<GrazerComponent>(player);
            var watch = world.TryGetComponent<ArenaGrazeWatchComponent>(player, out var w) ? w : default;
            Vector2 head = ArenaHooks.Center(world, player);
            int pips = Math.Max(1, (int)MathF.Round(grazer.MeterMax));
            float width = pips * ArenaGrazeTuning.PipWidth + (pips - 1) * ArenaGrazeTuning.PipGap;
            Vector2 origin = head + new Vector2(-width * .5f, ArenaGrazeTuning.MeterOffsetY);
            // Near the bottom edge the row would hide behind the HUD cards: put it above the ship instead.
            float cardsTop = UIScaling.HudPoint(new Vector2(VectorHudLayout.PrimaryCard.X, VectorHudLayout.PrimaryCard.Top), UIScaling.Scale).Y;
            if (ArenaHooks.WorldToScreen(world, origin + new Vector2(0f, ArenaGrazeTuning.PipHeight)).Y > cardsTop - ArenaGrazeTuning.MeterFlipMargin)
                origin.Y = head.Y - ArenaGrazeTuning.MeterOffsetY - ArenaGrazeTuning.PipHeight;
            int lit = (int)MathF.Floor(grazer.Meter + 1e-4f);
            float presence = lit > 0 ? 1f : Math.Clamp(1f - (watch.SinceGraze - ArenaGrazeTuning.MeterIdleFadeSeconds) / .6f, 0f, 1f);
            Color litColor = ArenaGrazeTuning.GrazeColor;

            if (watch.Break > 0f)
            {
                // The full row snaps: each pip flies off, turning, and fades.
                float t = 1f - watch.Break;
                for (int i = 0; i < pips; i++)
                {
                    Vector2 pip = origin + new Vector2(i * (ArenaGrazeTuning.PipWidth + ArenaGrazeTuning.PipGap) + ArenaGrazeTuning.PipWidth * .5f, ArenaGrazeTuning.PipHeight * .5f);
                    Vector2 dir = pip - head;
                    dir = dir.LengthSquared() > .01f ? Vector2.Normalize(dir) : Vector2.UnitY;
                    Vector2 at = pip + dir * 26f * t;
                    float turn = (i % 2 == 0 ? 1f : -1f) * 2.5f * t;
                    Vector2 half = new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * ArenaGrazeTuning.PipWidth * .6f;
                    DrawLine(_spriteBatch, at - half, at + half, watch.BreakColor * watch.Break, ArenaGrazeTuning.PipHeight);
                }
            }
            if (presence <= 0f) return;
            for (int i = 0; i < pips; i++)
            {
                float x = origin.X + i * (ArenaGrazeTuning.PipWidth + ArenaGrazeTuning.PipGap);
                bool on = i < lit;
                Color color = on ? litColor * .95f : new Color(150, 140, 160) * .22f;
                if (on && i == lit - 1 && watch.SinceGraze < .15f) color = Color.Lerp(color, Color.White, .6f);
                _spriteBatch.Draw(_pixel, new Rectangle((int)MathF.Round(x), (int)MathF.Round(origin.Y), (int)ArenaGrazeTuning.PipWidth, (int)ArenaGrazeTuning.PipHeight), color * presence);
            }
        }

        private void DrawPolygonRing(Vector2 center, float radius, int sides, Color color, float thickness, float turn)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = turn + i * MathF.Tau / sides, a1 = turn + (i + 1) * MathF.Tau / sides;
                DrawLine(_spriteBatch, center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, thickness);
            }
        }

        /// <summary>A line extended by half its thickness at both ends, so the corners of an outline meet cleanly.</summary>
        private void DrawEdge(SpriteBatch batch, Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            Vector2 extend = Vector2.Normalize(delta) * thickness * .5f;
            DrawLine(batch, start - extend, end + extend, color, thickness);
        }

        private void DrawLine(SpriteBatch batch, Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            batch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
