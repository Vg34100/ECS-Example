using System;

namespace ECS_Base.Mechanics.Minigames.Data
{
    /// <summary>
    /// A needle that sweeps back and forth across a 0..1 bar; pressing while it is inside the target zone is a hit.
    /// For fishing, lock-picking, power meters. Time-stepped by the caller; no input or drawing here.
    /// </summary>
    public sealed class TimingNeedle
    {
        public float Position { get; private set; }
        public float ZoneCenter { get; set; } = .5f;
        public float ZoneWidth { get; set; } = .2f;
        /// <summary>Bar widths per second.</summary>
        public float Speed { get; set; } = 1.2f;
        private int _direction = 1;

        public float ZoneStart => Math.Clamp(ZoneCenter - ZoneWidth * .5f, 0f, 1f);
        public float ZoneEnd => Math.Clamp(ZoneCenter + ZoneWidth * .5f, 0f, 1f);
        public bool InZone => Position >= ZoneStart && Position <= ZoneEnd;

        public void Reset(float zoneCenter, float zoneWidth, float speed, float start = 0f)
        {
            ZoneCenter = zoneCenter; ZoneWidth = zoneWidth; Speed = speed; Position = Math.Clamp(start, 0f, 1f); _direction = 1;
        }

        public void Update(float dt)
        {
            Position += _direction * Speed * dt;
            if (Position >= 1f) { Position = 2f - Position; _direction = -1; }
            if (Position <= 0f) { Position = -Position; _direction = 1; }
            Position = Math.Clamp(Position, 0f, 1f);
        }
    }

    /// <summary>A timed race: countdown, then elapsed time against a limit. The caller reports the finish.</summary>
    public sealed class RaceClock
    {
        public enum Phase { Idle, Countdown, Running, Won, Lost }

        public Phase State { get; private set; } = Phase.Idle;
        public float Countdown { get; private set; }
        public float Elapsed { get; private set; }
        public float Limit { get; private set; }
        /// <summary>Seconds the result stays up before the race goes idle.</summary>
        public float ResultTime { get; private set; }

        public bool IsActive => State == Phase.Countdown || State == Phase.Running;

        public void Start(float countdown, float limit)
        {
            State = Phase.Countdown; Countdown = countdown; Limit = limit; Elapsed = 0f; ResultTime = 0f;
        }

        public void Update(float dt)
        {
            switch (State)
            {
                case Phase.Countdown:
                    Countdown -= dt;
                    if (Countdown <= 0f) { State = Phase.Running; Elapsed = -Countdown; }
                    break;
                case Phase.Running:
                    Elapsed += dt;
                    if (Elapsed > Limit) { State = Phase.Lost; ResultTime = 0f; }
                    break;
                case Phase.Won:
                case Phase.Lost:
                    ResultTime += dt;
                    break;
            }
        }

        /// <summary>The racer reached the finish. Returns true if this won the race.</summary>
        public bool Finish()
        {
            if (State != Phase.Running) return false;
            State = Phase.Won;
            ResultTime = 0f;
            return true;
        }

        public void Cancel() => State = Phase.Idle;
    }
}
