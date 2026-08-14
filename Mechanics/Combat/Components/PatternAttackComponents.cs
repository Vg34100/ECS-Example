using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>Emits an evenly-spaced radial projectile pattern at a fixed cadence.</summary>
    public struct TimedRadialFireComponent
    {
        public float Cooldown, Interval, Damage, Speed;
        public int ProjectileCount;
        public Faction OwnerFaction;
        public Vector2 OriginOffset;
        public TimedRadialFireComponent(float interval, int projectileCount, float damage, float speed, Faction ownerFaction, Vector2 originOffset)
        { Cooldown = interval; Interval = interval; ProjectileCount = projectileCount; Damage = damage; Speed = speed; OwnerFaction = ownerFaction; OriginOffset = originOffset; }
    }

    /// <summary>Releases a radial pattern once a selected target enters detonation range, then kills its owner.</summary>
    public struct ProximityDetonationComponent
    {
        public float TriggerDistance, Damage, Speed;
        public int ProjectileCount;
        public Faction TargetFaction, OwnerFaction;
        public Vector2 OriginOffset;
        public ProximityDetonationComponent(float triggerDistance, int projectileCount, float damage, float speed, Faction targetFaction, Faction ownerFaction, Vector2 originOffset)
        { TriggerDistance = triggerDistance; ProjectileCount = projectileCount; Damage = damage; Speed = speed; TargetFaction = targetFaction; OwnerFaction = ownerFaction; OriginOffset = originOffset; }
    }
}
