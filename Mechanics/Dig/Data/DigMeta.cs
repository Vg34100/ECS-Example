using System;
using System.Collections.Generic;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Everything Dig keeps between runs (dig_meta.json in Dig's save folder): the sentence (debt), iron, relics,
    /// upgrade ranks, records and the last run's summary. Plain properties, serialized explicitly by <see cref="DigMetaStore"/>.
    /// </summary>
    public sealed class DigMetaState
    {
        public const int FirstSentenceDebt = 1200;
        public const float NextSentenceDebtFactor = 1.75f;

        public int Version { get; set; } = 1;
        /// <summary>1 = first sentence; each served sentence can start a harder one (NG+).</summary>
        public int Sentence { get; set; } = 1;
        public int DebtTotal { get; set; } = FirstSentenceDebt;
        public int DebtPaid { get; set; }
        public int Iron { get; set; }
        public int Relics { get; set; }
        public Dictionary<string, int> Ranks { get; set; } = new Dictionary<string, int>();
        public int Runs { get; set; }
        public int Deaths { get; set; }
        public int Extractions { get; set; }
        public int BestDepthMetres { get; set; }
        public int DiveBestMetres { get; set; }
        public int ContractBest { get; set; }
        /// <summary>The debt hit zero and the win screen has not been answered yet.</summary>
        public bool SentenceServed { get; set; }
        public DigRunReport LastRun { get; set; }

        public int DebtRemaining => Math.Max(0, DebtTotal - DebtPaid);
        public int RankOf(string id) => Ranks != null && Ranks.TryGetValue(id, out int r) ? r : 0;
    }

    /// <summary>What the summary screen shows (also kept as the hub's "last shift").</summary>
    public sealed class DigRunReport
    {
        public string Mode { get; set; }
        public string Outcome { get; set; }
        public string Cause { get; set; }
        public int GoldBanked { get; set; }
        public int GoldLost { get; set; }
        public int IronBanked { get; set; }
        public int RelicsBanked { get; set; }
        public int DepthMetres { get; set; }
        public float Seconds { get; set; }
        public string Objective { get; set; }
        public bool ObjectiveDone { get; set; }
        public int Score { get; set; }
        /// <summary>Shift: lifts reached (0 if it died on level 1).</summary>
        public int LevelsDescended { get; set; }
        public int DepthBonus { get; set; }
    }

    /// <summary>Loads and saves <see cref="DigMetaState"/>. Memory store by default (tests); the game calls <see cref="UseGameSave"/>.</summary>
    public static class DigMetaStore
    {
        public const string FileName = "dig_meta.json";
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true, IncludeFields = false };

        public static ITextSaveStore Store { get; set; } = new MemoryTextSaveStore();
        private static DigMetaState _current;

        /// <summary>The game's state (loaded on first use from <see cref="Store"/>).</summary>
        public static DigMetaState Current
        {
            get => _current ??= Load(Store);
            set => _current = value;
        }

        public static void UseGameSave()
        {
            if (Store is FileTextSaveStore) return;
            Store = new FileTextSaveStore(() => SaveLocation.File(FileName));
            _current = null;
        }

        public static string Serialize(DigMetaState state) => JsonSerializer.Serialize(state, Options);

        public static DigMetaState Parse(string text)
        {
            var state = JsonSerializer.Deserialize<DigMetaState>(text, Options) ?? throw new FormatException("empty dig save");
            state.Ranks ??= new Dictionary<string, int>();
            if (state.DebtTotal <= 0) state.DebtTotal = DigMetaState.FirstSentenceDebt;
            if (state.Sentence <= 0) state.Sentence = 1;
            DigUpgrades.MigrateRetiredUpgrades(state);
            return state;
        }

        public static DigMetaState Load(ITextSaveStore store) =>
            store != null && store.TryRead(Parse, out var state) ? state : new DigMetaState();

        public static void Save(ITextSaveStore store, DigMetaState state) => store?.Write(Serialize(state));

        public static void SaveCurrent() => Save(Store, Current);
    }
}
