using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigBombComponent
    {
        public float Fuse;
        public int Radius;
        public Entity Owner;
        public Vector2 Velocity;
        public Vector2 Remainder;

        public DigBombComponent(float fuse, int radius, Entity owner, Vector2 velocity)
        {
            Fuse = fuse;
            Radius = radius;
            Owner = owner;
            Velocity = velocity;
            Remainder = Vector2.Zero;
        }
    }
}
