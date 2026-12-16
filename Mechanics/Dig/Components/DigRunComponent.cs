using ECS_Base.Mechanics.Dig.Data;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>
    /// One run (world singleton): mode, seed, clock, deepest point, what was banked, the objective and how it ended.
    /// Variant loops keep their clocks here too (DIVE oxygen and perks, CONTRACT quota and timer).
    /// </summary>
    public struct DigRunComponent
    {
        public DigMode Mode;
        public int Seed;
        public float Time;
        public float MaxDepth;
        public DigRunOutcome Outcome;
        public string Cause;
        /// <summary>Who hurt the player last (the death cause if that hit kills).</summary>
        public string LastHurtCause;
        public int GoldBanked;
        public int IronBanked;
        public int RelicsBanked;
        public int GoldLost;
        public int Kills;

        public DigObjectiveType Objective;
        /// <summary>Depth objective: the target depth in world pixels below the surface.</summary>
        public float ObjectiveDepth;
        public bool ObjectiveDone;
        public bool ObjectiveRewarded;

        // SHIFT (main loop): which level this world is, and what CLOCK OUT paid.
        /// <summary>0-based level of the shift this world is.</summary>
        public int ShiftLevel;
        /// <summary>Lifts reached this shift when it ended (CLOCK OUT at level n = n + 1).</summary>
        public int LevelsDescended;
        public int DepthBonusGold;

        // DIVE
        public float Oxygen;
        public float OxygenMax;
        public float NextPerkDepth;
        public int PerkOptionA, PerkOptionB, PerkOptionC;
        public bool PerkPending;
        /// <summary>The highlighted perk card (0-2) while <see cref="PerkPending"/>: arrows / d-pad move it, confirm picks it.</summary>
        public int PerkIndex;
        public int PerksTaken;
        /// <summary>FAST BIT ranks taken (capped, each smaller: DigDiveRules.FastBitSteps).</summary>
        public int FastBitRanks;
        /// <summary>The save's DIVE best (metres) when this dive started (report: NEW BEST, "DEPTH N - BEST M").</summary>
        public int DiveBestBefore;

        // CONTRACT
        public int Quota;
        public float TimeLimit;
        public int ContractLevel;
        /// <summary>CONTRACT: 0-based day of the contract this world is, and the contract's day count (HUD).</summary>
        public int ContractDay;
        public int ContractDays;
        /// <summary>CONTRACT: the contract this day belongs to (shared reference; null outside CONTRACT).</summary>
        public DigContractState Contract;

        public bool Ended => Outcome != DigRunOutcome.None;

        public DigRunComponent(DigMode mode, int seed)
        {
            this = default;
            Mode = mode;
            Seed = seed;
            Cause = string.Empty;
            LastHurtCause = "the dark";
            ContractLevel = 1;
        }
    }

    /// <summary>Screen flow state (world singleton): which screen is up, menu cursor, pause.</summary>
    public struct DigScreenComponent
    {
        public DigScreen Screen;
        public DigMode Mode;
        public int MenuIndex;
        public bool Paused;
        public int PauseIndex;
        /// <summary>Seconds on the current screen (ignores input for the first moment after a switch).</summary>
        public float ScreenTime;
        public string Notice;
        public float NoticeTime;
        /// <summary>Hub: the seed of the next run (its objective is previewed).</summary>
        public int NextSeed;
        /// <summary>CONTRACT chain position for the next run.</summary>
        public int Level;
        /// <summary>Hub: the tunneller overlay is open (and its selected row).</summary>
        public bool Tunneller;
        public int TunnelIndex;
        /// <summary>Hub: the shop row last looked at (up from the bottom row returns there).</summary>
        public int ShopIndex;
        /// <summary>Title: the first-shift intake card is open (PLAY on a fresh save; confirm starts the shift).</summary>
        public bool Intro;

        public DigScreenComponent(DigScreen screen, DigMode mode)
        {
            this = default;
            Screen = screen;
            Mode = mode;
            Notice = string.Empty;
        }
    }
}
