using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TrailLoop.Components
{
    /// <summary>Tuning for a <see cref="TrailLoopComponent"/> (the game supplies it from its own data table).</summary>
    public struct TrailLoopSettings
    {
        /// <summary>Trail points older than this (seconds) drop off the tail.</summary>
        public float MaxAge;
        /// <summary>The trail never gets longer than this (world units); the tail is trimmed first.</summary>
        public float MaxLength;
        /// <summary>A new point is laid down once the head has moved this far from the last one.</summary>
        public float SampleSpacing;
        /// <summary>Loops enclosing less than this area (world units squared) are ignored (jitter, tight turns).</summary>
        public float MinArea;
        /// <summary>
        /// Forgiveness: the head coming back within this distance of an older trail point closes the loop even without
        /// an exact crossing (0 = exact crossings only). The point must be at least <see cref="MinLoopPoints"/> back.
        /// </summary>
        public float CloseRadius;
        /// <summary>Seconds after a loop closes before the trail records again.</summary>
        public float Cooldown;
        /// <summary>A loop needs at least this many trail points (keeps the snap radius from closing on the last few).</summary>
        public int MinLoopPoints;
    }

    /// <summary>
    /// Records the recent path of an entity as a polyline and reports when it closes on itself (see
    /// <see cref="Systems.TrailLoopSystem"/>). The point lists are references: create the component with
    /// <see cref="Create"/>, never with default.
    /// </summary>
    public struct TrailLoopComponent
    {
        public TrailLoopSettings Settings;
        /// <summary>Oldest first.</summary>
        public List<Vector2> Points;
        /// <summary>Seconds since each point was laid down (same order as <see cref="Points"/>).</summary>
        public List<float> Ages;
        public float CooldownRemaining;
        /// <summary>Loops closed so far (any area above the minimum).</summary>
        public int LoopsClosed;

        public static TrailLoopComponent Create(TrailLoopSettings settings) => new TrailLoopComponent
        {
            Settings = settings,
            Points = new List<Vector2>(),
            Ages = new List<float>()
        };

        public float Length
        {
            get
            {
                float length = 0f;
                if (Points == null) return 0f;
                for (int i = 1; i < Points.Count; i++) length += Vector2.Distance(Points[i - 1], Points[i]);
                return length;
            }
        }

        public void Clear()
        {
            Points?.Clear();
            Ages?.Clear();
        }
    }

    /// <summary>What a closed trail loop enclosed (passed to the game's callback).</summary>
    public sealed class TrailLoopClosed
    {
        public Core.Entity Owner;
        /// <summary>The loop's corners, in path order (first = the crossing point).</summary>
        public Vector2[] Polygon;
        public float Area;
        /// <summary>Candidates whose centre is inside the polygon.</summary>
        public List<Core.Entity> Contained = new List<Core.Entity>();
    }
}
