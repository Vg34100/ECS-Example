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
        /// <summary>Was 1200 before the economy pass (2026-12-15, DigEconomy): the first sentence took about 3 shifts.</summary>
        public const int FirstSentenceDebt = 20000;
        public const float NextSentenceDebtFactor = 1.75f;

        /// <summary>2 = licenses and milestones, 3 = economy pass (bigger debt, slower pay; 2026-12-15). Older saves are
        /// migrated once in <see cref="DigMetaStore.Parse"/>.</summary>
        public const int CurrentVersion = 3;
        public int Version { get; set; } = CurrentVersion;
        /// <summary>1 = first sentence; each served sentence can start a harder one (NG+).</summary>
        public int Sentence { get; set; } = 1;
        public int DebtTotal { get; set; } = FirstSentenceDebt;
        public int DebtPaid { get; set; }
        public int Iron { get; set; }
        public int Relics { get; set; }
        /// <summary>Banked gems (gems:resource only; see <see cref="DigEconomy"/>).</summary>
        public int Gems { get; set; }
        /// <summary>What gems are: "gold" (default) or "resource" (pending pick; scenario gems:, dev key F9 on the hub).</summary>
        public string GemMode { get; set; } = "resource"; // gems are their own currency by default (user pick 2026-12-15)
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

        // ---- Progression (plan step 3, 2026-12-15) ----
        /// <summary>Tool licenses held (ids from <see cref="DigLicenses"/>). A new inmate has none: pickaxe only.</summary>
        public List<string> Licenses { get; set; } = new List<string>();
        /// <summary>Debt milestones already fired (ids from <see cref="DigMilestones"/>; once per save, never per sentence).</summary>
        public List<string> Milestones { get; set; } = new List<string>();
        /// <summary>Warden cards waiting to be shown on the hub (milestone ids or shortcut card ids), oldest first.</summary>
        public List<string> PendingCards { get; set; } = new List<string>();
        /// <summary>How many tunneller routes the milestones have opened (0 = the tunneller won't work for you yet).</summary>
        public int TunnelRoutes { get; set; }
        /// <summary>Shortcuts paid off: 1 = a shift can start in biome 2, 2 = biome 3.</summary>
        public int Shortcuts { get; set; }
        /// <summary>Gold and iron already paid toward the next shortcut (partial payments persist across shifts).</summary>
        public int TunnelGold { get; set; }
        public int TunnelIron { get; set; }
        /// <summary>Share of banked gold (percent) sent to the tunneller at clock-out instead of the debt.</summary>
        public int TunnelDivert { get; set; }
        /// <summary>Biome index a shift starts in (0..<see cref="Shortcuts"/>).</summary>
        public int StartBiome { get; set; }
        /// <summary>Keyboard/mouse rebinds of the tool actions (<see cref="DigControls"/>; null = defaults).</summary>
        public Dictionary<string, string[]> Bindings { get; set; }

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
            state.Licenses ??= new List<string>();
            state.Milestones ??= new List<string>();
            state.PendingCards ??= new List<string>();
            if (state.DebtTotal <= 0) state.DebtTotal = DigMetaState.FirstSentenceDebt;
            if (state.Sentence <= 0) state.Sentence = 1;
            DigUpgrades.MigrateRetiredUpgrades(state);
            DigMilestones.MigrateToLicenses(state);
            DigEconomy.MigrateEconomy(state);
            return state;
        }

        public static DigMetaState Load(ITextSaveStore store) =>
            store != null && store.TryRead(Parse, out var state) ? state : new DigMetaState();

        public static void Save(ITextSaveStore store, DigMetaState state) => store?.Write(Serialize(state));

        public static void SaveCurrent() => Save(Store, Current);
    }
}
