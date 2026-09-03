using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Camera.Components
{
    public struct CameraShakeComponent
    {
        public float Trauma;       // Trauma level from 0.0 to 1.0
        public float DecayRate;    // Decay speed per second
        public float MaxOffset;    // Max pixel offset
        public Vector2 Offset;     // Current frame shake offset

        public CameraShakeComponent(float maxOffset = 16f, float decayRate = 2.5f)
        {
            Trauma = 0f;
            DecayRate = decayRate;
            MaxOffset = maxOffset;
            Offset = Vector2.Zero;
        }

        public void AddTrauma(float amount)
        {
            Trauma = MathHelper.Clamp(Trauma + amount, 0f, 1f);
        }
    }
}
