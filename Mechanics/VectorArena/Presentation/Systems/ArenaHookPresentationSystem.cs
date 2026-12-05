using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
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
    /// ECHO ships (translucent amber outlines) and the ring round the player that fills up to the next echo. Also moves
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

        /// <summary>Ages flashes, popups and echoes (static for tests).</summary>
        internal static void Tick(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaShapeFlashComponent>().ToList())
            {
                var flash = world.GetComponent<ArenaShapeFlashComponent>(entity);
                flash.Time += deltaTime;
                if (flash.Time >= flash.Duration) world.RemoveEntity(entity); else world.AddComponent(entity, flash);
            }
            foreach (var entity in world.Query<ArenaShapePopupComponent, UITextComponent>().ToList())
            {
                var popup = world.GetComponent<ArenaShapePopupComponent>(entity);
                popup.Time += deltaTime;
                if (popup.Time >= popup.Duration) { world.RemoveEntity(entity); continue; }
                world.AddComponent(entity, popup);
                var text = world.GetComponent<UITextComponent>(entity);
                float t = popup.Time / popup.Duration;
                text.Position = ArenaHooks.WorldToScreen(world, popup.WorldPosition) - new Vector2(0f, 18f + t * 26f);
                text.Color = popup.Color * (t < .7f ? 1f : 1f - (t - .7f) / .3f);
                text.Scale = 1.3f + (t < .12f ? (.12f - t) * 3f : 0f);
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<ArenaEchoComponent>().ToList())
            {
                var echo = world.GetComponent<ArenaEchoComponent>(entity);
                echo.Age += deltaTime;
                world.AddComponent(entity, echo);
            }
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null) return;
            bool any = world.Query<TrailLoopComponent>().Any() || world.Query<ArenaShapeFlashComponent>().Any() ||
                       world.Query<EchoPlaybackComponent>().Any() || world.Query<EchoSpawnerComponent>().Any();
            if (!any || ArenaMetaSystem.IsHomeOpen(world)) return;
            bool steady = ArenaImpactFeedback.ReducedFlashing(world);
            _spriteBatch.Begin(transformMatrix: _cameraSystem.GetViewMatrix(world), samplerState: SamplerState.LinearClamp);

            // Echo ships first (under the live trail and the player's own ship marker).
            foreach (var entity in world.Query<EchoPlaybackComponent, PositionComponent, ArenaEchoComponent>())
            {
                var playback = world.GetComponent<EchoPlaybackComponent>(entity);
                var echo = world.GetComponent<ArenaEchoComponent>(entity);
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + echo.HalfSize;
                float alpha = Math.Min(1f, echo.Age / ArenaHookTuning.EchoFadeSeconds);
                if (playback.LoopsLeft <= 1)
                {
                    float left = playback.Duration - playback.Time;
                    alpha = Math.Min(alpha, Math.Clamp(left / ArenaHookTuning.EchoFadeSeconds, 0f, 1f));
                }
                DrawShip(center, playback.Aim, echo.HalfSize.X, ArenaHookTuning.EchoColor * (.62f * alpha));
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
                if (world.TryGetComponent<EchoSpawnerComponent>(player, out var spawner))
                    DrawArc(head, 24f, spawner.Progress, ArenaHookTuning.EchoColor * .55f, 2f);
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
