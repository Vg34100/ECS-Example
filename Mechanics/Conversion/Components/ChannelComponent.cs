namespace ECS_Base.Mechanics.Conversion.Components
{
    /// <summary>
    /// Hold-to-channel on a nearby target (ChannelSystem). The game writes <see cref="Held"/> from its input each frame;
    /// while held, the channel locks the nearest valid target within <see cref="Range"/> and fills up over
    /// <see cref="Duration"/> seconds (the game decides the duration per target). Releasing, the target becoming invalid
    /// or moving past <see cref="BreakRange"/> cancels it. When it completes the game's callback runs and the channel waits
    /// for the input to be released before starting another. While a target is locked the caster moves at
    /// <see cref="MoveMultiplier"/> of its speed.
    /// </summary>
    public struct ChannelComponent
    {
        public bool Held;
        public float Range;
        public float BreakRange;
        public float MoveMultiplier;

        /// <summary>Locked target, or -1.</summary>
        public int TargetId;
        public float Progress;
        public float Duration;
        /// <summary>A channel completed and the input is still held: nothing starts until it is released.</summary>
        public bool AwaitRelease;
        public int Completions;
        public int Cancels;
        /// <summary>Channels a target refused partway (<see cref="RewriteRejectComponent"/>).</summary>
        public int Rejections;

        public ChannelComponent(float range, float breakRange, float moveMultiplier = 1f)
        {
            Held = false; Range = range; BreakRange = breakRange; MoveMultiplier = moveMultiplier;
            TargetId = -1; Progress = 0f; Duration = 0f; AwaitRelease = false; Completions = 0; Cancels = 0; Rejections = 0;
        }

        public readonly bool IsChanneling => TargetId >= 0;
        /// <summary>0..1 progress on the locked target.</summary>
        public readonly float Fraction => Duration > 0f ? System.Math.Clamp(Progress / Duration, 0f, 1f) : 0f;
    }
}
