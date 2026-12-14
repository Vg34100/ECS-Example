using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>GRAZE payoff when the meter fills: none (feature off) or a shot-clearing PULSE (OVERDRIVE was cut 2026-12-12).</summary>
    public enum ArenaGrazeMode { Off = 0, Pulse = 1 }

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
        /// <summary>HEALTH DROPS prototype (ArenaHealthDrops): the Arcade switch (scenario health:on; off by default) and the sandbox row.</summary>
        public bool ArcadeHealth;
        public bool SandboxHealth;
        /// <summary>Statistics for playtest logs: payoffs fired and enemy shots stopped by wreckage in this world.</summary>
        public int GrazePayoffs, WreckBlocks;
    }

    /// <summary>
    /// HEALTH DROPS bookkeeping (one holder entity): seconds since the last random drop, whether a boss was up last frame
    /// and where it was last seen (its drop goes there), and counts for playtest logs.
    /// </summary>
    public struct ArenaHealthDropStateComponent
    {
        public float SinceDrop;
        public bool BossWasUp;
        public Vector2 BossCenter;
        public int Dropped, Collected, Expired;
    }

    /// <summary>GRAZE bookkeeping on the player: health last seen (a hit drains the meter), last graze time.</summary>
    public struct ArenaGrazeWatchComponent
    {
        public float LastHealth;
        public float SinceGraze;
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
        /// <summary>The ship dashed through the shot (a bigger, brighter spark).</summary>
        public bool Phased;
    }

    /// <summary>A PULSE wave expanding from where it fired (presentation only).</summary>
    public struct ArenaGrazePulseComponent
    {
        public Vector2 Center;
        public float Time;
    }

    /// <summary>Vector side of a wreck (a DebrisShapeComponent): its colour and a flash when a shot hits it.</summary>
    public struct ArenaWreckageComponent
    {
        public Color Color;
        public float HitFlash;
        public ArenaWreckageComponent(Color color) { Color = color; HitFlash = 0f; }
    }

    /// <summary>A shot stopping on a wreck, or a wreck shattering (presentation only).</summary>
    public struct ArenaWreckageBurstComponent
    {
        /// <summary>Where the shot stopped (impact), or the wreck's centre (shatter).</summary>
        public Vector2 A;
        public Color Color;
        public float Time;
        public float Duration;
        /// <summary>True: a wreck breaking (its outline is <see cref="Points"/>). False: a shot stopping at A.</summary>
        public bool Shatter;
        public Vector2[] Points;
        public bool Closed;
    }

    /// <summary>Marks an enemy whose wreckage already dropped (it is removed later this frame).</summary>
    public struct ArenaWreckageDroppedComponent { }
}
