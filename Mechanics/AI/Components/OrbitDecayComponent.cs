namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>Tightens an <see cref="OrbitTargetComponent"/>'s preferred distance by <see cref="Rate"/> per second down to <see cref="MinDistance"/>.</summary>
    public struct OrbitDecayComponent
    {
        public float Rate;
        public float MinDistance;
        public OrbitDecayComponent(float rate, float minDistance) { Rate = rate; MinDistance = minDistance; }
    }
}
