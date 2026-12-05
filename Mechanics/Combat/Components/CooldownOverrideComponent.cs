using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Combat.Components
{
    /// <summary>
    /// World singleton: a global "no cooldowns" modifier (debug / sandbox). Systems that start a cooldown pass its length
    /// through <see cref="CooldownOverride.Apply"/>, which returns 0 while the override is on.
    /// </summary>
    public struct CooldownOverrideComponent
    {
        public bool NoCooldowns;
        public CooldownOverrideComponent(bool noCooldowns) { NoCooldowns = noCooldowns; }
    }

    public static class CooldownOverride
    {
        public static bool IsActive(World world)
        {
            foreach (var entity in world.Query<CooldownOverrideComponent>())
                return world.GetComponent<CooldownOverrideComponent>(entity).NoCooldowns;
            return false;
        }

        /// <summary>Turns the override on or off. Creates the singleton the first time it is switched on, so call it
        /// outside entity query loops.</summary>
        public static void Set(World world, bool noCooldowns)
        {
            foreach (var entity in world.Query<CooldownOverrideComponent>())
            {
                if (world.GetComponent<CooldownOverrideComponent>(entity).NoCooldowns != noCooldowns)
                    world.AddComponent(entity, new CooldownOverrideComponent(noCooldowns));
                return;
            }
            if (!noCooldowns) return;
            var holder = world.CreateEntity();
            world.AddComponent(holder, new CooldownOverrideComponent(true));
        }

        /// <summary>The cooldown to start: <paramref name="seconds"/>, or (while the override is on) at most
        /// <paramref name="floor"/> (0 by default; a rapid weapon may keep a short gap so it cannot spawn every frame).</summary>
        public static float Apply(World world, float seconds, float floor = 0f) => IsActive(world) ? System.Math.Min(seconds, floor) : seconds;
    }
}
