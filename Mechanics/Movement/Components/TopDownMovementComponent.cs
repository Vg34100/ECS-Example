namespace ECS_Base.Mechanics.Movement.Components
{
    /// <summary>
    /// Component for top-down 8-directional movement (no gravity)
    /// Use this instead of platformer physics for games like Isaac, Zelda, etc.
    /// </summary>
    public struct TopDownMovementComponent
    {
        public float MoveSpeed;

        public TopDownMovementComponent(float moveSpeed = 100f)
        {
            MoveSpeed = moveSpeed;
        }
    }

    /// <summary>Optional reusable acceleration profile. Without it TopDownMovement remains immediate and arcade-sharp.</summary>
    public struct AccelerationMovementComponent
    {
        public float Acceleration;
        public float Deceleration;
        public AccelerationMovementComponent(float acceleration = 1400f, float deceleration = 1800f)
        { Acceleration = acceleration; Deceleration = deceleration; }
    }
}
