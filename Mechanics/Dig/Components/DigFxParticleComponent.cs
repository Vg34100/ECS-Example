using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    public enum DigFxKind : byte
    {
        /// <summary>A tumbling chunk of rock in the material's colour: gravity, bounces off terrain.</summary>
        Debris,
        /// <summary>A short bright streak along its velocity (drill sparks, ore glints).</summary>
        Spark,
        /// <summary>A dashed ring growing from its centre (impact ring).</summary>
        Ring,
        /// <summary>A soft dust puff drifting up.</summary>
        Dust,
    }

    /// <summary>One feel particle. Updated by DigFeedbackSystem (freezes during hit stop), drawn by DigFxRenderSystem over the darkness.</summary>
    public struct DigFxParticleComponent
    {
        public DigFxKind Kind;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Gravity;
        public float Drag;
        public float Lifetime;
        public float Age;
        public float StartSize;
        public float EndSize;
        public Color StartColor;
        public Color EndColor;
        public float Rotation;
        public float Spin;
        public bool Collides;

        public readonly float T => Lifetime <= 0f ? 1f : MathHelper.Clamp(Age / Lifetime, 0f, 1f);
    }
}
