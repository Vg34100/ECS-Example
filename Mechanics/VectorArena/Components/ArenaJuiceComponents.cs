using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>A kill spark: a thin line flying out with drag, drawn on the floor layer (under shots and ships).</summary>
    public struct ArenaSparkComponent
    {
        public Vector2 Velocity;
        public Color Color;
        public float Life;
        public float InitialLife;
        public float Width;
        /// <summary>Spawn order, so the oldest are retired first when the world cap is hit.</summary>
        public int Serial;

        public ArenaSparkComponent(Vector2 velocity, Color color, float life, float width, int serial)
        {
            Velocity = velocity; Color = color; Life = life; InitialLife = life; Width = width; Serial = serial;
        }
    }

    /// <summary>
    /// An impact frame: for a couple of rendered frames, a dark disc with the target's silhouette in white and a few streaks
    /// (localized, never full screen). Counted in drawn frames; <see cref="SafetySeconds"/> retires it if nothing draws.
    /// </summary>
    public struct ArenaImpactFrameComponent
    {
        public Vector2 Center;
        public float Radius;
        public int FramesLeft;
        public ArenaGlyphType Glyph;
        public float Size;
        public float Rotation;
        public Color Color;
        public float SafetySeconds;
    }

    /// <summary>
    /// The boss death sequence: the beaten boss's outline stays for <see cref="Duration"/> real seconds, flickering, popping
    /// flashes along its outline and shedding pieces, then goes off in a final burst.
    /// </summary>
    public struct ArenaBossWreckComponent
    {
        public Vector2 Center;
        public float Size;
        public Color Color;
        public ArenaGlyphType Glyph;
        public float Rotation;
        public float Elapsed;
        public float Duration;
        public float NextPop;
        public int Pops;
        public int Seed;
        /// <summary>Real seconds left on the last outline flash (drawn white, or brighter with FLASHES REDUCED).</summary>
        public float FlashLeft;
    }

    /// <summary>World singleton for the juice pass: footage switches, the death beat, rate limits and the clutter reading.</summary>
    public struct ArenaJuiceStateComponent
    {
        /// <summary>Footage only (scenario juice:classic): the effects as they were before round 1.</summary>
        public bool Classic;
        /// <summary>Footage only (scenario rumblemeter): draw what the pad would feel as a meter.</summary>
        public bool ShowRumbleMeter;
        /// <summary>Footage only (scenario clutterlog): log [juice] coverage lines.</summary>
        public bool ClutterLog;
        /// <summary>Real seconds since the world started (impact frame gap, pulses).</summary>
        public float Clock;
        public float LastImpactAt;
        /// <summary>Run time of the last wave-clear slow motion (-1 = none yet).</summary>
        public float LastWaveClearAt;
        /// <summary>Real seconds left before the Arcade game over card shows (the ship breaking apart).</summary>
        public float DeathBeatLeft;
        public Vector2 DeathAt;
        /// <summary>Clutter within ArenaJuiceTuning.ClutterRadius of the ship, measured this frame (0..1).</summary>
        public float NearClutter;
        public float PeakNearClutter;
        public int SparkSerial;
    }
}
