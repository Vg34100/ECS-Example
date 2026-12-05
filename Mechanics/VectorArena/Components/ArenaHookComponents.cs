using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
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
        /// <summary>Autoplay scenario echoevery:N (0 = use the table / sandbox choice).</summary>
        public float EchoIntervalOverride;
    }

    /// <summary>Vector side of an echo ship (the generic EchoPlaybackComponent drives it): half its size, for centring.</summary>
    public struct ArenaEchoComponent
    {
        public Vector2 HalfSize;
        public float Age;
        public ArenaEchoComponent(Vector2 halfSize) { HalfSize = halfSize; Age = 0f; }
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
