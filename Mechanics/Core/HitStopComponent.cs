namespace ECS_Base.Mechanics.Core
{
    public struct HitStopComponent
    {
        public float FreezeTimer;

        public HitStopComponent(float duration = 0.05f)
        {
            FreezeTimer = duration;
        }

        public bool IsFrozen => FreezeTimer > 0f;
    }
}
