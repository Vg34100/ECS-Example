using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    public struct TimedTargetedFireComponent
    {
        public float Cooldown;
        public float Interval;
        public float Range;
        public float Damage;
        public float Speed;
        public int SpreadCount;
        public float SpreadAngle;
        public Faction TargetFaction;

        public TimedTargetedFireComponent(float interval, float range, float damage, float speed, Faction targetFaction, int spreadCount = 0, float spreadAngle = 0f)
        { Cooldown = interval; Interval = interval; Range = range; Damage = damage; Speed = speed; TargetFaction = targetFaction; SpreadCount = spreadCount; SpreadAngle = spreadAngle; }
    }

    /// <summary>Prototype adapters decide the visual/projectile implementation; generic AI only emits this intent.</summary>
    public struct ProjectileSpawnRequestComponent
    {
        public Vector2 Direction;
        public float Damage;
        public float Speed;
        public Faction OwnerFaction;
        /// <summary>Seconds the projectile lives; 0 lets the prototype adapter pick its default.</summary>
        public float Lifetime;
        public ProjectileSpawnRequestComponent(Vector2 direction, float damage, float speed, Faction ownerFaction, float lifetime = 0f)
        { Direction = direction; Damage = damage; Speed = speed; OwnerFaction = ownerFaction; Lifetime = lifetime; }
    }
}
