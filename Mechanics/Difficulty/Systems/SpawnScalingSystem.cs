using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Difficulty.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Difficulty.Systems
{
    /// <summary>
    /// Endless difficulty: every hostile body (enemy faction + stats) that has not been looked at yet gets its health scaled
    /// once by the game's multiplier, keeping its health fraction, then carries a <see cref="ScaledOnSpawnComponent"/>.
    /// Place it before the systems that deal damage so nothing is hit before it is scaled. The game supplies the rule
    /// (<c>multiplierFor</c> returns 1 to leave a body as it is, e.g. bodies whose health is a sum of others).
    /// </summary>
    public class SpawnScalingSystem
    {
        private readonly Func<World, Entity, float> _multiplierFor;
        private readonly List<Entity> _pending = new List<Entity>();

        public SpawnScalingSystem(Func<World, Entity, float> multiplierFor) { _multiplierFor = multiplierFor; }

        public void Update(World world)
        {
            _pending.Clear();
            foreach (var entity in world.QueryExcluding<StatsComponent, ScaledOnSpawnComponent>())
                if (world.TryGetComponent<FactionComponent>(entity, out var faction) && faction.Value == Faction.Enemy) _pending.Add(entity);
            foreach (var entity in _pending) Scale(world, entity, _multiplierFor(world, entity));
        }

        /// <summary>Scales <paramref name="entity"/>'s health by <paramref name="multiplier"/> (fraction kept) and marks it.</summary>
        public static void Scale(World world, Entity entity, float multiplier)
        {
            if (multiplier > 0f && Math.Abs(multiplier - 1f) > .0001f && world.TryGetComponent<StatsComponent>(entity, out var stats) && !stats.IsDead)
            {
                float fraction = stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 1f;
                stats.MaxHealth *= multiplier;
                stats.Health = stats.MaxHealth * fraction;
                world.AddComponent(entity, stats);
            }
            else multiplier = 1f;
            world.AddComponent(entity, new ScaledOnSpawnComponent(multiplier));
        }
    }
}
