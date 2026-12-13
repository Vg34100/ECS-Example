using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Noise.Components
{
    /// <summary>
    /// A sound in the world that listeners can hear for a moment: where it was, how far it carries
    /// (<see cref="Radius"/>, px) and how long it lingers. Emitted through <see cref="Systems.NoiseEvents.Emit"/>, aged and
    /// removed by <see cref="Systems.NoiseSystem"/>. Generic: anything that hunts by sound reads it.
    /// </summary>
    public struct NoiseEventComponent
    {
        public Vector2 Position;
        public float Radius;
        public float Age;
        public float Lifetime;

        public NoiseEventComponent(Vector2 position, float radius, float lifetime)
        {
            Position = position;
            Radius = radius;
            Age = 0f;
            Lifetime = lifetime;
        }

        /// <summary>0..1: how loud it still is (fades over its lifetime).</summary>
        public float Strength => Lifetime <= 0f ? 0f : MathHelper.Clamp(1f - Age / Lifetime, 0f, 1f);
    }
}
