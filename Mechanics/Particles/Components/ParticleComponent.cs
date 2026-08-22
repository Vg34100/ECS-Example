using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Particles.Components
{
    public enum ParticleType
    {
        Spark,
        Explosive,
        Circle,
        Trail,
        Ring
    }

    public struct ParticleComponent
    {
        public ParticleType Type;
        public Vector2 Velocity;
        public Vector2 Acceleration;
        public float Lifetime;
        public float TimeAlive;
        public float Scale;
        public float InitialScale;
        public float Rotation;
        public float RotationSpeed;
        public Color Color;
        public Color InitialColor;
        public float LayerDepth;

        public bool IsDead => TimeAlive >= Lifetime;
        public float LifetimeProgress => MathHelper.Clamp(TimeAlive / Lifetime, 0f, 1f);

        public ParticleComponent(
            Vector2 velocity,
            Color color,
            float scale,
            float lifetime,
            ParticleType type = ParticleType.Spark,
            float rotation = 0f,
            float rotationSpeed = 0f,
            float layerDepth = 0f)
        {
            Type = type;
            Velocity = velocity;
            Acceleration = Vector2.Zero;
            Lifetime = lifetime;
            TimeAlive = 0f;
            Scale = scale;
            InitialScale = scale;
            Rotation = rotation;
            RotationSpeed = rotationSpeed;
            Color = color;
            InitialColor = color;
            LayerDepth = layerDepth;
        }

        public ParticleComponent(
            ParticleType type,
            Vector2 velocity,
            Color color,
            float lifetime,
            float scale = 1f,
            float rotation = 0f,
            float rotationSpeed = 0f,
            float layerDepth = 0f)
        {
            Type = type;
            Velocity = velocity;
            Acceleration = Vector2.Zero;
            Lifetime = lifetime;
            TimeAlive = 0f;
            Scale = scale;
            InitialScale = scale;
            Rotation = rotation;
            RotationSpeed = rotationSpeed;
            Color = color;
            InitialColor = color;
            LayerDepth = layerDepth;
        }
    }
}
