using System;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The round upgrades added by vr2-upgrades (2026-12-27): numbers, the effects other systems ask about (damage, fire
    /// rate, REWRITE, pickups, score, CORE) and the stat changes when a rank is gained or lost. The cards' names and text
    /// live with the others in <see cref="ArenaProgressionSystem"/>.
    /// Repeatable cards (REPAIR, BOUNTY, DIVIDEND and the OVERCLOCK cards) have no rank cap: REPAIR is offered whenever the
    /// hull is damaged; the others fill level-ups once fewer than three capped cards are left, so a full build still
    /// gets something every level.
    /// </summary>
    [Flags]
    public enum ArenaUpgradeFlags { None = 0, Repeatable = 1, Overclock = 2 }

    public static class ArenaRoundUpgrades
    {
        // ---- tuning (index = rank - 1) ----
        internal static readonly float[] DeflectorInterval = { 20f, 15f, 11f };
        public const float DeflectorBlockInvulnerable = .6f;
        public const float ReflectDashRadius = 34f;
        public const float UplinkChannelPerRank = .2f;           // channel time x (1 - 0.2 x rank)
        public const float LoyaltyLifePerRank = .3f, LoyaltyHealthPerRank = .25f;
        public const float SidearmCooldownPerRank = .12f;
        public const float SurgeSeconds = 4f, SurgeCooldownScale = 1f / 1.5f; // +50% fire rate
        public const float GlassCannonDamage = 1.4f, GlassCannonHull = 3f, GlassCannonMinHull = 3f;
        public const float HeavyDamagePerRank = .25f, HeavyCooldownPerRank = .08f;
        public const float RedlineMaxBonus = .6f;
        public const float SalvageRangePerRank = 60f;
        public const float HullPerRank = 1f;                     // REINFORCED HULL: +1 max hull per rank (filled)
        public const float RepairAmount = 1f;
        public const float BountyScore = .04f, DividendCore = .03f;
        // OVERCLOCK (no cap except PLATING): small stacking boosts once the capped pool is used up.
        public const float OverclockDamageStep = .03f, OverclockCycleStep = .975f, OverclockThrustStep = 15f, OverclockPlatingHull = 1f;
        public const int OverclockPlatingMax = 4;
        /// <summary>Offer weight of a repeatable card when it competes with normal cards (REPAIR while damaged).</summary>
        public const double RepeatableWeight = .3;

        /// <summary>The card table's flags: which cards repeat and which are OVERCLOCK cards.</summary>
        public static ArenaUpgradeFlags Flags(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.Repair or ArenaUpgradeKind.Bounty or ArenaUpgradeKind.Dividend => ArenaUpgradeFlags.Repeatable,
            ArenaUpgradeKind.OverclockDamage or ArenaUpgradeKind.OverclockCycle or ArenaUpgradeKind.OverclockThrust => ArenaUpgradeFlags.Repeatable | ArenaUpgradeFlags.Overclock,
            ArenaUpgradeKind.OverclockPlating => ArenaUpgradeFlags.Overclock, // capped at OverclockPlatingMax picks
            _ => ArenaUpgradeFlags.None,
        };

        /// <summary>No rank cap: the card can be taken again and again.</summary>
        public static bool IsRepeatable(ArenaUpgradeKind upgrade) => (Flags(upgrade) & ArenaUpgradeFlags.Repeatable) != 0;
        /// <summary>An OVERCLOCK card (offered only once fewer than three capped cards are left).</summary>
        public static bool IsOverclock(ArenaUpgradeKind upgrade) => (Flags(upgrade) & ArenaUpgradeFlags.Overclock) != 0;
        /// <summary>Not part of the normal build pool (repeatable or OVERCLOCK).</summary>
        public static bool IsExtra(ArenaUpgradeKind upgrade) => Flags(upgrade) != ArenaUpgradeFlags.None;

        /// <summary>Cards outside the normal pool, in offer order: REPAIR, then the fillers (OVERCLOCK, BOUNTY, DIVIDEND).</summary>
        public static readonly ArenaUpgradeKind[] Extras =
        {
            ArenaUpgradeKind.Repair, ArenaUpgradeKind.OverclockDamage, ArenaUpgradeKind.OverclockCycle, ArenaUpgradeKind.OverclockThrust,
            ArenaUpgradeKind.OverclockPlating, ArenaUpgradeKind.Bounty, ArenaUpgradeKind.Dividend,
        };

        /// <summary>A repeatable card does something now (REPAIR: only below max hull; DIVIDEND: only when the run pays CORE).</summary>
        public static bool RepeatableUseful(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            if (upgrade == ArenaUpgradeKind.Repair)
                return player != null && world.TryGetComponent<StatsComponent>(player, out var stats) && stats.Health < stats.MaxHealth;
            if (upgrade == ArenaUpgradeKind.Dividend) return !ArenaVoltageRun.IsUnranked(world);
            if (upgrade == ArenaUpgradeKind.OverclockPlating) return Rank(world, player, upgrade) < OverclockPlatingMax;
            return true;
        }

        internal static int Rank(World world, Entity owner, ArenaUpgradeKind kind) => ArenaShotUpgrades.Rank(world, owner, kind);

        internal static Entity Player(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaUpgradeRanksComponent>()) return player;
            return null;
        }

        // ---- effects other systems ask about ----

        /// <summary>Damage multiplier on everything the pilot's weapons fire (HEAVY ROUNDS, GLASS CANNON, REDLINE, OVERCLOCK DAMAGE).</summary>
        public static float DamageScale(World world, Entity owner)
        {
            if (owner == null || !world.HasComponent<ArenaUpgradeRanksComponent>(owner)) return 1f;
            float scale = 1f + HeavyDamagePerRank * Rank(world, owner, ArenaUpgradeKind.HeavyRounds);
            if (Rank(world, owner, ArenaUpgradeKind.GlassCannon) > 0) scale *= GlassCannonDamage;
            if (Rank(world, owner, ArenaUpgradeKind.Redline) > 0 && world.TryGetComponent<StatsComponent>(owner, out var stats) && stats.MaxHealth > 1f)
                scale *= 1f + RedlineMaxBonus * Math.Clamp((stats.MaxHealth - stats.Health) / (stats.MaxHealth - 1f), 0f, 1f);
            scale *= 1f + OverclockDamageStep * Rank(world, owner, ArenaUpgradeKind.OverclockDamage);
            return scale;
        }

        /// <summary>Primary weapon cooldown multiplier (HEAVY ROUNDS slower, SURGE faster).</summary>
        public static float PrimaryCooldownScale(World world, Entity owner) =>
            (1f + HeavyCooldownPerRank * Rank(world, owner, ArenaUpgradeKind.HeavyRounds)) * SurgeScale(world, owner) * CycleScale(world, owner);

        /// <summary>Secondary weapon cooldown multiplier (SIDEARM, SURGE).</summary>
        public static float SecondaryCooldownScale(World world, Entity owner) =>
            Math.Max(.4f, 1f - SidearmCooldownPerRank * Rank(world, owner, ArenaUpgradeKind.Sidearm)) * SurgeScale(world, owner) * CycleScale(world, owner);

        /// <summary>OVERCLOCK CYCLE: x0.975 cooldown per pick, never below half.</summary>
        private static float CycleScale(World world, Entity owner) =>
            Math.Max(.5f, MathF.Pow(OverclockCycleStep, Rank(world, owner, ArenaUpgradeKind.OverclockCycle)));

        private static float SurgeScale(World world, Entity owner) =>
            owner != null && world.TryGetComponent<ArenaShotStateComponent>(owner, out var state) && state.SurgeRemaining > 0f ? SurgeCooldownScale : 1f;

        /// <summary>REWRITE channel time multiplier (UPLINK).</summary>
        public static float ChannelScale(World world) =>
            Math.Max(.3f, 1f - UplinkChannelPerRank * Rank(world, Player(world), ArenaUpgradeKind.Uplink));

        /// <summary>How much longer allies last (LOYALTY).</summary>
        public static float AllyLifeScale(World world) => 1f + LoyaltyLifePerRank * Rank(world, Player(world), ArenaUpgradeKind.Loyalty);

        /// <summary>How much tougher allies are rebuilt (LOYALTY).</summary>
        public static float AllyHealthScale(World world) => 1f + LoyaltyHealthPerRank * Rank(world, Player(world), ArenaUpgradeKind.Loyalty);

        /// <summary>Extra XP pickup magnet range (SALVAGE).</summary>
        public static float SalvageRange(World world, Entity player) => SalvageRangePerRank * Rank(world, player, ArenaUpgradeKind.Salvage);

        /// <summary>Score multiplier from BOUNTY picks.</summary>
        public static float ScoreScale(World world) => 1f + BountyScore * Rank(world, Player(world), ArenaUpgradeKind.Bounty);

        /// <summary>CORE multiplier from DIVIDEND picks.</summary>
        public static float CoreScale(World world) => 1f + DividendCore * Rank(world, Player(world), ArenaUpgradeKind.Dividend);

        // ---- gaining / losing a rank ----

        /// <summary>Stat changes when <paramref name="upgrade"/> reaches <paramref name="rank"/> (already counted).</summary>
        internal static void OnGained(World world, Entity player, ArenaUpgradeKind upgrade, int rank)
        {
            switch (upgrade)
            {
                case ArenaUpgradeKind.ReinforcedHull:
                    ChangeHull(world, player, HullPerRank, fill: true);
                    break;
                case ArenaUpgradeKind.Repair:
                    if (world.TryGetComponent<StatsComponent>(player, out var stats))
                    {
                        stats.Health = Math.Min(stats.MaxHealth, stats.Health + RepairAmount * ArenaVoltageRun.Stat(world, ArenaVoltageStats.HealScale, 1f));
                        world.AddComponent(player, stats);
                    }
                    break;
                case ArenaUpgradeKind.GlassCannon:
                    ChangeHull(world, player, -GlassCannonHull, fill: false);
                    break;
                case ArenaUpgradeKind.OverclockPlating:
                    ChangeHull(world, player, OverclockPlatingHull, fill: true);
                    break;
                case ArenaUpgradeKind.OverclockThrust:
                    if (world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon)) { weapon.ProjectileSpeedBonus += OverclockThrustStep; world.AddComponent(player, weapon); }
                    break;
                case ArenaUpgradeKind.Deflector:
                    SetDeflector(world, player, rank);
                    break;
                case ArenaUpgradeKind.ReflectDash:
                    world.AddComponent(player, new ProjectileReflectorComponent(ReflectDashRadius));
                    break;
            }
        }

        /// <summary>Undoes <see cref="OnGained"/> (sandbox): <paramref name="rank"/> is the rank left.</summary>
        internal static void OnLost(World world, Entity player, ArenaUpgradeKind upgrade, int rank)
        {
            switch (upgrade)
            {
                case ArenaUpgradeKind.ReinforcedHull: ChangeHull(world, player, -HullPerRank, fill: false); break;
                case ArenaUpgradeKind.GlassCannon: ChangeHull(world, player, GlassCannonHull, fill: false); break;
                case ArenaUpgradeKind.OverclockPlating: ChangeHull(world, player, -OverclockPlatingHull, fill: false); break;
                case ArenaUpgradeKind.OverclockThrust:
                    if (world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon)) { weapon.ProjectileSpeedBonus = Math.Max(0f, weapon.ProjectileSpeedBonus - OverclockThrustStep); world.AddComponent(player, weapon); }
                    break;
                case ArenaUpgradeKind.Deflector: SetDeflector(world, player, rank); break;
                case ArenaUpgradeKind.ReflectDash:
                    if (rank <= 0) world.RemoveComponent<ProjectileReflectorComponent>(player);
                    break;
            }
        }

        private static void ChangeHull(World world, Entity player, float delta, bool fill)
        {
            if (!world.TryGetComponent<StatsComponent>(player, out var stats)) return;
            float before = stats.MaxHealth;
            stats.MaxHealth = Math.Max(delta < 0f ? Math.Min(before, GlassCannonMinHull) : 1f, before + delta);
            float gained = stats.MaxHealth - before;
            if (fill && gained > 0f) stats.Health += gained;
            stats.Health = Math.Min(stats.Health, stats.MaxHealth);
            world.AddComponent(player, stats);
        }

        /// <summary>DEFLECTOR at <paramref name="rank"/> (0 = none). AEGIS holds two shields.</summary>
        internal static void SetDeflector(World world, Entity player, int rank)
        {
            if (!world.TryGetComponent<StatsComponent>(player, out var stats)) return;
            if (rank <= 0)
            {
                world.RemoveComponent<HitShieldRechargeComponent>(player);
                stats.HitShields = 0;
                world.AddComponent(player, stats);
                return;
            }
            int max = ArenaEvolutionRules.Has(world, player, ArenaEvolutionKind.Aegis) ? ArenaEvolutionTuning.AegisShields : 1;
            float interval = DeflectorInterval[Math.Clamp(rank, 1, 3) - 1];
            var recharge = world.TryGetComponent<HitShieldRechargeComponent>(player, out var existing) ? existing
                : new HitShieldRechargeComponent(max, interval, DeflectorBlockInvulnerable) { SeenBlocks = stats.ShieldBlocks };
            bool fresh = !world.HasComponent<HitShieldRechargeComponent>(player);
            recharge.Max = max;
            recharge.Interval = interval;
            world.AddComponent(player, recharge);
            if (fresh) { stats.HitShields = Math.Max(stats.HitShields, 1); world.AddComponent(player, stats); }
        }

        /// <summary>The pilot's fixed-step upkeep: SURGE timer.</summary>
        internal static void Tick(World world, Entity owner, float deltaTime)
        {
            if (!world.TryGetComponent<ArenaShotStateComponent>(owner, out var state) || state.SurgeRemaining <= 0f) return;
            state.SurgeRemaining = Math.Max(0f, state.SurgeRemaining - deltaTime);
            world.AddComponent(owner, state);
        }

        /// <summary>The ability was used: SURGE starts.</summary>
        internal static void OnAbilityUsed(World world, Entity owner)
        {
            if (Rank(world, owner, ArenaUpgradeKind.Surge) <= 0) return;
            var state = ArenaShotUpgrades.State(world, owner);
            state.SurgeRemaining = SurgeSeconds;
            world.AddComponent(owner, state);
        }
    }
}
