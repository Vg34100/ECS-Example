namespace ECS_Base.Mechanics.Squad.Components
{
    /// <summary>
    /// A member that attacks from range instead of latching on: it stops <see cref="Range"/> from its target and hits it
    /// every <see cref="Interval"/> seconds for <see cref="Damage"/> (armor applies like a latched hit). Copied from the game's
    /// recipe when the member spawns. <see cref="SquadRangedSystem"/> runs it.
    /// </summary>
    public struct SquadRangedComponent
    {
        public float Range;
        public float Interval;
        public float Damage;
        /// <summary>Seconds to the next shot.</summary>
        public float Timer;
        /// <summary>Readout: seconds since the last shot (the game animates the strike).</summary>
        public float SinceShot;

        public SquadRangedComponent(float range, float interval, float damage)
        {
            Range = range;
            Interval = interval;
            Damage = damage;
            Timer = interval * .5f;
            SinceShot = 99f;
        }
    }
}
