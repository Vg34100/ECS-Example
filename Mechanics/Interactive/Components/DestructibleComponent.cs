using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct DestructibleComponent
    {
        public int Health;
        public Color Color;
        public bool IsDestroyed;

        public DestructibleComponent(int health = 1, Color? color = null)
        {
            Health = health;
            Color = color ?? new Color(220, 140, 60);
            IsDestroyed = false;
        }
    }
}
