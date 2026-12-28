namespace ECS_Base.Mechanics.Stats.Components
{
    /// <summary>
    /// Core stats component for entities (health, damage, defense, etc.)
    /// </summary>
    public struct StatsComponent
    {
        /// <summary>Current health</summary>
        public float Health;

        /// <summary>Maximum health</summary>
        public float MaxHealth;

        /// <summary>Base attack damage</summary>
        public float Attack;

        /// <summary>Defense/armor value (reduces incoming damage)</summary>
        public float Defense;

        /// <summary>Movement speed multiplier</summary>
        public float Speed;

        /// <summary>Is this entity dead?</summary>
        public bool IsDead;

        /// <summary>Is this entity invulnerable? (takes no damage)</summary>
        public bool IsInvulnerable;

        /// <summary>
        /// Debug / cheat override: takes no damage whatever <see cref="IsInvulnerable"/> says. Kept separate so the
        /// systems that own IsInvulnerable (i-frames, shields) can keep switching it without ending the override.
        /// </summary>
        public bool InvulnerableOverride;

        /// <summary>Hit shields: while above 0, the next damaging hit is blocked (deals nothing) and uses one up.
        /// <see cref="ShieldBlocks"/> counts blocked hits so the owner's systems can react (see HitShieldSystem).</summary>
        public int HitShields;
        public int ShieldBlocks;

        /// <summary>Damage is ignored right now (i-frames, shields or the override).</summary>
        public readonly bool IsProtected => IsInvulnerable || InvulnerableOverride;

        /// <summary>Health percentage (0.0 to 1.0)</summary>
        public readonly float HealthPercentage => MaxHealth > 0 ? Health / MaxHealth : 0f;

        /// <summary>Is health at maximum?</summary>
        public readonly bool IsFullHealth => Health >= MaxHealth;

        /// <summary>Is health critically low? (below 25%)</summary>
        public readonly bool IsCriticalHealth => HealthPercentage < 0.25f;

        public StatsComponent(float maxHealth, float attack = 10f, float defense = 0f, float speed = 1f)
        {
            MaxHealth = maxHealth;
            Health = maxHealth;
            Attack = attack;
            Defense = defense;
            Speed = speed;
            IsDead = false;
            IsInvulnerable = false;
            InvulnerableOverride = false;
        }

        /// <summary>
        /// Take damage and return actual damage dealt (after defense)
        /// </summary>
        public float TakeDamage(float damage)
        {
            if (IsProtected || IsDead)
                return 0f;
            if (HitShields > 0 && damage > 0f)
            {
                HitShields--;
                ShieldBlocks++;
                return 0f;
            }

            // Calculate damage after defense (defense reduces damage by percentage)
            float damageMultiplier = 100f / (100f + Defense);
            float actualDamage = damage * damageMultiplier;

            Health -= actualDamage;

            if (Health <= 0)
            {
                Health = 0;
                IsDead = true;
            }

            return actualDamage;
        }

        /// <summary>
        /// Heal and return actual amount healed
        /// </summary>
        public float Heal(float amount)
        {
            if (IsDead)
                return 0f;

            float oldHealth = Health;
            Health = System.Math.Min(Health + amount, MaxHealth);
            return Health - oldHealth;
        }
    }
}
