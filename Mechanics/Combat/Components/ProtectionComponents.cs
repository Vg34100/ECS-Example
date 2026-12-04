using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    public struct TimedDamageModifierComponent
    {
        public float Multiplier, Remaining;
        /// <summary>Entity that grants this modifier, or -1. The modifier ends at once when that entity dies or is removed.</summary>
        public int ProviderId;
        public TimedDamageModifierComponent(float multiplier, float remaining, int providerId = -1) { Multiplier = multiplier; Remaining = remaining; ProviderId = providerId; }
    }

    /// <summary>
    /// Applies <see cref="Multiplier"/> to one ally. If the provider also has an EscortAllyComponent, the protected
    /// ally is the escort's ward; otherwise it is the nearest ally that is not itself a protector.
    /// </summary>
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
