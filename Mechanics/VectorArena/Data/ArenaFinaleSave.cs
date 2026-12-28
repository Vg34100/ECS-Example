using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_finale.json (version 1): the Arcade finish line's records. Its own file (the meta save format is pinned and
    /// vector_arcade.json belongs to the economy).
    /// { "Version": 1, "RunsCompleted": 3, "CompletedTiers": [0, 2], "BestLoops": { "Arcade": 2 }, "Beaten": ["Architect"],
    ///   "SecretFound": false, "SecretHintSeen": true }
    /// BestLoops counts final bosses beaten in one run (loop 1 done = 1). Unknown boss names are dropped on load.
    /// </summary>
    public sealed class ArenaFinaleSaveData
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public int RunsCompleted { get; set; }
        public List<int> CompletedTiers { get; set; } = new();
        public Dictionary<string, int> BestLoops { get; set; } = new();
        public List<string> Beaten { get; set; } = new();
        public bool SecretFound { get; set; }
        public bool SecretHintSeen { get; set; }

        public void Normalize()
        {
            Version = CurrentVersion;
            RunsCompleted = Math.Max(0, RunsCompleted);
            CompletedTiers = (CompletedTiers ?? new List<int>()).Where(t => t >= 0).Distinct().OrderBy(t => t).ToList();
            BestLoops = (BestLoops ?? new Dictionary<string, int>()).Where(p => !string.IsNullOrEmpty(p.Key) && p.Value > 0)
                .ToDictionary(p => p.Key, p => p.Value);
            Beaten = (Beaten ?? new List<string>()).Where(n => Enum.TryParse<ArenaBossKind>(n, true, out var k) && ArenaFinaleRules.IsFinalBoss(k))
                .Select(n => Enum.Parse<ArenaBossKind>(n, true).ToString()).Distinct().ToList();
        }

        public bool HasBeaten(ArenaBossKind kind) => Beaten?.Contains(kind.ToString()) ?? false;
        public bool TierCompleted(int tier) => CompletedTiers?.Contains(tier) ?? false;
        public int BestLoop(ArenaMode mode) => BestLoops != null && BestLoops.TryGetValue(mode.ToString(), out int loops) ? loops : 0;

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static ArenaFinaleSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaFinaleSaveData>(json, Options) ?? throw new JsonException("empty finale save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>The live finale records. Tests use the in-memory store; only the running game installs the file store.</summary>
    public static class ArenaFinaleProgress
    {
        public const string FileName = "vector_finale.json";
        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaFinaleSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static ArenaFinaleSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(ArenaFinaleSaveData.FromJson, out _data)) { _data = new ArenaFinaleSaveData(); _data.Normalize(); }
                    return _data;
                }
            }
        }

        public static void UseGameSave()
        {
            if (_store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
        }

        public static void Reset() { lock (Gate) _data = null; }

        /// <summary>A final boss was beaten in a ranked run (saved at once).</summary>
        public static void NoteBeaten(ArenaBossKind kind, int tier, ArenaMode mode, int loopsCompleted, bool secret)
        {
            var data = Data;
            if (!data.HasBeaten(kind)) data.Beaten.Add(kind.ToString());
            if (loopsCompleted == 1) data.RunsCompleted++;
            if (mode == ArenaMode.Arcade && !data.TierCompleted(tier)) { data.CompletedTiers.Add(tier); data.CompletedTiers.Sort(); }
            if (loopsCompleted > data.BestLoop(mode)) data.BestLoops[mode.ToString()] = loopsCompleted;
            if (secret) data.SecretFound = true;
            Persist();
        }

        public static void NoteHint()
        {
            if (Data.SecretHintSeen) return;
            Data.SecretHintSeen = true;
            Persist();
        }

        public static void Persist()
        {
            ArenaFinaleSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            _store.Write(data.ToJson());
        }
    }
}
