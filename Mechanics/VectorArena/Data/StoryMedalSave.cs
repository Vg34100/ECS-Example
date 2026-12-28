using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>One mission's best medals and scores (Story and Expert).</summary>
    public sealed class StoryMedalRecord
    {
        public string Id { get; set; } = "";
        /// <summary>Bits of <see cref="StoryMedal"/> ever earned on a normal run.</summary>
        public int Medals { get; set; }
        public int ExpertMedals { get; set; }
        public int BestScore { get; set; }
        public int BestExpertScore { get; set; }
    }

    /// <summary>
    /// vector_medals.json (version 1): medals per mission, the EXPERT MODE toggle, the hull color picked per ship and the
    /// medal rewards already announced. Its own file: the story save is campaign progress and the meta save is pinned.
    /// { "Version": 1, "Missions": [{ "Id": "signal-wake", "Medals": 3, ... }], "Expert": false,
    ///   "Colors": { "Needle": "signal" }, "Announced": ["colors-signal"] }
    /// </summary>
    public sealed class StoryMedalSaveData
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public List<StoryMedalRecord> Missions { get; set; } = new();
        /// <summary>EXPERT MODE picked on mission select (only used while it is unlocked).</summary>
        public bool Expert { get; set; }
        /// <summary>Hull color id per ship name (ArenaShipColors ids; missing = CLASSIC).</summary>
        public Dictionary<string, string> Colors { get; set; } = new();
        /// <summary>Reward ids whose unlock has been shown once.</summary>
        public List<string> Announced { get; set; } = new();

        public StoryMedalRecord Find(string id) => id == null ? null : Missions?.FirstOrDefault(r => r.Id == id);

        public StoryMedalRecord Record(string id)
        {
            var record = Find(id);
            if (record == null) { record = new StoryMedalRecord { Id = id }; Missions.Add(record); }
            return record;
        }

        public void Normalize()
        {
            Missions = (Missions ?? new List<StoryMedalRecord>()).Where(r => r != null && !string.IsNullOrEmpty(r.Id))
                .GroupBy(r => r.Id).Select(g => new StoryMedalRecord
                {
                    Id = g.Key,
                    Medals = g.Aggregate(0, (m, r) => m | (r.Medals & 7)),
                    ExpertMedals = g.Aggregate(0, (m, r) => m | (r.ExpertMedals & 7)),
                    BestScore = g.Max(r => Math.Max(0, r.BestScore)),
                    BestExpertScore = g.Max(r => Math.Max(0, r.BestExpertScore)),
                }).ToList();
            Colors = Colors == null ? new Dictionary<string, string>() : new Dictionary<string, string>(Colors, StringComparer.OrdinalIgnoreCase);
            Announced = (Announced ?? new List<string>()).Where(a => !string.IsNullOrEmpty(a)).Distinct().ToList();
            if (Version < CurrentVersion) Version = CurrentVersion;
        }

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static StoryMedalSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<StoryMedalSaveData>(json, Options) ?? throw new JsonException("empty medal save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>What <see cref="StoryMedalProgress.Record"/> made of a clear (for the debrief).</summary>
    public struct StoryMedalResult
    {
        public StoryMedal Earned;
        /// <summary>Medals this mission had before the clear (same set: Story or Expert).</summary>
        public StoryMedal Before;
        public StoryMedal New => Earned & ~Before;
        public int Score, BestBefore;
        public bool NewBest => Score > BestBefore;
        /// <summary>Rewards this clear reached (ids from StoryMedalRewards).</summary>
        public string[] Rewards;
    }

    /// <summary>
    /// The live medal save. Tests keep the in-memory store; only the running game installs the file store
    /// (<see cref="UseGameSave"/>), so tests never touch real saves.
    /// </summary>
    public static class StoryMedalProgress
    {
        public const string FileName = "vector_medals.json";

        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static StoryMedalSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static StoryMedalSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(StoryMedalSaveData.FromJson, out _data)) { _data = new StoryMedalSaveData(); _data.Normalize(); }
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

        public static void Persist()
        {
            StoryMedalSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            _store.Write(data.ToJson());
        }

        /// <summary>Records a clear: best medals and score (Story or Expert), saved. Returns what to show on the debrief.</summary>
        public static StoryMedalResult Record(string missionId, StoryMedal earned, int score, bool expert)
        {
            int totalBefore = StoryMedals.Total();
            var record = Data.Record(missionId);
            var result = new StoryMedalResult
            {
                Earned = earned, Score = score,
                Before = (StoryMedal)(expert ? record.ExpertMedals : record.Medals),
                BestBefore = expert ? record.BestExpertScore : record.BestScore,
            };
            if (expert) { record.ExpertMedals |= (int)earned & 7; record.BestExpertScore = Math.Max(record.BestExpertScore, score); }
            else { record.Medals |= (int)earned & 7; record.BestScore = Math.Max(record.BestScore, score); }
            int totalAfter = StoryMedals.Total();
            result.Rewards = StoryMedalRewards.Track.Where(r => r.Medals > totalBefore && r.Medals <= totalAfter).Select(r => r.Id).ToArray();
            StoryMedalRewards.ApplyEarned();
            Persist();
            return result;
        }
    }
}
