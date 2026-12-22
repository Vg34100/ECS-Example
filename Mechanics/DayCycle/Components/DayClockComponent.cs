namespace ECS_Base.Mechanics.DayCycle.Components
{
    public enum DayPhase { Morning, Afternoon, Evening, Dusk, Over }

    /// <summary>
    /// A day that runs from 0 to <see cref="Length"/> seconds. The last <see cref="DuskSeconds"/> are dusk (warnings);
    /// at the end <see cref="Ended"/> turns true once (the game decides what dusk costs).
    /// </summary>
    public struct DayClockComponent
    {
        public int Day;
        public float Elapsed;
        public float Length;
        public float DuskSeconds;
        public bool Running;
        public bool Ended;
        /// <summary>True for the single update in which the clock crossed into dusk.</summary>
        public bool DuskStartedThisFrame;

        public DayClockComponent(int day, float length, float duskSeconds)
        {
            Day = day;
            Elapsed = 0f;
            Length = length;
            DuskSeconds = duskSeconds;
            Running = true;
            Ended = false;
            DuskStartedThisFrame = false;
        }

        /// <summary>0 at sunrise, 1 at the end of the day.</summary>
        public readonly float Fraction => Length > 0f ? System.Math.Clamp(Elapsed / Length, 0f, 1f) : 1f;
        public readonly float Remaining => System.Math.Max(0f, Length - Elapsed);
        public readonly bool IsDusk => !Ended && Remaining <= DuskSeconds;

        public readonly DayPhase Phase =>
            Ended ? DayPhase.Over :
            IsDusk ? DayPhase.Dusk :
            Fraction < .34f ? DayPhase.Morning :
            Fraction < .67f ? DayPhase.Afternoon : DayPhase.Evening;
    }
}
