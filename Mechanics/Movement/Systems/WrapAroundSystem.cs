using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>
    /// Wraps <see cref="WrapAroundComponent"/> bodies across the first <see cref="WrapAroundAreaComponent"/>: a body
    /// touching a wrapping edge (within the margin) while its velocity points out of the area reappears just inside the
    /// opposite edge. Register after CollisionSystem (which integrates movement) and before confinement.
    /// </summary>
    public class WrapAroundSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public WrapAroundSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            Step(world);
        }

        /// <summary>One pass. Exposed for tests.</summary>
        public static void Step(World world)
        {
            WrapAroundAreaComponent? found = null;
            foreach (var entity in world.Query<WrapAroundAreaComponent>()) { found = world.GetComponent<WrapAroundAreaComponent>(entity); break; }
            if (found is not WrapAroundAreaComponent area) return;
            Rectangle bounds = area.Area;
            foreach (var entity in world.Query<WrapAroundComponent, PositionComponent>().ToList())
            {
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 velocity = world.TryGetComponent<VelocityComponent>(entity, out var v) ? v.Value : Vector2.Zero;
                Rectangle box = world.TryGetComponent<ColliderComponent>(entity, out var collider) ? collider.Bounds : Rectangle.Empty;
                float left = position.Value.X + box.X, top = position.Value.Y + box.Y;
                float right = left + box.Width, bottom = top + box.Height;
                Vector2 before = position.Value;
                if (area.Vertical)
                {
                    if (top <= bounds.Top + area.EdgeMargin && velocity.Y < -1f) position.Value.Y = bounds.Bottom - area.EdgeMargin - 1f - box.Height - box.Y;
                    else if (bottom >= bounds.Bottom - area.EdgeMargin && velocity.Y > 1f) position.Value.Y = bounds.Top + area.EdgeMargin + 1f - box.Y;
                }
                if (area.Horizontal)
                {
                    if (left <= bounds.Left + area.EdgeMargin && velocity.X < -1f) position.Value.X = bounds.Right - area.EdgeMargin - 1f - box.Width - box.X;
                    else if (right >= bounds.Right - area.EdgeMargin && velocity.X > 1f) position.Value.X = bounds.Left + area.EdgeMargin + 1f - box.X;
                }
                if (position.Value == before) continue;
                var wrap = world.GetComponent<WrapAroundComponent>(entity);
                wrap.Wraps++;
                Vector2 half = new Vector2(box.Width, box.Height) * .5f + new Vector2(box.X, box.Y);
                wrap.LastFrom = before + half; wrap.LastTo = position.Value + half;
                world.AddComponent(entity, wrap);
                world.AddComponent(entity, position);
            }
        }
    }
}
