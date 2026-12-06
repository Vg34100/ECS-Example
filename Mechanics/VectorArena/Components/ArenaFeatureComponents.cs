using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>GRAZE payoff when the meter fills: none (feature off), a shot-clearing PULSE, or a burst of OVERDRIVE.</summary>
    public enum ArenaGrazeMode { Off = 0, Pulse = 1, Overdrive = 2 }

    /// <summary>
    /// PROTOTYPE general features switched on in this world (one entity; none = all off): GRAZE and WRECKAGE. The sandbox
    /// flags apply while the sandbox is active, the Arcade ones (autoplay scenario only, for now) otherwise. Never in
    /// Story. Not saved.
    /// </summary>
    public struct ArenaFeaturesComponent
    {
        public ArenaGrazeMode ArcadeGraze;
        public ArenaGrazeMode SandboxGraze;
        public bool ArcadeWreckage;
        public bool SandboxWreckage;
        /// <summary>Statistics for playtest logs: payoffs fired and enemy shots stopped by wreckage in this world.</summary>
        public int GrazePayoffs, WreckBlocks;
    }

    /// <summary>GRAZE bookkeeping on the player: health last seen (a hit drains the meter), last graze time, overdrive left.</summary>
    public struct ArenaGrazeWatchComponent
    {
        public float LastHealth;
        public float SinceGraze;
        public float OverdriveLeft;
        /// <summary>1 when the meter fills, fading: the pips break apart.</summary>
        public float Break;
        public Color BreakColor;
    }

    /// <summary>A graze spark at the point a shot passed (presentation only).</summary>
    public struct ArenaGrazeSparkComponent
    {
        public Vector2 Point;
        public Vector2 Away;
        public float Time;
        public bool Counted;
    }

    /// <summary>A PULSE wave expanding from where it fired (presentation only).</summary>
    public struct ArenaGrazePulseComponent
    {
        public Vector2 Center;
        public float Time;
    }

    /// <summary>Vector side of a wreckage piece: its colour and a flash when a shot hits it.</summary>
    public struct ArenaWreckageComponent
    {
        public Color Color;
        public float HitFlash;
        public ArenaWreckageComponent(Color color) { Color = color; HitFlash = 0f; }
    }

    /// <summary>A shot stopping on wreckage, or a piece shattering (presentation only).</summary>
    public struct ArenaWreckageBurstComponent
    {
        public Vector2 A;
        public Vector2 B;
        public Color Color;
        public float Time;
        public float Duration;
        /// <summary>True: a piece breaking (A-B is the piece). False: a shot stopping at A.</summary>
        public bool Shatter;
    }

    /// <summary>Marks an enemy whose wreckage already dropped (it is removed later this frame).</summary>
    public struct ArenaWreckageDroppedComponent { }
}
