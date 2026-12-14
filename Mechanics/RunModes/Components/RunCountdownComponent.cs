namespace ECS_Base.Mechanics.RunModes.Components
{
    /// <summary>
    /// A run's countdown (a timed score attack): <see cref="Remaining"/> seconds left of <see cref="Duration"/>, ticked by
    /// <see cref="Systems.RunCountdownSystem"/> while play is live; <see cref="Expired"/> latches once it hits zero.
    /// </summary>
    public struct RunCountdownComponent
    {
        public float Duration;
        public float Remaining;
        public bool Expired;

        public RunCountdownComponent(float duration)
        {
            Duration = duration;
            Remaining = duration;
            Expired = false;
        }

        /// <summary>Share of the time used (0 at the start, 1 at the end).</summary>
        public float Progress => Duration > 0f ? 1f - Remaining / Duration : 1f;
    }
}
