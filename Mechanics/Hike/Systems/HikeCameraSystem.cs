using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike.Components;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Systems
{
    /// <summary>
    /// Camera (title tour, follow with look-ahead, ending pull-back at the summit), screen shake, particles, toasts,
    /// banners and fades. Realtime: feedback keeps moving during hit stops.
    /// </summary>
    public sealed class HikeCameraSystem : IRealtimeSystem, IAlwaysUpdateSystem
    {
        /// <summary>The title camera drifts beach -> village -> forest -> summit and back (tile coordinates).</summary>
        public static readonly Vector2[] TitleTour = { new Vector2(10, 44), new Vector2(26, 42), new Vector2(46, 30), new Vector2(62, 16), new Vector2(76, 6), new Vector2(90, 40) };

        public void Update(World world, float dt)
        {
            var game = HikeGame.Of(world);
            if (game == null) return;
            var t = game.Terrain;
            Vector2 target;
            float zoom = HikeTuning.Zoom;
            float follow = HikeTuning.CameraFollow;

            if (game.Mode == HikeMode.Title || !game.HasPlayer)
            {
                float s = game.Time * .045f % TitleTour.Length;
                int i = (int)s;
                var a = TitleTour[i] * HikeTerrain.TileSize;
                var b = TitleTour[(i + 1) % TitleTour.Length] * HikeTerrain.TileSize;
                float k = s - i;
                k = k * k * (3f - 2f * k);
                target = Vector2.Lerp(a, b, k);
                zoom = 1.25f;
                follow = 2f;
            }
            else if (game.Mode == HikeMode.Ending || game.Mode == HikeMode.Credits)
            {
                var body = game.PlayerBody;
                float k = Math.Clamp(game.EndingTime / 6f, 0f, 1f);
                target = Vector2.Lerp(body.Center, new Vector2(t.Width * .55f, t.Height * .42f), k * k);
                zoom = MathHelper.Lerp(HikeTuning.Zoom, .5f, k * k);
                follow = 3f;
            }
            else if (game.Lookout.Active && game.Mode == HikeMode.Play)
            {
                // Sitting at a lookout: ease out and look over the open side.
                var spot = game.Lookout.Spot;
                target = spot.Foot + new Vector2(game.Lookout.Side * HikeTuning.LookoutPan, -HikeTuning.LookoutRise);
                zoom = HikeTuning.LookoutZoom;
                follow = 1.2f;
            }
            else if (game.Mode == HikeMode.Fishing && game.Fishing != null)
            {
                // Fishing: frame Moss and the water in front (the lure once it's out).
                var f = game.Fishing;
                var hero = game.PlayerBody.Center;
                var water = f.LureOut ? f.Lure : f.ReelPoint + new Vector2(f.Facing * 110f, 0f);
                float top = hero.Y - 60f, bottom = f.Water.Surface + 80f;
                float left = Math.Min(hero.X, water.X) - 80f, right = Math.Max(hero.X, water.X) + 80f;
                zoom = Math.Clamp(Math.Min(640f / Math.Max(1f, bottom - top), 1200f / Math.Max(1f, right - left)), 1.25f, HikeTuning.Zoom);
                target = new Vector2((left + right) * .5f, (top + bottom) * .5f);
                follow = 3f;
            }
            else
            {
                var body = game.PlayerBody;
                var moves = world.GetComponent<SideMoveStateComponent>(game.Player);
                float look = body.Facing * HikeTuning.CameraLookAhead * Math.Clamp(Math.Abs(body.Velocity.X) / 120f, .3f, 1f);
                float up = moves.Move == SideMove.Climb && body.Velocity.Y < 0f ? -HikeTuning.CameraLookUp : 0f;
                if (body.Velocity.Y > 250f) up = 30f; // look down on long falls
                target = body.Center + new Vector2(look, up - 10f);
            }

            if (game.ZoomHold > 0f && game.Mode == HikeMode.Play) zoom = game.ZoomHold;
            game.Zoom = game.CameraSnap ? zoom : MathHelper.Lerp(game.Zoom, zoom, 1f - MathF.Exp(-dt * 2f));
            var desired = Clamp(target, game);
            game.Camera = game.CameraSnap ? desired : Vector2.Lerp(game.Camera, desired, 1f - MathF.Exp(-dt * follow));
            game.Camera = Clamp(game.Camera, game);
            game.CameraSnap = false;
            game.Shake = Math.Max(0f, game.Shake - dt * 18f);

            // Particles.
            for (int i = game.Particles.Count - 1; i >= 0; i--)
            {
                var p = game.Particles[i];
                p.Life -= dt;
                if (p.Life <= 0f) { game.Particles.RemoveAt(i); continue; }
                p.Velocity.Y += p.Gravity * dt;
                p.Velocity *= 1f - Math.Min(1f, dt * 1.5f);
                p.Position += p.Velocity * dt;
                game.Particles[i] = p;
            }
            for (int i = game.Toasts.Count - 1; i >= 0; i--)
            {
                var toast = game.Toasts[i];
                toast.Time += dt;
                if (toast.Time > 4f) game.Toasts.RemoveAt(i); else game.Toasts[i] = toast;
            }
            game.RegionBanner = Math.Max(0f, game.RegionBanner - dt);
            game.Fade = Math.Max(0f, game.Fade - dt * 2.5f);

            // Ambient updraft streaks so the canyon reads even when nobody glides.
            var rng = WorldRandom.Get(world);
            if (rng.NextDouble() < .5)
            {
                float vw = 1280f / game.Zoom, vh = 720f / game.Zoom;
                float x = game.Camera.X + ((float)rng.NextDouble() - .5f) * vw;
                float y = game.Camera.Y + ((float)rng.NextDouble() - .5f) * vh;
                if (t.Has((int)x, (int)y, HikeTerrain.Updraft) && game.Particles.Count < 500)
                    game.Particles.Add(new HikeParticle { Position = new Vector2(x, y), Velocity = new Vector2(0, -90f), Life = 1.2f, MaxLife = 1.2f, Size = 1f, Gravity = -40f, Color = new Color(235, 245, 255, 120) });
            }
        }

        public static Vector2 Clamp(Vector2 center, HikeGame game)
        {
            float halfW = 640f / game.Zoom, halfH = 360f / game.Zoom;
            var t = game.Terrain;
            float x = t.Width <= halfW * 2 ? t.Width * .5f : Math.Clamp(center.X, halfW, t.Width - halfW);
            float y = t.Height <= halfH * 2 ? t.Height * .5f : Math.Clamp(center.Y, halfH - 200f, t.Height - halfH);
            return new Vector2(x, y);
        }
    }
}
