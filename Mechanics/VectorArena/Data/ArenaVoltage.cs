using ECS_Base.Mechanics.Difficulty.Data;
using ECS_Base.Mechanics.Economy.Data;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Stat ids the VOLTAGE tiers modify. Base values live where the stat is applied.</summary>
    public static class ArenaVoltageStats
    {
        public const string EnemySpeed = "enemy-speed";
        public const string WaveSize = "wave-size";
        public const string HealScale = "heal-scale";
        public const string EnemyShotSpeed = "enemy-shot-speed";
        /// <summary>1 = bosses spawn as their HARD MODE version from the first loop (without it, from the second).</summary>
        public const string HardBosses = "hard-bosses";
        public const string EliteChance = "elite-chance";
        public const string TelegraphScale = "telegraph-scale";
        public const string PlayerMaxHealth = "player-max-health";
        public const string UpgradeChoices = "upgrade-choices";
        public const string SpawnInterval = "spawn-interval";
        public const string WaveBreak = "wave-break";
    }

    /// <summary>
    /// The Arcade difficulty ladder (Hades "Heat"-style): tier 0 is the normal Arcade; each tier adds one modifier on top of
    /// the ones below. Beat a tier (defeat the wave-<see cref="UnlockWave"/> boss at it) to unlock the next.
    /// </summary>
    public static class ArenaVoltage
    {
        /// <summary>The ladder's display name. Everything on screen reads it from here (or <see cref="ShortPrefix"/>).</summary>
        public const string DisplayName = "VOLTAGE";

        /// <summary>Beating a tier = defeating the boss of this wave (the Arcade's second boss, THE DIVIDER).</summary>
        public const int UnlockWave = 10;

        /// <summary>CORE reward and score multipliers per tier (+15% each, so tier 10 is x2.5).</summary>
        public const float RewardPerTier = .15f, ScorePerTier = .15f;

        /// <summary>Share of enemies that spawn elite (tier 6), and how much health an elite has.</summary>
        public const float EliteHealthMultiplier = 2f;

        /// <summary>Base number of cards a level-up offers.</summary>
        public const int BaseUpgradeChoices = 3;

        public static readonly DifficultyLadder Ladder = new(new[]
        {
            new DifficultyTier("SWIFT HOSTILES", "Enemies move 10% faster.", new[] { StatModifier.Multiply(ArenaVoltageStats.EnemySpeed, 1.10f) }),
            new DifficultyTier("DENSE WAVES", "Every wave brings 25% more enemies.", new[] { StatModifier.Multiply(ArenaVoltageStats.WaveSize, 1.25f) }),
            new DifficultyTier("SCARCE REPAIRS", "Hull repairs heal half as much.", new[] { StatModifier.Multiply(ArenaVoltageStats.HealScale, .5f) }),
            new DifficultyTier("HOT SHOTS", "Enemy shots fly 20% faster.", new[] { StatModifier.Multiply(ArenaVoltageStats.EnemyShotSpeed, 1.20f) }),
            new DifficultyTier("HARD BOSSES", "Bosses use their Hard Mode patterns from the first loop.", new[] { StatModifier.Set(ArenaVoltageStats.HardBosses, 1f) }),
            new DifficultyTier("ELITES", "15% of enemies spawn elite: double health, ringed.", new[] { StatModifier.Add(ArenaVoltageStats.EliteChance, .15f) }),
            new DifficultyTier("SHORT FUSE", "Enemy telegraphs are 20% shorter.", new[] { StatModifier.Multiply(ArenaVoltageStats.TelegraphScale, .80f) }),
            new DifficultyTier("THIN HULL", "Start with one heart less.", new[] { StatModifier.Add(ArenaVoltageStats.PlayerMaxHealth, -2f) }),
            new DifficultyTier("NARROW CHOICE", "Level-ups offer 2 cards instead of 3.", new[] { StatModifier.Add(ArenaVoltageStats.UpgradeChoices, -1f) }),
            new DifficultyTier("FULL VOLTAGE", "Faster waves: half the break, quicker spawns.",
                new[] { StatModifier.Multiply(ArenaVoltageStats.WaveBreak, .5f), StatModifier.Multiply(ArenaVoltageStats.SpawnInterval, .8f) }),
        }, RewardPerTier, ScorePerTier);

        public static int MaxTier => Ladder.MaxTier;

        /// <summary>Short prefix where space is tight ("V3").</summary>
        public const string ShortPrefix = "V";

        public static string TierName(int tier) => $"{DisplayName} {tier}";
        public static string ShortTierName(int tier) => $"{ShortPrefix}{tier}";

        /// <summary>"x1.45" style multiplier text.</summary>
        public static string Multiplier(float value) => "x" + value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }
}
