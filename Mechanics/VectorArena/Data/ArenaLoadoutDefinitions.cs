using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Content-owned weapon recipes. ArenaWeaponSystem only consumes these values and emits reusable combat components.</summary>
    public readonly struct ArenaWeaponDefinition
    {
        public readonly string Name, Description;
        public readonly float Cooldown, Damage, Speed, Lifetime;
        public readonly int Projectiles, Pierces;
        public readonly float Spread;
        public readonly Color Color;
        public readonly bool IsRay;
        public ArenaWeaponDefinition(string name, string description, float cooldown, float damage, float speed, float lifetime, int projectiles, float spread, int pierces, Color color, bool isRay = false)
        { Name = name; Description = description; Cooldown = cooldown; Damage = damage; Speed = speed; Lifetime = lifetime; Projectiles = projectiles; Spread = spread; Pierces = pierces; Color = color; IsRay = isRay; }
    }

    public readonly struct ArenaAbilityDefinition
    {
        public readonly string Name, Description;
        public readonly float Cooldown;
        public ArenaAbilityDefinition(string name, string description, float cooldown) { Name = name; Description = description; Cooldown = cooldown; }
    }

    public static class ArenaLoadouts
    {
        public static ArenaWeaponDefinition Weapon(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot => new("SINGLE SHOT", "Accurate rapid bolts.", .20f, 2f, 360f, 2.9f, 1, 0f, 0, Color.White),
            ArenaLoadoutWeapon.SpreadShot => new("SPREAD SHOT", "Three short-range rounds in a broad cone.", .60f, 1.25f, 275f, .82f, 3, .18f, 0, new Color(176, 239, 213)),
            ArenaLoadoutWeapon.RayGun => new("RAY GUN", "A quick, broad mid-range energy beam.", .72f, 4f, 0f, .14f, 1, 0f, 0, new Color(244, 219, 145), true),
            ArenaLoadoutWeapon.Piercer => new("PIERCER", "Slow, narrow shots that pass through several enemies.", .68f, 5f, 255f, 3.6f, 1, 0f, 3, new Color(146, 218, 246)),
            ArenaLoadoutWeapon.Pulse => new("PULSE", "An expanding close-range wave for crowded escapes.", .92f, 4f, 0f, .42f, 1, 0f, 0, new Color(205, 164, 245)),
            ArenaLoadoutWeapon.Ricochet => new("RICOCHET", "Hard bolts built to rebound around the arena.", .52f, 3f, 330f, 3.8f, 1, 0f, 2, new Color(255, 177, 98)),
            ArenaLoadoutWeapon.MineLayer => new("MINE LAYER", "Deploy slow armed charges into enemy paths.", .78f, 5f, 110f, 3.2f, 1, 0f, 0, new Color(255, 123, 140)),
            ArenaLoadoutWeapon.ArcGun => new("ARC GUN", "One seeking bolt that forks through a nearby pack.", .48f, 3.1f, 355f, 2.3f, 1, 0f, 1, new Color(113, 220, 246)),
            ArenaLoadoutWeapon.Lance => new("LANCE", "A long, narrow piercing beam with deliberate cadence.", 1.35f, 8f, 0f, .22f, 1, 0f, 0, new Color(245, 232, 175), true),
            ArenaLoadoutWeapon.Boomerang => new("BOOMERANG", "A heavy curved shot that returns through targets.", .82f, 4f, 285f, 2.6f, 1, 0f, 3, new Color(150, 239, 190)),
            ArenaLoadoutWeapon.OrbitShot => new("ORBIT SHOT", "A compact pair of close defensive orbiters.", .95f, 3f, 195f, 3.1f, 2, .28f, 2, new Color(198, 158, 246)),
            // Cooldown is the pause after a full 3-round burst; the rounds inside a burst are BurstGap apart.
            ArenaLoadoutWeapon.BurstShot => new("BURST SHOT", "Each trigger pull fires three quick rounds, then a short pause.", .50f, 1.6f, 400f, 2.4f, 1, 0f, 0, new Color(255, 214, 120)),
            ArenaLoadoutWeapon.Splitter => new("SPLITTER", "A heavy round that bursts into three shards on impact or at the end of its range.", .58f, 2.6f, 320f, 1.05f, 1, 0f, 0, new Color(132, 236, 168)),
            _ => Weapon(ArenaLoadoutWeapon.SingleShot)
        };

        /// <summary>Rounds per Burst Shot trigger pull, and the gap between them.</summary>
        public const int BurstCount = 3;
        public const float BurstGap = .07f;

        public static ArenaAbilityDefinition Ability(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new("BOMB", "Detonates a close-range area blast.", 8f),
            ArenaLoadoutAbility.Freeze => new("FREEZE", "Stops hostile movement and attacks briefly.", 11f),
            ArenaLoadoutAbility.Shield => new("SHIELD", "Blocks all damage for a short time.", 13f),
            ArenaLoadoutAbility.BlackHole => new("BLACK HOLE", "Pulls enemies into a temporary gravity well.", 12f),
            ArenaLoadoutAbility.Blink => new("BLINK", "Instantly relocates toward your aim direction.", 5f),
            ArenaLoadoutAbility.DashBurst => new("DASH BURST", "Dash through danger with brief invulnerability; the departure point detonates.", 7f),
            ArenaLoadoutAbility.PhaseDash => new("PHASE DASH", "A long, fast directional phase with extended invulnerability.", 7f),
            ArenaLoadoutAbility.Overdrive => new("OVERDRIVE", "Temporarily accelerates every weapon system.", 14f),
            ArenaLoadoutAbility.Repulse => new("REPULSE", "A powerful close shockwave that throws enemies clear.", 6.5f),
            ArenaLoadoutAbility.Decoy => new("DECOY", "Deploy a temporary false target that draws pressure.", 12f),
            ArenaLoadoutAbility.TimeSlow => new("TIME SLOW", "Briefly slows hostile movement and attacks.", 15f),
            ArenaLoadoutAbility.Drone => new("DRONE", "Deploy an orbiting automatic defense drone.", 16f),
            ArenaLoadoutAbility.MissileBarrage => new("MISSILE BARRAGE", "Launch a heavy converging volley toward your aim.", 11f),
            _ => Ability(ArenaLoadoutAbility.Bomb)
        };
    }
}

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Numbers behind each ability (ArenaWeaponSystem applies them; the Codex shows them).</summary>
    public static class ArenaAbilityTuning
    {
        public const int BombBlasts = 5;
        public const float BombRadius = 76f, BombCoreDamage = 10f, BombOuterDamage = 3f;
        public const float ShieldSeconds = 3.2f;
        public const float BlackHoleSeconds = 5f, BlackHoleRadius = 220f, BlackHolePull = 285f;
        public const float BlinkDistance = 112f, BlinkInvulnerable = .18f;
        public const float DashBurstInvulnerable = .38f, DashBurstRadius = 92f, DashBurstDamage = 12f;
        public const float PhaseDashInvulnerable = .88f;
        /// <summary>Overdrive multiplies weapon cooldowns by this (.58 = 72% faster fire) for its duration.</summary>
        public const float OverdriveSeconds = 5f, OverdriveCooldownScale = .58f;
        public const float RepulseRadius = 245f, RepulseStrength = 780f;
        public const float DecoySeconds = 5.5f;
        public const float TimeSlowLockSeconds = 2.8f;
        /// <summary>Missiles each side of the aim line (2 x side + 1 in all).</summary>
        public const int MissileSide = 3;
        public const float DroneSeconds = 8f, DroneInterval = .45f, DroneRange = 240f, DroneDamage = 2f;
    }
}
