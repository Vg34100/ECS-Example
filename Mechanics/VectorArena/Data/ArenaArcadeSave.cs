using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.Difficulty.Data;
using ECS_Base.Mechanics.Economy.Systems;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_arcade.json (version 1): meta module ranks and VOLTAGE progress. Kept out of vector-arena-meta.json, whose
    /// format is pinned. { "Version": 1, "ModuleRanks": [one int per module (17 since 2026-12-16; shorter files pad with 0)], "UnlockedTier": n, "SelectedTier": n, "BestScores": [11 ints] }.
    /// Modes (2026-12-13, additive: older files load with ARCADE selected and no mode bests): "SelectedMode": "arcade",
    /// "ModeBests": { "boss-rush": n, "blitz": n }, "Daily": { "RankedDay": 20261213, "Bests": { "20261213": n } }.
    /// </summary>
    public sealed class ArenaArcadeSaveData
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        /// <summary>Rank per meta module (index = ArenaMetaUpgrade). 0 = not bought yet.</summary>
        public int[] ModuleRanks { get; set; } = new int[ArenaMetaModules.Count];
        public DifficultyRecord Voltage { get; set; } = new DifficultyRecord();
        /// <summary>Key of the mode on the loadout's MODE row (ArenaModes key; unknown = ARCADE).</summary>
        public string SelectedMode { get; set; } = "arcade";
        /// <summary>Best score per mode key, for modes without their own record (BOSS RUSH, BLITZ). ARCADE uses the VOLTAGE bests.</summary>
        public Dictionary<string, int> ModeBests { get; set; } = new Dictionary<string, int>();
        /// <summary>DAILY: the day's ranked attempt and the best per day.</summary>
        public DailyRecord Daily { get; set; } = new DailyRecord();

        public int ModeBest(ArenaMode mode) => ModeBests != null && ModeBests.TryGetValue(ArenaModes.Get(mode).Key, out int best) ? best : 0;

        /// <summary>Records a finished ranked run of <paramref name="mode"/>. True when it beat the mode's best.</summary>
        public bool RecordModeScore(ArenaMode mode, int score)
        {
            if (score <= ModeBest(mode)) return false;
            ModeBests[ArenaModes.Get(mode).Key] = score;
            return true;
        }

        /// <summary>Fixes array lengths and ranges after a load (older/shorter files, hand edits).</summary>
        public void Normalize()
        {
            var ranks = new int[ArenaMetaModules.Count];
            if (ModuleRanks != null) Array.Copy(ModuleRanks, ranks, Math.Min(ModuleRanks.Length, ranks.Length));
            for (int i = 0; i < ranks.Length; i++) ranks[i] = Math.Clamp(ranks[i], 0, ArenaMetaModules.MaxRankOf(i));
            ModuleRanks = ranks;
            Voltage ??= new DifficultyRecord();
            Voltage.Normalize(ArenaVoltage.Ladder);
            SelectedMode = ArenaModes.Get(ArenaModes.FromKey(SelectedMode)).Key;
            ModeBests = (ModeBests ?? new Dictionary<string, int>()).Where(p => p.Value > 0 && ArenaModes.TryParse(p.Key, out _))
                .GroupBy(p => ArenaModes.Get(ArenaModes.FromKey(p.Key)).Key).ToDictionary(g => g.Key, g => g.Max(p => p.Value));
            Daily ??= new DailyRecord();
            Daily.Normalize(ArenaModes.DailyHistoryDays);
        }

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public string ToJson() => JsonSerializer.Serialize(this, Options);

        /// <summary>Parses a save. Throws on unreadable JSON (SafeSaveFile then falls back to the backup).</summary>
        public static ArenaArcadeSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaArcadeSaveData>(json, Options) ?? throw new JsonException("empty arcade save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>
    /// The live Arcade progress (module ranks, VOLTAGE). Tests use the in-memory store; only the running game installs the
    /// file store (<see cref="UseGameSave"/>), so tests never touch real saves.
    /// </summary>
    public static class ArenaArcadeProgress
    {
        public const string FileName = "vector_arcade.json";

        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaArcadeSaveData _data;

        /// <summary>Where the progress is saved. Setting it drops the loaded data (the next access loads from the new store).</summary>
        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; LoadedFromSave = false; } }
        }

        /// <summary>True when the data came from a save; false for a fresh one (it is seeded from the meta save on <see cref="Prepare"/>).</summary>
        public static bool LoadedFromSave { get; private set; }

        public static ArenaArcadeSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (_store.TryRead(ArenaArcadeSaveData.FromJson, out var loaded)) { _data = loaded; LoadedFromSave = true; }
                    else { _data = new ArenaArcadeSaveData(); _data.Normalize(); LoadedFromSave = false; }
                    return _data;
                }
            }
        }

        /// <summary>The game's store: vector_arcade.json in the (possibly sandboxed) save folder. Idempotent across restarts.</summary>
        public static void UseGameSave()
        {
            if (_store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
        }

        /// <summary>Forgets the loaded data (tests).</summary>
        public static void Reset() { lock (Gate) { _data = null; LoadedFromSave = false; } }

        /// <summary>
        /// Brings the arcade save in line with the meta save after it loads: every owned module is at least rank 1 (an old
        /// save with all modules owned becomes all rank 1), and a fresh file takes the meta BEST as the tier 0 best.
        /// True when something changed (then persist).
        /// </summary>
        public static bool Migrate(ArenaArcadeSaveData data, in ArenaMetaProgressionComponent meta, bool fresh)
        {
            bool changed = false;
            for (int i = 0; i < ArenaMetaModules.Count; i++)
                if (ModifierFlags.Has(meta.UnlockedMetaMask, i) && data.ModuleRanks[i] < 1) { data.ModuleRanks[i] = 1; changed = true; }
            if (fresh && meta.BestScore > 0 && data.Voltage.RecordScore(0, meta.BestScore)) changed = true;
            return changed;
        }

        /// <summary>Called once the meta save is loaded (ArenaMetaSystem).</summary>
        public static void Prepare(in ArenaMetaProgressionComponent meta)
        {
            var data = Data;
            if (Migrate(data, meta, !LoadedFromSave) || !LoadedFromSave) { Persist(); LoadedFromSave = true; }
        }

        public static void Persist()
        {
            ArenaArcadeSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            _store.Write(data.ToJson());
        }
    }
}
