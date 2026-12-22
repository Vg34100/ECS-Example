using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DayCycle.Components;

namespace ECS_Base.Mechanics.DayCycle.Systems
{
    /// <summary>Advances every running <see cref="DayClockComponent"/> (stops while the game is suspended).</summary>
    public class DayClockSystem
    {
        private readonly Func<World, bool> _isSuspended;

        public DayClockSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            bool suspended = _isSuspended?.Invoke(world) ?? false;
            foreach (var entity in world.Query<DayClockComponent>())
            {
                var clock = world.GetComponent<DayClockComponent>(entity);
                clock.DuskStartedThisFrame = false;
                if (!suspended) Advance(ref clock, deltaTime);
                world.AddComponent(entity, clock);
            }
        }

        public static void Advance(ref DayClockComponent clock, float deltaTime)
        {
            if (!clock.Running || clock.Ended) return;
            bool wasDusk = clock.IsDusk;
            clock.Elapsed = Math.Min(clock.Length, clock.Elapsed + deltaTime);
            if (!wasDusk && clock.IsDusk) clock.DuskStartedThisFrame = true;
            if (clock.Elapsed >= clock.Length) { clock.Ended = true; clock.Running = false; }
        }

        public static bool TryGet(World world, out DayClockComponent clock)
        {
            foreach (var entity in world.Query<DayClockComponent>())
            {
                clock = world.GetComponent<DayClockComponent>(entity);
                return true;
            }
            clock = default;
            return false;
        }
    }
}
