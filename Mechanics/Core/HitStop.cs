using System;

namespace ECS_Base.Mechanics.Core
{
    /// <summary>World singleton: how much freeze is left and how long since the last one ended.</summary>
    public struct HitStopStateComponent
    {
        public float Remaining;
        public float SinceLast;
        /// <summary>Slow motion (game time runs at <see cref="SlowScale"/>) for this much more real time.</summary>
        public float SlowRemaining;
        public float SlowScale;
    }

    /// <summary>
    /// Systems marked with this keep receiving real delta time during a hit stop
    /// (camera shake, menus, anything that must not freeze).
    /// </summary>
    public interface IRealtimeSystem
    {
    }

    /// <summary>
    /// Hit stop: a very short freeze of game time that sells the weight of a hit.
    /// <see cref="SystemManager"/> passes deltaTime = 0 to every system that is not an
    /// <see cref="IRealtimeSystem"/> while a stop is running. Worlds that never trigger one are unaffected.
    /// </summary>
    public static class HitStop
    {
        /// <summary>
        /// Freezes game time for <paramref name="seconds"/> (the longer of this and any running stop).
        /// When <paramref name="minGap"/> is set, the request is dropped if a stop ended less than that long ago,
        /// so rapid small hits (kill streams) don't turn into constant stutter.
        /// </summary>
        public static void Trigger(World world, float seconds, float minGap = 0f)
        {
            if (seconds <= 0f) return;
            var (holder, state) = GetOrCreate(world);
            if (state.Remaining <= 0f && state.SinceLast < minGap) return;
            state.Remaining = Math.Max(state.Remaining, seconds);
            world.AddComponent(holder, state);
        }

        /// <summary>
        /// Slow motion: game systems see deltaTime x <paramref name="scale"/> for <paramref name="seconds"/> of real time
        /// (a level-clear moment, a final blow). A hit stop running at the same time still freezes.
        /// </summary>
        public static void SlowMotion(World world, float seconds, float scale)
        {
            if (seconds <= 0f) return;
            var (holder, state) = GetOrCreate(world);
            state.SlowRemaining = Math.Max(state.SlowRemaining, seconds);
            state.SlowScale = Math.Clamp(scale, 0f, 1f);
            world.AddComponent(holder, state);
        }

        public static bool IsActive(World world)
        {
            foreach (var entity in world.Query<HitStopStateComponent>())
                return world.GetComponent<HitStopStateComponent>(entity).Remaining > 0f;
            return false;
        }

        /// <summary>Advances the stop by real time and returns the delta game systems should see.</summary>
        public static float Advance(World world, float deltaTime)
        {
            // Create the state here, before any system runs: Trigger is often called inside a query loop,
            // where creating an entity would break the enumeration.
            var (entity, state) = GetOrCreate(world);
            bool frozen = state.Remaining > 0f;
            if (frozen) { state.Remaining = Math.Max(0f, state.Remaining - deltaTime); state.SinceLast = 0f; }
            else state.SinceLast += deltaTime;
            float scale = 1f;
            if (state.SlowRemaining > 0f) { scale = state.SlowScale; state.SlowRemaining = Math.Max(0f, state.SlowRemaining - deltaTime); }
            world.AddComponent(entity, state);
            return frozen ? 0f : deltaTime * scale;
        }

        private static (Entity, HitStopStateComponent) GetOrCreate(World world)
        {
            foreach (var entity in world.Query<HitStopStateComponent>())
                return (entity, world.GetComponent<HitStopStateComponent>(entity));
            var holder = world.CreateEntity();
            // A fresh world has had no stop yet: allow the first one through any gap.
            var state = new HitStopStateComponent { SinceLast = float.MaxValue };
            world.AddComponent(holder, state);
            return (holder, state);
        }
    }
}
