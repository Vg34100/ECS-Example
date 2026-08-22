namespace ECS_Base.Mechanics.Movement.Components
{
    public struct SlopeSurfingComponent
    {
        public bool IsSurfing;
        public float SurfSpeedBoost;
        public float FrictionReduction;

        public SlopeSurfingComponent(float surfSpeedBoost = 1.6f, float frictionReduction = 0.15f)
        {
            IsSurfing = false;
            SurfSpeedBoost = surfSpeedBoost;
            FrictionReduction = frictionReduction;
        }
    }
}
