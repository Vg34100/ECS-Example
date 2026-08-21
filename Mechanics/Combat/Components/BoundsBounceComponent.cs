namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Reflect an entity's velocity from configured world bounds a limited number of times.</summary>
    public struct BoundsBounceComponent
    {
        public int RemainingBounces;
        public float Restitution;
        public BoundsBounceComponent(int remainingBounces, float restitution = 1f)
        { RemainingBounces = remainingBounces; Restitution = restitution; }
    }
}
