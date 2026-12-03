using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// Every <see cref="Interval"/> seconds, while it can see its target, the entity casts a
    /// telegraphed line hazard (a beam that charges, then hits) toward it.
    /// </summary>
    public struct TimedLineAttackComponent
    {
        public float Interval;
        public float Cooldown;
        public float Range;
        public float HalfWidth;
        public float Damage;
        public float ChargeTime;
        public float ActiveTime;
        public Faction TargetFaction;
        public bool RequiresLineOfSight;

        public TimedLineAttackComponent(float interval, float range, float halfWidth, float damage, Faction targetFaction,
            float initialCooldown = 0f, float chargeTime = .7f, float activeTime = .22f, bool requiresLineOfSight = true)
        {
            Interval = interval; Cooldown = initialCooldown; Range = range; HalfWidth = halfWidth; Damage = damage;
            TargetFaction = targetFaction; ChargeTime = chargeTime; ActiveTime = activeTime; RequiresLineOfSight = requiresLineOfSight;
        }
    }
}
