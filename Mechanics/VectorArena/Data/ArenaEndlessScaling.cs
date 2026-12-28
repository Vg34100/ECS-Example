using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Difficulty.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// Endless scaling (vr2-upgrades, 2026-12-27). Before this, enemy and boss health never grew: by wave 55 a real run
    /// killed the hard WATCHER pair in 0.6 s and the wave-75 INSECT in 0.33 s. Health now compounds per wave after the
    /// early game and steps up per boss loop. Waves 1-15 are exactly as before (multiplier 1, pinned by tests). Applied
    /// once per body when it appears (generic <c>Difficulty/SpawnScalingSystem</c>); never in Story. Wave composition
    /// (which enemies, how many) belongs to the wave director, not here.
    /// </summary>
    public static class ArenaEndlessScaling
    {
        /// <summary>Normal enemies (and boss minions): flat to wave 20, then x1.035 per wave, x1.15 per boss loop.</summary>
        public static readonly EndlessCurve Enemy = new EndlessCurve(flatUntil: 20, perStep: 1.035f, perLoop: 1.15f, loopFrom: 1, max: 200f);
        /// <summary>Bosses (every body and segment): flat to wave 20, then x1.07 per wave, x1.5 per boss loop.</summary>
        public static readonly EndlessCurve Boss = new EndlessCurve(flatUntil: 20, perStep: 1.07f, perLoop: 1.5f, loopFrom: 1, max: 2000f);

        /// <summary>Everything the scaling says about one moment of a run.</summary>
        public readonly struct Step
        {
            public readonly int Wave, Loop;
            public readonly float EnemyHealth, BossHealth, HealthDropGap;
            public Step(int wave, int loop, float enemy, float boss, float gap) { Wave = wave; Loop = loop; EnemyHealth = enemy; BossHealth = boss; HealthDropGap = gap; }
        }

        /// <summary>
        /// THE entry point: the scaling for <paramref name="wave"/> on run loop <paramref name="loop"/> (pure; no world).
        /// Waves 1-15 of loop 0 are always exactly 1 (tests pin it). Use <see cref="ArenaRunLoops.LoopFor"/> for the loop.
        /// </summary>
        public static Step For(int wave, int loop)
        {
            if (ArenaXpCurve.Classic) return new Step(wave, loop, 1f, 1f, ArenaHealthDropTuning.MinSecondsBetweenDrops);
            return new Step(wave, loop, Enemy.At(wave, loop), Boss.At(wave, loop),
                ArenaHealthDropTuning.MinSecondsBetweenDrops * (1f + .5f * System.Math.Max(0, loop)));
        }

        /// <summary>Health multiplier for a normal enemy on <paramref name="wave"/> (loop from the boss rotation).</summary>
        public static float EnemyHealth(int wave) => For(wave, ArenaBossSystem.LoopForWave(wave)).EnemyHealth;

        /// <summary>Health multiplier for a boss on <paramref name="wave"/> (loop from the boss rotation).</summary>
        public static float BossHealth(int wave) => For(wave, ArenaBossSystem.LoopForWave(wave)).BossHealth;

        /// <summary>Seconds between random health capsules: the base gap, +50% per loop.</summary>
        public static float HealthDropGap(World world, int wave) => For(wave, ArenaRunLoops.LoopFor(world, wave)).HealthDropGap;

        /// <summary>The rule the spawn scaling system asks: 1 in Story, for bodies whose health is a sum of others (the
        /// Divider's controller) and outside Arcade-style runs; the boss curve for boss bodies/segments; else the enemy curve.</summary>
        public static float MultiplierFor(World world, Entity entity)
        {
            if (ArenaXpCurve.Classic || ArenaStorySystem.IsInStoryRun(world) || world.HasComponent<HealthPoolComponent>(entity)) return 1f;
            if (!world.HasComponent<ArenaEnemyComponent>(entity) && !world.HasComponent<ArenaBossComponent>(entity)) return 1f;
            if (!ArenaVoltageRun.TryGetRun(world, out _, out var run)) return 1f;
            var step = For(run.Wave, ArenaRunLoops.LoopFor(world, run.Wave));
            return IsBossBody(world, entity) ? step.BossHealth : step.EnemyHealth;
        }

        internal static bool IsBossBody(World world, Entity entity)
        {
            if (world.HasComponent<ArenaBossComponent>(entity)) return true;
            if (world.TryGetComponent<HealthPoolMemberComponent>(entity, out var member))
                foreach (var owner in world.Query<ArenaBossComponent, HealthPoolComponent>())
                    if (owner.Id == member.OwnerId) return true;
            return false;
        }
    }

    /// <summary>
    /// The one place that says which loop a run is on. Default: the boss rotation (a new loop every 25 waves, the hard
    /// variants from loop 1). When the run's finish line exists (vr2-finale), it sets <see cref="ArenaRunLoopComponent"/>
    /// and that wins. Anything loop-aware (scaling, health drops, OVERCLOCK) should ask here.
    /// </summary>
    public static class ArenaRunLoops
    {
        public static int LoopFor(World world, int wave)
        {
            if (world != null)
                foreach (var entity in world.Query<ArenaRunLoopComponent>())
                    return System.Math.Max(0, world.GetComponent<ArenaRunLoopComponent>(entity).Loop);
            return ArenaBossSystem.LoopForWave(wave);
        }
    }
}
