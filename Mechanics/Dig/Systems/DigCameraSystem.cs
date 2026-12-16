using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dig camera: follows the player close (reference framing), mouse-wheel zoom between "whole map fits" and close,
    /// eased; stays inside the map (plus some sky); short directional kicks from <see cref="Kick"/>. Real-time, so a
    /// hit stop does not freeze the kick. The shared CameraSystem only supplies the view matrix (not in the update list).
    /// </summary>
    public class DigCameraSystem : IRealtimeSystem
    {
        public const float SkyMargin = 70f;
        public const float WheelStep = 1.18f;
        private readonly Vector2 _screen;

        public DigCameraSystem(Vector2 screenSize) { _screen = screenSize; }

        /// <summary>Zoom at which the whole map (plus the sky margin) fits in the frame.</summary>
        public static float FitZoom(Vector2 screen, int worldWidth, int worldHeight, int surfaceY)
        {
            float visibleHeight = worldHeight - (surfaceY - SkyMargin);
            return MathF.Min(screen.X / Math.Max(1, worldWidth), screen.Y / Math.Max(1f, visibleHeight));
        }

        /// <summary>Zoom steps from "whole map fits" (<paramref name="min"/>) to <paramref name="max"/>: every whole number in between, plus min itself if it is not whole.</summary>
        public static float[] ZoomLevels(float min, float max)
        {
            var levels = new System.Collections.Generic.List<float>();
            float first = MathF.Ceiling(min - 0.001f);
            if (first - min > 0.001f) levels.Add(min);
            for (float z = Math.Max(1f, first); z <= max + 0.001f; z += 1f) levels.Add(z);
            if (levels.Count == 0) levels.Add(Math.Max(min, max));
            return levels.ToArray();
        }

        public static int NearestLevel(float[] levels, float zoom)
        {
            int best = 0;
            for (int i = 1; i < levels.Length; i++)
                if (MathF.Abs(levels[i] - zoom) < MathF.Abs(levels[best] - zoom)) best = i;
            return best;
        }

        /// <summary>Pushes the camera along <paramref name="direction"/> for a moment (a hit's weight).</summary>
        public static void Kick(World world, Vector2 direction, float strength)
        {
            foreach (var entity in world.Query<DigCameraComponent>())
            {
                var cam = world.GetComponent<DigCameraComponent>(entity);
                if (direction.LengthSquared() > 0.0001f) direction.Normalize();
                cam.KickVelocity += direction * strength * 60f;
                world.AddComponent(entity, cam);
                return;
            }
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<DigCameraComponent, CameraComponent>())
            {
                var dig = world.GetComponent<DigCameraComponent>(entity);
                var camera = world.GetComponent<CameraComponent>(entity);
                if (IsTitle(world)) Cutaway(world, ref dig, ref camera, deltaTime);
                // Menus and full screens (title, hub, pause, summary) never zoom: the wheel is for the run only.
                else Step(world, ref dig, ref camera, deltaTime, InputDevices.Mouse().ScrollWheelValue, !DigFlowSystem.BlocksGameplay(world));
                world.AddComponent(entity, dig);
                world.AddComponent(entity, camera);
                return;
            }
        }

        private static bool IsTitle(World world)
        {
            foreach (var e in world.Query<DigScreenComponent>())
                return world.GetComponent<DigScreenComponent>(e).Screen == DigScreen.Title;
            return false;
        }

        /// <summary>
        /// The title's cutaway (public for tests): a fixed whole-step zoom (<see cref="DigFrontScreens.CutawayZoom"/>), no
        /// wheel, the whole frame. It eases slowly down the level and back up, keeping the route
        /// (<see cref="DigTitleCutawayComponent"/>) at <see cref="DigFrontScreens.CutawayFocusX"/> on screen, right of the
        /// menu; the view lands on whole output pixels.
        /// </summary>
        public void Cutaway(World world, ref DigCameraComponent dig, ref CameraComponent camera, float deltaTime)
        {
            int width = 1280, height = 720, surfaceY = 0;
            if (DigWorldUtils.TryGetWorld(world, out _, out var map)) { width = map.Width; height = map.Height; surfaceY = map.SurfaceY; }
            float zoom = DigFrontScreens.CutawayZoom;
            dig.TargetZoom = zoom;
            camera.Zoom = zoom;
            dig.ShowcaseTime += deltaTime;
            Vector2 view = _screen / zoom;
            float top = surfaceY - 28f; // a strip of sky over the level, no empty space above it
            float span = Math.Max(0f, height - top - view.Y);
            float period = Math.Max(1f, 2f * span / DigFrontScreens.CutawaySpeed);
            float t = 0.5f - 0.5f * MathF.Cos(dig.ShowcaseTime / period * MathHelper.TwoPi);
            float y = top + span * t;
            float routeX = RouteX(world, y + view.Y / 2f, width / 2f);
            float x = view.X >= width ? (width - view.X) / 2f : MathHelper.Clamp(routeX - DigFrontScreens.CutawayFocusX / zoom, 0f, width - view.X);
            var position = new Vector2(x, y);
            dig.BasePosition = position;
            dig.Initialized = true;
            camera.Position = PixelSnap(position, zoom * RenderResolution.LastFrameScale);
            camera.TargetPosition = position;
        }

        /// <summary>The title route's x at height <paramref name="y"/> (linear between its points), or <paramref name="fallback"/>.</summary>
        public static float RouteX(World world, float y, float fallback)
        {
            foreach (var e in world.Query<DigTitleCutawayComponent>())
            {
                var path = world.GetComponent<DigTitleCutawayComponent>(e).Path;
                if (path == null || path.Length == 0) break;
                if (y <= path[0].Y) return path[0].X;
                for (int i = 1; i < path.Length; i++)
                    if (y <= path[i].Y)
                    {
                        float span = path[i].Y - path[i - 1].Y;
                        float k = span <= 0.001f ? 1f : (y - path[i - 1].Y) / span;
                        // Smoothstep: the camera eases between rooms instead of turning sharp corners.
                        k = k * k * (3f - 2f * k);
                        return MathHelper.Lerp(path[i - 1].X, path[i].X, k);
                    }
                return path[^1].X;
            }
            return fallback;
        }

        /// <summary>One camera step (public for tests): wheel, zoom limits, follow, clamp, kick.</summary>
        public void Step(World world, ref DigCameraComponent dig, ref CameraComponent camera, float deltaTime, int wheel, bool wheelEnabled)
        {
            if (!dig.Initialized) dig.PreviousWheel = wheel;
            int wheelDelta = wheel - dig.PreviousWheel;
            dig.PreviousWheel = wheel;

            int width = 1280, height = 720, surfaceY = 0;
            if (DigWorldUtils.TryGetWorld(world, out _, out var map)) { width = map.Width; height = map.Height; surfaceY = map.SurfaceY; }
            dig.MinZoom = Math.Min(dig.MaxZoom, FitZoom(_screen, width, height, surfaceY));
            dig.MaxZoom = MathF.Floor(dig.MaxZoom); // whole

            // Point-sampled pixel art: the zoom rests on whole steps (1x, 2x, 3x...), plus "whole map fits" as the
            // lowest step when that is not whole. Each wheel notch moves one step; the camera tweens between them.
            var levels = ZoomLevels(dig.MinZoom, dig.MaxZoom);
            int current = NearestLevel(levels, dig.TargetZoom);
            if (wheelEnabled && wheelDelta != 0)
                current = Math.Clamp(current + Math.Sign(wheelDelta) * Math.Max(1, Math.Abs(wheelDelta) / 120), 0, levels.Length - 1);
            dig.TargetZoom = levels[current];
            float zoomBlend = dig.Initialized ? Ease(DigCameraTuning.ZoomRate, deltaTime) : 1f;
            // Ease in log space so zooming in and out feel the same speed.
            camera.Zoom = MathF.Exp(MathHelper.Lerp(MathF.Log(Math.Max(0.01f, camera.Zoom)), MathF.Log(dig.TargetZoom), zoomBlend));

            Vector2 focus = new Vector2(width / 2f, surfaceY);
            Vector2 aim = Vector2.Zero;
            foreach (var p in world.Query<DigPlayerComponent, PositionComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(p).Value;
                var player = world.GetComponent<DigPlayerComponent>(p);
                if (world.TryGetComponent<ColliderComponent>(p, out var col))
                    pos += new Vector2(col.Bounds.X + col.Bounds.Width / 2f, col.Bounds.Y + col.Bounds.Height / 2f);
                focus = pos;
                aim = player.AimDirection;
                break;
            }

            // Teleports, warps and swaps snap: only ordinary movement glides.
            bool snap = !dig.Initialized || Vector2.Distance(focus, dig.PreviousFocus) > DigCameraTuning.SnapDistance;
            dig.PreviousFocus = focus;

            // A look-ahead toward the aim (the cursor or the stick), eased on its own so flicks glide.
            Vector2 lookTarget = aim * DigCameraTuning.LookAhead;
            dig.LookOffset = snap ? lookTarget : Vector2.Lerp(dig.LookOffset, lookTarget, Ease(DigCameraTuning.LookAheadRate, deltaTime));

            Vector2 target = ClampView(focus + dig.LookOffset, camera.Zoom, width, height, surfaceY);

            float rate = DigCameraTuning.FollowRate;
            // While the zoom is still easing, follow much tighter so the focus stays centred (no swimming).
            if (MathF.Abs(camera.Zoom - dig.TargetZoom) > 0.002f) rate *= DigCameraTuning.ZoomFollowBoost;
            dig.BasePosition = snap ? target : Vector2.Lerp(dig.BasePosition, target, Ease(rate, deltaTime));

            // Kick: a damped spring back to zero.
            dig.KickVelocity += (-dig.KickOffset * 260f - dig.KickVelocity * 22f) * deltaTime;
            dig.KickOffset += dig.KickVelocity * deltaTime;
            if (dig.KickOffset.LengthSquared() > 36f) dig.KickOffset = Vector2.Normalize(dig.KickOffset) * 6f;

            // The drawn view lands on whole output pixels (zoom x render scale): point-sampled art never shimmers.
            camera.Position = PixelSnap(dig.BasePosition + dig.KickOffset, camera.Zoom * RenderResolution.LastFrameScale);
            camera.TargetPosition = target;
            dig.Initialized = true;
        }

        /// <summary>Framerate-independent exponential ease: the share of the gap closed in <paramref name="deltaTime"/>.</summary>
        public static float Ease(float rate, float deltaTime) => 1f - MathF.Exp(-rate * Math.Max(0f, deltaTime));

        /// <summary>Rounds a view position so it falls on whole output pixels at <paramref name="pixelsPerMapPixel"/>.</summary>
        public static Vector2 PixelSnap(Vector2 position, float pixelsPerMapPixel)
        {
            if (pixelsPerMapPixel <= 0.0001f) return position;
            return new Vector2(MathF.Round(position.X * pixelsPerMapPixel) / pixelsPerMapPixel, MathF.Round(position.Y * pixelsPerMapPixel) / pixelsPerMapPixel);
        }

        /// <summary>The view's top-left that centres <paramref name="focus"/>, kept inside the map (plus the sky margin).</summary>
        private Vector2 ClampView(Vector2 focus, float zoom, int width, int height, int surfaceY)
        {
            Vector2 view = _screen / zoom;
            Vector2 target = focus - view / 2f;
            float top = surfaceY - SkyMargin;
            target.X = view.X >= width ? (width - view.X) / 2f : MathHelper.Clamp(target.X, 0f, width - view.X);
            float spanY = height - top;
            target.Y = view.Y >= spanY ? top + (spanY - view.Y) / 2f : MathHelper.Clamp(target.Y, top, height - view.Y);
            return target;
        }
    }
}
