using System;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// Platformer camera: look-ahead in the facing direction, vertical follow that settles on the ground height (no bob
    /// on every jump), clamped to the level, rounded to whole output pixels. Writes the shared CameraComponent.
    /// </summary>
    public sealed class PipCamera
    {
        public const float Zoom = 3f;
        public static Vector2 ViewSize => new Vector2(1280f / Zoom, 720f / Zoom);

        private readonly PipContext _ctx;
        private float _lookAhead;
        private float _groundY = float.NaN;
        private Vector2 _pos;
        private bool _hasPos;

        public PipCamera(PipContext ctx) { _ctx = ctx; }

        public void Update(World world, float deltaTime)
        {
            var level = _ctx.Level;
            if (level == null || !PipWorld.TryHero(world, out var hero, out var body)) return;
            float dt = Math.Min(deltaTime, 1 / 30f);
            if (dt <= 0f) return;
            _lookAhead = MathHelper.Lerp(_lookAhead, body.Facing * 36f + body.Velocity.X * 0.12f, 1f - MathF.Exp(-3f * dt));
            var center = body.Center;
            if (float.IsNaN(_groundY) || body.Grounded || center.Y > _groundY + 40f || center.Y < _groundY - 70f || body.WallSliding)
                _groundY = MathHelper.Lerp(float.IsNaN(_groundY) ? center.Y : _groundY, center.Y, body.Grounded ? 1f - MathF.Exp(-8f * dt) : 1f - MathF.Exp(-4f * dt));
            var focus = new Vector2(center.X + _lookAhead, _groundY - 12f);
            foreach (var e in world.Query<CameraComponent>())
            {
                var cam = world.GetComponent<CameraComponent>(e);
                var target = Clamp(level, focus - ViewSize / 2f);
                float k = 1f - MathF.Exp(-9f * dt);
                if (!_hasPos || Vector2.Distance(_pos, cam.Position) > 2f) { _pos = cam.Position; _hasPos = true; }
                _pos = Vector2.Lerp(_pos, target, k);
                cam.Position = Rounded(_pos);
                cam.TargetPosition = target;
                world.AddComponent(e, cam);
                break;
            }
        }

        /// <summary>Puts the camera on <paramref name="focus"/> at once (level start, respawn).</summary>
        public static void Snap(World world, PipLevelState level, Vector2 focus)
        {
            foreach (var e in world.Query<CameraComponent>())
            {
                var cam = world.GetComponent<CameraComponent>(e);
                cam.Position = Clamp(level, focus - ViewSize / 2f);
                cam.TargetPosition = cam.Position;
                world.AddComponent(e, cam);
            }
        }

        public static Vector2 Clamp(PipLevelState level, Vector2 topLeft)
        {
            var size = ViewSize;
            float w = level.Map.PixelWidth, h = level.Map.PixelHeight;
            float x = w <= size.X ? (w - size.X) / 2f : Math.Clamp(topLeft.X, 0f, w - size.X);
            float y = h <= size.Y ? (h - size.Y) : Math.Clamp(topLeft.Y, 0f, h - size.Y);
            return new Vector2(x, y);
        }

        /// <summary>Camera position rounded to whole output pixels (crisp tiles while scrolling).</summary>
        public static Vector2 Rounded(Vector2 position)
        {
            float px = Zoom * Math.Max(1f, RenderResolution.LastFrameScale);
            return new Vector2(MathF.Round(position.X * px) / px, MathF.Round(position.Y * px) / px);
        }
    }
}
