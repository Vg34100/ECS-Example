using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Components
{
    /// <summary>
    /// A small ballistic shot on a pixel grid (a lobbed glob, a thrown rock): position, velocity, gravity and a
    /// lifetime. <see cref="Systems.PixelProjectiles.Step"/> moves it pixel by pixel and reports the first solid pixel
    /// it hits. Generic: the owner decides what a hit does.
    /// </summary>
    public struct PixelProjectileComponent
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float Gravity;
        public float Age;
        public float Lifetime;
        /// <summary>Half size of its hitbox (px) for actor hits.</summary>
        public float Radius;

        public PixelProjectileComponent(Vector2 position, Vector2 velocity, float gravity, float lifetime, float radius = 1.5f)
        {
            Position = position;
            Velocity = velocity;
            Gravity = gravity;
            Age = 0f;
            Lifetime = lifetime;
            Radius = radius;
        }

        public Rectangle Bounds => new Rectangle((int)(Position.X - Radius), (int)(Position.Y - Radius), (int)(Radius * 2f) + 1, (int)(Radius * 2f) + 1);

        /// <summary>Launch velocity that lobs a shot from <paramref name="from"/> to <paramref name="to"/> in <paramref name="time"/> seconds under <paramref name="gravity"/>.</summary>
        public static Vector2 LobVelocity(Vector2 from, Vector2 to, float gravity, float time)
        {
            time = MathHelper.Max(0.05f, time);
            var d = to - from;
            return new Vector2(d.X / time, d.Y / time - 0.5f * gravity * time);
        }
    }
}
