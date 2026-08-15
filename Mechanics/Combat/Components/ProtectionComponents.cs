using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    public struct TimedDamageModifierComponent
    {
        public float Multiplier, Remaining;
        public TimedDamageModifierComponent(float multiplier, float remaining) { Multiplier = multiplier; Remaining = remaining; }
    }

    public struct NearbyAllyProtectionComponent
    {
        public float Range, Duration, Multiplier;
        public int ProtectedEntityId;
        public Faction AllyFaction;
        public NearbyAllyProtectionComponent(float range, float duration, float multiplier, Faction allyFaction)
        { Range = range; Duration = duration; Multiplier = multiplier; AllyFaction = allyFaction; ProtectedEntityId = -1; }
    }

    /// <summary>Applies a temporary modifier to every nearby friendly entity, useful for readable support-zone enemies.</summary>
    public struct AreaAllyProtectionComponent
    {
        public float Radius, Duration, Multiplier;
        public Faction AllyFaction;
        public AreaAllyProtectionComponent(float radius, float duration, float multiplier, Faction allyFaction)
        { Radius = radius; Duration = duration; Multiplier = multiplier; AllyFaction = allyFaction; }
    }
}
