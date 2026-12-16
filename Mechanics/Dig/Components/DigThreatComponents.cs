using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>On the run entity of a shift level: which creature set it was built with (threat:classic|new).</summary>
    public struct DigThreatComponent
    {
        public DigThreatMode Mode;
        /// <summary>The player's landing impact last frame (a hard landing makes noise with threat:new).</summary>
        public float LastLandImpact;
    }

    public enum DigHunterState { Idle, Alert, Investigate, Chase }

    /// <summary>
    /// A creature that hunts by sound (threat:new grubs and mimics): it hears digging, drilling, bombs and hard landings
    /// (Mechanics/Noise), freezes and flashes for a moment (the tell), then follows a route through the tunnels to the
    /// sound (PixelNavField; it climbs walls), and chases the miner once it sees them. Run by DigHunters; the kind's own
    /// step skips it while it hunts.
    /// </summary>
    public struct DigHunterComponent
    {
        public DigHunterState State;
        /// <summary>Hears a sound inside its reach x this.</summary>
        public float Hearing;
        public Vector2 Goal;
        public float Timer;
        public float Lost;
        /// <summary>After the tell: chase the miner (true) or go to the sound (false).</summary>
        public bool ChaseAfterAlert;
        public PixelNavAgent Nav;
        /// <summary>The way it faces while it hunts (-1/1) and where it last moved that way (DigCritterSystem.RouteFacing).</summary>
        public int Facing;
        public float FacingAnchor;
    }
}
