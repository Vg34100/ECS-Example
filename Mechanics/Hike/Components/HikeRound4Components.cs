using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Components
{
    public enum HikeObstacleKind : byte { Icicle, CrumbleLedge, LogRoller, GustVent, PuffMushroom }

    /// <summary>
    /// A round 4 obstacle placed by a marker (numbers in <see cref="Data.HikeObstacleTuning"/>). Icicles also carry a
    /// shared DropHazardComponent and a body; gust vents a shared ForceZoneComponent.
    /// </summary>
    public struct HikeObstacleComponent
    {
        public HikeObstacleKind Kind;
        public Point Tile;
        /// <summary>Bottom-center of the marker tile (where floor things stand).</summary>
        public Vector2 Foot;
        /// <summary>Which way logs roll / a vent blows (-1 / +1).</summary>
        public int Direction;
        /// <summary>Crumbling ledge: 0 solid, 1 shaking, 2 gone.</summary>
        public byte State;
        public float Timer;
        /// <summary>Puff mushroom squash (seconds left), log pile wobble, etc.</summary>
        public float Anim;
        public int Live;
    }

    /// <summary>A log rolling down from a log roller (a body with a walker tuning; despawns on a wall, in water or after its life).</summary>
    public struct HikeLogComponent
    {
        public float Life, Age, Spin;
        public int Direction;
        public Point Roller;
    }

    /// <summary>Night-only (or day-only) creatures: 0 hidden .. 1 fully out; fades at dawn and dusk. Hidden = no contact.</summary>
    public struct HikeCritterPresenceComponent
    {
        public float Visible;
    }
}
