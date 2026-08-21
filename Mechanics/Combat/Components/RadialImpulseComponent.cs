using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>One-shot falloff impulse applied to a faction around an entity's position.</summary>
    public struct RadialImpulseComponent
    {
        public float Radius, Strength, Decay;
        public Faction TargetFaction;
        public RadialImpulseComponent(float radius, float strength, float decay, Faction targetFaction)
        { Radius = radius; Strength = strength; Decay = decay; TargetFaction = targetFaction; }
    }
}
