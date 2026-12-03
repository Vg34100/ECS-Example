using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Collision
{
    /// <summary>Geometry helpers for entities whose PositionComponent is the top-left of their collider.</summary>
    public static class EntityBounds
    {
        /// <summary>Center of the entity's collider, or its position when it has none.</summary>
        public static Vector2 Center(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return position;
        }

        public static bool TryGetCenter(World world, Entity entity, out Vector2 center)
        {
            if (entity != null && world.TryGetComponent<PositionComponent>(entity, out var position))
            {
                center = Center(world, entity, position.Value);
                return true;
            }
            center = Vector2.Zero;
            return false;
        }

        /// <summary>Half of the collider's larger side; <paramref name="fallback"/> without a collider.</summary>
        public static float Radius(World world, Entity entity, float fallback = 14f)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return System.MathF.Max(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return fallback;
        }
    }
}
