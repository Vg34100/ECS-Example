using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    public struct DigFeedbackParticleComponent
    {
        public Vector2 Velocity;
        public Vector2 Acceleration;
        public float Lifetime;
        public float Age;
        public float StartScale;
        public float EndScale;
        public Color StartColor;
        public Color EndColor;

        public readonly bool IsExpired => Age >= Lifetime;

        public DigFeedbackParticleComponent(
            Vector2 velocity,
            Vector2 acceleration,
            float lifetime,
            float startScale,
            float endScale,
            Color startColor,
            Color endColor)
        {
            Velocity = velocity;
            Acceleration = acceleration;
            Lifetime = lifetime;
            Age = 0f;
            StartScale = startScale;
            EndScale = endScale;
            StartColor = startColor;
            EndColor = endColor;
        }
    }
}
