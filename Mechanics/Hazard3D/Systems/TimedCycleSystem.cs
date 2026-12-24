using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hazard3D.Components;

namespace ECS_Base.Mechanics.Hazard3D.Systems
{
    /// <summary>Runs every <see cref="TimedCycleComponent"/>: off, warning, on, off... (held = off, cycle restarts).</summary>
    public class TimedCycleSystem
    {
        private readonly Func<World, bool> _isSuspended;

        public TimedCycleSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended != null && _isSuspended(world)) return;
            foreach (var e in world.Query<TimedCycleComponent>().ToList())
            {
                var c = world.GetComponent<TimedCycleComponent>(e);
                world.AddComponent(e, Step(c, deltaTime));
            }
        }

        /// <summary>One step of the cycle (pure, for tests). The cycle starts with the off part.</summary>
        public static TimedCycleComponent Step(TimedCycleComponent c, float dt)
        {
            bool was = c.Active;
            if (c.Held)
            {
                c.Timer = 0f;
                c.Active = false;
                c.Warning = false;
                c.JustOn = false;
                return c;
            }
            float period = c.Period;
            if (period <= 0f) { c.Active = c.OnTime > 0f; c.JustOn = c.Active && !was; return c; }
            c.Timer = (c.Timer + dt) % period;
            c.Active = c.Timer >= c.OffTime;
            c.Warning = !c.Active && c.Timer >= c.OffTime - c.WarnTime;
            c.JustOn = c.Active && !was;
            return c;
        }
    }
}
