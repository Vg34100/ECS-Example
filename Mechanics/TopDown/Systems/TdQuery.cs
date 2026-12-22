using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>Lookups every THORNVALE system needs.</summary>
    public static class TdQuery
    {
        public static TdSession Session(World world)
        {
            foreach (var e in world.Query<TdSessionComponent>())
                return world.GetComponent<TdSessionComponent>(e).Session;
            return null;
        }

        public static Entity Player(World world)
        {
            foreach (var e in world.Query<TdPlayerComponent>()) return e;
            return null;
        }

        /// <summary>Center of an entity (position = hitbox top-left).</summary>
        public static Vector2 Center(World world, Entity e) =>
            ECS_Base.Mechanics.Collision.EntityBounds.Center(world, e, world.GetComponent<PositionComponent>(e).Value);

        public static Rectangle Bounds(World world, Entity e)
        {
            var p = world.GetComponent<PositionComponent>(e).Value;
            if (world.TryGetComponent<ECS_Base.Mechanics.Collision.Components.ColliderComponent>(e, out var c))
                return new Rectangle((int)System.MathF.Round(p.X), (int)System.MathF.Round(p.Y), c.Bounds.Width, c.Bounds.Height);
            return new Rectangle((int)p.X, (int)p.Y, 1, 1);
        }

        /// <summary>No gameplay simulation this frame: menus, transitions, dialogue, item pose.</summary>
        public static bool Frozen(World world)
        {
            var s = Session(world);
            if (s == null) return true;
            return Frozen(world, s);
        }

        public static bool Frozen(World world, TdSession s)
        {
            if (s.Screen != TdScreen.Play || s.Transition != TdTransition.None || s.Dialogue != null) return true;
            var p = Player(world);
            if (p != null && world.TryGetComponent<TdPlayerComponent>(p, out var pc) && (pc.Action == TdPlayerAction.ItemGet || pc.Action == TdPlayerAction.Dead)) return true;
            return false;
        }

        /// <summary>4-way-snapped unit direction of an 8-way facing (for tiles in front).</summary>
        public static Point FacingStep(Vector2 facing)
        {
            if (System.MathF.Abs(facing.X) >= System.MathF.Abs(facing.Y)) return new Point(facing.X >= 0 ? 1 : -1, 0);
            return new Point(0, facing.Y >= 0 ? 1 : -1);
        }
    }
}
