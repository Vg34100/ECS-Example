using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Graze.Components
{
    /// <summary>
    /// An entity that earns a meter from hostile shots passing close without hitting it (a "graze"). A shot counts once,
    /// at its closest approach, when that distance (centre to centre) lies in [<see cref="InnerRadius"/>,
    /// <see cref="OuterRadius"/>]. A shot that comes closer than the inner radius never counts (it hit, or would have).
    /// Grazes closer together than <see cref="MinInterval"/> still report (for sparks) but do not fill the meter.
    /// When the meter reaches <see cref="MeterMax"/> the system reports it full and empties it.
    /// Phasing: while the prototype says the grazer is deliberately passing through shots (a dash with i-frames), a shot
    /// that overlaps it (inside the inner radius) counts too, worth <see cref="PhaseWorth"/> (0 = never).
    /// </summary>
    public struct GrazerComponent
    {
        public float InnerRadius;
        public float OuterRadius;
        public float Meter;
        public float MeterMax;
        /// <summary>Seconds that must pass between two grazes that fill the meter (rate limit against shot streams).</summary>
        public float MinInterval;
        /// <summary>Seconds since the last graze that filled the meter.</summary>
        public float SinceLastCounted;
        /// <summary>While above 0 (counting down), grazes still report but do not fill (e.g. a payoff is running).</summary>
        public float MeterLock;
        /// <summary>Grazes that filled the meter (statistics).</summary>
        public int TotalGrazes;
        /// <summary>Meter gained by a shot passed through while phasing (0 = phasing through shots never counts).</summary>
        public float PhaseWorth;

        public GrazerComponent(float innerRadius, float outerRadius, float meterMax, float minInterval, float phaseWorth = 0f)
        {
            PhaseWorth = phaseWorth;
            InnerRadius = innerRadius;
            OuterRadius = outerRadius;
            Meter = 0f;
            MeterMax = meterMax;
            MinInterval = minInterval;
            SinceLastCounted = minInterval;
            MeterLock = 0f;
            TotalGrazes = 0;
        }

        public readonly float Fill => MeterMax > 0f ? Microsoft.Xna.Framework.MathHelper.Clamp(Meter / MeterMax, 0f, 1f) : 0f;
    }

    /// <summary>Per shot: the approach to a grazer is being watched. Done once it passed (counted or not): a shot counts once.</summary>
    public struct GrazeTrackComponent
    {
        public int GrazerId;
        public float MinDistance;
        public float LastDistance;
        public Vector2 ClosestPoint;
        public bool Done;
    }

    /// <summary>One graze, reported to the prototype.</summary>
    public struct GrazeEvent
    {
        public Core.Entity Grazer;
        public Core.Entity Shot;
        /// <summary>Where the shot passed closest (on its path).</summary>
        public Vector2 Point;
        public float Distance;
        /// <summary>False when the graze came too soon after the last one (or the meter is locked): no fill.</summary>
        public bool Counted;
        /// <summary>The meter after this graze, 0-1 (1 = this graze filled it).</summary>
        public float Fill;
        /// <summary>True: the shot passed through the grazer while it was phasing (worth <see cref="GrazerComponent.PhaseWorth"/>).</summary>
        public bool Phased;
        /// <summary>Meter this graze added (0 when not counted).</summary>
        public float Worth;
    }
}
