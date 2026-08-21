using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Reusable post-collision bounds reflection for projectiles, hazards, or moving actors.</summary>
    public class BoundsBounceSystem
    {
        private readonly Rectangle _bounds;
        public BoundsBounceSystem(Rectangle bounds) { _bounds = bounds; }
        public void Update(World world)
        {
            foreach (var entity in world.Query<BoundsBounceComponent, PositionComponent, VelocityComponent, ColliderComponent>())
            {
                var bounce = world.GetComponent<BoundsBounceComponent>(entity);
                if (bounce.RemainingBounces <= 0) continue;
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity).Bounds;
                float left = position.Value.X + collider.X, top = position.Value.Y + collider.Y;
                float right = left + collider.Width, bottom = top + collider.Height;
                bool hitX = left <= _bounds.Left || right >= _bounds.Right;
                bool hitY = top <= _bounds.Top || bottom >= _bounds.Bottom;
                if (!hitX && !hitY) continue;
                if (hitX) velocity.Value.X = -velocity.Value.X * bounce.Restitution;
                if (hitY) velocity.Value.Y = -velocity.Value.Y * bounce.Restitution;
                position.Value.X = MathHelper.Clamp(position.Value.X, _bounds.Left - collider.X, _bounds.Right - collider.Width - collider.X);
                position.Value.Y = MathHelper.Clamp(position.Value.Y, _bounds.Top - collider.Y, _bounds.Bottom - collider.Height - collider.Y);
                bounce.RemainingBounces--;
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
                // A final reflection should still fly away from this wall, but must not opt out of
                // normal wall cleanup when it reaches the arena boundary again.
                if (bounce.RemainingBounces <= 0) world.RemoveComponent<BoundsBounceComponent>(entity);
                else world.AddComponent(entity, bounce);
            }
        }
    }
}
