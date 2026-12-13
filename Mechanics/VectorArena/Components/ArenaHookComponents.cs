using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>Vector side of an echo ship (the generic EchoPlaybackComponent drives it): half its size, for centring.</summary>
    public struct ArenaEchoComponent
    {
        public Vector2 HalfSize;
        public float Age;
        public ArenaEchoComponent(Vector2 halfSize) { HalfSize = halfSize; Age = 0f; }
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

    /// <summary>A short popup ("PULSE"): a screen-space UI text that follows its world point and fades.</summary>
    public struct ArenaWorldPopupComponent
    {
        public Vector2 WorldPosition;
        public float Time;
        public float Duration;
        public Color Color;
    }
}
