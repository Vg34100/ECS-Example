using System;
using System.Runtime.CompilerServices;

namespace ECS_Base.Mechanics.Core
{
    /// <summary>
    /// One random source per <see cref="World"/>. Gameplay rolls (boss jitter, spawn spots, teleport targets) take it
    /// from here instead of <see cref="Random.Shared"/>, so a test can fix the seed of its own world and get the same
    /// run every time, whatever other tests are doing in parallel. A world that is never seeded gets a random seed.
    /// Kept in a side table (not a component) so asking for it never creates an entity mid-query.
    /// </summary>
    public static class WorldRandom
    {
        private static readonly ConditionalWeakTable<World, Random> Sources = new();

        /// <summary>The world's random source (created with a random seed the first time, unless <see cref="Seed"/> ran).</summary>
        public static Random Get(World world) =>
            world == null ? Random.Shared : Sources.GetValue(world, _ => new Random(Random.Shared.Next()));

        /// <summary>Restarts the world's random source from <paramref name="seed"/> (tests, replays).</summary>
        public static void Seed(World world, int seed) => Sources.AddOrUpdate(world, new Random(seed));

        /// <summary>A float in [0, 1).</summary>
        public static float NextFloat(World world) => (float)Get(world).NextDouble();
    }
}
