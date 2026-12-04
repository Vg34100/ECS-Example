using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    public enum ShrinkingBoundsState { Waiting, Warning, Closing, Done }

    /// <summary>
    /// A play area that closes in steps: wait <see cref="Interval"/>, show the next edge for <see cref="WarningDuration"/>
    /// (Warning: <see cref="Next"/> is the telegraphed rectangle), slide the edges there over <see cref="CloseDuration"/>,
    /// repeat until <see cref="Minimum"/>. Each step moves every edge up to <see cref="StepInsetX"/>/<see cref="StepInsetY"/>
    /// toward the minimum. The prototype decides what the area means (e.g. ConfineToBoundsSystem bounds); ShrinkingBoundsSystem runs it.
    /// </summary>
    public struct ShrinkingBoundsComponent
    {
        public Rectangle Current, Minimum;
        /// <summary>Where the edges start from (Closing) / are going to (Warning, Closing).</summary>
        public Rectangle From, Next;
        public int StepInsetX, StepInsetY;
        public float Interval, WarningDuration, CloseDuration;
        public float Timer;
        public ShrinkingBoundsState State;
        public int StepsTaken;

        public ShrinkingBoundsComponent(Rectangle start, Rectangle minimum, int stepInsetX, int stepInsetY,
            float interval, float warningDuration, float closeDuration, float firstDelay)
        {
            Current = start; Minimum = minimum; From = start; Next = start;
            StepInsetX = stepInsetX; StepInsetY = stepInsetY;
            Interval = interval; WarningDuration = warningDuration; CloseDuration = closeDuration;
            Timer = firstDelay; State = ShrinkingBoundsState.Waiting; StepsTaken = 0;
        }

        /// <summary>0..1 through the current Warning or Closing.</summary>
        public float StateProgress => State switch
        {
            ShrinkingBoundsState.Warning => WarningDuration > 0f ? 1f - MathHelper.Clamp(Timer / WarningDuration, 0f, 1f) : 1f,
            ShrinkingBoundsState.Closing => CloseDuration > 0f ? 1f - MathHelper.Clamp(Timer / CloseDuration, 0f, 1f) : 1f,
            _ => 0f
        };
    }
}
