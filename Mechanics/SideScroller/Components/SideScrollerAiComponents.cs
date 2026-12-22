using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>Walks one way until a wall (or a ledge, if <see cref="TurnAtLedges"/>), then turns. Writes the intent.</summary>
    public struct PatrolWalkerComponent
    {
        public int Direction;
        public bool TurnAtLedges;
        /// <summary>Seconds before it may turn again (no flip-flopping in a one-tile pit).</summary>
        public float TurnCooldown;

        public PatrolWalkerComponent(int direction, bool turnAtLedges)
        {
            Direction = direction == 0 ? -1 : direction;
            TurnAtLedges = turnAtLedges;
            TurnCooldown = 0f;
        }
    }

    /// <summary>Waits on the ground, then hops toward the target (if within <see cref="Range"/>) or forward.</summary>
    public struct HopperComponent
    {
        public float Interval;
        public float Timer;
        public float Range;
        /// <summary>Seconds of crouch (tell) before the hop.</summary>
        public float Crouch;
        public bool Crouching;
        public int Direction;

        public HopperComponent(float interval, float range, float crouch = 0.35f, float phase = 0f)
        {
            Interval = interval;
            Timer = interval * (0.5f + phase);
            Range = range;
            Crouch = crouch;
            Crouching = false;
            Direction = -1;
        }
    }

    /// <summary>Flies along a figure around <see cref="Origin"/> (top-left): x = sin(t), y = sin(2t) scaled by <see cref="Amplitude"/>.</summary>
    public struct SineFlyerComponent
    {
        public Vector2 Origin;
        public Vector2 Amplitude;
        /// <summary>Radians per second.</summary>
        public float Speed;
        public float Time;

        public SineFlyerComponent(Vector2 origin, Vector2 amplitude, float speed, float phase = 0f)
        {
            Origin = origin;
            Amplitude = amplitude;
            Speed = speed;
            Time = phase;
        }
    }

    public enum ChargerState : byte { Patrol, WindUp, Charge, Recover }

    /// <summary>
    /// Patrols; when the target is ahead within <see cref="SightRange"/> and roughly level, winds up, then charges at
    /// <see cref="ChargeSpeed"/> until it hits a wall or runs <see cref="ChargeTime"/>, then recovers. Needs a
    /// <see cref="PatrolWalkerComponent"/> for the patrol part.
    /// </summary>
    public struct ChargerComponent
    {
        public ChargerState State;
        public float Timer;
        public float SightRange;
        public float SightHeight;
        public float WindUp;
        public float ChargeSpeed;
        public float ChargeTime;
        public float Recover;
        public float PatrolSpeed;

        public ChargerComponent(float patrolSpeed, float chargeSpeed, float sightRange = 140f, float sightHeight = 24f,
            float windUp = 0.45f, float chargeTime = 1.4f, float recover = 0.8f)
        {
            State = ChargerState.Patrol;
            Timer = 0f;
            SightRange = sightRange;
            SightHeight = sightHeight;
            WindUp = windUp;
            ChargeSpeed = chargeSpeed;
            ChargeTime = chargeTime;
            Recover = recover;
            PatrolSpeed = patrolSpeed;
        }
    }

    /// <summary>Stops all AI intent while &gt; 0 (stunned, flipped over, hit stun).</summary>
    public struct AiStunComponent
    {
        public float Remaining;
        public AiStunComponent(float seconds) { Remaining = seconds; }
    }
}
