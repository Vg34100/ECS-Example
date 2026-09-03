namespace ECS_Base.Mechanics.Movement.Components
{
    public struct GroundPoundComponent
    {
        public bool IsGroundPounding;
        public float SlamSpeed;
        public float ImpactRadius;

        public GroundPoundComponent(float slamSpeed = 950f, float impactRadius = 85f)
        {
            IsGroundPounding = false;
            SlamSpeed = slamSpeed;
            ImpactRadius = impactRadius;
        }
    }
}
