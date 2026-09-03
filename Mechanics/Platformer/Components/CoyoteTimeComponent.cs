namespace ECS_Base.Mechanics.Platformer.Components
{
    public struct CoyoteTimeComponent
    {
        public float TimeWindow;
        public float TimeLeftGround;
        public bool WasGroundedLastFrame;

        public CoyoteTimeComponent(float timeWindow = 0.15f)
        {
            TimeWindow = timeWindow;
            TimeLeftGround = 0f;
            WasGroundedLastFrame = false;
        }

        public bool IsActive => TimeLeftGround < TimeWindow;
    }
}
