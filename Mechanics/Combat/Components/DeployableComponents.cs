using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Marks an area attack as visible; the host renderer decides how the pulse is drawn.</summary>
    public struct AreaEffectVisualComponent { }

    /// <summary>A delayed proximity charge. Rendering and detonation presentation belong to the host game.</summary>
    public struct TimedProximityChargeComponent
    {
        public float ArmRemaining, Remaining, TriggerRadius, Damage, EffectLifetime;
        public Faction TargetFaction;
        public TimedProximityChargeComponent(float armTime, float lifetime, float triggerRadius, float damage, Faction targetFaction, float effectLifetime = .22f)
        { ArmRemaining = armTime; Remaining = lifetime; TriggerRadius = triggerRadius; Damage = damage; TargetFaction = targetFaction; EffectLifetime = effectLifetime; }
    }

    /// <summary>A short-lived owner-relative companion which emits generic projectile requests at a faction.</summary>
    public struct OwnerAutoFireComponent
    {
        public int OwnerId;
        public float Remaining, FireCooldown, FireInterval, Range, Damage, Speed;
        public Vector2 Offset;
        public Faction TargetFaction, OwnerFaction;
        public OwnerAutoFireComponent(int ownerId, float lifetime, float interval, float range, float damage, float speed, Faction targetFaction, Faction ownerFaction, Vector2 offset)
        { OwnerId = ownerId; Remaining = lifetime; FireCooldown = .15f; FireInterval = interval; Range = range; Damage = damage; Speed = speed; TargetFaction = targetFaction; OwnerFaction = ownerFaction; Offset = offset; }
    }
}
