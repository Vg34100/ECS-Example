using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Which rockfall a shift level gets once the tremors start (2026-12-15, three directions to show the user; scenario
    /// <c>tremorstyle:classic|A|B|C</c>). CLASSIC is the 2026-12-13 rule (drops near where the player is) and stays the
    /// default until the user picks.
    /// </summary>
    public enum DigTremorStyle
    {
        /// <summary>Drops land near where the player is now (moving is always safe).</summary>
        Classic,
        /// <summary>A "HUNTED": drops lead the player, come in clusters, warn less late on, some land on the way to the lift.</summary>
        Hunted,
        /// <summary>B "MINE IS FAILING": ceilings over open tunnels sag and fall in sequence, floors drop, dug tunnels refill. Danger = the route.</summary>
        Failing,
        /// <summary>C "CAVE-IN FRONT": a collapse front advances from the far side toward the lift; behind it rock falls all the time.</summary>
        Front,
    }

    /// <summary>
    /// Numbers for the three new rockfall styles (DigTremorPressure.Hunted/Failing/Front). The warning before the
    /// first rock (<see cref="DigReasonsRules.TremorWarning"/>) and the start time are shared with CLASSIC. Untuned:
    /// first pass for the user to compare.
    /// </summary>
    public static class DigTremorRules
    {
        public static DigTremorStyle Parse(string value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "a" or "hunted" => DigTremorStyle.Hunted,
            "b" or "failing" or "mine" => DigTremorStyle.Failing,
            "c" or "front" or "cavein" => DigTremorStyle.Front,
            _ => DigTremorStyle.Classic,
        };

        public static string Letter(DigTremorStyle style) => style switch
        {
            DigTremorStyle.Hunted => "A",
            DigTremorStyle.Failing => "B",
            DigTremorStyle.Front => "C",
            _ => "CLASSIC",
        };

        private static float Ramp(float since, float ramp) => Math.Clamp(since / ramp, 0f, 1f);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // ---------------- A: HUNTED ----------------
        /// <summary>Seconds between clusters: <see cref="HuntIntervalStart"/> down to <see cref="HuntIntervalEnd"/> over <see cref="HuntRamp"/> s.</summary>
        public const float HuntIntervalStart = 3.6f, HuntIntervalEnd = 1.6f, HuntRamp = 90f;
        /// <summary>Crack-and-trickle time before a drop lets go: long at first, shorter late.</summary>
        public const float HuntWarningStart = 1.1f, HuntWarningEnd = 0.6f;
        /// <summary>Drops per cluster: 2 at first, up to 3 from <see cref="HuntTripleFrom"/> of the ramp on.</summary>
        public const int HuntClusterMin = 2, HuntClusterMax = 3;
        public const float HuntTripleFrom = 0.4f;
        /// <summary>Gap between neighbouring drops of a cluster (px) and the delay between their releases (s).</summary>
        public const int HuntClusterGap = 3;
        public const float HuntClusterStagger = 0.12f;
        /// <summary>Drop size (cells): start / end of the ramp.</summary>
        public const int HuntMinWidth = 6, HuntMaxWidth = 10, HuntMinHeight = 4, HuntMaxHeight = 6;
        /// <summary>The aim leads the player by their speed x (warning + fall time), at most this far sideways (px).</summary>
        public const float HuntMaxLead = 96f;
        /// <summary>Every Nth cluster lands on the way to the lift instead, this far ahead of the player (px).</summary>
        public const int HuntRouteEvery = 3;
        public const float HuntRouteMin = 50f, HuntRouteMax = 130f;

        public static float HuntInterval(float since) => Lerp(HuntIntervalStart, HuntIntervalEnd, Ramp(since, HuntRamp));
        public static float HuntWarning(float since) => Lerp(HuntWarningStart, HuntWarningEnd, Ramp(since, HuntRamp));
        public static int HuntClusterSize(float since, Random random) =>
            Ramp(since, HuntRamp) < HuntTripleFrom ? HuntClusterMin : random.Next(HuntClusterMin, HuntClusterMax + 1);
        public static (int Width, int Height) HuntSize(float since)
        {
            float t = Ramp(since, HuntRamp);
            return ((int)MathF.Round(Lerp(HuntMinWidth, HuntMaxWidth, t)), (int)MathF.Round(Lerp(HuntMinHeight, HuntMaxHeight, t)));
        }

        /// <summary>Seconds a rock takes to fall <paramref name="height"/> px from rest.</summary>
        public static float FallTime(float height, float gravity) => height <= 0f || gravity <= 0f ? 0f : MathF.Sqrt(2f * height / gravity);

        /// <summary>Where the player will be (x) when a drop released after <paramref name="warning"/> s from
        /// <paramref name="ceilingHeight"/> px above them reaches them, if they keep their sideways speed. Capped at
        /// <see cref="HuntMaxLead"/>. Standing still = right where they are.</summary>
        public static float LeadX(float x, float velocityX, float warning, float ceilingHeight, float gravity)
        {
            float lead = velocityX * (warning + FallTime(ceilingHeight, gravity));
            return x + Math.Clamp(lead, -HuntMaxLead, HuntMaxLead);
        }

        /// <summary>Centre x of drop <paramref name="index"/> of a <paramref name="count"/>-drop cluster around <paramref name="centerX"/>.</summary>
        public static float ClusterX(float centerX, int index, int count, int width) =>
            centerX + (index - (count - 1) / 2f) * (width + HuntClusterGap);

        // ---------------- B: MINE IS FAILING ----------------
        /// <summary>Seconds between failures: <see cref="FailIntervalStart"/> down to <see cref="FailIntervalEnd"/> over <see cref="FailRamp"/> s.</summary>
        public const float FailIntervalStart = 6f, FailIntervalEnd = 3f, FailRamp = 120f;
        /// <summary>SAG: a ceiling over an open tunnel comes down in pieces of <see cref="SagPieceWidth"/> x
        /// <see cref="SagDepth"/>, one after another (<see cref="SagStep"/> s apart) after <see cref="SagWarning"/> s of cracking.</summary>
        public const int SagPieceWidth = 8, SagDepth = 7, SagMaxPieces = 7, SagMinPieces = 2;
        public const float SagWarning = 1.6f, SagStep = 0.3f;
        /// <summary>A sag needs a ceiling with this much air under it (px).</summary>
        public const int SagMinAir = 12;
        /// <summary>FLOOR: a thin floor (at most <see cref="FloorMaxThickness"/> px) over a gap of at least
        /// <see cref="FloorMinGap"/> px cracks for <see cref="FloorWarning"/> s and drops, <see cref="FloorWidth"/> px wide.</summary>
        public const int FloorMaxThickness = 10, FloorMinGap = 16, FloorWidth = 16;
        public const float FloorWarning = 1.4f;
        /// <summary>REFILL: a tunnel the player dug fills back in: a <see cref="RefillWidth"/> x <see cref="RefillDepth"/>
        /// slab of its ceiling drops after <see cref="RefillWarning"/> s.</summary>
        public const int RefillWidth = 14, RefillDepth = 12;
        public const float RefillWarning = 1.8f;
        /// <summary>Failures happen between the player and the lift: a point this far along the straight line (0..1), near there.</summary>
        public const float FailRouteMin = 0.15f, FailRouteMax = 0.7f, FailRouteSpread = 48f;
        /// <summary>...but never further than this from the player (px)...</summary>
        public const float FailMaxDistance = 170f;
        /// <summary>...and inside this box around them (half width / half height, px), so it happens on screen (the
        /// camera shows about 320 x 180 px at the default zoom).</summary>
        public const float FailMaxDx = 130f, FailMaxDy = 64f;
        /// <summary>Refills pick a trail point at least this far from the player (px), at most <see cref="FailMaxDistance"/>.</summary>
        public const float RefillMinDistance = 36f;
        /// <summary>Player trail breadcrumbs (where they have been): one every <see cref="TrailEvery"/> s, the last <see cref="TrailKeep"/>.</summary>
        public const float TrailEvery = 0.6f;
        public const int TrailKeep = 80;
        /// <summary>Every failure also shakes the settled stress off rock within this radius (DigCollapse.Shake), so
        /// load-bearing spans near it can fail on their own (their own cracks and trickle first).</summary>
        public const float FailShakeRadius = 36f;
        /// <summary>The order failures come in (repeats): sag, floor, refill, sag...</summary>
        public static readonly DigFailureKind[] FailCycle = { DigFailureKind.Sag, DigFailureKind.Floor, DigFailureKind.Sag, DigFailureKind.Refill };

        public static float FailInterval(float since) => Lerp(FailIntervalStart, FailIntervalEnd, Ramp(since, FailRamp));
        public static DigFailureKind FailureAt(int index) => FailCycle[((index % FailCycle.Length) + FailCycle.Length) % FailCycle.Length];

        /// <summary>Release delay of sag piece <paramref name="index"/> (0 = the first to fall).</summary>
        public static float SagDelay(int index) => SagWarning + index * SagStep;

        // ---------------- C: CAVE-IN FRONT ----------------
        /// <summary>Front speed (px/s along the line to the lift): <see cref="FrontSpeedStart"/> up to <see cref="FrontSpeedEnd"/>
        /// over <see cref="FrontRamp"/> s. The miner walks 36 px/s, so it is outrun on foot but not while digging or detouring.</summary>
        public const float FrontSpeedStart = 7f, FrontSpeedEnd = 13f, FrontRamp = 60f;
        /// <summary>The front starts this far behind the player (px), or at the far edge of the level if that is nearer.</summary>
        public const float FrontStartGap = 150f;
        /// <summary>The front stops this short of the lift (px): the lift itself is never buried.</summary>
        public const float FrontStopShort = 36f;
        /// <summary>Behind the front: a drop every <see cref="FrontDropInterval"/> s in the band <see cref="FrontBand"/> px behind the
        /// line, within <see cref="FrontLateral"/> px of the player sideways; warning <see cref="FrontDropWarning"/> s.</summary>
        public const float FrontDropInterval = 0.4f, FrontBand = 80f, FrontLateral = 220f, FrontDropWarning = 0.7f;
        public const int FrontDropWidth = 8, FrontDropHeight = 5;
        /// <summary>Player caught behind the front: a drop aimed at them every <see cref="FrontCaughtInterval"/> s
        /// (warning <see cref="FrontCaughtWarning"/> s), bigger.</summary>
        public const float FrontCaughtInterval = 0.7f, FrontCaughtWarning = 0.55f;
        public const int FrontCaughtWidth = 12, FrontCaughtHeight = 6;
        /// <summary>The front line shakes the settled stress off the rock it passes (radius px, every N s).</summary>
        public const float FrontShakeRadius = 40f, FrontShakeEvery = 1.5f;
        /// <summary>HUD: the front distance turns urgent under this many px.</summary>
        public const float FrontCloseDistance = 64f;

        public static float FrontSpeed(float since) => Lerp(FrontSpeedStart, FrontSpeedEnd, Ramp(since, FrontRamp));

        /// <summary>Signed distance of <paramref name="point"/> along the line to the lift (0 = the lift, negative = before it).</summary>
        public static float Along(Vector2 point, Vector2 lift, Vector2 axis) => Vector2.Dot(point - lift, axis);

        /// <summary>The unit direction the front travels (from the player toward the lift; straight down if they are on it).</summary>
        public static Vector2 FrontAxis(Vector2 from, Vector2 lift)
        {
            var d = lift - from;
            return d.LengthSquared() < 1f ? Vector2.UnitY : Vector2.Normalize(d);
        }

        /// <summary>Where the front starts: <see cref="FrontStartGap"/> behind the player, but not past the level's far edge.</summary>
        public static float FrontStart(float playerAlong, float farEdgeAlong) => Math.Max(farEdgeAlong, playerAlong - FrontStartGap);

        /// <summary>The front's position after a frame (never past <see cref="FrontStopShort"/> before the lift).</summary>
        public static float AdvanceFront(float front, float since, float dt) => Math.Min(-FrontStopShort, front + FrontSpeed(since) * dt);
    }

    public enum DigFailureKind { Sag, Floor, Refill }
}
