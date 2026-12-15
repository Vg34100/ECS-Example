namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Navigation and info aids in a run (2026-12-15). The base kit shows only what a miner could know; the rest
    /// comes from the SCANNER (its own key, DigToolTuning.Scanner). Numbers untuned.
    ///
    /// Base kit:  glints of ore pockets in the dark, first-sighting callouts (once per type, only for things on screen
    ///            and near the lamp), enemy attack tells, the LIFT marker once the miner is within
    ///            <see cref="LiftNearRange"/> or has a reason to go (objective done, relic in hand, quota met), RELIC and
    ///            NEST markers within <see cref="SightRange"/>.
    /// Scanner ping: pocket value tags / edge arrows and creature blips within the ping range, RELIC direction at any
    ///            range, NEST and LIFT within the ping range. Rank 3 adds a passive compass (LIFT + RELIC arrows always).
    /// Dev only:  F9 or the scenario key <c>aids:all</c> shows everything (DevMode builds only).
    /// </summary>
    public static class DigAidRules
    {
        /// <summary>RELIC / NEST markers show without a scanner this close (px).</summary>
        public const float SightRange = 110f;
        /// <summary>The LIFT marker shows without a scanner this close (px).</summary>
        public const float LiftNearRange = 200f;
        /// <summary>The ping ring grows out to the ping range over this many seconds.</summary>
        public const float PingRingTime = 0.8f;
        /// <summary>Range of everything while the dev "all aids" view is on (px).</summary>
        public const float DevRange = 2000f;
    }
}
