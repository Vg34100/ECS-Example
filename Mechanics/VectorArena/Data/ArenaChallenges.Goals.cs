using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Challenges.Data;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vr2 GOALS: the challenge list grown ~3x (approved plan). Append only: ids are save keys. Goals that do not unlock a
    /// toy pay CORE ("core.N"): the amount waits in vector_challenges.json (PendingCore) and is paid at the next ranked
    /// game over. Bands 3-5 group them on the CHALLENGES screen (SECTORS, EVENTS AND ELITES, BOSSES).
    /// </summary>
    public static partial class ArenaChallenges
    {
        public const string CorePrefix = "core.";
        public static string Core(int amount) => CorePrefix + amount;

        /// <summary>The CORE a reward pays (0 when it is not a CORE reward).</summary>
        public static int CoreOf(string rewardId) =>
            rewardId != null && rewardId.StartsWith(CorePrefix, StringComparison.Ordinal) && int.TryParse(rewardId.AsSpan(CorePrefix.Length), out int n) ? n : 0;

        public static bool IsCoreReward(string rewardId) => CoreOf(rewardId) > 0;

        private static IEnumerable<ChallengeDefinition> Goals()
        {
            // ---- band 0: first runs ----
            yield return Ever("goal-first-run", Core(50), 0, Counters.Runs, 1, "Start your first Arcade run.");
            yield return Ever("goal-runs-5", Core(100), 0, Counters.Runs, 5, "Play 5 Arcade runs.");
            yield return Ever("goal-runs-15", Core(200), 0, Counters.Runs, 15, "Play 15 Arcade runs.");
            yield return Ever("goal-runs-40", Core(400), 0, Counters.Runs, 40, "Play 40 Arcade runs.");
            yield return Run("goal-kills-30", Core(50), 0, Counters.Kills, 30, "Destroy 30 enemies in one run.");
            yield return Run("goal-wave-6", Core(80), 0, Counters.Wave, 6, "Reach wave 6.");
            yield return Run("goal-wave-8", Core(100), 0, Counters.Wave, 8, "Reach wave 8.");
            yield return Ever("goal-kills-1000", Core(200), 0, Counters.Kills, 1000, "Destroy 1,000 enemies across your runs.");
            yield return Ever("goal-kills-5000", Core(500), 0, Counters.Kills, 5000, "Destroy 5,000 enemies across your runs.");
            yield return Ever("goal-play-30m", Core(150), 0, Counters.Seconds, 1800, "Fly 30 minutes in the Arcade.");
            yield return Ever("goal-play-2h", Core(400), 0, Counters.Seconds, 7200, "Fly 2 hours in the Arcade.");
            yield return Run("goal-grazes-30", Core(100), 0, Counters.Grazes, 30, "Graze 30 shots in one run.");
            yield return Run("goal-dashes-80", Core(100), 0, Counters.Dashes, 80, "Dash 80 times in one run.");
            yield return Run("goal-clean-3", Core(120), 0, Counters.CleanWaves, 3, "Clear 3 waves without taking a hit in one run.");
            yield return Ever("goal-rewrites-25", Core(150), 0, Counters.Rewrites, 25, "REWRITE 25 enemies across your runs.");
            yield return Run("goal-allies-2", Core(80), 0, Counters.AlliesAtOnce, 2, "Hold 2 REWRITE allies at once.");

            // ---- band 1: VOLTAGE 1-3 ----
            yield return Run("goal-wave-10-v1", Core(150), 1, Counters.Wave, 10, "Reach wave 10 at VOLTAGE 1+.", 1);
            yield return Run("goal-wave-15-v2", Core(200), 1, Counters.Wave, 15, "Reach wave 15 at VOLTAGE 2+.", 2);
            yield return Run("goal-wave-20-v3", Core(300), 1, Counters.Wave, 20, "Reach wave 20 at VOLTAGE 3+.", 3);
            yield return Run("goal-kills-250-v2", Core(250), 1, Counters.Kills, 250, "Destroy 250 enemies in one run at VOLTAGE 2+.", 2);
            yield return Run("goal-bosses-2-v1", Core(200), 1, Counters.Bosses, 2, "Defeat 2 bosses in one run at VOLTAGE 1+.", 1);
            yield return Ever("goal-bosses-20-v1", Core(300), 1, Counters.Bosses, 20, "Defeat 20 bosses at VOLTAGE 1+ across your runs.", 1);
            yield return Run("goal-flawless-5-v2", Core(250), 1, Counters.FlawlessWave, 5, "Reach wave 5 without taking a hit at VOLTAGE 2+.", 2);
            yield return Run("goal-unhit-25-v1", Core(150), 1, Counters.UnhitKills, 25, "Destroy 25 enemies in a row without a hit at VOLTAGE 1+.", 1);
            yield return Run("goal-clean-8-v3", Core(300), 1, Counters.CleanWaves, 8, "Clear 8 waves without a hit in one run at VOLTAGE 3+.", 3);

            // ---- band 2: VOLTAGE 4+ ----
            yield return Run("goal-wave-25-v4", Core(400), 2, Counters.Wave, 25, "Reach wave 25 at VOLTAGE 4+.", 4);
            yield return Run("goal-wave-30-v5", Core(500), 2, Counters.Wave, 30, "Reach wave 30 at VOLTAGE 5+.", 5);
            yield return Run("goal-bosses-4-v4", Core(450), 2, Counters.Bosses, 4, "Defeat 4 bosses in one run at VOLTAGE 4+.", 4);
            yield return Ever("goal-hard-5", Core(500), 2, Counters.HardBosses, 5, "Defeat 5 HARD MODE bosses across your runs.");
            yield return Run("goal-kills-400-v6", Core(500), 2, Counters.Kills, 400, "Destroy 400 enemies in one run at VOLTAGE 6+.", 6);
            yield return Run("goal-wave-15-v8", Core(600), 2, Counters.Wave, 15, "Reach wave 15 at VOLTAGE 8+.", 8);
            yield return Run("goal-wave-10-v10", Core(800), 2, Counters.Wave, 10, "Reach wave 10 at VOLTAGE 10.", 10);

            // ---- band 3: sectors ----
            yield return Run("goal-sector-pillars", Core(100), 3, Counters.Sector, 2, "Reach PILLARS, the second sector (wave 11).");
            yield return Run("goal-sector-lanes", Core(150), 3, Counters.Sector, 3, "Reach LANES, the third sector (wave 21).");
            yield return Run("goal-sector-blackout", Core(200), 3, Counters.Sector, 4, "Reach BLACKOUT, the fourth sector (wave 31).");
            yield return Run("goal-sector-bombard", Core(300), 3, Counters.Sector, 5, "Reach BOMBARD, the fifth sector (wave 41).");
            yield return Run("goal-sector-crossfire", Core(400), 3, Counters.Sector, 6, "Reach CROSSFIRE, the sixth sector (wave 51).");
            yield return Run("goal-sector-mk2", Core(600), 3, Counters.Sector, 7, "Reach a MK 2 sector (wave 61).");
            yield return Ever("goal-clear-pillars", Core(150), 3, Counters.SectorCleared("pillars"), 1, "Clear PILLARS: survive to its last wave.");
            yield return Ever("goal-clear-lanes", Core(200), 3, Counters.SectorCleared("lanes"), 1, "Clear LANES: survive to its last wave.");
            yield return Ever("goal-clear-blackout", Core(250), 3, Counters.SectorCleared("blackout"), 1, "Clear BLACKOUT: survive to its last wave.");
            yield return Ever("goal-clear-bombard", Core(300), 3, Counters.SectorCleared("bombard"), 1, "Clear BOMBARD: survive to its last wave.");
            yield return Ever("goal-clear-crossfire", Core(400), 3, Counters.SectorCleared("crossfire"), 1, "Clear CROSSFIRE: survive to its last wave.");
            yield return Run("goal-sector-3-v3", Core(300), 3, Counters.Sector, 3, "Reach the third sector at VOLTAGE 3+.", 3);
            yield return Run("goal-sector-4-v5", Core(500), 3, Counters.Sector, 4, "Reach the fourth sector at VOLTAGE 5+.", 5);

            // ---- band 4: events and elites ----
            yield return Ever("goal-event-1", Core(100), 4, Counters.Events, 1, "Get through a run event.");
            yield return Ever("goal-event-10", Core(250), 4, Counters.Events, 10, "Get through 10 run events.");
            yield return Ever("goal-event-30", Core(500), 4, Counters.Events, 30, "Get through 30 run events.");
            yield return Run("goal-event-3-run", Core(300), 4, Counters.Events, 3, "Get through 3 run events in one run.");
            yield return Ever("goal-event-swarm", Core(100), 4, Counters.Event("swarm"), 1, "Survive a SWARM.");
            yield return Ever("goal-event-overcharge", Core(100), 4, Counters.Event("overcharge"), 1, "Get through an OVERCHARGE wave.");
            yield return Ever("goal-event-blackout", Core(150), 4, Counters.Event("blackout"), 1, "Survive a BLACKOUT wave.");
            yield return Ever("goal-event-elite-hunt", Core(200), 4, Counters.Event("elite-hunt"), 1, "Take all three elites of an ELITE HUNT.");
            yield return Ever("goal-event-bounty", Core(200), 4, Counters.Event("bounty"), 1, "Claim a BOUNTY.");
            yield return Ever("goal-event-bounty-10", Core(400), 4, Counters.Event("bounty"), 10, "Claim 10 BOUNTIES.");
            yield return Ever("goal-event-swarm-5", Core(250), 4, Counters.Event("swarm"), 5, "Survive 5 SWARMS.");
            yield return Ever("goal-elite-1", Core(80), 4, Counters.Elites, 1, "Destroy an elite.");
            yield return Ever("goal-elite-25", Core(200), 4, Counters.Elites, 25, "Destroy 25 elites.");
            yield return Ever("goal-elite-100", Core(400), 4, Counters.Elites, 100, "Destroy 100 elites.");
            yield return Run("goal-elite-5-run", Core(250), 4, Counters.Elites, 5, "Destroy 5 elites in one run.");
            yield return Run("goal-elite-10-v3", Core(400), 4, Counters.Elites, 10, "Destroy 10 elites in one run at VOLTAGE 3+.", 3);

            // ---- band 5: bosses ----
            yield return Ever("goal-watcher-5", Core(150), 5, Counters.Boss(ArenaBossKind.Eye), 5, "Defeat THE WATCHER 5 times.");
            yield return Ever("goal-divider-5", Core(150), 5, Counters.Boss(ArenaBossKind.Worm), 5, "Defeat THE DIVIDER 5 times.");
            yield return Ever("goal-false-mind-5", Core(150), 5, Counters.Boss(ArenaBossKind.Brain), 5, "Defeat THE FALSE MIND 5 times.");
            yield return Ever("goal-king-3", Core(200), 5, Counters.Boss(ArenaBossKind.King), 3, "Defeat THE KING 3 times.");
            yield return Ever("goal-insect-3", Core(200), 5, Counters.Boss(ArenaBossKind.Insect), 3, "Defeat THE INSECT 3 times.");
            yield return Run("goal-echo", Core(400), 5, Counters.Boss(ArenaBossKind.Echo), 1, "Defeat ECHO in the Arcade (wave 30).");
            yield return Run("goal-chorus", Core(500), 5, Counters.Boss(ArenaBossKind.Chorus), 1, "Defeat THE CHORUS in the Arcade (wave 35).");
            yield return Ever("goal-echo-3", Core(500), 5, Counters.Boss(ArenaBossKind.Echo), 3, "Defeat ECHO 3 times in the Arcade.");
            yield return Ever("goal-chorus-3", Core(600), 5, Counters.Boss(ArenaBossKind.Chorus), 3, "Defeat THE CHORUS 3 times in the Arcade.");
            yield return Run("goal-all-seven", Core(800), 5, Counters.Bosses, 7, "Defeat all seven bosses in one run.");
            yield return Ever("goal-bosses-50", Core(600), 5, Counters.Bosses, 50, "Defeat 50 bosses across your runs.");
        }
    }
}
