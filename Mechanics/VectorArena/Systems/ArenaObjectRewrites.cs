using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// What rewriting an object does in VECTOR, by the generic <see cref="Conversion.Components.RewritableComponent"/>'s
    /// effect key (the generic <see cref="Conversion.Data.ObjectRewrite"/> has already switched its side). Act I has one
    /// key; Act II adds gates, hazard lasers and egg clusters here.
    /// </summary>
    public static class ArenaObjectRewrites
    {
        /// <summary>M5: a Watcher shield pylon. It stops shielding, and its beam turns on the Watcher (WatcherMission).</summary>
        public const string ShieldPylon = "shield-pylon";

        public static void Apply(World world, Entity caster, Entity target, string effect)
        {
            // Every rewritten object: yours now, so your shots pass it and nothing wears it down.
            world.RemoveComponent<EnemyComponent>(target);
            if (world.TryGetComponent<StatsComponent>(target, out var stats)) { stats.InvulnerableOverride = true; world.AddComponent(target, stats); }
            if (world.TryGetComponent<ArenaVisualComponent>(target, out var visual)) { visual.FillColor = ArenaRewriteTuning.AllyCore; world.AddComponent(target, visual); }
            Burst(world, target);
            switch (effect)
            {
                case ShieldPylon:
                    System.Console.WriteLine("[rewrite] shield pylon rewritten: its beam turns on the Watcher");
                    break;
            }
        }

        private static void Burst(World world, Entity target)
        {
            if (!world.TryGetComponent<ECS_Base.Mechanics.Movement.Components.PositionComponent>(target, out var position)) return;
            Vector2 center = ArenaWorld.GetCenter(world, target, position.Value);
            world.TryGetComponent<ArenaVisualComponent>(target, out var visual);
            var burst = world.CreateEntity();
            world.AddComponent(burst, new ArenaRewriteBurstComponent
            {
                Center = center, Radius = visual.BaseSize.X > 0f ? visual.BaseSize.X * .5f : 18f, Expired = false,
                Duration = ArenaRewriteTuning.BurstSeconds, Glyph = visual.Glyph, Size = visual.BaseSize, Rotation = visual.Rotation
            });
        }
    }
}
