using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Translates the pilot's round-upgrade ranks into the shared projectile-modifier components
    /// (Mechanics/Combat ProjectileModifierComponents) when Vector spawns player shots. All tuning lives here.
    /// Effects are read from ArenaUpgradeRanksComponent at fire time, so applying or removing a rank needs no extra bookkeeping.
    /// </summary>
    public static class ArenaShotUpgrades
    {
        /// <summary>Player projectiles alive before split shards start merging (same total damage; see ProjectileSplitSystem.Budget).</summary>
        public const int ProjectileBudget = 240;

        // --- Tuning (index = rank - 1) ---
        public const int SizeStepPerRank = 2;                 // Larger Shots: +2 px hitbox per rank (base 6)
        public const float RangePerRank = .20f;               // Longer Range: +20% lifetime per rank
        internal static readonly float[] CritChance = { .10f, .17f, .25f };
        public const float CritMultiplier = 2f;
        internal static readonly float[] ExecuteThreshold = { .15f, .25f, .35f };
        public const float ExecuteMultiplier = 1.6f;
        internal static readonly float[] KnockbackImpulse = { 180f, 270f, 380f };
        public const float KnockbackDecay = 8f;
        internal static readonly float[] ExplosionRadius = { 40f, 52f, 64f };
        public const float ExplosionDamage = 2f;
        internal static readonly float[] HomingTurnRate = { 1.6f, 2.8f, 4.2f };   // radians per second
        internal static readonly float[] HomingRange = { 190f, 230f, 270f };
        public const float MomentumPerUnit = .002f, MomentumMax = .8f;   // +0.2% per px travelled, up to +80%
        public const float CloseQuartersRange = 130f, CloseQuartersBonus = 1f; // up to 2x at point blank, fading to 1x at 130 px
        public const int LastShotEvery = 8;                   // every 8th discharge is the "last round of the magazine"
        public const float LastShotMultiplier = 3f;
        public const int CrossfireEvery = 5;
        public const float PerfectReloadDelay = .9f, PerfectReloadMultiplier = 2f;
        public const float AftershockMultiplier = 2.5f;
        public const int DashShotCount = 6;
        public const float DashShotDamage = 1.5f, DashShotSpeed = 320f, DashShotLifetime = .55f;
        /// <summary>Empowered discharges (any x2+ trigger bonus) draw two pixels larger so the player can read them.</summary>
        public const int EmpoweredSizeBonus = 2;

        internal readonly struct Discharge
        {
            public readonly float DamageMultiplier;
            public readonly bool Crossfire;
            public bool Empowered => DamageMultiplier >= 2f;
            public Discharge(float damageMultiplier, bool crossfire) { DamageMultiplier = damageMultiplier; Crossfire = crossfire; }
        }

        internal static int Rank(World world, Entity owner, ArenaUpgradeKind kind)
        {
            return owner != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(owner, out var ranks) && ranks.Ranks != null && (int)kind < ranks.Ranks.Length
                ? ranks.Ranks[(int)kind] : 0;
        }

        internal static ArenaShotStateComponent State(World world, Entity owner) =>
            world.TryGetComponent<ArenaShotStateComponent>(owner, out var state) ? state : new ArenaShotStateComponent();

        /// <summary>Advance the pilot's shot clock (Perfect Reload).</summary>
        internal static void Tick(World world, Entity owner, float deltaTime)
        {
            var state = State(world, owner);
            state.TimeSinceShot += deltaTime;
            world.AddComponent(owner, state);
        }

        /// <summary>Count one weapon discharge and work out its trigger bonuses (Last Shot, Perfect Reload, Aftershock, Crossfire).</summary>
        internal static Discharge BeginDischarge(World world, Entity owner)
        {
            var state = State(world, owner);
            state.ShotCounter++;
            float multiplier = 1f;
            if (Rank(world, owner, ArenaUpgradeKind.LastShot) > 0 && state.ShotCounter % LastShotEvery == 0) multiplier *= LastShotMultiplier;
            if (Rank(world, owner, ArenaUpgradeKind.PerfectReload) > 0 && state.TimeSinceShot >= PerfectReloadDelay) multiplier *= PerfectReloadMultiplier;
            if (state.AftershockReady && Rank(world, owner, ArenaUpgradeKind.Aftershock) > 0) multiplier *= AftershockMultiplier;
            state.AftershockReady = false;
            bool crossfire = Rank(world, owner, ArenaUpgradeKind.Crossfire) > 0 && state.ShotCounter % CrossfireEvery == 0;
            state.TimeSinceShot = 0f;
            world.AddComponent(owner, state);
            return new Discharge(multiplier, crossfire);
        }

        internal static void OnAbilityUsed(World world, Entity owner)
        {
            if (Rank(world, owner, ArenaUpgradeKind.Aftershock) <= 0) return;
            var state = State(world, owner);
            state.AftershockReady = true;
            world.AddComponent(owner, state);
        }

        /// <summary>
        /// Burst Shot cadence: the first round of a trigger pull queues BurstCount-1 more, each BurstGap apart;
        /// the last round of the burst returns the weapon's full cooldown.
        /// </summary>
        internal static float AdvanceBurst(ref int remaining, float fullCooldown)
        {
            if (remaining <= 0) remaining = ArenaLoadouts.BurstCount - 1;
            else remaining--;
            return remaining > 0 ? ArenaLoadouts.BurstGap : fullCooldown;
        }

        /// <summary>Adds the pilot's projectile modifiers (and weapon-intrinsic ones such as Splitter) to a freshly spawned player shot.</summary>
        internal static void ApplyToProjectile(World world, Entity owner, Entity projectile, ArenaLoadoutWeapon weapon, bool empowered)
        {
            if (projectile == null) return;
            int size = Rank(world, owner, ArenaUpgradeKind.LargerShots) * SizeStepPerRank + (empowered ? EmpoweredSizeBonus : 0);
            if (size > 0) Resize(world, projectile, 6 + size);

            int range = Rank(world, owner, ArenaUpgradeKind.LongerRange);
            if (range > 0) ScaleLifetime(world, projectile, 1f + range * RangePerRank);

            int bounce = Rank(world, owner, ArenaUpgradeKind.BouncingShots);
            if (bounce > 0)
            {
                int existing = world.TryGetComponent<BoundsBounceComponent>(projectile, out var current) ? current.RemainingBounces : 0;
                world.AddComponent(projectile, new BoundsBounceComponent(existing + bounce));
            }

            int crit = Rank(world, owner, ArenaUpgradeKind.CriticalShot);
            if (crit > 0) world.AddComponent(projectile, new CriticalHitComponent(CritChance[crit - 1], CritMultiplier));

            int execute = Rank(world, owner, ArenaUpgradeKind.Execution);
            if (execute > 0) world.AddComponent(projectile, new ExecuteBonusComponent(ExecuteThreshold[execute - 1], ExecuteMultiplier));

            bool momentum = Rank(world, owner, ArenaUpgradeKind.Momentum) > 0;
            bool closeQuarters = Rank(world, owner, ArenaUpgradeKind.CloseQuarters) > 0;
            if (momentum || closeQuarters)
                world.AddComponent(projectile, new TravelDamageComponent(momentum ? MomentumPerUnit : 0f, momentum ? MomentumMax : 0f,
                    closeQuarters ? CloseQuartersRange : 0f, closeQuarters ? CloseQuartersBonus : 0f));

            int knockback = Rank(world, owner, ArenaUpgradeKind.Knockback);
            if (knockback > 0) world.AddComponent(projectile, new HitKnockbackComponent(KnockbackImpulse[knockback - 1], KnockbackDecay));

            int explosive = Rank(world, owner, ArenaUpgradeKind.ExplosiveShots);
            if (explosive > 0) world.AddComponent(projectile, new ExplodeOnKillComponent(ExplosionRadius[explosive - 1], ExplosionDamage, Faction.Enemy));

            int homing = Rank(world, owner, ArenaUpgradeKind.HomingShots);
            if (homing > 0) world.AddComponent(projectile, new HomingComponent(HomingTurnRate[homing - 1], HomingRange[homing - 1], Faction.Enemy));

            var split = SplitFor(weapon, Rank(world, owner, ArenaUpgradeKind.SplittingShots));
            if (split.Count > 0) world.AddComponent(projectile, split);

            // Evolutions last: the components they set replace the base upgrade's (ArenaEvolutions table).
            ArenaEvolutionRules.ApplyToShot(world, owner, projectile);
        }

        /// <summary>Splitter's intrinsic burst merged with the Splitting Shots upgrade (Lv1: 2 shards at 35%, Lv2: 2 at 50%, Lv3: 3 at 50%).</summary>
        internal static SplitOnHitComponent SplitFor(ArenaLoadoutWeapon weapon, int splittingRank)
        {
            SplitOnHitComponent split = default;
            if (splittingRank > 0)
                split = new SplitOnHitComponent(splittingRank >= 3 ? 3 : 2, splittingRank >= 3 ? .42f : .5f, splittingRank >= 2 ? .5f : .35f);
            if (weapon == ArenaLoadoutWeapon.Splitter)
            {
                var intrinsic = new SplitOnHitComponent(3, .42f, .45f, splitOnExpire: true);
                if (split.Count > 0) { intrinsic.Count += 1; intrinsic.AngleStep = .34f; intrinsic.DamageMultiplier = Math.Max(intrinsic.DamageMultiplier, split.DamageMultiplier); }
                split = intrinsic;
            }
            return split;
        }

        /// <summary>Dash Shot: a ring of bolts thrown out from where the dash starts.</summary>
        internal static void FireDashShot(World world, Entity owner, Vector2 center, Vector2 dashDirection)
        {
            if (Rank(world, owner, ArenaUpgradeKind.DashShot) <= 0) return;
            bool nova = ArenaEvolutionRules.Has(world, owner, ArenaEvolutionKind.NovaDash);
            int count = nova ? ArenaEvolutionTuning.NovaDashBolts : DashShotCount;
            float start = MathF.Atan2(dashDirection.Y, dashDirection.X) + MathF.PI / count;
            for (int i = 0; i < count; i++)
            {
                float angle = start + i * MathF.Tau / count;
                var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                if (!nova)
                {
                    ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, ArenaWorld.SpawnProjectile(world, center, direction, true, Color.White, DashShotDamage, DashShotSpeed, 0, DashShotLifetime), "DashShot");
                    continue;
                }
                // NOVA DASH: twice the bolts, harder, longer, piercing and seeking in every direction.
                var bolt = ArenaWorld.SpawnProjectile(world, center, direction, true, ArenaEvolutionTuning.Accent, ArenaEvolutionTuning.NovaDashDamage,
                    ArenaEvolutionTuning.NovaDashSpeed, ArenaEvolutionTuning.NovaDashPierce, ArenaEvolutionTuning.NovaDashLifetime);
                if (bolt != null) world.AddComponent(bolt, new HomingComponent(ArenaEvolutionTuning.NovaDashTurnRate, ArenaEvolutionTuning.NovaDashRange, Faction.Enemy, -1f));
                ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, bolt, "NovaDash");
            }
        }

        /// <summary>Vector's factory for ProjectileSplitSystem: small, short-lived shards that skip the target that split them.</summary>
        internal static Entity SpawnSplitChild(World world, ProjectileSplitRequestComponent request, Vector2 direction, float damage)
        {
            float speed = request.Speed > 10f ? request.Speed * .9f : 300f;
            var child = ArenaWorld.SpawnProjectile(world, request.Position, direction, true, Color.White, damage, speed, 0, .5f);
            if (child == null) return null;
            ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Tag(world, child, "Split");
            Resize(world, child, 4);
            if (request.IgnoreTargetId >= 0 && world.TryGetComponent<ArenaProjectileComponent>(child, out var arena))
                arena.HitEntityIds.Add(request.IgnoreTargetId);
            return child;
        }

        internal static void Resize(World world, Entity projectile, int size)
        {
            if (!world.TryGetComponent<ColliderComponent>(projectile, out var collider) || !world.TryGetComponent<PositionComponent>(projectile, out var position)) return;
            float delta = (collider.Bounds.Width - size) * .5f;
            position.Value += new Vector2(delta, delta);
            collider.Bounds = new Rectangle(0, 0, size, size);
            world.AddComponent(projectile, collider);
            world.AddComponent(projectile, position);
        }

        private static void ScaleLifetime(World world, Entity projectile, float scale)
        {
            if (world.TryGetComponent<ArenaProjectileComponent>(projectile, out var arena)) { arena.Lifetime *= scale; world.AddComponent(projectile, arena); }
            if (world.TryGetComponent<ProjectileComponent>(projectile, out var shared)) { shared.Lifetime *= scale; world.AddComponent(projectile, shared); }
        }
    }
}
