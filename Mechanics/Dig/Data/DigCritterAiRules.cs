namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// How deliberately Dig creatures move (2026-12-15, round 3: they used to turn round every frame in some spots).
    /// Every turn commits for a while, decisions have a dead band, and a chaser that reaches a ledge or wall toward the
    /// miner waits there instead of turning away and back. Also the buried mole's tells. Tune here.
    /// </summary>
    public static class DigCritterAiRules
    {
        // ---------------- floor walkers (DigEnemySystem.StepCrawler: crawler, slug, spitter, pilferer pacing) ----------------
        /// <summary>After any turn a walker keeps its new way at least this long (s) before the miner can turn it again.</summary>
        public const float CrawlerTurnCommit = 0.5f;
        /// <summary>A chaser this close across (px) to the miner stops instead of turning on the spot under / on them.</summary>
        public const float CrawlerChaseDeadzone = 4f;

        // ---------------- spitter (keeps its range) ----------------
        /// <summary>It leaves back-off / close-in only this many px past the range it started them at.</summary>
        public const float SpitterRangeBand = 12f;
        /// <summary>Seconds a back-off / close-in / hold choice stands before it can change.</summary>
        public const float SpitterCommit = 0.6f;

        // ---------------- hoppers (grub, tick): facing ----------------
        /// <summary>A hop this close across (px) to the miner goes straight up and keeps the old facing.</summary>
        public const float HopFacingDeadzone = 4f;

        // ---------------- route followers (pilferer, hunters): facing ----------------
        /// <summary>They face the other way only after moving this many px that way (a 1-2 px route wobble does not flip them).</summary>
        public const float RouteTurnDistance = 3f;

        // ---------------- mole ----------------
        /// <summary>In the open: it stops when this close across (px) to the miner, turns only past <see cref="MoleTurnDeadzone"/>
        /// px and holds a turn <see cref="MoleTurnCommit"/> s. Against a wall it stops (and dives sooner) instead of turning.</summary>
        public const float MoleStopReach = 3f, MoleTurnDeadzone = 7f, MoleTurnCommit = 0.5f;
        /// <summary>Buried: it turns (route facing) only when the route heads mostly across (|dir.X| over this).</summary>
        public const float MoleBurrowTurnShare = 0.5f;
        /// <summary>Seconds it sits at the breach (cracks, dust, red, "!") before it breaks out.</summary>
        public const float MoleBreachTell = 0.75f;
        /// <summary>A buried mole within this many px of the miner shows: cracks over it, a moving bump on the nearest
        /// rock surface within <see cref="MoleBumpReach"/> px, and a fading crack trail (a point every <see cref="MoleTrailEvery"/> s).</summary>
        public const float MoleTellRange = 150f;
        public const int MoleBumpReach = 14;
        public const float MoleTrailEvery = 0.18f;
        public const int MoleTrailLength = 8;
        /// <summary>When it hits a wall in the open, it dives this many s later (if there is floor to dig).</summary>
        public const float MoleWallDiveAfter = 0.6f;
    }
}
