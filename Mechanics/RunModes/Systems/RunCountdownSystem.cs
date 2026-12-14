using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.RunModes.Components;

namespace ECS_Base.Mechanics.RunModes.Systems
{
    /// <summary>
    /// Ticks every <see cref="RunCountdownComponent"/> while the game's gate says play is live, and reports the ones that
    /// ran out this frame (the game decides what "time up" means). Generic: no game types.
    /// </summary>
    public static class RunCountdownSystem
    {
        /// <summary>One frame. Returns the entities whose countdown expired during it.</summary>
        public static List<Entity> Tick(World world, float deltaTime, Func<World, bool> isSuspended = null)
        {
            var expired = new List<Entity>();
            if (deltaTime <= 0f || (isSuspended != null && isSuspended(world))) return expired;
            foreach (var entity in world.Query<RunCountdownComponent>().ToList())
            {
                var countdown = world.GetComponent<RunCountdownComponent>(entity);
                if (countdown.Expired) continue;
                countdown.Remaining = Math.Max(0f, countdown.Remaining - deltaTime);
                if (countdown.Remaining <= 0f) { countdown.Expired = true; expired.Add(entity); }
                world.AddComponent(entity, countdown);
            }
            return expired;
        }

        /// <summary>
        /// Puts <paramref name="seconds"/> back on <paramref name="entity"/>'s countdown, never above <paramref name="cap"/>
        /// (0 = no cap) and never on one that already expired. Returns the seconds actually added.
        /// </summary>
        public static float AddTime(World world, Entity entity, float seconds, float cap = 0f)
        {
            if (seconds <= 0f || !world.TryGetComponent<RunCountdownComponent>(entity, out var countdown) || countdown.Expired) return 0f;
            float before = countdown.Remaining;
            float after = before + seconds;
            if (cap > 0f) after = Math.Min(after, Math.Max(cap, before));
            countdown.Remaining = after;
            world.AddComponent(entity, countdown);
            return after - before;
        }
    }
}
