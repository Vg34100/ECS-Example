using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Particles.Components
{
    public enum HikeParticleType
    {
        WindTrail,
        UpdraftGust,
        WeatherSnow,
        FeatherSparkle,
        FootstepDust
    }

    public struct HikeParticleComponent
    {
        public HikeParticleType Type;
        public Vector2 Velocity;
        public float Lifetime;
        public float MaxLifetime;
        public Color Color;
        public float Size;

        public HikeParticleComponent(HikeParticleType type, Vector2 velocity, float lifetime, Color color, float size = 3f)
        {
            Type = type;
            Velocity = velocity;
            Lifetime = lifetime;
            MaxLifetime = lifetime;
            Color = color;
            Size = size;
        }
    }
}
