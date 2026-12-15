using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>Arcade modes (one MODE row on the Arcade loadout). Saved by <see cref="ArenaModeDefinition.Key"/>, never by number.</summary>
    public enum ArenaMode { Arcade, Daily, BossRush, Blitz }

    /// <summary>Where a mode's run gets its randomness: a fresh roll each run, or the local date (the same run for everyone that day).</summary>
    public enum ArenaModeSeed { Random, Date }

    /// <summary>How bosses are scheduled: the Arcade rotation every 5th wave, a rotation shuffled per day, or the bosses back to back.</summary>
    public enum ArenaModeBosses { Rotation, DailyShuffle, Rush }

    /// <summary>How the score is made: kills, time alive and style (Arcade), or points per boss with a bonus for a fast kill.</summary>
    public enum ArenaModeScoring { Survival, BossTime }

    /// <summary>One mode's rules, as data. Numbers are untuned.</summary>
    public sealed class ArenaModeDefinition
    {
        public ArenaMode Mode { get; init; }
        /// <summary>Save key (vector_arcade.json): never rename one that shipped.</summary>
        public string Key { get; init; } = "";
        public string Name { get; init; } = "";
        /// <summary>One line under the MODE row.</summary>
        public string Text { get; init; } = "";
        public Color Accent { get; init; } = Color.White;
        public string LaunchLabel { get; init; } = "BEGIN ENDLESS RUN";

        public ArenaModeSeed Seed { get; init; }
        public ArenaModeBosses Bosses { get; init; }
        public ArenaModeScoring Scoring { get; init; }

        /// <summary>Multipliers on the Arcade wave director (seconds between spawns, the break between waves, enemies per wave).</summary>
        public float SpawnInterval { get; init; } = 1f;
        public float WaveBreak { get; init; } = 1f;
        public float WaveSize { get; init; } = 1f;
        /// <summary>XP each pickup gives.</summary>
        public int XpPerPickup { get; init; } = 1;
        /// <summary>Seconds on the run clock (0 = none): the run ends when it runs out.</summary>
        public float TimeLimit { get; init; }
        /// <summary>Timed runs: seconds a cleared wave puts back on the clock (0 = none), and a cleared boss wave instead.</summary>
        public float WaveTimeBonus { get; init; }
        public float BossWaveTimeBonus { get; init; }
        /// <summary>Timed runs: the clock never goes above this (a bonus past it is lost). 0 = no cap.</summary>
        public float MaxClock { get; init; }

        /// <summary>Share of the Arcade CORE formula a ranked run pays (practice runs pay nothing).</summary>
        public float CoreScale { get; init; } = 1f;
        /// <summary>The selected VOLTAGE tier applies (its modifiers, its score and CORE multipliers). Off: always tier 0.</summary>
        public bool UsesVoltage { get; init; } = true;
        /// <summary>Clearing the wave-10 boss here unlocks the next VOLTAGE tier (Arcade only).</summary>
        public bool UnlocksVoltage { get; init; }
        /// <summary>Arcade challenges count here (wave and boss counters mean what they say).</summary>
        public bool CountsChallenges { get; init; }
        /// <summary>One ranked attempt per day; later runs that day are practice (no CORE, no best).</summary>
        public bool OneRankedAttemptPerDay { get; init; }
        /// <summary>The run uses a fixed ship and loadout (from the seed) instead of the player's.</summary>
        public bool FixedLoadout { get; init; }
        /// <summary>
        /// HEALTH DROPS (repair capsules, <see cref="ArenaHealthDropTuning"/>) fall in this mode's runs. On in ARCADE and BLITZ
        /// (user's pick, 2026-12-15); never in DAILY (the same run for everyone) or BOSS RUSH; Story and the sandbox have their
        /// own rule (ArenaHealthDrops.IsOn).
        /// </summary>
        public bool HealthDrops { get; init; }
        /// <summary>The first-run Arcade tutorial may start in this mode.</summary>
        public bool AllowsTutorial { get; init; }

        /// <summary>Challenge reward that unlocks the mode (null = available from the start).</summary>
        public string UnlockReward { get; init; }
        /// <summary>What unlocks it, short enough for the MODE row ("REACH WAVE 15").</summary>
        public string UnlockHint { get; init; } = "";
    }

    /// <summary>
    /// The Arcade modes (approved 2026-12-04: ARCADE, DAILY, BOSS RUSH, BLITZ, all offline, one MODE row). Every number here
    /// is untuned. Rules live in this table; the glue is ArenaModeRun / ArenaModeSystem. BOSS RUSH and BLITZ are unlocked
    /// by challenges (rows appended to ArenaChallenges; reward ids "mode.&lt;Mode&gt;").
    /// </summary>
    public static class ArenaModes
    {
        public static readonly ArenaModeDefinition[] All =
        {
            new ArenaModeDefinition
            {
                Mode = ArenaMode.Arcade, Key = "arcade", Name = "ARCADE", Text = "Endless waves. Bosses every 5th wave.",
                Accent = new Color(126, 225, 246), LaunchLabel = "BEGIN ENDLESS RUN",
                UnlocksVoltage = true, CountsChallenges = true, AllowsTutorial = true, HealthDrops = true,
            },
            new ArenaModeDefinition
            {
                Mode = ArenaMode.Daily, Key = "daily", Name = "DAILY", Text = "The same waves, bosses and kit for everyone today.",
                Accent = new Color(255, 214, 114), LaunchLabel = "BEGIN DAILY RUN",
                Seed = ArenaModeSeed.Date, Bosses = ArenaModeBosses.DailyShuffle,
                CoreScale = 1.5f, UsesVoltage = false, CountsChallenges = true, OneRankedAttemptPerDay = true, FixedLoadout = true,
            },
            new ArenaModeDefinition
            {
                Mode = ArenaMode.BossRush, Key = "boss-rush", Name = "BOSS RUSH", Text = "Every boss back to back. Faster kills score more.",
                Accent = new Color(255, 112, 104), LaunchLabel = "BEGIN BOSS RUSH",
                Bosses = ArenaModeBosses.Rush, Scoring = ArenaModeScoring.BossTime, WaveBreak = 1.6f,
                CoreScale = .5f, UnlockReward = Reward(ArenaMode.BossRush), UnlockHint = "BEAT 2 BOSSES IN A RUN",
            },
            new ArenaModeDefinition
            {
                Mode = ArenaMode.Blitz, Key = "blitz", Name = "BLITZ", Text = "Each cleared wave adds 10 seconds. Double XP.",
                Accent = new Color(176, 136, 255), LaunchLabel = "BEGIN BLITZ",
                SpawnInterval = .6f, WaveBreak = .4f, XpPerPickup = 2, TimeLimit = 300f,
                WaveTimeBonus = BlitzWaveBonus, BossWaveTimeBonus = BlitzBossWaveBonus, MaxClock = BlitzMaxClock,
                CoreScale = .6f, UnlockReward = Reward(ArenaMode.Blitz), UnlockHint = "REACH WAVE 15", HealthDrops = true,
            },
        };

        public static int Count => All.Length;

        public static ArenaModeDefinition Get(ArenaMode mode) => All.FirstOrDefault(m => m.Mode == mode) ?? All[0];

        public static bool TryParse(string keyOrName, out ArenaMode mode)
        {
            string text = (keyOrName ?? "").Trim().ToLowerInvariant().Replace(" ", "-").Replace("_", "-");
            foreach (var definition in All)
                if (definition.Key == text || definition.Mode.ToString().ToLowerInvariant() == text.Replace("-", ""))
                { mode = definition.Mode; return true; }
            mode = ArenaMode.Arcade;
            return false;
        }

        /// <summary>Mode for a saved key (unknown or empty: ARCADE).</summary>
        public static ArenaMode FromKey(string key) => TryParse(key, out var mode) ? mode : ArenaMode.Arcade;

        // ---------------- unlocks (challenge rewards) ----------------
        public static string Reward(ArenaMode mode) => "mode." + mode;

        /// <summary>A challenge reward that is a mode ("mode.BossRush").</summary>
        public static bool TryDecodeReward(string rewardId, out ArenaMode mode)
        {
            mode = ArenaMode.Arcade;
            return rewardId != null && rewardId.StartsWith("mode.", StringComparison.Ordinal) &&
                   Enum.TryParse(rewardId.Substring(5), out mode) && Enum.IsDefined(typeof(ArenaMode), mode);
        }

        /// <summary>The reward's display name, modes included ("BOSS RUSH", "PIERCER").</summary>
        public static string RewardName(string rewardId) => TryDecodeReward(rewardId, out var mode) ? Get(mode).Name : ArenaChallenges.RewardName(rewardId);

        /// <summary>"MODE" / "WEAPON" / "ABILITY" / "SHIP".</summary>
        public static string RewardKind(string rewardId) => TryDecodeReward(rewardId, out _) ? "MODE" : ArenaChallenges.RewardKind(rewardId);

        // ---------------- DAILY ----------------
        /// <summary>The daily's fixed kit is drawn from these (PRISM and other hidden ships never).</summary>
        public static readonly ArenaShip[] DailyShips = { ArenaShip.Vector, ArenaShip.Needle, ArenaShip.Echo, ArenaShip.Anchor, ArenaShip.Tether };
        public static ArenaLoadoutWeapon[] DailyWeapons => (ArenaLoadoutWeapon[])Enum.GetValues(typeof(ArenaLoadoutWeapon));
        public static ArenaLoadoutAbility[] DailyAbilities => (ArenaLoadoutAbility[])Enum.GetValues(typeof(ArenaLoadoutAbility));
        /// <summary>Daily bests kept in the save (most recent days).</summary>
        public const int DailyHistoryDays = 60;

        // ---------------- BOSS RUSH ----------------
        /// <summary>Bosses in a rush: the Arcade rotation (Watcher, Divider, False Mind, King, Insect).</summary>
        public const int RushBosses = 5;
        /// <summary>Points per boss, plus <see cref="RushPointsPerSecond"/> for every second under <see cref="RushParSeconds"/>.</summary>
        public const int RushBossPoints = 1000, RushPointsPerSecond = 25;
        public const float RushParSeconds = 75f;

        /// <summary>Boss rush score for one boss killed in <paramref name="fightSeconds"/>.</summary>
        public static int RushBossScore(float fightSeconds) =>
            RushBossPoints + (int)MathF.Round(MathF.Max(0f, RushParSeconds - fightSeconds) * RushPointsPerSecond);

        // ---------------- BLITZ ----------------
        /// <summary>The HUD clock turns red under this many seconds.</summary>
        public const float BlitzWarningSeconds = 30f;
        /// <summary>
        /// Seconds back on the BLITZ clock for clearing a wave, and for clearing a boss wave (the boss is the wave's last
        /// enemy). The clock is capped at the starting 5:00: early waves clear in ~10 s at BLITZ pace, so without a cap a
        /// good start would bank minutes and the clock would stop mattering; with it the pressure returns as waves grow.
        /// </summary>
        public const float BlitzWaveBonus = 10f, BlitzBossWaveBonus = 20f, BlitzMaxClock = 300f;
        /// <summary>How long the "+10s" beside the clock shows, and how long the clock flashes, after a bonus.</summary>
        public const float BlitzBonusShowSeconds = 1.6f, BlitzBonusFlashSeconds = .6f;
    }
}
