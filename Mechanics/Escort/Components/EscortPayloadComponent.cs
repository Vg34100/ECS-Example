using ECS_Base.Mechanics.AI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Escort.Components
{
    /// <summary>
    /// Something escorted along a fixed path (a cart, a courier): it advances toward the next waypoint at <see cref="Speed"/>
    /// only while a leader (an entity with a PlayerComponent) is within <see cref="LeashRadius"/> of it, and stops while a
    /// <see cref="BlockingFaction"/> entity is within <see cref="BlockRadius"/>. Path points are its center positions.
    /// Health and failure are the owner's rules; <see cref="EscortPayloadSystem"/> only moves it.
    /// </summary>
    public struct EscortPayloadComponent
    {
        public Vector2[] Path;
        public int NextWaypoint;
        public float Speed;
        public float LeashRadius;
        public float BlockRadius;
        public Faction BlockingFaction;

        // State (read by the owner and presentation).
        public bool Moving, Blocked, LeaderNear, Arrived;
        public float Travelled;
        public float TotalLength;

        public float Progress => TotalLength > 0f ? MathHelper.Clamp(Travelled / TotalLength, 0f, 1f) : (Arrived ? 1f : 0f);

        public EscortPayloadComponent(Vector2[] path, float speed, float leashRadius, float blockRadius, Faction blockingFaction = Faction.Enemy)
        {
            Path = path ?? System.Array.Empty<Vector2>();
            NextWaypoint = Path.Length > 1 ? 1 : 0;
            Speed = speed; LeashRadius = leashRadius; BlockRadius = blockRadius; BlockingFaction = blockingFaction;
            Moving = false; Blocked = false; LeaderNear = false; Arrived = Path.Length <= 1;
            Travelled = 0f;
            TotalLength = 0f;
            for (int i = 1; i < Path.Length; i++) TotalLength += Vector2.Distance(Path[i - 1], Path[i]);
        }
    }
}
