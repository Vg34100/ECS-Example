using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;

namespace ECS_Base.Mechanics.Combat.Components
{
    // Opt-in projectile modifiers. A prototype adds any mix of these to a projectile when it spawns it;
    // CombatSystem (through ProjectileHitModifiers) and the small systems below resolve them generically.

    /// <summary>Chance per hit to multiply the projectile's damage.</summary>
    public struct CriticalHitComponent
    {
        public float Chance;
        public float Multiplier;
        public CriticalHitComponent(float chance, float multiplier = 2f) { Chance = chance; Multiplier = multiplier; }
    }

    /// <summary>Extra damage against targets at or below a fraction of their max health.</summary>
    public struct ExecuteBonusComponent
    {
        public float HealthThreshold;
        public float Multiplier;
        public ExecuteBonusComponent(float healthThreshold, float multiplier) { HealthThreshold = healthThreshold; Multiplier = multiplier; }
    }

    /// <summary>
    /// Damage that scales with how far the projectile has travelled (tracked by <c>ProjectileTravelSystem</c>).
    /// Far: +FarBonusPerUnit per unit travelled, capped at FarBonusMax. Near: up to +NearBonus at point blank, fading out by NearRange.
    /// </summary>
    public struct TravelDamageComponent
    {
        public float Traveled;
        public Vector2 LastPosition;
        public bool HasLastPosition;
        public float FarBonusPerUnit;
        public float FarBonusMax;
        public float NearRange;
        public float NearBonus;

        public TravelDamageComponent(float farBonusPerUnit, float farBonusMax, float nearRange, float nearBonus)
        {
            Traveled = 0f; LastPosition = Vector2.Zero; HasLastPosition = false;
            FarBonusPerUnit = farBonusPerUnit; FarBonusMax = farBonusMax; NearRange = nearRange; NearBonus = nearBonus;
        }

        public readonly float Multiplier
        {
            get
            {
                float far = MathHelper.Min(FarBonusMax, Traveled * FarBonusPerUnit);
                float near = NearRange > 0f ? NearBonus * MathHelper.Clamp(1f - Traveled / NearRange, 0f, 1f) : 0f;
                return 1f + MathHelper.Max(0f, far) + MathHelper.Max(0f, near);
            }
        }
    }

    /// <summary>Pushes the hit target along the projectile's travel direction.</summary>
    public struct HitKnockbackComponent
    {
        public float Impulse;
        public float Decay;
        public HitKnockbackComponent(float impulse, float decay = 7f) { Impulse = impulse; Decay = decay; }
    }

    /// <summary>When this projectile's hit kills the target, a small area blast goes off at the target.</summary>
    public struct ExplodeOnKillComponent
    {
        public float Radius;
        public float Damage;
        public Faction TargetFaction;
        public ExplodeOnKillComponent(float radius, float damage, Faction targetFaction) { Radius = radius; Damage = damage; TargetFaction = targetFaction; }
    }

    /// <summary>
    /// Splits into <see cref="Count"/> weaker child shots fanned around the travel direction when it hits a target
    /// (and, with SplitOnExpire, when its lifetime runs out). Children are spawned by <c>ProjectileSplitSystem</c>.
    /// </summary>
    public struct SplitOnHitComponent
    {
        public int Count;
        public float AngleStep;
        public float DamageMultiplier;
        public bool SplitOnExpire;
        /// <summary>How many split generations remain; children of a 2-generation shot split once more.</summary>
        public int Generations;

        public SplitOnHitComponent(int count, float angleStep, float damageMultiplier, bool splitOnExpire = false, int generations = 1)
        { Count = count; AngleStep = angleStep; DamageMultiplier = damageMultiplier; SplitOnExpire = splitOnExpire; Generations = generations; }
    }

    /// <summary>One pending split (a short-lived event entity), consumed by <c>ProjectileSplitSystem</c>.</summary>
    public struct ProjectileSplitRequestComponent
    {
        public Vector2 Position;
        public Vector2 Direction;
        public float Speed;
        public float ParentDamage;
        public SplitOnHitComponent Split;
        /// <summary>Entity id the children must not hit again immediately (the target that caused the split), or -1.</summary>
        public int IgnoreTargetId;

        public ProjectileSplitRequestComponent(Vector2 position, Vector2 direction, float speed, float parentDamage, SplitOnHitComponent split, int ignoreTargetId)
        { Position = position; Direction = direction; Speed = speed; ParentDamage = parentDamage; Split = split; IgnoreTargetId = ignoreTargetId; }
    }

    /// <summary>Steers the velocity toward the nearest live target of a faction, at most TurnRate radians per second.</summary>
    public struct HomingComponent
    {
        public float TurnRate;
        public float Range;
        public Faction TargetFaction;
        public HomingComponent(float turnRate, float range, Faction targetFaction) { TurnRate = turnRate; Range = range; TargetFaction = targetFaction; }
    }
}
