namespace ECS_Base.Mechanics.Movement.Components
{
    public struct WallClimbComponent
    {
        public bool IsClimbing;
        public int WallDirection; // -1 for left wall, +1 for right wall, 0 for none
        public float ClimbSpeed;
        public float StaminaCostPerSecond;

        public WallClimbComponent(float climbSpeed = 120f, float staminaCostPerSecond = 0.9f)
        {
            IsClimbing = false;
            WallDirection = 0;
            ClimbSpeed = climbSpeed;
            StaminaCostPerSecond = staminaCostPerSecond;
        }
    }
}
