namespace ECS_Base.Mechanics.DayCycle.Components
{
    /// <summary>
    /// A looping day clock (dawn, day, dusk, night, then dawn again), unlike the one-shot <see cref="DayClockComponent"/>
    /// that ends a day. <see cref="Time01"/> 0 = midnight, .25 = sunrise, .5 = noon, .75 = sunset. Advanced by
    /// <see cref="Systems.TimeOfDaySystem"/>; jumps (resting till morning) go through <see cref="Data.TimeOfDay"/>.
    /// </summary>
    public struct TimeOfDayComponent
    {
        /// <summary>Where in the day it is, 0..1 (wraps).</summary>
        public float Time01;
        /// <summary>Real seconds for one whole day (0 or less = the clock stands still).</summary>
        public float DayLengthSeconds;
        /// <summary>Days that have passed (counts up each time the clock wraps past midnight).</summary>
        public int Day;
        /// <summary>When true the clock does not move (menus, cutscenes, a fixed-time footage scenario).</summary>
        public bool Frozen;

        public TimeOfDayComponent(float dayLengthSeconds, float time01 = .3f)
        {
            DayLengthSeconds = dayLengthSeconds;
            Time01 = time01;
            Day = 0;
            Frozen = false;
        }
    }
}
