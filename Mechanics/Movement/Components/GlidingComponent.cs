namespace ECS_Base.Mechanics.Movement.Components
{
    public struct GlidingComponent
    {
        public bool IsGliding;
        public float MaxFallSpeed;
        public float AirSteerForce;
        public float GlideGravityScale;

        public GlidingComponent(float maxFallSpeed = 70f, float airSteerForce = 450f, float glideGravityScale = 0.25f)
        {
            IsGliding = false;
            MaxFallSpeed = maxFallSpeed;
            AirSteerForce = airSteerForce;
            GlideGravityScale = glideGravityScale;
        }
    }
}
