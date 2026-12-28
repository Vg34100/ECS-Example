using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Achievements.Data;
using ECS_Base.Mechanics.Challenges.Data;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Everything the achievements read, gathered from the saves that already exist (Story, Arcade/VOLTAGE, challenges,
    /// ships, Codex) plus the achievement save's own counters for goals nothing else records (a BOSS RUSH clear, the BLITZ
    /// wave, a close call). Because almost every goal reads saved data, an old save earns what it already proves on first
    /// load. Built by <see cref="ArenaAchievementProgress.GatherFacts"/>; tests build their own.
    /// </summary>
    public sealed class ArenaAchievementFacts
    {
        public VectorStorySaveData Story = new();
        public StoryCampaign Campaign = VectorStory.Campaign;
        public ArenaArcadeSaveData Arcade = new();
        public ChallengeRecord Challenges = new();
        public Func<ArenaShip, bool> ShipUnlocked = ship => ship == ArenaShip.Vector;
        public Func<ArenaLoadoutWeapon, bool> WeaponUnlocked = ArenaChallenges.IsStarter;
        public Func<ArenaLoadoutAbility, bool> AbilityUnlocked = ArenaChallenges.IsStarter;
        public CodexLog Codex;
        public CodexCompletion CodexDone = new(0, 1);
        public AchievementRecord Own = new();

        public int Lifetime(string counter) => Challenges?.LifetimeValue(counter) ?? 0;
        public int ActsCleared(int act) => Campaign == null || Story == null ? 0 : (act < 0 ? StoryProgress.CompletedCount(Story, Campaign) : StoryProgress.MainSlotsCleared(Story, Campaign, act));
        public int ActSize(int act) => Campaign == null ? 0 : StoryProgress.MainSlots(Campaign, act);
        public bool ActDone(int act) => ActSize(act) > 0 && ActsCleared(act) >= ActSize(act);

        /// <summary>Missions (optionally of one act) whose saved SP bonuses include every bit of <paramref name="bonusMask"/>.</summary>
        public int MissionsWithBonus(int bonusMask, int act = -1)
        {
            if (Campaign == null || Story == null) return 0;
            int count = 0;
            for (int i = 0; i < Campaign.Count; i++)
            {
                if (act > 0 && Campaign[i].Act != act) continue;
                var record = StoryProgress.Find(Story, Campaign[i].Id);
                if (record != null && record.Completed && (record.BonusMask & bonusMask) == bonusMask) count++;
            }
            return count;
        }

        public int MissionCount(int act = -1) => Campaign == null ? 0 : act > 0 ? ActSize(act) : Campaign.Count;
        public int UnlockedTier => Arcade?.Voltage?.UnlockedTier ?? 0;
        public int DailiesPlayed => Math.Max(Own?.Counter(ArenaAchievements.Counters.Dailies) ?? 0, Arcade?.Daily?.Bests?.Count(p => p.Value > 0) ?? 0);
    }

    /// <summary>
    /// VECTOR's achievements (round 1 toward release, 2026-12-27). Ids are the future Steamworks API names, 1:1 (see
    /// docs/steam-mapping.md): never rename or reuse one that shipped; append new ones. Each row says how to measure its
    /// progress from <see cref="ArenaAchievementFacts"/>. Arcade goals read the challenge counters, which only count in
    /// ranked ARCADE and ranked DAILY runs (never the sandbox); mode goals read the Arcade save or this save's own counters.
    /// </summary>
    public static class ArenaAchievements
    {
        /// <summary>Counters kept in vector_achievements.json (fed by ArenaAchievementSystem, ranked runs only).</summary>
        public static class Counters
        {
            public const string RushClears = "rush.clears";     // sum: BOSS RUSH runs cleared
            public const string BlitzWave = "blitz.wave";       // high-water: wave reached in BLITZ
            public const string Dailies = "daily.runs";         // sum: ranked DAILY runs finished
            public const string CloseCalls = "close-calls";     // sum: bosses defeated with 1 health or less left
            public const string Runs = "runs";                  // sum: ranked Arcade-family runs finished
        }

        public const string GroupStory = "STORY", GroupArcade = "ARCADE", GroupModes = "MODES", GroupBosses = "BOSSES",
            GroupSkill = "SKILL", GroupRewrite = "REWRITE", GroupShips = "SHIPS", GroupLoadout = "LOADOUT", GroupSecret = "SECRET";

        /// <summary>List order of the groups on the ACHIEVEMENTS screen.</summary>
        public static readonly string[] Groups = { GroupStory, GroupArcade, GroupModes, GroupBosses, GroupSkill, GroupRewrite, GroupShips, GroupLoadout, GroupSecret };

        private sealed class Row
        {
            public AchievementDefinition Definition;
            public Func<ArenaAchievementFacts, int> Measure;
        }

        private static Row A(string id, string group, string title, string text, int target, Func<ArenaAchievementFacts, int> measure, bool secret = false) =>
            new() { Definition = new AchievementDefinition { Id = id, Group = group, Title = title, Text = text, Target = target, Secret = secret }, Measure = measure };

        private static int Yes(bool value) => value ? 1 : 0;
        private static string Boss(ArenaBossKind kind) => ArenaChallenges.Counters.Boss(kind);

        private static readonly Row[] Rows =
        {
            // ---- Story ----
            A("STORY_FIRST_MISSION", GroupStory, "FIRST LIGHT", "Clear the first Story mission.", 1, f => Yes(f.ActsCleared(-1) >= 1)),
            A("STORY_ACT_1", GroupStory, "ACT I COMPLETE", "Clear every mission of Act I.", 1, f => Yes(f.ActDone(1))),
            A("STORY_ACT_2", GroupStory, "ACT II COMPLETE", "Clear every mission of Act II.", 1, f => Yes(f.ActDone(2))),
            A("STORY_ACT_3", GroupStory, "ACT III COMPLETE", "Clear every mission of Act III.", 1, f => Yes(f.ActDone(3))),
            A("STORY_ENDING", GroupStory, "THE GRID IS LIT", "Finish the Story.", 1, f => Yes(f.Story?.CampaignComplete ?? false)),
            A("STORY_FLEET_ACT_1", GroupStory, "NOBODY LEFT BEHIND", "Earn the FLEET INTACT bonus on every Act I mission.", 1,
                f => Yes(f.MissionCount(1) > 0 && f.MissionsWithBonus(StoryProgress.BonusFleetIntact, 1) >= f.MissionCount(1))),
            A("STORY_PAR_10", GroupStory, "ON THE CLOCK", "Beat the par time on 10 Story missions.", 10, f => f.MissionsWithBonus(StoryProgress.BonusPar)),
            A("STORY_ALL_MEDALS", GroupStory, "FULL MARKS", "Earn every bonus on every Story mission.", 1,
                f => Yes(f.MissionCount() > 0 && f.MissionsWithBonus(StoryProgress.BonusClear | StoryProgress.BonusFleetIntact | StoryProgress.BonusPar) >= f.MissionCount())),

            // ---- Arcade ----
            A("ARCADE_WAVE_5", GroupArcade, "WARMED UP", "Reach wave 5 in an Arcade run.", 5, f => f.Lifetime(ArenaChallenges.Counters.Wave)),
            A("ARCADE_WAVE_10", GroupArcade, "DOUBLE DIGITS", "Reach wave 10 in an Arcade run.", 10, f => f.Lifetime(ArenaChallenges.Counters.Wave)),
            A("ARCADE_WAVE_20", GroupArcade, "LONG HAUL", "Reach wave 20 in an Arcade run.", 20, f => f.Lifetime(ArenaChallenges.Counters.Wave)),
            A("ARCADE_WAVE_30", GroupArcade, "SECOND LOOP", "Reach wave 30 in an Arcade run.", 30, f => f.Lifetime(ArenaChallenges.Counters.Wave)),
            A("ARCADE_KILLS_1000", GroupArcade, "THOUSAND POINTS OF LIGHT", "Destroy 1,000 enemies across your Arcade runs.", 1000, f => f.Lifetime(ArenaChallenges.Counters.Kills)),
            A("VOLTAGE_1", GroupArcade, "LIVE WIRE", "Unlock VOLTAGE 1: beat the wave 10 boss.", 1, f => f.UnlockedTier),
            A("VOLTAGE_3", GroupArcade, "HIGH TENSION", "Unlock VOLTAGE 3.", 3, f => f.UnlockedTier),
            A("VOLTAGE_5", GroupArcade, "OVERLOAD", "Unlock VOLTAGE 5.", 5, f => f.UnlockedTier),
            A("VOLTAGE_MAX", GroupArcade, "FULL VOLTAGE", "Unlock the last VOLTAGE tier.", 1, f => Yes(f.UnlockedTier >= ArenaVoltage.MaxTier)),

            // ---- Modes ----
            A("MODE_DAILY", GroupModes, "SAME TIME TOMORROW", "Finish a ranked DAILY run.", 1, f => f.DailiesPlayed),
            A("MODE_DAILY_7", GroupModes, "REGULAR", "Finish 7 ranked DAILY runs.", 7, f => f.DailiesPlayed),
            A("MODE_BOSS_RUSH", GroupModes, "RUSH CLEARED", "Beat every boss in one BOSS RUSH.", 1, f => f.Own.Counter(Counters.RushClears)),
            A("MODE_BLITZ_15", GroupModes, "AGAINST THE CLOCK", "Reach wave 15 in BLITZ.", 15, f => f.Own.Counter(Counters.BlitzWave)),

            // ---- Bosses (Arcade) ----
            A("BOSS_WATCHER", GroupBosses, "EYE CONTACT", "Defeat THE WATCHER in the Arcade.", 1, f => f.Lifetime(Boss(ArenaBossKind.Eye))),
            A("BOSS_DIVIDER", GroupBosses, "SPLIT DECISION", "Defeat THE DIVIDER in the Arcade.", 1, f => f.Lifetime(Boss(ArenaBossKind.Worm))),
            A("BOSS_FALSE_MIND", GroupBosses, "CLEAR THOUGHTS", "Defeat THE FALSE MIND in the Arcade.", 1, f => f.Lifetime(Boss(ArenaBossKind.Brain))),
            A("BOSS_KING", GroupBosses, "CHECKMATE", "Defeat THE KING in the Arcade.", 1, f => f.Lifetime(Boss(ArenaBossKind.King))),
            A("BOSS_INSECT", GroupBosses, "PEST CONTROL", "Defeat THE INSECT in the Arcade.", 1, f => f.Lifetime(Boss(ArenaBossKind.Insect))),
            A("BOSS_HARD", GroupBosses, "HARD LINE", "Defeat a HARD MODE boss.", 1, f => f.Lifetime(ArenaChallenges.Counters.HardBosses)),

            // ---- Skill ----
            A("SKILL_FLAWLESS_5", GroupSkill, "UNTOUCHED", "Reach wave 5 without taking a hit.", 5, f => f.Lifetime(ArenaChallenges.Counters.FlawlessWave)),
            A("SKILL_UNHIT_100", GroupSkill, "GHOST", "Destroy 100 enemies in a row without taking a hit.", 100, f => f.Lifetime(ArenaChallenges.Counters.UnhitKills)),
            A("SKILL_GRAZE_500", GroupSkill, "CLOSE SHAVE", "Graze 500 enemy shots across your Arcade runs.", 500, f => f.Lifetime(ArenaChallenges.Counters.Grazes)),

            // ---- REWRITE ----
            A("REWRITE_FIRST", GroupRewrite, "CHANGE OF HEART", "REWRITE an enemy in the Arcade.", 1, f => f.Lifetime(ArenaChallenges.Counters.Rewrites)),
            A("REWRITE_100", GroupRewrite, "CONVERTER", "REWRITE 100 enemies across your Arcade runs.", 100, f => f.Lifetime(ArenaChallenges.Counters.Rewrites)),
            A("REWRITE_SQUAD", GroupRewrite, "FULL SQUAD", "Hold 3 REWRITE allies at once.", 3, f => f.Lifetime(ArenaChallenges.Counters.AlliesAtOnce)),

            // ---- Ships ----
            A("SHIP_SECOND", GroupShips, "NEW HULL", "Unlock a second ship.", 1, f => Yes(ArenaShips.All.Any(s => s.Ship != ArenaShip.Vector && !s.Unreleased && f.ShipUnlocked(s.Ship)))),
            A("SHIP_PRISM", GroupShips, "SPECTRUM", "Unlock PRISM.", 1, f => Yes(f.ShipUnlocked(ArenaShip.Prism))),
            A("SHIP_ALL", GroupShips, "HANGAR FULL", "Unlock every ship.", 1, f => Yes(ArenaShips.All.Where(s => !s.Unreleased).All(s => f.ShipUnlocked(s.Ship)))),

            // ---- Loadout ----
            A("LOADOUT_ALL_WEAPONS", GroupLoadout, "ARSENAL", "Unlock every Arcade weapon.", 1, f => Yes(Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().All(f.WeaponUnlocked))),
            A("LOADOUT_ALL_ABILITIES", GroupLoadout, "TOOLKIT", "Unlock every Arcade ability.", 1, f => Yes(Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().All(f.AbilityUnlocked))),
            A("LOADOUT_EVOLVE", GroupLoadout, "EVOLVED", "Take an EVOLVED upgrade.", 1, f => Yes(EvolutionsTaken(f) > 0)),
            A("CHALLENGES_10", GroupLoadout, "CHALLENGER", "Complete 10 Arcade challenges.", 10, f => f.Challenges?.Completed?.Count ?? 0),
            A("CHALLENGES_ALL", GroupLoadout, "NOTHING LEFT TO PROVE", "Complete every Arcade challenge.", 1,
                f => Yes(f.Challenges != null && ArenaChallenges.Book.All.All(c => f.Challenges.IsCompleted(c.Id)))),
            A("META_MAX_MODULE", GroupLoadout, "FULLY CHARGED", "Raise a meta module to its top rank.", 1,
                f => Yes(f.Arcade?.ModuleRanks != null && Enumerable.Range(0, Math.Min(f.Arcade.ModuleRanks.Length, ArenaMetaModules.Count)).Any(i => ArenaMetaModules.MaxRankOf(i) > 1 && f.Arcade.ModuleRanks[i] >= ArenaMetaModules.MaxRankOf(i)))),

            // ---- Secret ----
            A("SECRET_CLOSE_CALL", GroupSecret, "BY A THREAD", "Defeat a boss with 1 health left.", 1, f => f.Own.Counter(Counters.CloseCalls), secret: true),
            A("SECRET_CODEX", GroupSecret, "ARCHIVIST", "Discover every Codex entry.", 1, f => Yes(f.CodexDone.Total > 0 && f.CodexDone.IsComplete), secret: true),
        };

        public static readonly AchievementBook Book = new(Rows.Select(r => r.Definition));
        private static readonly Dictionary<string, Func<ArenaAchievementFacts, int>> Measures = Rows.ToDictionary(r => r.Definition.Id, r => r.Measure);

        /// <summary>Progress of <paramref name="achievement"/> from <paramref name="facts"/> (0 when the id is unknown).</summary>
        public static int Measure(AchievementDefinition achievement, ArenaAchievementFacts facts) =>
            achievement != null && facts != null && Measures.TryGetValue(achievement.Id, out var measure) ? measure(facts) : 0;

        public static int EvolutionsTaken(ArenaAchievementFacts facts)
        {
            if (facts.Codex == null) return 0;
            int taken = 0;
            foreach (ArenaEvolutionKind kind in Enum.GetValues(typeof(ArenaEvolutionKind)))
                if (facts.Codex.Get(ECS_Base.Mechanics.VectorArena.Codex.VectorCodexIds.Evolution(kind), CodexStats.Picks) > 0) taken++;
            return taken;
        }

        /// <summary>Achievements in screen order: by group, then table order.</summary>
        public static AchievementDefinition[] ScreenOrder() =>
            Book.All.Select((a, i) => (a, i)).OrderBy(p => Math.Max(0, Array.IndexOf(Groups, p.a.Group))).ThenBy(p => p.i).Select(p => p.a).ToArray();

        /// <summary>Segments on an achievement row.</summary>
        public const int MaxPips = 5;
    }
}
