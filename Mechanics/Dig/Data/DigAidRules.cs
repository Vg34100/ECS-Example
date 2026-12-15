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
    /// Dev only:  F4 or the scenario key <c>aids:all</c> shows everything (DevMode builds only).
    /// </summary>
    public enum DigMarkerShape { None, Chevron, EdgeArrow }

    public static class DigAidRules
    {
        /// <summary>RELIC / NEST markers show without a scanner this close (px).</summary>
        public const float SightRange = 110f;
        /// <summary>The LIFT marker shows without a scanner this close (px).</summary>
        public const float LiftNearRange = 200f;
        /// <summary>The LIFT marker is an edge arrow only: it shows while the lift is off screen (outside the HUD's
        /// marker band) and never as a chevron over a lift that is in view (2026-12-15). RELIC / NEST keep their
        /// chevrons (small, easy to miss in the rock).</summary>
        public const bool LiftChevronOnScreen = false;
        /// <summary>The ping ring grows out to the ping range over this many seconds.</summary>
        public const float PingRingTime = 0.8f;
        /// <summary>Range of everything while the dev "all aids" view is on (px).</summary>
        public const float DevRange = 2000f;

        /// <summary>How a marker shows for a point at <paramref name="screen"/>: a chevron over it inside the marker
        /// area (if the kind has one), an edge arrow outside it.</summary>
        public static DigMarkerShape MarkerShape(Microsoft.Xna.Framework.Rectangle area, Microsoft.Xna.Framework.Vector2 screen, bool chevronOnScreen)
        {
            if (area.Contains(screen.ToPoint())) return chevronOnScreen ? DigMarkerShape.Chevron : DigMarkerShape.None;
            return (screen - area.Center.ToVector2()).LengthSquared() < 1f ? DigMarkerShape.None : DigMarkerShape.EdgeArrow;
        }
    }
}
