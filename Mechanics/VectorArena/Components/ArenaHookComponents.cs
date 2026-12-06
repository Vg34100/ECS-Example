using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>
    /// ECHOES variants (2026-12-05 rework). EARNED (default, the user's pick): 10 kills without being hit earn one
    /// shooting echo that loops until you are hit. WAKE (sandbox): echoes replay your path without shooting; their hull
    /// hurts what they pass through and erases enemy shots. CLASSIC: the original timed, shooting echoes (comparison).
    /// EARNED is 0 so a fresh <see cref="ArenaHooksComponent"/> defaults to it. Session-only, never saved: renumbering is safe.
    /// </summary>
    public enum ArenaEchoMode { Earned = 0, Wake = 1, Classic = 2 }

    /// <summary>
    /// PROTOTYPE hooks switched on in this world (one entity). Arcade = the loadout choice (H / Y), Sandbox = the HOOKS
    /// page; the sandbox flags apply while the sandbox is active, the Arcade ones otherwise. Never in Story. Not saved.
    /// </summary>
    public struct ArenaHooksComponent
    {
        public bool ArcadeShape;
        public bool ArcadeEchoes;
        public bool SandboxShape;
        public bool SandboxEchoes;
        /// <summary>Index into ArenaHookTuning.EchoIntervals (sandbox ECHO EVERY).</summary>
        public int SandboxEchoIntervalIndex;
        /// <summary>Autoplay scenario echoevery:N (0 = use the table / sandbox choice). CLASSIC only.</summary>
        public float EchoIntervalOverride;
        /// <summary>Which ECHOES variant runs (sandbox ECHO MODE, scenario echomode:); EARNED by default.</summary>
        public ArenaEchoMode EchoMode;
        /// <summary>REWRITE (hold R / X next to an enemy to switch it to your side), Arcade loadout choice.</summary>
        public bool ArcadeRewrite;
        /// <summary>REWRITE, sandbox HOOKS page.</summary>
        public bool SandboxRewrite;
    }

    /// <summary>Vector side of an echo ship (the generic EchoPlaybackComponent drives it): half its size, for centring.</summary>
    public struct ArenaEchoComponent
    {
        public Vector2 HalfSize;
        public float Age;
        /// <summary>1 on a hull touch, fading (WAKE flash).</summary>
        public float HitFlash;
        public ArenaEchoComponent(Vector2 halfSize) { HalfSize = halfSize; Age = 0f; HitFlash = 0f; }
    }

    /// <summary>EARNED bookkeeping on the player: the kill count and health last seen (kills charge, a health drop shatters).</summary>
    public struct ArenaEchoWatchComponent
    {
        public int LastKills;
        public float LastHealth;
    }

    /// <summary>An EARNED echo breaking apart (presentation only).</summary>
    public struct ArenaEchoShatterComponent
    {
        public Vector2 Center;
        public float Time;
        public float Duration;
    }

    /// <summary>A closed shape flashing briefly (presentation only).</summary>
    public struct ArenaShapeFlashComponent
    {
        public Vector2[] Polygon;
        public float Time;
        public float Duration;
    }

    /// <summary>The "x3 SHAPE" popup: a screen-space UI text that follows its world point and fades.</summary>
    public struct ArenaShapePopupComponent
    {
        public Vector2 WorldPosition;
        public float Time;
        public float Duration;
        public Color Color;
    }
}
