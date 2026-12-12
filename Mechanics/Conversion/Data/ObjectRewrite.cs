using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Conversion.Data
{
    /// <summary>
    /// Rewriting objects (<see cref="RewritableComponent"/>): who can be rewritten, and the rewrite itself, which swaps
    /// the object's sides (<see cref="Allegiance.SwitchSides"/>, so a turret's fire now hunts the other side), marks it
    /// <see cref="RewrittenObjectComponent"/> and hands the effect key to the game. The game decides what each key does
    /// (open a gate, turn a laser, turn a pylon's beam); nothing here knows any game.
    /// </summary>
    public static class ObjectRewrite
    {
        /// <summary>A rewritable object that is still standing and not rewritten yet.</summary>
        public static bool CanRewrite(World world, Entity entity) =>
            entity != null && world.HasComponent<RewritableComponent>(entity) && !world.HasComponent<RewrittenObjectComponent>(entity) &&
            !(world.TryGetComponent<StatsComponent>(entity, out var stats) && (stats.IsDead || stats.Health <= 0f && stats.MaxHealth > 0f));

        /// <summary>The object's own channel time, or <paramref name="fallback"/> when it leaves it to the game.</summary>
        public static float Seconds(World world, Entity entity, float fallback) =>
            world.TryGetComponent<RewritableComponent>(entity, out var rewritable) && rewritable.Seconds > 0f ? rewritable.Seconds : fallback;

        /// <summary>Objects rewritable right now.</summary>
        public static IEnumerable<Entity> Rewritable(World world) => world.Query<RewritableComponent>().Where(e => CanRewrite(world, e));

        /// <summary>Objects rewritten with this effect key (any key when null).</summary>
        public static List<Entity> Rewritten(World world, string effect = null) =>
            world.Query<RewrittenObjectComponent>().Where(e => effect == null || world.GetComponent<RewrittenObjectComponent>(e).Effect == effect).ToList();

        /// <summary>
        /// Rewrites <paramref name="target"/> for <paramref name="caster"/>: from <paramref name="from"/>'s side to
        /// <paramref name="to"/>'s, then <paramref name="onRewritten"/>(world, caster, target, effect). False when it
        /// cannot be rewritten.
        /// </summary>
        public static bool Rewrite(World world, Entity caster, Entity target, Faction from, Faction to, Action<World, Entity, Entity, string> onRewritten = null)
        {
            if (!CanRewrite(world, target)) return false;
            var rewritable = world.GetComponent<RewritableComponent>(target);
            world.RemoveComponent<RewritableComponent>(target);
            Allegiance.SwitchSides(world, target, from, to);
            world.AddComponent(target, new RewrittenObjectComponent(caster?.Id ?? -1, rewritable.Effect));
            onRewritten?.Invoke(world, caster, target, rewritable.Effect);
            return true;
        }

        /// <summary>Ages rewritten objects (for presentation and timed effects).</summary>
        public static void Age(World world, float deltaTime)
        {
            foreach (var entity in world.Query<RewrittenObjectComponent>().ToList())
            {
                var rewritten = world.GetComponent<RewrittenObjectComponent>(entity);
                rewritten.Age += deltaTime;
                world.AddComponent(entity, rewritten);
            }
        }
    }
}
