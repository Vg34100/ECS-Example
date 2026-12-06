using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Echoes.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.TrailLoop.Components;
using ECS_Base.Mechanics.TrailLoop.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.VectorArena.Presentation.Systems
{
    /// <summary>
    /// PROTOTYPE hooks, drawn: the CLOSE THE SHAPE trail (a thin line fading with age) and the flash of a closed shape;
    /// ECHO ships (translucent pale ghost outlines that blink at the loop seam; WAKE echoes add their hull ring), the
    /// segmented ring round the player that fills up to the next echo (EARNED: one pip per kill; timed modes: 8 steps) and EARNED echoes shattering. Also moves
    /// and fades the "x3 SHAPE" popups (UI texts). Drawn after the world (ArenaVisualSystem), outlines only.
    /// </summary>
    public class ArenaHookPresentationSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;

        public ArenaHookPresentationSystem(GraphicsDevice graphicsDevice, CameraSystem cameraSystem)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice == null) return;
            _spriteBatch = new SpriteBatch(graphicsDevice);
            _pixel = new Texture2D(graphicsDevice, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        public void Update(World world, float deltaTime) => Tick(world, deltaTime);

        /// <summary>
        /// Keeps a centred popup fully on the 1280x720 screen (a PULSE at the arena's edge used to clip). The width is an
        /// estimate from the text length (the bundled bold font is about .6 em per glyph).
        /// </summary>
        internal static Vector2 ClampOnScreen(Vector2 position, string text, float scale)
        {
            float halfWidth = (text?.Length ?? 0) * 5.5f * scale + 10f, halfHeight = 12f * scale + 6f;
            return new Vector2(Math.Clamp(position.X, halfWidth, 1280f - halfWidth), Math.Clamp(position.Y, halfHeight, 720f - halfHeight));
        }

        /// <summary>Ages flashes, popups and echoes (static for tests).</summary>
        internal static void Tick(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaShapeFlashComponent>().ToList())
            {
                var flash = world.GetComponent<ArenaShapeFlashComponent>(entity);
                flash.Time += deltaTime;
                if (flash.Time >= flash.Duration) world.RemoveEntity(entity); else world.AddComponent(entity, flash);
            }
            // World popups (SHAPE, PULSE...) are screen text: hide them while a level-up card, pause or the home screen
            // is over the arena (they used to print over the upgrade cards), and hold their clock meanwhile.
            bool covered = ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world) || ArenaMetaSystem.IsHomeOpen(world);
            foreach (var entity in world.Query<ArenaShapePopupComponent, UITextComponent>().ToList())
            {
                var popup = world.GetComponent<ArenaShapePopupComponent>(entity);
                if (covered)
                {
                    var hidden = world.GetComponent<UITextComponent>(entity);
                    hidden.Color = Color.Transparent;
                    world.AddComponent(entity, hidden);
                    continue;
                }
                popup.Time += deltaTime;
                if (popup.Time >= popup.Duration) { world.RemoveEntity(entity); continue; }
                world.AddComponent(entity, popup);
                var text = world.GetComponent<UITextComponent>(entity);
                float t = popup.Time / popup.Duration;
                text.Position = ClampOnScreen(ArenaHooks.WorldToScreen(world, popup.WorldPosition) - new Vector2(0f, 18f + t * 26f), text.Text, 1.3f);
                text.Color = popup.Color * (t < .7f ? 1f : 1f - (t - .7f) / .3f);
                text.Scale = 1.3f + (t < .12f ? (.12f - t) * 3f : 0f);
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<ArenaEchoComponent>().ToList())
            {
                var echo = world.GetComponent<ArenaEchoComponent>(entity);
                echo.Age += deltaTime;
                echo.HitFlash = Math.Max(0f, echo.HitFlash - deltaTime / ArenaHookTuning.EchoHitFlashSeconds);
                world.AddComponent(entity, echo);
            }
            foreach (var entity in world.Query<ArenaEchoShatterComponent>().ToList())
            {
                var shatter = world.GetComponent<ArenaEchoShatterComponent>(entity);
                shatter.Time += deltaTime;
                if (shatter.Time >= shatter.Duration) world.RemoveEntity(entity); else world.AddComponent(entity, shatter);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null) return;
            bool any = world.Query<TrailLoopComponent>().Any() || world.Query<ArenaShapeFlashComponent>().Any() ||
                       world.Query<EchoPlaybackComponent>().Any() || world.Query<EchoSpawnerComponent>().Any() ||
                       world.Query<ArenaEchoShatterComponent>().Any();
            if (!any || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            // Echo ships first (under the live trail and the player's own ship marker). An echo crossing the player's ship
            // dims so it never muddies the real silhouette.
            Vector2? playerCenter = ArenaWorld.TryGetPlayer(world, out _, out var livePlayer) ? livePlayer : null;
            foreach (var entity in world.Query<EchoPlaybackComponent, PositionComponent, ArenaEchoComponent>())
            {
                var playback = world.GetComponent<EchoPlaybackComponent>(entity);
                var echo = world.GetComponent<ArenaEchoComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + echo.HalfSize;
                float alpha = EchoVisibility(playback, echo.Age);
                // A looping echo blinks out at the end of its path and back in at the start: it shrinks a little as it fades.
                float size = echo.HalfSize.X * MathHelper.Lerp(.6f, 1f, alpha);
                if (playerCenter.HasValue)
                    alpha *= MathHelper.Lerp(.35f, 1f, Math.Clamp((Vector2.Distance(center, playerCenter.Value) - 20f) / 40f, 0f, 1f));
                if (world.TryGetComponent<EchoHullComponent>(entity, out var hull))
                {
                    // WAKE: the hull as a ring, the ship pointing the way it moves (no path line ahead: it showed how
                    // jittery your own flying is). A touch flashes it.
                    Vector2 heading = Heading(playback, echo.HalfSize, center);
                    float flash = echo.HitFlash;
                    DrawArc(center, hull.Radius, 1f, ArenaHookTuning.EchoColor * ((.22f + .5f * flash) * alpha), 1.5f + flash);
                    DrawShip(center, heading, size, Color.Lerp(ArenaHookTuning.EchoColor, Color.White, flash) * ((.6f + .35f * flash) * alpha));
                }
                else DrawShip(center, playback.Aim, size, ArenaHookTuning.EchoColor * (.62f * alpha));
            }
            foreach (var entity in world.Query<ArenaEchoShatterComponent>())
            {
                var shatter = world.GetComponent<ArenaEchoShatterComponent>(entity);
                float t = shatter.Duration > 0f ? shatter.Time / shatter.Duration : 1f;
                float alpha = (1f - t) * (steady ? .5f : .9f);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * MathF.Tau / 8f + .3f;
                    Vector2 dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                    Vector2 start = shatter.Center + dir * (8f + 46f * t);
                    Vector2 side = new Vector2(-dir.Y, dir.X) * (i % 2 == 0 ? 5f : -5f);
                    DrawLine(start, start + dir * 9f + side, ArenaHookTuning.EchoColor * alpha, 2f);
                }
            }

            foreach (var player in world.Query<PlayerComponent, PositionComponent>())
            {
                Vector2 head = ArenaHooks.Center(world, player);
                if (world.TryGetComponent<TrailLoopComponent>(player, out var trail) && trail.Points != null && trail.Points.Count > 0)
                {
                    float maxAge = Math.Max(.01f, trail.Settings.MaxAge);
                    for (int i = 1; i < trail.Points.Count; i++)
                    {
                        float fade = 1f - Math.Clamp(trail.Ages[i] / maxAge, 0f, 1f);
                        DrawLine(trail.Points[i - 1], trail.Points[i], ArenaHookTuning.TrailColor * (.15f + .7f * fade), 2f);
                    }
                    DrawLine(trail.Points[trail.Points.Count - 1], head, ArenaHookTuning.TrailColor * .85f, 2f);
                }
                if (world.TryGetComponent<EchoChargeComponent>(player, out var charge))
                    DrawChargeMeter(world, player, head, charge);
                else if (world.TryGetComponent<EchoSpawnerComponent>(player, out var spawner))
                    DrawPips(head, ArenaHookTuning.EchoTimerSegments, TimerSegmentsLit(spawner.Progress), false);
            }

            foreach (var entity in world.Query<ArenaShapeFlashComponent>())
            {
                var flash = world.GetComponent<ArenaShapeFlashComponent>(entity);
                if (flash.Polygon == null || flash.Polygon.Length < 3) continue;
                float t = flash.Duration > 0f ? flash.Time / flash.Duration : 1f;
                float alpha = (1f - t) * (steady ? .55f : 1f);
                Vector2 centroid = TrailLoopGeometry.Centroid(flash.Polygon);
                float grow = 1f + t * .12f;
                for (int i = 0; i < flash.Polygon.Length; i++)
                {
                    Vector2 a = flash.Polygon[i], b = flash.Polygon[(i + 1) % flash.Polygon.Length];
                    DrawLine(a, b, ArenaHookTuning.ShapeColor * alpha, 3f);
                    DrawLine(centroid + (a - centroid) * grow, centroid + (b - centroid) * grow, Color.White * (alpha * .5f), 1.5f);
                }
                // Faint spokes: reads as a filled vector shape without a solid fill hiding what is inside.
                for (int i = 0; i < flash.Polygon.Length; i += Math.Max(1, flash.Polygon.Length / 14))
                    DrawLine(centroid, flash.Polygon[i], ArenaHookTuning.ShapeColor * (alpha * .22f), 1f);
            }
            _spriteBatch.End();
        }

        /// <summary>
        /// EARNED meter round the ship: one pip per kill needed, lit as kills come in. With the echo out, the full ring
        /// glows steadily (it is what a hit will cost you).
        /// </summary>
        private void DrawChargeMeter(World world, Entity player, Vector2 head, EchoChargeComponent charge)
        {
            int pips = Math.Max(1, (int)MathF.Round(charge.Threshold));
            bool live = EchoSystem.LiveCount(world, player.Id) > 0;
            DrawPips(head, pips, live ? pips : (int)MathF.Floor(charge.Charge + 1e-4f), live);
        }

        /// <summary>Lit segments of the timed modes' ring (WAKE, CLASSIC): it fills a whole segment at a time.</summary>
        internal static int TimerSegmentsLit(float progress) =>
            Math.Clamp((int)MathF.Floor(progress * ArenaHookTuning.EchoTimerSegments + 1e-4f), 0, ArenaHookTuning.EchoTimerSegments);

        /// <summary>The ring of segments every ECHOES mode shares (EARNED's look): <paramref name="lit"/> of <paramref name="pips"/> bright.</summary>
        private void DrawPips(Vector2 head, int pips, int lit, bool live)
        {
            const float radius = 25f, gap = .12f;
            float step = MathF.Tau / pips;
            for (int i = 0; i < pips; i++)
            {
                float a0 = -MathF.PI / 2f + i * step + gap * .5f, a1 = a0 + step - gap;
                Color color = i < lit ? ArenaHookTuning.EchoColor * (live ? .7f : .85f) : ArenaHookTuning.EchoColor * .16f;
                DrawLine(head + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, head + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, i < lit ? 2.5f : 1.5f);
            }
        }

        /// <summary>
        /// 0..1 opacity of an echo: fades in when it appears, and at each end of its path: out over the last
        /// <see cref="ArenaHookTuning.EchoSeamFadeSeconds"/> and back in over the first, so a looping echo blinks at the
        /// seam instead of jumping from the end of the path to the start. The final replay fades out over
        /// <see cref="ArenaHookTuning.EchoFadeSeconds"/>.
        /// </summary>
        internal static float EchoVisibility(EchoPlaybackComponent playback, float age)
        {
            float alpha = Math.Min(1f, age / ArenaHookTuning.EchoFadeSeconds);
            float duration = playback.Duration;
            if (duration <= 0f) return alpha;
            bool lastReplay = playback.LoopsLeft == 1;
            float fadeOut = lastReplay ? ArenaHookTuning.EchoFadeSeconds : ArenaHookTuning.EchoSeamFadeSeconds;
            alpha = Math.Min(alpha, Math.Clamp((duration - playback.Time) / fadeOut, 0f, 1f));
            // Back in from the seam (on the first replay the slower appear fade above is the lower one anyway).
            alpha = Math.Min(alpha, Math.Clamp(playback.Time / ArenaHookTuning.EchoSeamFadeSeconds, 0f, 1f));
            return alpha;
        }

        /// <summary>WAKE: the way the echo is about to move (a few frames ahead on its replay).</summary>
        private static Vector2 Heading(EchoPlaybackComponent playback, Vector2 half, Vector2 center)
        {
            var frames = playback.Frames;
            if (frames == null || frames.Length == 0 || playback.SampleInterval <= 0f) return Vector2.Zero;
            int start = Math.Clamp(playback.NextFrame, 0, frames.Length - 1);
            int end = Math.Min(frames.Length - 1, start + (int)(.5f / playback.SampleInterval));
            for (int i = start; i <= end; i += 2)
            {
                Vector2 point = frames[i].Position + half;
                if (Vector2.DistanceSquared(point, center) > 9f) return point - center;
            }
            return Vector2.Zero;
        }

        /// <summary>The ship as an outline: a square turned to the aim with a short nose.</summary>
        private void DrawShip(Vector2 center, Vector2 aim, float half, Color color)
        {
            if (aim.LengthSquared() < .0001f) aim = Vector2.UnitX;
            aim.Normalize();
            Vector2 side = new Vector2(-aim.Y, aim.X);
            Vector2[] corners =
            {
                center + (aim + side) * half * .9f, center + (aim - side) * half * .9f,
                center + (-aim - side) * half * .9f, center + (-aim + side) * half * .9f
            };
            for (int i = 0; i < 4; i++) DrawLine(corners[i], corners[(i + 1) % 4], color, 2f);
            DrawLine(center + aim * half * .9f, center + aim * half * 1.6f, color, 2f);
        }

        private void DrawArc(Vector2 center, float radius, float fraction, Color color, float thickness)
        {
            int segments = Math.Max(1, (int)(40 * fraction));
            float start = -MathF.PI / 2f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = start + MathF.Tau * fraction * i / segments, a1 = start + MathF.Tau * fraction * (i + 1) / segments;
                DrawLine(center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius, center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, color, thickness);
            }
        }

        private void DrawLine(Vector2 start, Vector2 end, Color color, float thickness)
        {
            Vector2 delta = end - start;
            if (delta.LengthSquared() < .01f) return;
            _spriteBatch.Draw(_pixel, start, null, color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
        }
    }
}
