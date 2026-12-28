using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Progression.Data;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vr2 UNLOCK PACING (approved: "something new every 10-15 minutes in the first hours"; enemy types join the Arcade
    /// over the first runs). A new save starts with <see cref="FreshPool"/>; every other role joins at its step (runs played,
    /// best wave, bosses beaten: challenge counters in vector_challenges.json). <see cref="Ladder"/> is the whole plan in
    /// order with its planned minute: contacts (gated here), weapons / abilities / ships / modes (their challenges), sectors
    /// and bosses (by wave). Minutes are estimates from the run log (a strong player: wave 80 in 28 min; a new player:
    /// first runs die around waves 6-12 in 3-6 min). Saves with Arcade progress keep the full pool (ArenaPacingProgress).
    /// </summary>
    public static class ArenaPacing
    {
        public static readonly ArenaEnemyRole[] FreshPool =
            { ArenaEnemyRole.Seeker, ArenaEnemyRole.Hunter, ArenaEnemyRole.Sprayer, ArenaEnemyRole.Charger, ArenaEnemyRole.Turret, ArenaEnemyRole.Tank };

        public static string ContactId(ArenaEnemyRole role) => "contact." + role;

        private static UnlockStep Contact(ArenaEnemyRole role, string counter, int target, float minute, string how) =>
            new() { Id = ContactId(role), Counter = counter, Target = target, Minute = minute, Label = how };
        private static UnlockStep Other(string id, float minute, string label) => new() { Id = id, Minute = minute, Label = label };

        public static readonly UnlockLadder Ladder = new(new[]
        {
            Contact(ArenaEnemyRole.Orbiter, ArenaChallenges.Counters.Wave, 6, 4f, "Reach wave 6"),
            Other("weapon.BurstShot", 7f, "Reach wave 4 (challenge)"),
            Contact(ArenaEnemyRole.Splitter, ArenaChallenges.Counters.Runs, 2, 9f, "Play a second run"),
            Other("weapon.SpreadShot", 12f, "60 kills in one run (challenge)"),
            Contact(ArenaEnemyRole.Bomber, ArenaChallenges.Counters.Runs, 3, 15f, "Play 3 runs"),
            Other("weapon.Ricochet", 18f, "Defeat THE WATCHER (challenge)"),
            Contact(ArenaEnemyRole.Shielder, ArenaChallenges.Counters.Bosses, 1, 20f, "Defeat a boss"),
            Other("ability.Repulse", 24f, "Clear a wave without a hit (challenge)"),
            Contact(ArenaEnemyRole.Rayer, ArenaChallenges.Counters.Wave, 9, 27f, "Reach wave 9"),
            Other("ability.Blink", 30f, "40 dashes in one run (challenge)"),
            Other("weapon.MineLayer", 33f, "Defeat THE DIVIDER (challenge)"),
            Other("voltage.1", 34f, "Beat the wave-10 boss: VOLTAGE 1"),
            Other("sector.pillars", 35f, "Reach wave 11: PILLARS"),
            Contact(ArenaEnemyRole.Walls, ArenaChallenges.Counters.Wave, 12, 38f, "Reach wave 12"),
            Other("ability.Freeze", 42f, "8 ability uses in one run (challenge)"),
            Contact(ArenaEnemyRole.Spikes, ArenaChallenges.Counters.Runs, 6, 46f, "Play 6 runs"),
            Other("weapon.OrbitShot", 50f, "15 grazes in one run (challenge)"),
            Other("ability.BlackHole", 54f, "Defeat THE FALSE MIND (challenge)"),
            Contact(ArenaEnemyRole.Warder, ArenaChallenges.Counters.Bosses, 4, 58f, "Defeat 4 bosses"),
            Other("mode.Blitz", 62f, "Reach wave 15 (challenge)"),
            Contact(ArenaEnemyRole.Sweeper, ArenaChallenges.Counters.Wave, 16, 66f, "Reach wave 16"),
            Other("ability.Decoy", 70f, "REWRITE 4 enemies in one run (challenge)"),
            Other("weapon.Piercer", 75f, "300 kills across runs (challenge)"),
            Other("mode.BossRush", 80f, "Defeat two bosses in one run (challenge)"),
            Other("ability.Shield", 85f, "Take 15 hits across runs (challenge)"),
            Other("sector.lanes", 90f, "Reach wave 21: LANES"),
            Other("ship.Needle", 100f, "150 grazes across runs (challenge)"),
            Other("ability.DashBurst", 105f, "5 clean waves in one run (challenge)"),
            Other("ability.Drone", 110f, "Hold 3 allies (challenge)"),
            Other("weapon.ArcGun", 116f, "150 kills at VOLTAGE 1+ (challenge)"),
            Other("ability.Overdrive", 122f, "Wave 12 at VOLTAGE 1+ (challenge)"),
            Other("boss.echo", 128f, "Reach wave 30: ECHO joins the rotation"),
            Other("sector.blackout", 132f, "Reach wave 31: BLACKOUT"),
            Other("boss.chorus", 136f, "Reach wave 35: THE CHORUS"),
            Other("weapon.Boomerang", 145f, "Wave 15 at VOLTAGE 2+ (challenge)"),
            Other("ability.TimeSlow", 155f, "50 grazes at VOLTAGE 2+ (challenge)"),
            Other("ship.Echo", 165f, "40 kills without a hit at VOLTAGE 3+ (challenge)"),
            Other("ship.Prism", 175f, "40 allied kills at VOLTAGE 3+ (challenge)"),
            Other("sector.bombard", 185f, "Reach wave 41: BOMBARD"),
        });

        /// <summary>Roles that join over the first runs (every role that can spawn in the Arcade and is not in the fresh pool).</summary>
        public static IEnumerable<ArenaEnemyRole> Contacts() =>
            Ladder.Steps.Where(s => s.Id.StartsWith("contact.", StringComparison.Ordinal)).Select(s => Enum.Parse<ArenaEnemyRole>(s.Id.Substring(8)));

        public static bool InFreshPool(ArenaEnemyRole role) => Array.IndexOf(FreshPool, role) >= 0;

        /// <summary>Has <paramref name="role"/> joined, given the save's counters (roles outside the ladder are always in).</summary>
        public static bool HasJoined(ArenaEnemyRole role, Func<string, int> counter, bool fullPool)
        {
            if (fullPool || InFreshPool(role)) return true;
            var step = Ladder.Get(ContactId(role));
            return step == null || UnlockLadder.IsOpen(step, counter);
        }

        /// <summary>What spawns instead of a role that has not joined yet (always a fresh-pool role of a similar job).</summary>
        public static ArenaEnemyRole Substitute(ArenaEnemyRole role) => role switch
        {
            ArenaEnemyRole.Splitter => ArenaEnemyRole.Seeker,
            ArenaEnemyRole.Orbiter => ArenaEnemyRole.Hunter,
            ArenaEnemyRole.Bomber => ArenaEnemyRole.Charger,
            ArenaEnemyRole.Shielder => ArenaEnemyRole.Tank,
            ArenaEnemyRole.Rayer => ArenaEnemyRole.Turret,
            ArenaEnemyRole.Walls => ArenaEnemyRole.Turret,
            ArenaEnemyRole.Spikes => ArenaEnemyRole.Tank,
            ArenaEnemyRole.Warder => ArenaEnemyRole.Sprayer,
            ArenaEnemyRole.Sweeper => ArenaEnemyRole.Turret,
            _ => ArenaEnemyRole.Seeker,
        };

        /// <summary>The role that actually spawns.</summary>
        public static ArenaEnemyRole Pick(ArenaEnemyRole role, Func<string, int> counter, bool fullPool) =>
            HasJoined(role, counter, fullPool) ? role : Substitute(role);
    }
}
