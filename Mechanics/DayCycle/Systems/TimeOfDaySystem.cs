using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DayCycle.Components;
using ECS_Base.Mechanics.DayCycle.Data;

namespace ECS_Base.Mechanics.DayCycle.Systems
{
    /// <summary>
    /// Moves every <see cref="TimeOfDayComponent"/> forward by real time. The game decides when the clock runs (a
    /// gate, e.g. only during play); hit stops pass dt = 0 so they pause it too.
    /// </summary>
    public sealed class TimeOfDaySystem
    {
        private readonly Func<World, bool> _isRunning;

        public TimeOfDaySystem(Func<World, bool> isRunning = null) { _isRunning = isRunning; }

        public void Update(World world, float dt)
        {
            if (dt <= 0f || (_isRunning != null && !_isRunning(world))) return;
            foreach (var e in world.Query<TimeOfDayComponent>().ToList())
            {
                var clock = world.GetComponent<TimeOfDayComponent>(e);
                if (clock.Frozen || clock.DayLengthSeconds <= 0f) continue;
                TimeOfDay.Advance(ref clock, dt / clock.DayLengthSeconds);
                world.AddComponent(e, clock);
            }
        }
    }
}
