using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Echoes.Components
{
    /// <summary>One recorded step: where the entity was, where it aimed, and which fire slots went off (bit mask).</summary>
    public struct RecordedFrame
    {
        public Vector2 Position;
        public Vector2 Aim;
        public int FireMask;

        public RecordedFrame(Vector2 position, Vector2 aim, int fireMask)
        {
            Position = position;
            Aim = aim;
            FireMask = fireMask;
        }
    }

    /// <summary>
    /// Records position + aim at fixed steps and the fire events the game reports (<see cref="Systems.EchoSystem.MarkFire"/>).
    /// Keeps the last <see cref="Capacity"/> frames. Create with <see cref="Create"/> (the frame list is a reference).
    /// </summary>
    public struct MotionRecorderComponent
    {
        public float SampleInterval;
        public float Accumulator;
        public int Capacity;
        /// <summary>Oldest first.</summary>
        public List<RecordedFrame> Frames;
        /// <summary>Fire slots reported since the last frame was written.</summary>
        public int PendingFireMask;

        public static MotionRecorderComponent Create(float sampleInterval, float seconds) => new MotionRecorderComponent
        {
            SampleInterval = sampleInterval,
            Capacity = (int)System.Math.Ceiling(seconds / sampleInterval) + 2,
            Frames = new List<RecordedFrame>()
        };
    }

    /// <summary>
    /// Every <see cref="Interval"/> seconds, the last <see cref="ReplayLength"/> seconds of the recording become an echo.
    /// With <see cref="Interval"/> 0 the timer is off: echoes come only from a full <see cref="EchoChargeComponent"/>.
    /// </summary>
    public struct EchoSpawnerComponent
    {
        public float Interval;
        /// <summary>Seconds each echo replays (0 = <see cref="Interval"/>).</summary>
        public float ReplaySeconds;
        /// <summary>Echoes replay movement only: the fire callback is never called for them.</summary>
        public bool Silent;
        public float Timer;
        /// <summary>Live echoes per source; spawning one more retires the oldest.</summary>
        public int MaxEchoes;
        /// <summary>How many times an echo replays its recording before it fades (0 or less: until it is removed).</summary>
        public int Loops;
        /// <summary>Damage of an echo's shots relative to the source's (passed to the fire callback).</summary>
        public float DamageMultiplier;
        /// <summary>Echoes spawned so far (orders them for the cap).</summary>
        public int Spawned;

        public EchoSpawnerComponent(float interval, int maxEchoes, int loops, float damageMultiplier)
        {
            Interval = interval;
            ReplaySeconds = 0f;
            Silent = false;
            Timer = 0f;
            MaxEchoes = maxEchoes;
            Loops = loops;
            DamageMultiplier = damageMultiplier;
            Spawned = 0;
        }

        /// <summary>0..1 progress to the next echo (for a timer ring).</summary>
        public float Progress => Interval > 0f ? System.Math.Clamp(Timer / Interval, 0f, 1f) : 0f;

        /// <summary>Seconds of recording an echo replays.</summary>
        public float ReplayLength => ReplaySeconds > 0f ? ReplaySeconds : Interval;
    }

    /// <summary>
    /// Earned echoes: the game adds charge (<see cref="Systems.EchoSystem.AddCharge"/>, e.g. one per kill); at
    /// <see cref="Threshold"/> an echo spawns and the charge empties. No charge builds while the source is at its echo cap.
    /// </summary>
    public struct EchoChargeComponent
    {
        public float Charge;
        public float Threshold;

        public EchoChargeComponent(float threshold) { Charge = 0f; Threshold = threshold; }

        /// <summary>0..1 toward the next echo (for a meter).</summary>
        public float Progress => Threshold > 0f ? System.Math.Clamp(Charge / Threshold, 0f, 1f) : 0f;
    }

    /// <summary>
    /// A damaging body: whatever the game's candidate list puts within <see cref="Radius"/> (plus the target's own
    /// radius) of the entity's position + <see cref="Offset"/> is touched (<see cref="Systems.EchoHullSystem"/>), at
    /// most once per <see cref="TickInterval"/> seconds per target. Create with <see cref="Create"/> (the map is a reference).
    /// </summary>
    public struct EchoHullComponent
    {
        public float Radius;
        public float Damage;
        public float TickInterval;
        public Vector2 Offset;
        /// <summary>Time this hull has existed (the tick clock).</summary>
        public float Clock;
        /// <summary>Target id to the clock time it can next be touched.</summary>
        public Dictionary<int, float> NextTouch;
        /// <summary>Touches so far (the game can flash on change).</summary>
        public int Touches;

        public static EchoHullComponent Create(float radius, float damage, float tickInterval, Vector2 offset) => new EchoHullComponent
        {
            Radius = radius,
            Damage = damage,
            TickInterval = tickInterval,
            Offset = offset,
            NextTouch = new Dictionary<int, float>()
        };
    }

    /// <summary>An echo replaying a recording: it moves along the recorded path and fires where the source fired.</summary>
    public struct EchoPlaybackComponent
    {
        public RecordedFrame[] Frames;
        public float SampleInterval;
        /// <summary>Time into the current replay.</summary>
        public float Time;
        public int NextFrame;
        public int LoopsLeft;
        public float DamageMultiplier;
        /// <summary>Movement only (see <see cref="EchoSpawnerComponent.Silent"/>).</summary>
        public bool Silent;
        public int SourceId;
        public int Sequence;
        /// <summary>Aim at the current time (for drawing).</summary>
        public Vector2 Aim;

        public float Duration => Frames == null ? 0f : Frames.Length * SampleInterval;
    }
}
