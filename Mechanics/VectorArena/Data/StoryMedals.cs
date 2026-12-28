using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>The three medals of a Story mission (bits in the saved masks: never renumber).</summary>
    [Flags]
    public enum StoryMedal { None = 0, Score = 1, Clean = 2, Keep = 4 }

    /// <summary>What KEEP asks for on a mission.</summary>
    public enum StoryKeepRule
    {
        /// <summary>At least one REWRITE, and no rewritten ally destroyed or taken back (wearing out or being replaced does not count).</summary>
        NoAllyLost,
        /// <summary>The substitute where allies are not a real option (boss duels): finish without losing a ship.</summary>
        NoShipLost,
    }

    /// <summary>One mission's medal rules.</summary>
    public sealed class StoryMedalRow
    {
        public string MissionId { get; init; }
        /// <summary>SCORE: the Story score to beat (see <see cref="StoryScore.Par"/> for how it was set).</summary>
        public int ParScore { get; init; }
        /// <summary>What the par assumed (kills, rewrites): kept beside the number so it can be re-derived.</summary>
        public int ExpectedKills { get; init; }
        public int ExpectedRewrites { get; init; }
        public StoryKeepRule Keep { get; init; } = StoryKeepRule.NoAllyLost;
        /// <summary>True for rows made up at run time for a mission without a row (never in the shipped table).</summary>
        public bool IsDefault { get; init; }
    }

    /// <summary>
    /// The Story score (new in round 2; the Story had none): a clear, kills, REWRITEs, speed against the par time and
    /// ships kept. Numbers here so the debrief, the pars and the tests agree.
    /// </summary>
    public static class StoryScore
    {
        public const int Clear = 1000, PerKill = 25, PerRewrite = 50, PerShipLeft = 300;
        /// <summary>Time bonus: this much at the par time, twice it for an instant clear, nothing at twice the par time.</summary>
        public const int TimeAtPar = 1500;
        /// <summary>The par score is a clear at this share of the par time, all ships, the expected kills and rewrites.</summary>
        public const float ParTimeShare = .75f;
        /// <summary>Pars are rounded to this.</summary>
        public const int Rounding = 50;

        public static int TimeBonus(float seconds, float parSeconds)
        {
            if (parSeconds <= 0f) return 0;
            float bonus = TimeAtPar * (2f - Math.Max(0f, seconds) / parSeconds);
            return (int)Math.Round(Math.Clamp(bonus, 0f, TimeAtPar * 2f));
        }

        public static int Compute(int kills, int rewrites, float seconds, float parSeconds, int shipsLeft) =>
            Clear + PerKill * Math.Max(0, kills) + PerRewrite * Math.Max(0, rewrites) + TimeBonus(seconds, parSeconds) + PerShipLeft * Math.Max(0, shipsLeft);

        /// <summary>The par rule written out (the table's numbers come from it).</summary>
        public static int Par(float parSeconds, int lives, int expectedKills, int expectedRewrites)
        {
            int raw = Compute(expectedKills, expectedRewrites, parSeconds * ParTimeShare, parSeconds, lives);
            return (int)Math.Round(raw / (double)Rounding) * Rounding;
        }
    }

    /// <summary>What one finished attempt did, for <see cref="StoryMedals.Evaluate"/>.</summary>
    public struct StoryMedalAttempt
    {
        public int Score;
        public int Hits;
        public int AlliesLost;
        public int Rewrites;
        public int ShipsLeft, StartShips;
    }

    /// <summary>A mission's medals for menus (route map tooltips, mission select, the MEDALS screen).</summary>
    public readonly struct StoryMedalInfo
    {
        public StoryMedalRow Row { get; init; }
        public StoryMedal Best { get; init; }
        public StoryMedal BestExpert { get; init; }
        public int BestScore { get; init; }
        public int BestExpertScore { get; init; }
        public int ParScore { get; init; }
        public int ExpertParScore { get; init; }
        public int Count => StoryMedals.CountOf(Best);
        public int ExpertCount => StoryMedals.CountOf(BestExpert);
    }

    /// <summary>
    /// Medal rules and the per-mission table (hub answer 2026-12-27: SCORE beat the par score, CLEAN at most one hit, KEEP
    /// lose no ally). Pars: <see cref="StoryScore.Par"/> with the expected kills from each script's spawn timers and caps
    /// (there is no Story simulator); the user's real clears (M1 28.7 s, M2 51.1 s) beat them comfortably, so a good first
    /// clear earns one or two medals and all three takes a fast, clean, thorough run.
    /// Rows for vr2-routes' new missions use the ids in docs/vector-r2-vr2-routes.md.
    /// </summary>
    public static class StoryMedals
    {
        public static readonly StoryMedal[] All = { StoryMedal.Score, StoryMedal.Clean, StoryMedal.Keep };
        public const int PerMission = 3;
        /// <summary>CLEAN allows this many hits.</summary>
        public const int CleanHits = 1;

        private static StoryMedalRow Row(string id, int par, int kills, int rewrites, StoryKeepRule keep = StoryKeepRule.NoAllyLost) =>
            new() { MissionId = id, ParScore = par, ExpectedKills = kills, ExpectedRewrites = rewrites, Keep = keep };

        /// <summary>
        /// One row per mission id. ParScore = StoryScore.Par(par time, 3 ships, kills, rewrites) (a test checks it).
        /// </summary>
        public static readonly StoryMedalRow[] Table =
        {
            // ACT I
            Row("signal-wake", 4200, 14, 1),
            Row("debris-run", 4200, 16, 1),
            Row("relay-siege", 4400, 22, 2),
            Row("the-fork", 4500, 22, 3),
            Row("the-watcher", 4000, 6, 1, StoryKeepRule.NoShipLost),   // a duel: the pylons are objects
            // ACT II
            Row("dark-sector", 4600, 26, 4),
            Row("courier", 4300, 16, 2),                                   // the courier itself is a rewritten Tank
            Row("echo", 4000, 8, 1, StoryKeepRule.NoShipLost),            // a duel: the only rewrite is ECHO itself
            Row("collapse", 4400, 20, 3),
            Row("the-divider", 4400, 20, 3),
            // ACT III
            Row("false-signal", 4600, 26, 3),
            Row("hive", 4900, 34, 5),
            Row("last-relay", 4400, 20, 3),
            Row("the-throne", 4300, 16, 3),
            Row("the-chorus", 4200, 10, 3),
            // Round 2 routes (vr2-routes, docs/vector-r2-vr2-routes.md)
            // (par 0 = worked out from the mission's own par time: those missions are not merged here yet)
            Row("scrap-field", 0, 22, 2),
            Row("lantern-line", 0, 18, 4),
            Row("split-signal", 0, 16, 3),
            Row("ghost-relay", 0, 20, 3),
            Row("the-quiet", 0, 16, 3),
            Row("the-key", 0, 12, 3),
        };

        private static readonly Dictionary<string, StoryMedalRow> ById = Table.ToDictionary(r => r.MissionId);

        public static bool HasRow(string missionId) => missionId != null && ById.ContainsKey(missionId);

        /// <summary>The row for a mission; a default one from its par time when the table has none (never null).</summary>
        public static StoryMedalRow RowFor(StoryMission mission)
        {
            if (mission == null) return new StoryMedalRow { MissionId = "", ParScore = StoryScore.Par(150f, 3, 15, 2), ExpectedKills = 15, ExpectedRewrites = 2, IsDefault = true };
            if (ById.TryGetValue(mission.Id, out var row))
            {
                if (row.ParScore > 0) return row;
                return new StoryMedalRow { MissionId = row.MissionId, ExpectedKills = row.ExpectedKills, ExpectedRewrites = row.ExpectedRewrites, Keep = row.Keep,
                    ParScore = StoryScore.Par(mission.ParSeconds, mission.Lives, row.ExpectedKills, row.ExpectedRewrites) };
            }
            return new StoryMedalRow { MissionId = mission.Id, ParScore = StoryScore.Par(mission.ParSeconds, mission.Lives, 15, 2), ExpectedKills = 15, ExpectedRewrites = 2, IsDefault = true };
        }

        public static StoryMedalRow RowFor(string missionId)
        {
            if (missionId != null && ById.TryGetValue(missionId, out var row) && row.ParScore > 0) return row;
            int index = StoryProgress.Campaign.IndexOf(missionId ?? "");
            return RowFor(index >= 0 ? StoryProgress.Campaign[index] : null);
        }

        /// <summary>The par time a run is measured against (Expert: tighter).</summary>
        public static float ParSeconds(StoryMission mission, bool expert) =>
            (mission?.ParSeconds ?? 150f) * (expert ? StoryExpertTuning.ParTimeScale : 1f);

        /// <summary>The par score (Expert: higher, rounded the same way).</summary>
        public static int ParScore(StoryMedalRow row, bool expert) =>
            expert ? (int)Math.Round(row.ParScore * StoryExpertTuning.ParScoreScale / StoryScore.Rounding) * StoryScore.Rounding : row.ParScore;

        /// <summary>The medals one attempt earned.</summary>
        public static StoryMedal Evaluate(StoryMedalRow row, StoryMedalAttempt attempt, bool expert = false)
        {
            var medals = StoryMedal.None;
            if (attempt.Score >= ParScore(row, expert)) medals |= StoryMedal.Score;
            if (attempt.Hits <= CleanHits) medals |= StoryMedal.Clean;
            bool keep = row.Keep switch
            {
                StoryKeepRule.NoShipLost => attempt.ShipsLeft >= attempt.StartShips,
                _ => attempt.Rewrites >= 1 && attempt.AlliesLost == 0,
            };
            if (keep) medals |= StoryMedal.Keep;
            return medals;
        }

        public static int CountOf(StoryMedal medals) => ((medals & StoryMedal.Score) != 0 ? 1 : 0) + ((medals & StoryMedal.Clean) != 0 ? 1 : 0) + ((medals & StoryMedal.Keep) != 0 ? 1 : 0);

        public static string Name(StoryMedal medal) => medal switch { StoryMedal.Score => "SCORE", StoryMedal.Clean => "CLEAN", StoryMedal.Keep => "KEEP", _ => "" };

        /// <summary>The medal's rule in a line, for this mission.</summary>
        public static string RuleText(StoryMedal medal, StoryMedalRow row, bool expert = false) => medal switch
        {
            StoryMedal.Score => $"Score {ParScore(row, expert):N0} or more.",
            StoryMedal.Clean => "Take at most 1 hit.",
            StoryMedal.Keep => row.Keep == StoryKeepRule.NoShipLost ? "Lose no ship." : "REWRITE at least once and lose no ally.",
            _ => "",
        };

        /// <summary>The read API: a mission's medal state (vr2-routes' route map tooltip uses this).</summary>
        public static StoryMedalInfo For(string missionId)
        {
            var row = RowFor(missionId);
            var record = StoryMedalProgress.Data.Find(missionId);
            return new StoryMedalInfo
            {
                Row = row,
                Best = (StoryMedal)(record?.Medals ?? 0),
                BestExpert = (StoryMedal)(record?.ExpertMedals ?? 0),
                BestScore = record?.BestScore ?? 0,
                BestExpertScore = record?.BestExpertScore ?? 0,
                ParScore = ParScore(row, false),
                ExpertParScore = ParScore(row, true),
            };
        }

        /// <summary>Medals earned over the registered missions (Story, Expert, or both).</summary>
        public static int Total(bool story = true, bool expert = true, int act = -1)
        {
            var campaign = StoryProgress.Campaign;
            var data = StoryMedalProgress.Data;
            int total = 0;
            foreach (var mission in campaign.Missions)
            {
                if (act >= 0 && mission.Act != act) continue;
                var record = data.Find(mission.Id);
                if (record == null) continue;
                if (story) total += CountOf((StoryMedal)record.Medals);
                if (expert) total += CountOf((StoryMedal)record.ExpertMedals);
            }
            return total;
        }

        public static int TotalForAct(int act, bool expert = false) => Total(!expert, expert, act);

        /// <summary>Medals there are to earn (Story or Expert), optionally in one act.</summary>
        public static int Possible(int act = -1) => StoryProgress.Campaign.Missions.Count(m => act < 0 || m.Act == act) * PerMission;
    }
}
