using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>After a direct projectile hit, immediately damages nearby valid targets in sequence.</summary>
    public struct ChainOnHitComponent
    {
        public int RemainingJumps;
        public float Range, DamageMultiplier;
        public Faction TargetFaction;
        public ChainOnHitComponent(int jumps, float range, float damageMultiplier, Faction targetFaction)
        { RemainingJumps = jumps; Range = range; DamageMultiplier = damageMultiplier; TargetFaction = targetFaction; }
    }

    /// <summary>Generic life timer for temporary actors such as decoys, effects, and summoned allies.</summary>
    public struct ExpireAfterComponent
    {
        public float Remaining;
        public ExpireAfterComponent(float remaining) { Remaining = remaining; }
    }
}
