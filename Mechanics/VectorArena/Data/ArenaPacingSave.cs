using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_pacing.json (version 1): { "Version": 1, "Migrated": true, "FullPool": false, "Introduced": ["Splitter"] }.
    /// FullPool = an older save with Arcade progress (every enemy from the start, no NEW CONTACT cards). Introduced = roles
    /// whose card has been shown.
    /// </summary>
    public sealed class ArenaPacingSaveData
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public bool Migrated { get; set; }
        public bool FullPool { get; set; }
        public List<string> Introduced { get; set; } = new();

        public void Normalize() => Introduced = (Introduced ?? new List<string>()).Where(r => Enum.TryParse<ArenaEnemyRole>(r, out _)).Distinct().ToList();

        public bool WasIntroduced(ArenaEnemyRole role) => Introduced.Contains(role.ToString());

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);
        public static ArenaPacingSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaPacingSaveData>(json, Options) ?? throw new JsonException("empty pacing save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>
    /// The live pacing state. Only the running game (file store, <see cref="UseGameSave"/>) gates enemies: the in-memory
    /// store (tests, the simulator) always plays the full pool, so nothing else changes under them.
    /// </summary>
    public static class ArenaPacingProgress
    {
        public const string FileName = "vector_pacing.json";
        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaPacingSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static ArenaPacingSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(ArenaPacingSaveData.FromJson, out _data)) { _data = new ArenaPacingSaveData(); _data.Normalize(); }
                    return _data;
                }
            }
        }

        public static void UseGameSave()
        {
            if (_store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
        }

        /// <summary>Gating is on: the game's own save, migrated, not an old save with the full pool.</summary>
        public static bool Enforced => _store is FileTextSaveStore && Data.Migrated && !Data.FullPool;

        /// <summary>Lifetime challenge counters (the ladder's counters).</summary>
        public static int Counter(string name) => ArenaChallengeProgress.Data.LifetimeValue(name);

        /// <summary>The role that spawns in an Arcade run for <paramref name="role"/> (gated on a fresh save).</summary>
        public static ArenaEnemyRole Pick(ArenaEnemyRole role) => Enforced ? ArenaPacing.Pick(role, Counter, false) : role;

        /// <summary>
        /// Once per save: any Arcade progress (best score, CORE, a VOLTAGE tier, a kill counted by challenges) keeps the full
        /// pool; a new player starts with the fresh pool. True when something changed.
        /// </summary>
        public static bool Migrate(ArenaPacingSaveData data, in ArenaMetaProgressionComponent meta, ArenaArcadeSaveData arcade, ECS_Base.Mechanics.Challenges.Data.ChallengeRecord challenges)
        {
            if (data.Migrated) return false;
            data.Migrated = true;
            bool progress = meta.BestScore > 0 || meta.Currency > 0;
            if (arcade?.Voltage != null) progress |= arcade.Voltage.UnlockedTier > 0;
            if (challenges != null) progress |= challenges.LifetimeValue(ArenaChallenges.Counters.Kills) > 0;
            data.FullPool = progress;
            return true;
        }

        /// <summary>Called once the other saves are loaded (ArenaMetaSystem, after the challenges).</summary>
        public static void Prepare(in ArenaMetaProgressionComponent meta)
        {
            if (_store is not FileTextSaveStore) return;
            if (Migrate(Data, meta, ArenaArcadeProgress.Data, ArenaChallengeProgress.Data)) Persist();
        }

        /// <summary>Footage only (autoplay "pacing:fresh"): a brand-new player's pool.</summary>
        public static void ResetToFresh()
        {
            lock (Gate) { _data = new ArenaPacingSaveData { Migrated = true, FullPool = false }; }
            Persist();
        }

        public static void MarkIntroduced(ArenaEnemyRole role)
        {
            var data = Data;
            lock (data) { if (data.WasIntroduced(role)) return; data.Introduced.Add(role.ToString()); }
            Persist();
        }

        public static void Persist()
        {
            ArenaPacingSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            string json;
            lock (data) json = data.ToJson();
            _store.Write(json);
        }
    }
}
