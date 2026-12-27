using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.Achievements.Data;
using ECS_Base.Mechanics.Codex.Data;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_achievements.json (version 1): { "Version": 1, "CaughtUp": true, "Unlocked": [ { "Id": "ARCADE_WAVE_5",
    /// "Date": 20261227 } ], "Counters": { "rush.clears": 1 } }. Its own file (the meta save's format is pinned).
    /// CaughtUp = older saves have been read once (what they prove was unlocked silently, dated 0).
    /// </summary>
    public sealed class ArenaAchievementSaveData : AchievementRecord
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public bool CaughtUp { get; set; }

        public void Normalize() => NormalizeRecord(ArenaAchievements.Book);

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static ArenaAchievementSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaAchievementSaveData>(json, Options) ?? throw new JsonException("empty achievement save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>
    /// The live achievement progress. Tests use the in-memory store; only the running game installs the file store
    /// (<see cref="UseGameSave"/>), so tests never touch real saves.
    /// </summary>
    public static class ArenaAchievementProgress
    {
        public const string FileName = "vector_achievements.json";

        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaAchievementSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static ArenaAchievementSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(ArenaAchievementSaveData.FromJson, out _data)) { _data = new ArenaAchievementSaveData(); _data.Normalize(); }
                    return _data;
                }
            }
        }

        public static void UseGameSave()
        {
            if (_store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
        }

        /// <summary>Forgets the loaded data (tests).</summary>
        public static void Reset() { lock (Gate) _data = null; }

        /// <summary>Footage only: a brand-new player's achievements (already caught up, nothing earned).</summary>
        public static void ResetToFresh()
        {
            lock (Gate) { _data = new ArenaAchievementSaveData { CaughtUp = true }; _data.Normalize(); }
            Persist();
        }

        /// <summary>The facts from the live saves (the ones the game has loaded).</summary>
        public static ArenaAchievementFacts GatherFacts()
        {
            var codex = VectorCodex.Log;
            return new ArenaAchievementFacts
            {
                Story = StoryProgress.Save,
                Campaign = StoryProgress.Campaign,
                Arcade = ArenaArcadeProgress.Data,
                Challenges = ArenaChallengeProgress.Data,
                ShipUnlocked = ArenaShipProgress.IsUnlocked,
                WeaponUnlocked = ArenaChallengeProgress.IsUnlocked,
                AbilityUnlocked = ArenaChallengeProgress.IsUnlocked,
                Codex = codex,
                CodexDone = CodexCompletion.Of(codex, VectorCodexContent.Book.Entries),
                Own = Data,
            };
        }

        /// <summary>Progress toward <paramref name="achievement"/> from <paramref name="facts"/> (Target once earned).</summary>
        public static int Progress(AchievementDefinition achievement, ArenaAchievementFacts facts) =>
            AchievementTracker.Progress(achievement, facts?.Own ?? Data, a => ArenaAchievements.Measure(a, facts));

        /// <summary>
        /// Unlocks what <paramref name="facts"/> prove. The first call on a save that predates achievements (CaughtUp false)
        /// is silent: everything it proves is unlocked dated 0 and nothing is returned for a toast. Later calls return the
        /// newly earned ones (dated <paramref name="day"/>). Saves when anything changed.
        /// </summary>
        public static List<AchievementDefinition> Evaluate(ArenaAchievementSaveData data, ArenaAchievementFacts facts, int day)
        {
            bool silent = !data.CaughtUp;
            var earned = AchievementTracker.Evaluate(ArenaAchievements.Book, data, a => ArenaAchievements.Measure(a, facts), silent ? 0 : day, notify: !silent);
            if (silent) { data.CaughtUp = true; return new List<AchievementDefinition>(); }
            return earned;
        }

        /// <summary>Called once the other saves are loaded (ArenaMetaSystem): the silent catch-up for an older save.</summary>
        public static void Prepare()
        {
            var data = Data;
            if (data.CaughtUp) return;
            int before = data.Unlocked.Count;
            Evaluate(data, GatherFacts(), DateSeed.Today());
            Console.WriteLine($"[achievement] caught up from older saves: {data.Unlocked.Count - before} earned");
            Persist();
        }

        public static void Persist()
        {
            ArenaAchievementSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            string json;
            lock (data) json = data.ToJson();
            _store.Write(json);
        }
    }
}
