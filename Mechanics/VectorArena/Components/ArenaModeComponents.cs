namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>
    /// The Arcade mode this run plays (on the run entity; set when the run starts: BEGIN, or a restart straight into play).
    /// No component = ARCADE (Story and the sandbox never get one). Rules: ArenaModes; glue: ArenaModeRun / ArenaModeSystem.
    /// </summary>
    public struct ArenaModeRunComponent
    {
        public Data.ArenaMode Mode;
        /// <summary>DAILY: the day (yyyymmdd) whose run this is.</summary>
        public int Day;
        /// <summary>DAILY: the day's ranked attempt was already used: no CORE, no best.</summary>
        public bool Practice;
        /// <summary>DAILY: the day's boss order (ArenaBossKind values, one pass of the rotation).</summary>
        public int[] BossOrder;
        /// <summary>BOSS RUSH: bosses beaten, the last wave whose boss was beaten, when the current boss appeared (run clock).</summary>
        public int BossesBeaten;
        public int LastClearedWave;
        public int FightWave;
        public float FightStart;
        /// <summary>BOSS RUSH: score earned so far (before the score multipliers).</summary>
        public int BankedScore;
        /// <summary>The run ended by the mode's own rule (BOSS RUSH cleared, BLITZ time up), not by a death.</summary>
        public bool Finished;
        public string FinishReason;
        /// <summary>Timed runs (BLITZ): the last wave whose clear put time back, the seconds it added (after the cap), and
        /// seconds since (the HUD's "+10s" and clock flash; negative = no bonus yet). Bonuses given this run.</summary>
        public int TimeBonusWave;
        public float LastTimeBonus;
        public float TimeBonusAge;
        public int TimeBonuses;

        public ArenaModeRunComponent(Data.ArenaMode mode)
        {
            Mode = mode; Day = 0; Practice = false; BossOrder = null;
            BossesBeaten = 0; LastClearedWave = 0; FightWave = 0; FightStart = 0f; BankedScore = 0;
            Finished = false; FinishReason = null;
            TimeBonusWave = 0; LastTimeBonus = 0f; TimeBonusAge = -1f; TimeBonuses = 0;
        }
    }
}
