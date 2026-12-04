using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>
    /// Last line of defence for play-area walls: clamps ConfineToBounds entities back inside.
    /// The prototype supplies the bounds per frame; null means "no confinement right now".
    /// Register after CollisionSystem.
    /// </summary>
    public class ConfineToBoundsSystem
    {
        private readonly Func<World, Rectangle?> _bounds;
        public ConfineToBoundsSystem(Func<World, Rectangle?> bounds) { _bounds = bounds; }

        public void Update(World world, float deltaTime)
        {
            if (_bounds(world) is not Rectangle area) return;
            foreach (var entity in world.Query<ConfineToBoundsComponent, PositionComponent>())
            {
                var position = world.GetComponent<PositionComponent>(entity);
                Rectangle box = world.TryGetComponent<ColliderComponent>(entity, out var collider) ? collider.Bounds : Rectangle.Empty;
                float minX = area.Left - box.X, maxX = area.Right - box.X - box.Width;
                float minY = area.Top - box.Y, maxY = area.Bottom - box.Y - box.Height;
                var clamped = new Vector2(MathHelper.Clamp(position.Value.X, minX, Math.Max(minX, maxX)), MathHelper.Clamp(position.Value.Y, minY, Math.Max(minY, maxY)));
                if (clamped == position.Value) continue;
                position.Value = clamped;
                world.AddComponent(entity, position);
            }
        }
    }
}
