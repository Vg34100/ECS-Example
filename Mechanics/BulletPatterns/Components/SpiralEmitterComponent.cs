using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BulletPatterns.Components
{
    /// <summary>
    /// Fires <see cref="Arms"/> evenly spaced shots every <see cref="Interval"/> seconds while turning at
    /// <see cref="TurnRate"/> rad/s: a spiral (one arm = a rotating stream, a negative rate turns the other way). Rides on
    /// its owner's center (<see cref="OwnerId"/> &gt;= 0; the emitter is removed when the owner dies or leaves) or stays where
    /// it is. Stops after <see cref="Remaining"/> seconds (&lt;= 0 at start = forever). The game spawns the shots
    /// (<see cref="Systems.SpiralEmitterSystem"/>'s delegate), so it decides their look.
    /// </summary>
    public struct SpiralEmitterComponent
    {
        public int OwnerId;
        public Vector2 Offset;
        public int Arms;
        public float TurnRate, Interval, Speed, Damage, Lifetime;
        public float Angle, Timer, Remaining;
        public bool Forever;
        /// <summary>Volleys fired so far (the game uses it for colors).</summary>
        public int Volleys;
        /// <summary>A game tag passed back to the spawn delegate (e.g. a palette index).</summary>
        public int Tag;

        public SpiralEmitterComponent(int ownerId, int arms, float turnRate, float interval, float speed, float damage, float seconds,
            float startAngle = 0f, float lifetime = 0f, int tag = 0)
        {
            OwnerId = ownerId; Offset = Vector2.Zero; Arms = System.Math.Max(1, arms); TurnRate = turnRate; Interval = System.Math.Max(.02f, interval);
            Speed = speed; Damage = damage; Lifetime = lifetime; Angle = startAngle; Timer = 0f; Remaining = seconds; Forever = seconds <= 0f;
            Volleys = 0; Tag = tag;
        }
    }

    /// <summary>One shot an emitter wants: where, which way, how fast/hard, and which arm/volley it belongs to.</summary>
    public readonly struct PatternShot
    {
        public readonly Vector2 Origin, Direction;
        public readonly float Speed, Damage, Lifetime;
        public readonly int Arm, Volley, Tag;
        public PatternShot(Vector2 origin, Vector2 direction, float speed, float damage, float lifetime, int arm, int volley, int tag)
        { Origin = origin; Direction = direction; Speed = speed; Damage = damage; Lifetime = lifetime; Arm = arm; Volley = volley; Tag = tag; }
    }
}
