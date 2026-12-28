using System;
using System.Linq;
using ECS_Base.Mechanics.Challenges.Data;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Arcade challenges (approved 2026-12-04: "CORE buys power, challenges unlock toys"). Every Arcade weapon and ability
    /// except the starters is unlocked by one challenge, and every ship can also be earned in the Arcade.
    /// Bands: 0 = first runs (VOLTAGE 0), 1 = mid (bosses, VOLTAGE 1-3), 2 = late (VOLTAGE 4-5+). Each challenge teaches
    /// or fits what it unlocks. Numbers are untuned and all live here. Challenges only count in ranked Arcade runs.
    /// Ids are save keys (vector_challenges.json): never rename one that shipped.
    /// </summary>
    public static partial class ArenaChallenges
    {
        /// <summary>Counter names the Arcade reports (ArenaChallengeSystem).</summary>
        public static class Counters
        {
            public const string Kills = "kills";              // sum
            public const string Wave = "wave";                // high-water: wave reached
            public const string Grazes = "grazes";            // sum: grazes that count (every ship scores them)
            public const string Hits = "hits";                // sum: times the player lost health
            public const string Dashes = "dashes";            // sum
            public const string AbilityUses = "ability";      // sum
            public const string CleanWaves = "clean-waves";   // sum: waves cleared without losing health
            public const string Rewrites = "rewrites";        // sum: enemies rewritten
            public const string AlliesAtOnce = "allies";      // high-water: rewritten allies alive together
            public const string Bosses = "boss";              // sum: any boss defeated
            public const string HardBosses = "boss.hard";     // sum: HARD MODE bosses defeated
            public const string FlawlessWave = "flawless";    // high-water: wave reached with no hit taken this run
            public const string UnhitKills = "unhit-kills";   // high-water: kills in a row without a hit
            public static string Boss(ArenaBossKind kind) => "boss." + kind.ToString().ToLowerInvariant();
            // vr2 sectors / events / elites / pacing
            public const string Runs = "runs";                // sum: Arcade runs started (counted on the first live frame)
            public const string Seconds = "seconds";          // sum: seconds of Arcade play
            public const string Sector = "sector";            // high-water: sector number reached (1 = waves 1-10)
            public const string Events = "events";            // sum: run events got through
            public const string Elites = "elites";            // sum: elites destroyed
            public static string Event(string id) => "event." + id;
            public static string SectorCleared(string id) => "sector." + id; // sum: walls of that sector seen through to its last wave
        }

        /// <summary>Always unlocked: what a first run uses (the default loadout's two weapons and its ability).</summary>
        public static readonly ArenaLoadoutWeapon[] StarterWeapons = { ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun };
        public static readonly ArenaLoadoutAbility[] StarterAbilities = { ArenaLoadoutAbility.Bomb };

        public static string Reward(ArenaLoadoutWeapon weapon) => "weapon." + weapon;
        public static string Reward(ArenaLoadoutAbility ability) => "ability." + ability;
        public static string Reward(ArenaShip ship) => "ship." + ship;

        public static bool IsStarter(ArenaLoadoutWeapon weapon) => Array.IndexOf(StarterWeapons, weapon) >= 0;
        public static bool IsStarter(ArenaLoadoutAbility ability) => Array.IndexOf(StarterAbilities, ability) >= 0;

        private static ChallengeDefinition Run(string id, string reward, int band, string counter, int target, string text, int minLevel = 0) =>
            new() { Id = id, RewardId = reward, Band = band, Scope = ChallengeScope.Run, Counter = counter, Target = target, MinLevel = minLevel, Text = text };

        private static ChallengeDefinition Ever(string id, string reward, int band, string counter, int target, string text, int minLevel = 0) =>
            new() { Id = id, RewardId = reward, Band = band, Scope = ChallengeScope.Lifetime, Counter = counter, Target = target, MinLevel = minLevel, Text = text };

        public static readonly ChallengeBook Book = new(Originals().Concat(Goals()));

        /// <summary>The first 31 challenges (2026-12-13); vr2 goals follow in <see cref="Goals"/> (ArenaChallenges.Goals.cs).</summary>
        private static ChallengeDefinition[] Originals() => new[]
        {
            // ---- band 0: first runs ----
            Run("spread-60-kills", Reward(ArenaLoadoutWeapon.SpreadShot), 0, Counters.Kills, 60, "Destroy 60 enemies in one run."),
            Run("burst-wave-4", Reward(ArenaLoadoutWeapon.BurstShot), 0, Counters.Wave, 4, "Reach wave 4."),
            Ever("piercer-300-kills", Reward(ArenaLoadoutWeapon.Piercer), 0, Counters.Kills, 300, "Destroy 300 enemies across your runs."),
            Run("orbit-15-grazes", Reward(ArenaLoadoutWeapon.OrbitShot), 0, Counters.Grazes, 15, "Graze 15 enemy shots in one run: let them pass close."),
            Ever("shield-15-hits", Reward(ArenaLoadoutAbility.Shield), 0, Counters.Hits, 15, "Take 15 hits across your runs."),
            Run("blink-40-dashes", Reward(ArenaLoadoutAbility.Blink), 0, Counters.Dashes, 40, "Dash 40 times in one run."),
            Run("freeze-8-abilities", Reward(ArenaLoadoutAbility.Freeze), 0, Counters.AbilityUses, 8, "Use your ability 8 times in one run."),
            Run("repulse-clean-wave", Reward(ArenaLoadoutAbility.Repulse), 0, Counters.CleanWaves, 1, "Clear a wave without taking a hit."),
            Run("decoy-4-rewrites", Reward(ArenaLoadoutAbility.Decoy), 0, Counters.Rewrites, 4, "REWRITE 4 enemies in one run."),

            // ---- band 1: mid (bosses, VOLTAGE 1-3) ----
            Run("ricochet-watcher", Reward(ArenaLoadoutWeapon.Ricochet), 1, Counters.Boss(ArenaBossKind.Eye), 1, "Defeat THE WATCHER (wave 5)."),
            Run("mines-divider", Reward(ArenaLoadoutWeapon.MineLayer), 1, Counters.Boss(ArenaBossKind.Worm), 1, "Defeat THE DIVIDER (wave 10)."),
            Run("blackhole-false-mind", Reward(ArenaLoadoutAbility.BlackHole), 1, Counters.Boss(ArenaBossKind.Brain), 1, "Defeat THE FALSE MIND (wave 15)."),
            Run("arc-150-kills-v1", Reward(ArenaLoadoutWeapon.ArcGun), 1, Counters.Kills, 150, "Destroy 150 enemies in one run at VOLTAGE 1+.", 1),
            Run("overdrive-wave-12-v1", Reward(ArenaLoadoutAbility.Overdrive), 1, Counters.Wave, 12, "Reach wave 12 at VOLTAGE 1+.", 1),
            Run("boomerang-wave-15-v2", Reward(ArenaLoadoutWeapon.Boomerang), 1, Counters.Wave, 15, "Reach wave 15 at VOLTAGE 2+.", 2),
            Run("dashburst-5-clean", Reward(ArenaLoadoutAbility.DashBurst), 1, Counters.CleanWaves, 5, "Clear 5 waves without taking a hit in one run."),
            Run("drone-3-allies", Reward(ArenaLoadoutAbility.Drone), 1, Counters.AlliesAtOnce, 3, "Hold 3 REWRITE allies at once."),
            Run("timeslow-50-grazes-v2", Reward(ArenaLoadoutAbility.TimeSlow), 1, Counters.Grazes, 50, "Graze 50 shots in one run at VOLTAGE 2+.", 2),
            Ever("needle-150-grazes", Reward(ArenaShip.Needle), 1, Counters.Grazes, 150, "Graze 150 shots across your runs."),

            // ---- band 2: late (VOLTAGE 4-5+) ----
            Run("lance-king-v4", Reward(ArenaLoadoutWeapon.Lance), 2, Counters.Boss(ArenaBossKind.King), 1, "Defeat THE KING at VOLTAGE 4+.", 4),
            Run("splitter-insect-v4", Reward(ArenaLoadoutWeapon.Splitter), 2, Counters.Boss(ArenaBossKind.Insect), 1, "Defeat THE INSECT at VOLTAGE 4+.", 4),
            Run("pulse-wave-20-v5", Reward(ArenaLoadoutWeapon.Pulse), 2, Counters.Wave, 20, "Reach wave 20 at VOLTAGE 5+.", 5),
            Run("phasedash-flawless-8-v4", Reward(ArenaLoadoutAbility.PhaseDash), 2, Counters.FlawlessWave, 8, "Reach wave 8 without taking a hit at VOLTAGE 4+.", 4),
            Ever("missiles-10-bosses-v4", Reward(ArenaLoadoutAbility.MissileBarrage), 2, Counters.Bosses, 10, "Defeat 10 bosses at VOLTAGE 4+ across your runs.", 4),
            Run("echo-40-unhit-v3", Reward(ArenaShip.Echo), 2, Counters.UnhitKills, 40, "Destroy 40 enemies in a row without taking a hit at VOLTAGE 3+.", 3),
            Run("anchor-hard-boss", Reward(ArenaShip.Anchor), 2, Counters.HardBosses, 1, "Defeat a HARD MODE boss (after the first loop, or any boss at VOLTAGE 5+)."),
            Run("tether-25-rewrites-v4", Reward(ArenaShip.Tether), 2, Counters.Rewrites, 25, "REWRITE 25 enemies in one run at VOLTAGE 4+.", 4),
            Run("prism-40-allied-kills-v3", Reward(ArenaShip.Prism), 2, ArenaShipTuning.PrismChallengeCounter, 40, "Destroy 40 enemies in one run while 3 REWRITE allies are alive, at VOLTAGE 3+.", 3),

            // ---- Arcade modes (ArenaModes: reward ids "mode.<Mode>") ----
            Run("mode-boss-rush-2-bosses", "mode.BossRush", 1, Counters.Bosses, 2, "Defeat two bosses in one run (the wave 10 boss)."),
            Run("mode-blitz-wave-15", "mode.Blitz", 1, Counters.Wave, 15, "Reach wave 15."),
        };

        public static readonly string[] BandNames = { "FIRST RUNS", "VOLTAGE 1-3", "VOLTAGE 4+", "SECTORS", "EVENTS AND ELITES", "BOSSES" };

        public static ChallengeDefinition For(ArenaLoadoutWeapon weapon) => Book.ForReward(Reward(weapon));
        public static ChallengeDefinition For(ArenaLoadoutAbility ability) => Book.ForReward(Reward(ability));
        public static ChallengeDefinition For(ArenaShip ship) => Book.ForReward(Reward(ship));

        /// <summary>What a reward id unlocks, decoded (exactly one of the three is set).</summary>
        public static bool TryDecode(string rewardId, out ArenaLoadoutWeapon? weapon, out ArenaLoadoutAbility? ability, out ArenaShip? ship)
        {
            weapon = null; ability = null; ship = null;
            if (string.IsNullOrEmpty(rewardId)) return false;
            int dot = rewardId.IndexOf('.');
            if (dot < 0) return false;
            string kind = rewardId.Substring(0, dot), name = rewardId.Substring(dot + 1);
            if (kind == "weapon" && Enum.TryParse(name, out ArenaLoadoutWeapon w)) { weapon = w; return true; }
            if (kind == "ability" && Enum.TryParse(name, out ArenaLoadoutAbility a)) { ability = a; return true; }
            if (kind == "ship" && Enum.TryParse(name, out ArenaShip s)) { ship = s; return true; }
            return false;
        }

        /// <summary>The reward's display name ("PIERCER", "NEEDLE").</summary>
        public static string RewardName(string rewardId)
        {
            if (IsCoreReward(rewardId)) return $"+{CoreOf(rewardId)} CORE";
            if (!TryDecode(rewardId, out var weapon, out var ability, out var ship)) return rewardId?.ToUpperInvariant() ?? "";
            if (weapon.HasValue) return ArenaLoadouts.Weapon(weapon.Value).Name;
            if (ability.HasValue) return ArenaLoadouts.Ability(ability.Value).Name;
            return ArenaShips.Get(ship.Value).Name;
        }

        /// <summary>"WEAPON" / "ABILITY" / "SHIP".</summary>
        public static string RewardKind(string rewardId) => IsCoreReward(rewardId) ? "CORE" :
            TryDecode(rewardId, out var weapon, out var ability, out _) ? weapon.HasValue ? "WEAPON" : ability.HasValue ? "ABILITY" : "SHIP" : "";

        /// <summary>Every weapon/ability reward (the migration grants all of them to an old save).</summary>
        public static string[] LoadoutRewards() =>
            Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Where(w => !IsStarter(w)).Select(Reward)
                .Concat(Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().Where(a => !IsStarter(a)).Select(Reward)).ToArray();

        /// <summary>Segments on a locked card / challenge row.</summary>
        public const int MaxPips = 5;
    }
}
