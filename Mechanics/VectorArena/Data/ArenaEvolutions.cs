using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Upgrade evolutions (2026-12-13): a round upgrade at max rank plus a matching catalyst (a second upgrade, a weapon
    /// or an ability) is offered once as an EVOLVED level-up card; taking it transforms the base upgrade (its slot is kept).
    /// Arcade and sandbox only: Story keeps firmware. Every evolution works on every ship (ships never touch the loadout).
    /// Rules (offers, grants) live in <c>Systems/ArenaEvolutionRules</c>; this file is the table. Never reorder the enum:
    /// <see cref="ArenaEvolutionsComponent.Mask"/> stores it as bits.
    /// </summary>
    public enum ArenaEvolutionKind { LockOn, ChainReaction, Pinball, Guillotine, Supernova, Hailstorm, Cluster, NovaDash,
        // vr2-upgrades (2026-12-27); append only (bits)
        Aegis, Hivemind, Railgun }

    /// <summary>One way to meet a recipe's second half: an upgrade at a rank, an equipped weapon (either slot) or an ability.</summary>
    public readonly struct ArenaEvolutionCatalyst
    {
        public readonly ArenaUpgradeKind? Upgrade;
        public readonly int MinRank;
        public readonly ArenaLoadoutWeapon? Weapon;
        public readonly ArenaLoadoutAbility? Ability;

        private ArenaEvolutionCatalyst(ArenaUpgradeKind? upgrade, int minRank, ArenaLoadoutWeapon? weapon, ArenaLoadoutAbility? ability)
        { Upgrade = upgrade; MinRank = minRank; Weapon = weapon; Ability = ability; }

        public static ArenaEvolutionCatalyst OfUpgrade(ArenaUpgradeKind upgrade, int minRank = 1) => new(upgrade, Math.Max(1, minRank), null, null);
        public static ArenaEvolutionCatalyst OfWeapon(ArenaLoadoutWeapon weapon) => new(null, 0, weapon, null);
        public static ArenaEvolutionCatalyst OfAbility(ArenaLoadoutAbility ability) => new(null, 0, null, ability);
    }

    /// <summary>One evolution: what it comes from, what it needs, what it does (as text and as code), how it looks.</summary>
    public sealed class ArenaEvolutionDefinition
    {
        public ArenaEvolutionKind Kind { get; init; }
        public string Name { get; init; } = "";
        /// <summary>What it does, one line (card and Codex).</summary>
        public string Text { get; init; } = "";
        /// <summary>The round upgrade it transforms; it must be at max rank.</summary>
        public ArenaUpgradeKind Base { get; init; }
        /// <summary>Any one of these completes the recipe.</summary>
        public ArenaEvolutionCatalyst[] Catalysts { get; init; } = Array.Empty<ArenaEvolutionCatalyst>();
        public UI.Components.UIPreviewShape Halo { get; init; } = UI.Components.UIPreviewShape.Burst;
        /// <summary>
        /// Added to every player shot after the base upgrades (so components it sets replace the base upgrade's). May be null.
        /// (world, owner, projectile)
        /// </summary>
        public Action<World, Entity, Entity> OnShot { get; init; }
        /// <summary>Stat changes when taken (and undone by <see cref="OnLose"/> when the sandbox removes it). May be null.</summary>
        public Action<World, Entity> OnGain { get; init; }
        public Action<World, Entity> OnLose { get; init; }
    }

    /// <summary>Every number an evolution uses (the Codex and the tests read these).</summary>
    public static class ArenaEvolutionTuning
    {
        // LOCK-ON (Homing Shots)
        public const float LockOnTurnRate = 7f, LockOnRange = 420f, LockOnAheadDot = -1f;
        public const int LockOnPierce = 1;
        // CHAIN REACTION (Explosive Shots)
        public const float ChainRadius = 80f, ChainDamage = 3f;
        public const int ChainLinks = 3;
        // PINBALL (Bouncing Shots)
        public const int PinballExtraBounces = 2;
        public const float PinballGainPerBounce = .35f, PinballMaxMultiplier = 3f;
        // GUILLOTINE (Execution)
        public const float GuillotineThreshold = .5f, GuillotineMultiplier = 2.5f;
        // SUPERNOVA (Critical Shot)
        public const float SupernovaChance = .35f, SupernovaMultiplier = 2.5f, SupernovaBlastRadius = 60f, SupernovaBlastShare = .5f;
        // HAILSTORM (Split Shot)
        public const int HailstormExtraSpread = 2, HailstormPierce = 1;
        // CLUSTER (Splitting Shots)
        public const int ClusterShards = 3, ClusterGenerations = 2;
        public const float ClusterDamage = .6f, ClusterAngleStep = .42f;
        // NOVA DASH (Dash Shot)
        public const int NovaDashBolts = 12, NovaDashPierce = 2;
        public const float NovaDashDamage = 2.5f, NovaDashSpeed = 340f, NovaDashLifetime = .8f, NovaDashTurnRate = 5f, NovaDashRange = 320f;

        // AEGIS (Deflector)
        public const int AegisShields = 2, AegisBolts = 10;
        public const float AegisBoltDamage = 3f, AegisBoltSpeed = 330f, AegisBoltLifetime = .7f;
        // HIVEMIND (Uplink)
        public const int HivemindExtraAllies = 1;
        // RAILGUN (Heavy Rounds)
        public const int RailgunPierce = 3;
        public const float RailgunSpeed = 1.3f;

        /// <summary>The EVOLVED accent: card frame, tag and sandbox rows.</summary>
        public static readonly Color Accent = new Color(118, 255, 214);
    }

    public static class ArenaEvolutions
    {
        public static readonly ArenaEvolutionDefinition[] All =
        {
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.LockOn, Name = "LOCK-ON", Base = ArenaUpgradeKind.HomingShots,
                Text = "Shots hunt in every direction, even behind you, and pierce one more enemy.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.SwiftBolts), ArenaEvolutionCatalyst.OfWeapon(ArenaLoadoutWeapon.Piercer) },
                Halo = UI.Components.UIPreviewShape.Bullseye,
                OnShot = (world, owner, shot) =>
                {
                    world.AddComponent(shot, new HomingComponent(ArenaEvolutionTuning.LockOnTurnRate, ArenaEvolutionTuning.LockOnRange, Faction.Enemy, ArenaEvolutionTuning.LockOnAheadDot));
                    AddPierce(world, shot, ArenaEvolutionTuning.LockOnPierce);
                },
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.ChainReaction, Name = "CHAIN REACTION", Base = ArenaUpgradeKind.ExplosiveShots,
                Text = "Bigger kill blasts. Enemies a blast kills explode too, up to 3 links.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.BlastRadius), ArenaEvolutionCatalyst.OfAbility(ArenaLoadoutAbility.Bomb) },
                OnShot = (world, owner, shot) => world.AddComponent(shot,
                    new ExplodeOnKillComponent(ArenaEvolutionTuning.ChainRadius, ArenaEvolutionTuning.ChainDamage, Faction.Enemy, ArenaEvolutionTuning.ChainLinks)),
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Pinball, Name = "PINBALL", Base = ArenaUpgradeKind.BouncingShots,
                Text = "+2 bounces. Every wall bounce adds 35% damage (up to 3x).",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.LargerShots), ArenaEvolutionCatalyst.OfWeapon(ArenaLoadoutWeapon.Ricochet) },
                Halo = UI.Components.UIPreviewShape.Diamond,
                OnShot = (world, owner, shot) =>
                {
                    int existing = world.TryGetComponent<BoundsBounceComponent>(shot, out var bounce) ? bounce.RemainingBounces : 0;
                    world.AddComponent(shot, new BoundsBounceComponent(existing + ArenaEvolutionTuning.PinballExtraBounces));
                    world.AddComponent(shot, new BounceDamageGainComponent(ArenaEvolutionTuning.PinballGainPerBounce, ArenaEvolutionTuning.PinballMaxMultiplier));
                },
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Guillotine, Name = "GUILLOTINE", Base = ArenaUpgradeKind.Execution,
                Text = "x2.5 damage to enemies below half health.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.CriticalShot), ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.PowerShot, 2) },
                Halo = UI.Components.UIPreviewShape.Octagon,
                OnShot = (world, owner, shot) => world.AddComponent(shot,
                    new ExecuteBonusComponent(ArenaEvolutionTuning.GuillotineThreshold, ArenaEvolutionTuning.GuillotineMultiplier)),
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Supernova, Name = "SUPERNOVA", Base = ArenaUpgradeKind.CriticalShot,
                Text = "35% crit chance at x2.5. Crits burst, hitting everything nearby.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.PowerShot), ArenaEvolutionCatalyst.OfWeapon(ArenaLoadoutWeapon.BurstShot) },
                Halo = UI.Components.UIPreviewShape.Burst,
                OnShot = (world, owner, shot) =>
                {
                    world.AddComponent(shot, new CriticalHitComponent(ArenaEvolutionTuning.SupernovaChance, ArenaEvolutionTuning.SupernovaMultiplier));
                    world.AddComponent(shot, new CriticalBlastComponent(ArenaEvolutionTuning.SupernovaBlastRadius, ArenaEvolutionTuning.SupernovaBlastShare, Faction.Enemy));
                },
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Hailstorm, Name = "HAILSTORM", Base = ArenaUpgradeKind.SpreadShot,
                Text = "+2 more side rounds, and every round pierces one more enemy.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.RapidFire, 2), ArenaEvolutionCatalyst.OfWeapon(ArenaLoadoutWeapon.SpreadShot) },
                Halo = UI.Components.UIPreviewShape.Star,
                OnGain = (world, player) => ChangeWeapon(world, player, ArenaEvolutionTuning.HailstormExtraSpread, ArenaEvolutionTuning.HailstormPierce),
                OnLose = (world, player) => ChangeWeapon(world, player, -ArenaEvolutionTuning.HailstormExtraSpread, -ArenaEvolutionTuning.HailstormPierce),
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Cluster, Name = "CLUSTER", Base = ArenaUpgradeKind.SplittingShots,
                Text = "Hits burst into 3 shards at 60% damage, and the shards burst again.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.HomingShots), ArenaEvolutionCatalyst.OfWeapon(ArenaLoadoutWeapon.Splitter) },
                Halo = UI.Components.UIPreviewShape.TripleDot,
                OnShot = (world, owner, shot) =>
                {
                    var split = world.TryGetComponent<SplitOnHitComponent>(shot, out var existing) ? existing : default;
                    split.Count = Math.Max(split.Count, ArenaEvolutionTuning.ClusterShards);
                    split.AngleStep = split.AngleStep > 0f ? split.AngleStep : ArenaEvolutionTuning.ClusterAngleStep;
                    split.DamageMultiplier = Math.Max(split.DamageMultiplier, ArenaEvolutionTuning.ClusterDamage);
                    split.Generations = Math.Max(split.Generations, ArenaEvolutionTuning.ClusterGenerations);
                    world.AddComponent(shot, split);
                },
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.NovaDash, Name = "NOVA DASH", Base = ArenaUpgradeKind.DashShot,
                Text = "Dashing throws 12 seeking bolts that pierce two enemies.",
                Catalysts = new[]
                {
                    ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.DashDrive, 2), ArenaEvolutionCatalyst.OfAbility(ArenaLoadoutAbility.Blink),
                    ArenaEvolutionCatalyst.OfAbility(ArenaLoadoutAbility.PhaseDash), ArenaEvolutionCatalyst.OfAbility(ArenaLoadoutAbility.DashBurst),
                },
                Halo = UI.Components.UIPreviewShape.Ring,
                // The ring itself is ArenaShotUpgrades.FireDashShot; nothing changes on normal shots.
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Aegis, Name = "AEGIS", Base = ArenaUpgradeKind.Deflector,
                Text = "The deflector holds 2 shields. Every blocked hit throws a ring of 10 bolts.",
                Catalysts = new[]
                {
                    ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.ReinforcedHull, 2), ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.ReflectDash),
                    ArenaEvolutionCatalyst.OfAbility(ArenaLoadoutAbility.Shield),
                },
                Halo = UI.Components.UIPreviewShape.Hexagon,
                OnGain = (world, player) => Systems.ArenaRoundUpgrades.SetDeflector(world, player, Systems.ArenaRoundUpgrades.Rank(world, player, ArenaUpgradeKind.Deflector)),
                OnLose = (world, player) => Systems.ArenaRoundUpgrades.SetDeflector(world, player, Systems.ArenaRoundUpgrades.Rank(world, player, ArenaUpgradeKind.Deflector)),
                // The bolt ring is ArenaRoundUpgradeSystem (on a block).
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Hivemind, Name = "HIVEMIND", Base = ArenaUpgradeKind.Uplink,
                Text = "REWRITE holds one more ally.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.Loyalty), ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.AbilityCapacitor, 2) },
                Halo = UI.Components.UIPreviewShape.TripleDot,
                // Read by ArenaRewrite.MaxAllies.
            },
            new ArenaEvolutionDefinition
            {
                Kind = ArenaEvolutionKind.Railgun, Name = "RAILGUN", Base = ArenaUpgradeKind.HeavyRounds,
                Text = "Rounds fly 30% faster and pierce 3 more enemies.",
                Catalysts = new[] { ArenaEvolutionCatalyst.OfUpgrade(ArenaUpgradeKind.PiercingRounds, 2), ArenaEvolutionCatalyst.OfWeapon(ArenaLoadoutWeapon.Piercer) },
                Halo = UI.Components.UIPreviewShape.Chevron,
                OnShot = (world, owner, shot) =>
                {
                    AddPierce(world, shot, ArenaEvolutionTuning.RailgunPierce);
                    if (world.TryGetComponent<Movement.Components.VelocityComponent>(shot, out var velocity))
                    {
                        velocity.Value *= ArenaEvolutionTuning.RailgunSpeed;
                        world.AddComponent(shot, velocity);
                        if (world.TryGetComponent<ProjectileComponent>(shot, out var shared)) { shared.InitialVelocity = velocity.Value; world.AddComponent(shot, shared); }
                    }
                },
            },
        };

        public static int Count => All.Length;

        public static ArenaEvolutionDefinition Get(ArenaEvolutionKind kind) => All.First(d => d.Kind == kind);

        /// <summary>The evolution that transforms <paramref name="upgrade"/>, if any.</summary>
        public static ArenaEvolutionDefinition ForBase(ArenaUpgradeKind upgrade) => All.FirstOrDefault(d => d.Base == upgrade);

        /// <summary>Lenient name lookup for scenario keys: enum name or display name, any case, dashes/spaces ignored.</summary>
        public static bool TryParse(string text, out ArenaEvolutionKind kind)
        {
            string key = Normalize(text);
            foreach (var definition in All)
                if (Normalize(definition.Kind.ToString()) == key || Normalize(definition.Name) == key) { kind = definition.Kind; return true; }
            kind = default;
            return false;
        }

        private static string Normalize(string text) => new string((text ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        private static void AddPierce(World world, Entity shot, int extra)
        {
            if (!world.TryGetComponent<ArenaProjectileComponent>(shot, out var arena)) return;
            arena.RemainingPierces += extra;
            world.AddComponent(shot, arena);
        }

        private static void ChangeWeapon(World world, Entity player, int spread, int pierce)
        {
            if (!world.TryGetComponent<ArenaWeaponComponent>(player, out var weapon)) return;
            weapon.SpreadLevel = Math.Max(0, weapon.SpreadLevel + spread);
            weapon.PierceLevel = Math.Max(0, weapon.PierceLevel + pierce);
            world.AddComponent(player, weapon);
        }
    }
}
