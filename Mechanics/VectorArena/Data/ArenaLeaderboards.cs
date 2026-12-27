using System;
using System.Linq;
using System.Text.Json;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Leaderboards.Data;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// vector_leaderboards.json (version 1): local top 10 per board. { "Version": 1, "Seeded": true, "Size": 10,
    /// "Boards": { "arcade@0": [ { "Score": 48210, "Date": 20261227, "Wave": 14, "Tag": "NEEDLE", "Seconds": 412,
    /// "Seed": 0, "Order": 3 } ], "daily": [...], "boss-rush": [...], "blitz": [...] }, "NextOrder": 4 }.
    /// Its own file, so vector_arcade.json is untouched. Seeded = the best scores already in vector_arcade.json were
    /// copied in once (score only: date, wave and ship were never saved, so they show as dashes).
    /// </summary>
    public sealed class ArenaLeaderboardSaveData : LeaderboardBook
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public bool Seeded { get; set; }

        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static ArenaLeaderboardSaveData FromJson(string json)
        {
            var data = JsonSerializer.Deserialize<ArenaLeaderboardSaveData>(json, Options) ?? throw new JsonException("empty leaderboard save");
            data.Normalize();
            return data;
        }
    }

    /// <summary>
    /// VECTOR's local leaderboards: one per mode, and one per VOLTAGE tier for ARCADE. Only ranked runs are recorded (the
    /// same rule as best scores: never the sandbox, never a DAILY practice run, never Story). Tests use the in-memory store.
    /// </summary>
    public static class ArenaLeaderboards
    {
        public const string FileName = "vector_leaderboards.json";

        private static readonly object Gate = new();
        private static ITextSaveStore _store = new MemoryTextSaveStore();
        private static ArenaLeaderboardSaveData _data;

        public static ITextSaveStore Store
        {
            get => _store;
            set { lock (Gate) { _store = value ?? new MemoryTextSaveStore(); _data = null; } }
        }

        public static ArenaLeaderboardSaveData Data
        {
            get
            {
                lock (Gate)
                {
                    if (_data != null) return _data;
                    if (!_store.TryRead(ArenaLeaderboardSaveData.FromJson, out _data)) { _data = new ArenaLeaderboardSaveData(); _data.Normalize(); }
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
            ArenaLeaderboardSaveData data;
            lock (Gate) data = _data;
            if (data == null) return;
            string json;
            lock (data) json = data.ToJson();
            _store.Write(json);
        }

        // ---------------- boards ----------------

        /// <summary>A board the LEADERBOARDS screen pages through: its key, title and accent mode.</summary>
        public readonly struct Board
        {
            public readonly string Key, Title;
            public readonly ArenaMode Mode;
            public readonly int Tier;
            public Board(string key, string title, ArenaMode mode, int tier) { Key = key; Title = title; Mode = mode; Tier = tier; }
        }

        public static string ArcadeKey(int tier) => "arcade@" + Math.Clamp(tier, 0, ArenaVoltage.MaxTier);
        public static string ModeKey(ArenaMode mode) => ArenaModes.Get(mode).Key;

        /// <summary>The key a run of <paramref name="mode"/> at <paramref name="tier"/> goes on.</summary>
        public static string KeyFor(ArenaMode mode, int tier) => mode == ArenaMode.Arcade ? ArcadeKey(tier) : ModeKey(mode);

        /// <summary>Every board in screen order: ARCADE per VOLTAGE tier (tier 0 first), then DAILY, BOSS RUSH, BLITZ.</summary>
        public static Board[] Boards()
        {
            var boards = Enumerable.Range(0, ArenaVoltage.MaxTier + 1)
                .Select(t => new Board(ArcadeKey(t), $"ARCADE  ·  {ArenaVoltage.TierName(t)}", ArenaMode.Arcade, t)).ToList();
            foreach (var mode in new[] { ArenaMode.Daily, ArenaMode.BossRush, ArenaMode.Blitz })
                boards.Add(new Board(ModeKey(mode), ArenaModes.Get(mode).Name, mode, 0));
            return boards.ToArray();
        }

        /// <summary>Boards worth paging to: every ARCADE tier unlocked so far, and every mode.</summary>
        public static Board[] VisibleBoards(int unlockedTier) =>
            Boards().Where(b => b.Mode != ArenaMode.Arcade || b.Tier <= Math.Max(0, unlockedTier) || Data.Top(b.Key).Count > 0).ToArray();

        /// <summary>Records one finished run. Returns its place (1..10) or 0 when it missed the board.</summary>
        public static int Submit(ArenaLeaderboardSaveData data, ArenaMode mode, int tier, LeaderboardEntry entry)
        {
            lock (data) return data.Submit(KeyFor(mode, tier), entry);
        }

        /// <summary>
        /// Once per file: copies the best scores vector_arcade.json already has (per tier, per mode, per day) so an old
        /// player's boards are not empty. True when it changed something (then persist).
        /// </summary>
        public static bool SeedFromArcade(ArenaLeaderboardSaveData data, ArenaArcadeSaveData arcade, int metaBest)
        {
            if (data.Seeded) return false;
            data.Seeded = true;
            if (arcade == null) return true;
            lock (data)
            {
                for (int tier = 0; tier <= ArenaVoltage.MaxTier; tier++)
                {
                    int best = arcade.Voltage?.Best(tier) ?? 0;
                    if (tier == 0) best = Math.Max(best, metaBest);
                    if (best > 0 && data.Top(ArcadeKey(tier)).Count == 0) data.Submit(ArcadeKey(tier), new LeaderboardEntry { Score = best });
                }
                foreach (var mode in new[] { ArenaMode.BossRush, ArenaMode.Blitz })
                {
                    int best = arcade.ModeBest(mode);
                    if (best > 0 && data.Top(ModeKey(mode)).Count == 0) data.Submit(ModeKey(mode), new LeaderboardEntry { Score = best });
                }
                if (data.Top(ModeKey(ArenaMode.Daily)).Count == 0 && arcade.Daily?.Bests != null)
                    foreach (var pair in arcade.Daily.Bests.Where(p => p.Value > 0))
                        if (int.TryParse(pair.Key, out int day))
                            data.Submit(ModeKey(ArenaMode.Daily), new LeaderboardEntry { Score = pair.Value, Date = day, Seed = day });
            }
            return true;
        }

        /// <summary>Called once the meta save is loaded (ArenaMetaSystem).</summary>
        public static void Prepare(int metaBest)
        {
            if (SeedFromArcade(Data, ArenaArcadeProgress.Data, metaBest)) Persist();
        }

        // ---------------- the DAILY result card ----------------

        /// <summary>Salt mixed into share codes so codes from another game never validate here.</summary>
        public const string ShareSalt = "VECTOR-DAILY";

        public static string ShareCode(int day, int score, int wave, ArenaShip ship) =>
            RunShareCode.Encode(day, score, wave, ShipTag(ship), ShareSalt);

        /// <summary>Three letters for a ship in a share code (VEC, NDL, ECH, ANC, TTH, PRS, HLO).</summary>
        public static string ShipTag(ArenaShip ship) => ship switch
        {
            ArenaShip.Vector => "VEC", ArenaShip.Needle => "NDL", ArenaShip.Echo => "ECH",
            ArenaShip.Anchor => "ANC", ArenaShip.Tether => "TTH", ArenaShip.Prism => "PRS", ArenaShip.Halo => "HLO", _ => "X",
        };

        /// <summary>The seed shown on the card: the day's world seed, as 6 hex digits (the same for everyone that day).</summary>
        public static string SeedLabel(int day) => (DateSeed.Seed(day, 1) & 0xFFFFFF).ToString("X6");
    }

    /// <summary>Where the run's leaderboard entry landed (run entity; set at settle time, read by the results screen).</summary>
    public struct ArenaLeaderboardResultComponent
    {
        public string Board;
        public int Place;
        public ArenaLeaderboardResultComponent(string board, int place) { Board = board; Place = place; }
    }
}
