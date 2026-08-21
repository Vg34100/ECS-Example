using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Timed radial pull with tangential drift, suitable for black holes, whirlpools, or tractor fields.</summary>
    public struct VortexForceComponent
    {
        public float Remaining, Radius, PullStrength, CoreRadius;
        public Faction TargetFaction;
        public VortexForceComponent(float remaining, float radius, float pullStrength, Faction targetFaction, float coreRadius = 18f)
        { Remaining = remaining; Radius = radius; PullStrength = pullStrength; TargetFaction = targetFaction; CoreRadius = coreRadius; }
    }
}
