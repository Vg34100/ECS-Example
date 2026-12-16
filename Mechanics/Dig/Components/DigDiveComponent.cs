using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Components
{
    /// <summary>
    /// One DIVE segment (world singleton, DIVE only): what the next segment is built from, the segment's tier, the
    /// depth of the segments above, and where the drop shaft out of the bottom is.
    /// </summary>
    public struct DigDiveComponent
    {
        public DigDiveState State;
        public DigDiveTier Tier;
        /// <summary>World pixels of the segments above (added to the local depth for the readout and the score).</summary>
        public float DepthOffset;
        /// <summary>Top centre of the drop shaft (the lift bay floor of the room-template level).</summary>
        public Vector2 Exit;
        /// <summary>The player fell out of the bottom: the next segment is being built, ignore the rest.</summary>
        public bool Leaving;
    }
}
