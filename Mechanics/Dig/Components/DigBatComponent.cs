using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigBatComponent
    {
        public float Speed;
        public float AggroRange;
        public Vector2 Home;
        public Vector2 Remainder;

        public DigBatComponent(Vector2 home)
        {
            Speed = 26f;
            AggroRange = 46f;
            Home = home;
            Remainder = Vector2.Zero;
        }
    }
}
