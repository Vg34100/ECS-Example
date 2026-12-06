using System;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Debris.Components;
using ECS_Base.Mechanics.Graze.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// PROTOTYPE general features, drawn. WRECKAGE pieces sit on the floor layer (under ships and shots, through
    /// <see cref="DrawFloor"/>, which ArenaVisualSystem calls): a faint glow under a thin line in the wreck's dimmed colour,
    /// flashing on a shot, flickering out crisply at the end. Over the world: shot impacts and pieces shattering, graze
    /// sparks, the PULSE wave, and the GRAZE meter (a row of pips under the ship that breaks apart when it fires; during
    /// OVERDRIVE it drains as the timer).
    /// </summary>
    public class ArenaFeaturePresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private float _clock;

        public ArenaFeaturePresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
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

        /// <summary>Wreckage on the floor layer: called by ArenaVisualSystem inside its world batch, before trails and ships.</summary>
        public void DrawFloor(World world, SpriteBatch batch)
        {
            if (_pixel == null) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            foreach (var entity in world.Query<DebrisSegmentComponent, ArenaWreckageComponent>())
            {
                var segment = world.GetComponent<DebrisSegmentComponent>(entity);
                var wreck = world.GetComponent<ArenaWreckageComponent>(entity);
                float alpha = Visibility(segment.Age, segment.Lifetime, steady);
                if (alpha <= 0f) continue;
                Color core = Color.Lerp(wreck.Color, Color.White, wreck.HitFlash * .7f);
                // A piece dims a little with each shot it has stopped.
                float worn = segment.Unbreakable ? 1f : MathHelper.Lerp(.6f, 1f, Math.Clamp(segment.HitsLeft / (float)ArenaWreckageTuning.HitsPerPiece, 0f, 1f));
                DrawLine(batch, segment.A, segment.B, wreck.Color * (.16f * alpha), segment.HalfThickness * 2f + 5f);
                DrawLine(batch, segment.A, segment.B, core * (.9f * alpha * worn), segment.HalfThickness * 2f);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool any = world.Query<ArenaGrazeSparkComponent>().Any() || world.Query<ArenaGrazePulseComponent>().Any() ||
                       world.Query<ArenaWreckageBurstComponent>().Any() || world.Query<GrazerComponent>().Any();
            if (!any) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            foreach (var entity in world.Query<ArenaWreckageBurstComponent>())
            {
                var burst = world.GetComponent<ArenaWreckageBurstComponent>(entity);
                float t = burst.Duration > 0f ? burst.Time / burst.Duration : 1f;
                float alpha = (1f - t) * (steady ? .5f : .9f);
                if (burst.Shatter)
                {
                    // The piece snaps into three shorter bits that fly apart and shrink.
                    Vector2 along = burst.B - burst.A, mid = (burst.A + burst.B) * .5f;
                    Vector2 normal = along.LengthSquared() > .01f ? Vector2.Normalize(new Vector2(-along.Y, along.X)) : Vector2.UnitY;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 a = burst.A + along * (i / 3f), b = burst.A + along * ((i + 1) / 3f);
                        Vector2 c = (a + b) * .5f;
                        Vector2 push = (c - mid) * .9f * t + normal * ((i - 1) * 7f * t);
                        float shrink = 1f - .6f * t;
                        DrawLine(_spriteBatch, c + (a - c) * shrink + push, c + (b - c) * shrink + push, Color.Lerp(burst.Color, Color.White, .5f) * alpha, 2f);
                    }
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float angle = i * MathF.Tau / 4f + .4f;
                        Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                        DrawLine(_spriteBatch, burst.A + dir * (2f + 7f * t), burst.A + dir * (5f + 9f * t), Color.White * alpha, 1.5f);
                    }
                }
            }

            foreach (var entity in world.Query<ArenaGrazeSparkComponent>())
            {
                var spark = world.GetComponent<ArenaGrazeSparkComponent>(entity);
                float t = spark.Time / ArenaGrazeTuning.SparkSeconds;
                float alpha = (1f - t) * (spark.Counted ? 1f : .45f);
                Vector2 side = new Vector2(-spark.Away.Y, spark.Away.X);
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
                float t = pulse.Time / ArenaGrazeTuning.PulseRingSeconds;
                float eased = 1f - (1f - t) * (1f - t);
                float alpha = (1f - t) * (steady ? .45f : .85f);
                DrawPolygonRing(pulse.Center, 30f + (ArenaGrazeTuning.PulseRingRadius - 30f) * eased, 16, ArenaGrazeTuning.PulseColor * alpha, 3f, t * .3f);
                // The damage reach, a brief crisp outline.
                if (t < .5f) DrawPolygonRing(pulse.Center, ArenaGrazeTuning.PulseRadius, 16, ArenaGrazeTuning.GrazeColor * ((1f - t * 2f) * alpha * .8f), 2f, 0f);
            }

            foreach (var player in world.Query<PlayerComponent, GrazerComponent>())
                DrawMeter(world, player);
            _spriteBatch.End();
        }

        /// <summary>
        /// The GRAZE meter: <see cref="ArenaGrazeTuning.MeterPips"/> small pips in a row under the ship, lit one per graze.
        /// It fades out when empty and idle. Full: the pips break apart. OVERDRIVE: the row is the timer, draining.
        /// </summary>
        private void DrawMeter(World world, Entity player)
        {
            var grazer = world.GetComponent<GrazerComponent>(player);
            var watch = world.TryGetComponent<ArenaGrazeWatchComponent>(player, out var w) ? w : default;
            Vector2 head = ArenaHooks.Center(world, player);
            int pips = Math.Max(1, (int)MathF.Round(grazer.MeterMax));
            float width = pips * ArenaGrazeTuning.PipWidth + (pips - 1) * ArenaGrazeTuning.PipGap;
            Vector2 origin = head + new Vector2(-width * .5f, ArenaGrazeTuning.MeterOffsetY);
            bool overdrive = watch.OverdriveLeft > 0f;
            int lit = overdrive ? (int)MathF.Ceiling(watch.OverdriveLeft / ArenaGrazeTuning.OverdriveSeconds * pips) : (int)MathF.Floor(grazer.Meter + 1e-4f);
            float presence = lit > 0 || overdrive ? 1f : Math.Clamp(1f - (watch.SinceGraze - ArenaGrazeTuning.MeterIdleFadeSeconds) / .6f, 0f, 1f);
            Color litColor = overdrive ? ArenaGrazeTuning.OverdriveColor : ArenaGrazeTuning.GrazeColor;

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
                if (on && i == lit - 1 && !overdrive && watch.SinceGraze < .15f) color = Color.Lerp(color, Color.White, .6f);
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

        private void DrawLine(SpriteBatch batch, Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            batch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
