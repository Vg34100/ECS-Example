using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct StalactiteHazardComponent
    {
        public bool IsTriggered;
        public float DelayTimer;
        public float FallDelay;
        public float FallSpeed;
        public bool HasFallen;

        public StalactiteHazardComponent(float fallDelay = 0.35f, float fallSpeed = 720f)
        {
            IsTriggered = false;
            DelayTimer = 0f;
            FallDelay = fallDelay;
            FallSpeed = fallSpeed;
            HasFallen = false;
        }
    }
}
