using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>How a CONTRACT day ended.</summary>
    public enum DigContractDayEnd { None, LeftOnTime, LeftBehind, Died, WalkedAway }

    /// <summary>Where the contract stands after a day: still running, paid (quota met on the last day) or failed.</summary>
    public enum DigContractVerdict { Running, Paid, Failed }

    /// <summary>
    /// One CONTRACT in progress, carried from day to day (each day is its own world, like a shift level): which contract
    /// of the chain, which day, the quota, what is banked, the miner's kit, and how the last day went.
    /// </summary>
    public sealed class DigContractState
    {
        public int Seed;
        /// <summary>1-based contract number in the chain (the quota grows with it).</summary>
        public int Contract = 1;
        /// <summary>0-based day of this contract.</summary>
        public int Day;
        public int Quota;
        /// <summary>Haul banked toward the quota so far (spent at the supply rack too: gear costs quota progress).</summary>
        public int Banked;
        public int BankedToday;
        public int LostToday;
        public int SpentToday;
        public int KillsToday;
        public float SecondsToday;
        public float MaxDepthToday;
        public DigContractDayEnd LastDay;
        public DigContractVerdict Verdict;
        /// <summary>Contracts paid in this chain (the record).</summary>
        public int Paid;
        /// <summary>The miner between days (kit bought at the rack stays for the whole chain); null = fresh loadout.</summary>
        public DigPlayerComponent? Player;
        public float MaxHealth;
        /// <summary>One-time rack wares already bought this chain (not offered again).</summary>
        public HashSet<DigShopItemType> Owned = new HashSet<DigShopItemType>();
        /// <summary>Set once the day's world has been closed (CloseDay is idempotent).</summary>
        public bool DayClosed;

        public int Days => DigContractRules.DaysPerContract;
        public bool LastDayOfContract => Day >= Days - 1;
        public int DaysLeftAfterToday => Math.Max(0, Days - 1 - Day);

        /// <summary>The day's site seed (same contract seed and day = same site).</summary>
        public int SiteSeed => unchecked(Seed * 31 + Contract * 7919 + Day * 104729 + 11);

        public static DigContractState New(int seed, int contract = 1) => new DigContractState
        {
            Seed = seed,
            Contract = Math.Max(1, contract),
            Quota = DigContractRules.Quota(Math.Max(1, contract)),
        };
    }

    /// <summary>One ware of the CONTRACT supply rack (at the site lift): what it is, its price, whether it is bought once per chain.</summary>
    public readonly struct DigContractWare
    {
        public readonly DigShopItemType Type;
        public readonly int Price;
        /// <summary>Kit that stays (bought once per chain); otherwise a consumable offered every day.</summary>
        public readonly bool Once;
        public DigContractWare(DigShopItemType type, int price, bool once) { Type = type; Price = price; Once = once; }
    }

    /// <summary>
    /// CONTRACT (variant `dig-contract`): take a contract, go down, haul enough out before time runs out, meet a quota
    /// over several days. Every number is here.
    /// - A contract is <see cref="DaysPerContract"/> days; each day is a fresh site (room-template map, the same room scale
    ///   as Main shift levels, but <see cref="SiteRows"/> rooms deep). You arrive in the lift at the top.
    /// - Haul = carried gold (+ iron at <see cref="IronHaulRate"/>). It only counts once it is back in the lift: stepping
    ///   into the cage banks it. The satchel is small (no shift multiplier), so a day is several trips down and back.
    /// - The day clock is <see cref="DaySeconds"/>. Leave by the lift any time (interact twice); when the clock runs out
    ///   in the cage the day ends normally, anywhere else the miner is left behind and the satchel is lost. Death loses
    ///   the satchel too and ends the day. Kit and banked haul stay.
    /// - The supply rack beside the lift sells wares for banked haul: buying gear sets the quota back by its price.
    /// - After the last day: banked &gt;= quota = paid (the surplus starts the next contract, whose quota is higher),
    ///   else the contract fails and the chain starts over at contract 1 with a fresh kit.
    /// - The deeper the room, the more its bars pay; the bottom room holds a seam of gold bars.
    /// </summary>
    public static class DigContractRules
    {
        public const int DaysPerContract = 3;
        /// <summary>Seconds of a site day (4:00; the bottom of a site is ~25 s one way for a solver that knows the route,
        /// a real miner ~4x that, so the seam is about one trip a day). Untuned.</summary>
        public const float DaySeconds = 240f;
        /// <summary>The clock turns red / the lift is pointed at from this many seconds.</summary>
        public const float HurryAt = 30f;

        /// <summary>Quota of contract n: 600, then +150 per contract (untuned: a satchel is 150, a good day is 2-3 trips).</summary>
        public const int QuotaBase = 600, QuotaStep = 150;
        public static int Quota(int contract) => QuotaBase + QuotaStep * (Math.Max(1, contract) - 1);

        /// <summary>Iron counts toward the haul at this rate (bank time, rounded down).</summary>
        public const float IronHaulRate = 0.5f;

        // Site shape: Main shift levels are 4 x 3 rooms; a contract site is as wide and deeper, so going to the
        // bottom and back is a real trip (DigContractTests pins the bounds).
        public const int SiteColumns = 4;
        public const int SiteRows = 5;
        public static Microsoft.Xna.Framework.Point SiteSize => DigLevelGenerator.LevelSize(SiteColumns, SiteRows);

        /// <summary>Contract 1 on TOPSOIL, 2 in the STONE CAVERNS, 3+ in the MAGMA DEEP.</summary>
        public static int BiomeIndex(int contract) => Math.Clamp(contract - 1, 0, DigShiftRules.Biomes.Length - 1);
        /// <summary>Ore pockets grow a little with every contract.</summary>
        public static float Richness(int contract) => 1f + 0.1f * (Math.Max(1, contract) - 1);
        /// <summary>Creature health / speed scale.</summary>
        public static float Toughness(int contract) => 1f + 0.12f * (Math.Max(1, contract) - 1);

        /// <summary>A bar in room row r (0 = top) pays this much gold: deeper rooms pay more.</summary>
        public static int BarGold(int row) => (int)MathF.Round(12f * (1f + 0.35f * Math.Max(0, row)));
        public static int BarIron(int row) => 6 + 2 * Math.Max(0, row);
        /// <summary>The seam in the bottom room: this many gold bars, each paying <see cref="SeamBarGold"/>.</summary>
        public const int SeamBars = 4;
        public static int SeamBarGold(int contract) => 30 + 5 * (Math.Max(1, contract) - 1);

        /// <summary>The supply rack (prices in banked haul). Consumables every day; kit once per chain. Untuned.</summary>
        public static readonly DigContractWare[] Wares =
        {
            new DigContractWare(DigShopItemType.PatchKit, 40, once: false),
            new DigContractWare(DigShopItemType.BombPack, 60, once: false),
            new DigContractWare(DigShopItemType.SatchelStrap, 120, once: true),
            new DigContractWare(DigShopItemType.LanternOil, 50, once: true),
            new DigContractWare(DigShopItemType.ReinforcedSuit, 140, once: true),
            new DigContractWare(DigShopItemType.DrillMod, 110, once: true),
        };
        /// <summary>Wares on the rack each day (the rack fits four side by side).</summary>
        public const int RackSize = 4;

        public static DigContractWare? Ware(DigShopItemType type)
        {
            foreach (var w in Wares) if (w.Type == type) return w;
            return null;
        }

        /// <summary>The day's rack: every consumable, then kit not owned yet (seeded order), up to <see cref="RackSize"/>.</summary>
        public static List<DigContractWare> Rack(DigContractState state)
        {
            var rack = new List<DigContractWare>();
            var kit = new List<DigContractWare>();
            foreach (var w in Wares)
            {
                if (!w.Once) rack.Add(w);
                else if (!state.Owned.Contains(w.Type)) kit.Add(w);
            }
            var random = new Random(state.SiteSeed ^ 0x2f6b);
            for (int i = kit.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (kit[i], kit[j]) = (kit[j], kit[i]); }
            foreach (var w in kit) if (rack.Count < RackSize) rack.Add(w);
            return rack;
        }

        /// <summary>What the carried satchel is worth as haul.</summary>
        public static int HaulOf(DigPlayerComponent player) => Math.Max(0, player.Gold) + (int)MathF.Floor(Math.Max(0, player.Iron) * IronHaulRate);

        /// <summary>Banks the satchel at the lift: haul goes into the contract, the satchel empties. Returns the haul banked.</summary>
        public static int Bank(DigContractState state, ref DigPlayerComponent player, ref DigRunComponent run)
        {
            int haul = HaulOf(player);
            if (haul <= 0 && player.Gold <= 0 && player.Iron <= 0) return 0;
            state.Banked += haul;
            state.BankedToday += haul;
            run.GoldBanked = state.Banked;
            run.IronBanked += player.Iron;
            player.Gold = 0;
            player.Iron = 0;
            player.Gems = 0;
            player.CarryingRelic = false;
            return haul;
        }

        /// <summary>Pays a rack ware from the banked haul. False if the bank is short.</summary>
        public static bool TryPay(DigContractState state, ref DigRunComponent run, int price)
        {
            if (price < 0 || state.Banked < price) return false;
            state.Banked -= price;
            state.SpentToday += price;
            run.GoldBanked = state.Banked;
            return true;
        }

        public static float TimeLeft(DigRunComponent run) => Math.Max(0f, run.TimeLimit - run.Time);

        /// <summary>Head for the lift: the satchel is full, the haul would meet the quota, or the clock is short.</summary>
        public static bool ReasonToGo(DigRunComponent run, DigPlayerComponent player)
        {
            int haul = HaulOf(player);
            return (player.CarryCap > 0 && player.Gold >= player.CarryCap)
                   || (haul > 0 && run.GoldBanked + haul >= run.Quota)
                   || TimeLeft(run) <= HurryAt;
        }

        /// <summary>The clock ran out. In the cage: the day ends normally. Anywhere else: left behind, the satchel is lost.</summary>
        public static void ClockOut(DigContractState state, ref DigPlayerComponent player, ref DigRunComponent run, bool inLift)
        {
            if (run.Ended) return;
            if (inLift) { Bank(state, ref player, ref run); Leave(ref run); return; }
            run.GoldLost += HaulOf(player);
            state.LostToday += HaulOf(player);
            player.Gold = 0; player.Iron = 0; player.Gems = 0; player.CarryingRelic = false;
            run.Outcome = DigRunOutcome.TimeUp;
            run.Cause = "left behind";
        }

        /// <summary>The miner takes the lift up: the day is over (the satchel was banked on the way in).</summary>
        public static void Leave(ref DigRunComponent run)
        {
            if (run.Ended) return;
            run.Outcome = DigRunOutcome.Extracted;
            run.Cause = string.Empty;
        }

        /// <summary>
        /// Closes the day (once): records how it went, keeps the kit, and on the last day decides the contract. The run's
        /// satchel is already empty (banked, lost or dropped by DigRunRules.Die).
        /// </summary>
        public static void CloseDay(DigContractState state, DigRunComponent run, DigPlayerComponent player, StatsComponent stats)
        {
            if (state.DayClosed) return;
            state.DayClosed = true;
            state.LastDay = run.Outcome switch
            {
                DigRunOutcome.Extracted => DigContractDayEnd.LeftOnTime,
                DigRunOutcome.TimeUp => DigContractDayEnd.LeftBehind,
                DigRunOutcome.Abandoned => DigContractDayEnd.WalkedAway,
                _ => DigContractDayEnd.Died,
            };
            if (run.Outcome == DigRunOutcome.Died || run.Outcome == DigRunOutcome.Abandoned) state.LostToday = Math.Max(state.LostToday, run.GoldLost); // DigRunRules.Die counted the satchel
            state.KillsToday = run.Kills;
            state.SecondsToday = run.Time;
            state.MaxDepthToday = run.MaxDepth;
            var kept = player;
            kept.Gold = 0; kept.Iron = 0; kept.Gems = 0; kept.CarryingRelic = false;
            state.Player = kept;
            state.MaxHealth = Math.Max(1f, stats.MaxHealth);
            if (state.LastDay == DigContractDayEnd.WalkedAway) state.Verdict = DigContractVerdict.Failed; // walking away gives up the contract
            else if (state.LastDayOfContract) state.Verdict = state.Banked >= state.Quota ? DigContractVerdict.Paid : DigContractVerdict.Failed;
            else state.Verdict = DigContractVerdict.Running;
            if (state.Verdict == DigContractVerdict.Paid) state.Paid++;
        }

        /// <summary>What the next world is built from after a closed day: the next day, the next contract (surplus kept,
        /// higher quota) or, after a failure, contract 1 with a fresh kit.</summary>
        public static DigContractState Next(DigContractState state)
        {
            switch (state.Verdict)
            {
                case DigContractVerdict.Running:
                    return new DigContractState
                    {
                        Seed = state.Seed, Contract = state.Contract, Day = state.Day + 1, Quota = state.Quota,
                        Banked = state.Banked, Paid = state.Paid, Player = state.Player, MaxHealth = state.MaxHealth,
                        Owned = new HashSet<DigShopItemType>(state.Owned),
                    };
                case DigContractVerdict.Paid:
                    var next = DigContractState.New(state.Seed, state.Contract + 1);
                    next.Banked = Surplus(state);
                    next.Paid = state.Paid;
                    next.Player = state.Player;
                    next.MaxHealth = state.MaxHealth;
                    next.Owned = new HashSet<DigShopItemType>(state.Owned);
                    return next;
                default:
                    return DigContractState.New(unchecked(state.Seed + 1), 1);
            }
        }

        /// <summary>Banked over the quota (carried into the next contract when paid).</summary>
        public static int Surplus(DigContractState state) => Math.Max(0, state.Banked - state.Quota);

        /// <summary>The day's restore: the kit from the last day on a fresh body (health full every morning).</summary>
        public static void Restore(DigContractState state, ref DigPlayerComponent player, ref StatsComponent stats)
        {
            if (state?.Player is not DigPlayerComponent carried) return;
            var spawn = player.Spawn;
            player = carried;
            player.Spawn = spawn;
            player.Remainder = Microsoft.Xna.Framework.Vector2.Zero;
            player.GrappleAttached = false;
            player.IsGrounded = false;
            player.PreviousVelocityY = 0f;
            player.InventoryOpen = false;
            player.HazardTimer = 0f;
            player.Gold = 0; player.Iron = 0; player.Gems = 0; player.CarryingRelic = false;
            stats.MaxHealth = Math.Max(1f, state.MaxHealth);
            stats.Health = stats.MaxHealth;
        }

        // ---------- text (plain, functional) ----------

        public static string DayLabel(DigContractState state) => $"DAY {state.Day + 1}/{state.Days}";

        /// <summary>The run HUD's objective line.</summary>
        public static string HudLine(DigContractState state, DigRunComponent run, DigPlayerComponent player)
        {
            string clock = Clock(TimeLeft(run));
            if (state == null) return $"{clock}  BANKED {run.GoldBanked}/{run.Quota}";
            int haul = HaulOf(player);
            if (state.Banked + haul >= state.Quota && haul > 0) return $"{DayLabel(state)}  {clock}  BANK IT AT THE LIFT";
            return $"{DayLabel(state)}  {clock}  QUOTA {state.Banked}/{state.Quota}";
        }

        public static string ReportTitle(DigContractState state) =>
            state == null ? "CONTRACT REPORT" : $"CONTRACT {state.Contract}  DAY {state.Day + 1} OF {state.Days}";

        public static (string word, bool good) Outcome(DigContractState state)
        {
            if (state == null) return ("DAY OVER", true);
            if (state.Verdict == DigContractVerdict.Paid) return ("CONTRACT PAID", true);
            if (state.Verdict == DigContractVerdict.Failed) return ("CONTRACT FAILED", false);
            return state.LastDay switch
            {
                DigContractDayEnd.LeftOnTime => ("DAY OVER", true),
                DigContractDayEnd.LeftBehind => ("LEFT BEHIND", false),
                _ => ("DIED", false),
            };
        }

        public static string Cause(DigContractState state, DigRunComponent run)
        {
            if (state == null) return null;
            string day = state.LastDay switch
            {
                DigContractDayEnd.LeftBehind => "THE LIFT LEFT WITHOUT YOU: THE SATCHEL IS LOST",
                DigContractDayEnd.Died => string.IsNullOrEmpty(run.Cause) ? "YOU DIED: THE SATCHEL IS LOST" : $"KILLED BY {run.Cause.ToUpperInvariant()}: THE SATCHEL IS LOST",
                DigContractDayEnd.WalkedAway => "YOU WALKED AWAY FROM THE CONTRACT",
                _ => null,
            };
            if (state.Verdict == DigContractVerdict.Failed && state.LastDay != DigContractDayEnd.WalkedAway)
                return $"QUOTA MISSED BY {Math.Max(0, state.Quota - state.Banked)}";
            if (state.Verdict == DigContractVerdict.Paid) return null; // the surplus is a report row
            return day;
        }

        /// <summary>The report's rows (label, value, tone: 0 ink, 1 gold, 2 good, 3 bad).</summary>
        public static List<(string label, string value, int tone)> ReportLines(DigContractState state, DigRunComponent run)
        {
            var lines = new List<(string, string, int)>();
            if (state == null) return lines;
            lines.Add(("BANKED TODAY", state.BankedToday.ToString(), 1));
            lines.Add(("LOST TODAY", state.LostToday.ToString(), state.LostToday > 0 ? 3 : 0));
            if (state.SpentToday > 0) lines.Add(("SPENT AT THE RACK", state.SpentToday.ToString(), 0));
            lines.Add(("QUOTA", $"{state.Banked}/{state.Quota}", state.Banked >= state.Quota ? 2 : 0));
            lines.Add(state.Verdict == DigContractVerdict.Running
                ? ("DAYS LEFT", state.DaysLeftAfterToday.ToString(), 0)
                : ("NEXT QUOTA", state.Verdict == DigContractVerdict.Paid ? Quota(state.Contract + 1).ToString() : Quota(1).ToString(), 0));
            if (state.Verdict == DigContractVerdict.Paid) lines.Add(("SURPLUS CARRIED OVER", Surplus(state).ToString(), Surplus(state) > 0 ? 2 : 0));
            lines.Add(("DEPTH REACHED", $"{DigBiomes.Metres(run.MaxDepth)}M", 0));
            lines.Add(("CONTRACTS PAID", state.Paid.ToString(), state.Paid > 0 ? 2 : 0));
            return lines;
        }

        public static string[] SummaryRows(DigContractState state) => state?.Verdict switch
        {
            DigContractVerdict.Paid => new[] { "NEXT CONTRACT", "TITLE" },
            DigContractVerdict.Failed => new[] { "NEW CONTRACT", "TITLE" },
            null => new[] { "NEXT CONTRACT", "TITLE" },
            _ => new[] { "NEXT DAY", "TITLE" },
        };

        /// <summary>The lift's context prompt.</summary>
        public static string LiftPrompt(DigContractState state, DigPlayerComponent player, bool armed)
        {
            if (armed) return "LEAVE THE SITE?\nUSE AGAIN TO END THE DAY";
            int haul = HaulOf(player);
            return haul > 0 ? $"SITE LIFT\nSTEP IN TO BANK {haul}" : $"SITE LIFT\nLEAVE THE SITE  ({DayLabel(state)})";
        }

        public static string Clock(float seconds)
        {
            int s = (int)MathF.Ceiling(Math.Max(0f, seconds));
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
