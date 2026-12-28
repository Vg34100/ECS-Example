using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.BossParts.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pickups.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Applies the picked loop modifiers (<see cref="ArenaLoopModifiers"/>) to the live run: new enemies get HARDENED
    /// health and ELITE SURGE rolls, rotation bosses get BOSS FURY (the final bosses scale at spawn), NO REPAIRS removes
    /// repair capsules. SWARM (wave size), OVERCLOCK (enemy shot speed) and GLASS HULL (on pick) are applied where those
    /// numbers live. Nothing happens without a stack.
    /// </summary>
    public class ArenaLoopModifierSystem
    {
        public void Update(World world)
        {
            ulong stacks = ArenaFinale.Stacks(world);
            if (stacks == 0UL) return;
            Apply(world, stacks);
        }

        /// <summary>One pass. Exposed for tests.</summary>
        public static void Apply(World world, ulong stacks)
        {
            float hardened = ArenaLoopModifiers.Product(stacks, ArenaLoopModifier.Hardened);
            float fury = ArenaLoopModifiers.Product(stacks, ArenaLoopModifier.BossFury);
            float eliteChance = ArenaLoopModifiers.Get(ArenaLoopModifier.EliteSurge).Amount * ArenaLoopModifiers.Stacks(stacks, ArenaLoopModifier.EliteSurge);
            foreach (var enemy in world.Query<ArenaEnemyComponent, StatsComponent>().ToList())
            {
                if (world.HasComponent<ArenaLoopScaledComponent>(enemy)) continue;
                world.AddComponent(enemy, new ArenaLoopScaledComponent());
                if (world.TryGetComponent<FactionComponent>(enemy, out var faction) && faction.Value != Faction.Enemy) continue;
                if (world.HasComponent<AttachedPartComponent>(enemy) || world.HasComponent<ArenaSeveredHandComponent>(enemy)) continue; // final boss parts scale at spawn
                bool boss = world.TryGetComponent<ArenaBossComponent>(enemy, out var bossKind);
                if (boss && ArenaFinaleRules.IsFinalBoss(bossKind.Kind)) continue;
                bool bossPart = boss || world.HasComponent<HealthPoolMemberComponent>(enemy);
                float scale = bossPart ? fury : hardened;
                if (scale != 1f)
                {
                    var stats = world.GetComponent<StatsComponent>(enemy);
                    stats.MaxHealth *= scale;
                    stats.Health *= scale;
                    world.AddComponent(enemy, stats);
                }
                if (!bossPart && eliteChance > 0f && !world.HasComponent<ArenaEliteComponent>(enemy) && WorldRandom.NextFloat(world) < eliteChance)
                    ArenaVoltageRun.MakeElite(world, enemy);
            }
            if (ArenaLoopModifiers.Stacks(stacks, ArenaLoopModifier.NoRepairs) > 0)
                foreach (var pickup in world.Query<HealPickupComponent>().ToList()) world.RemoveEntity(pickup);
        }
    }
}
