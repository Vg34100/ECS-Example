using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.RunModes.Data
{
    /// <summary>
    /// Named, separately seeded random streams per <see cref="World"/> ("waves", "upgrades"...). A seeded run (a daily)
    /// draws each kind of roll from its own stream, so what the player does in one (where shots land, which spots the
    /// boss teleports to) never shifts another (which enemies come next, which cards are offered). A world without a
    /// seeded stream gets null and the caller uses its usual source. Kept in a side table like <see cref="WorldRandom"/>.
    /// </summary>
    public static class RunStreams
    {
        private static readonly ConditionalWeakTable<World, Dictionary<string, Random>> Streams = new();

        /// <summary>Seeds (or reseeds) the stream <paramref name="name"/> of <paramref name="world"/>.</summary>
        public static void Seed(World world, string name, int seed)
        {
            var table = Streams.GetValue(world, _ => new Dictionary<string, Random>());
            lock (table) table[name] = new Random(seed);
        }

        /// <summary>The seeded stream, or null when this world never seeded it.</summary>
        public static Random Get(World world, string name)
        {
            if (world == null || !Streams.TryGetValue(world, out var table)) return null;
            lock (table) return table.TryGetValue(name, out var random) ? random : null;
        }

        /// <summary>Forgets every stream of the world (a run that is no longer seeded).</summary>
        public static void Clear(World world)
        {
            if (world != null && Streams.TryGetValue(world, out var table)) lock (table) table.Clear();
        }
    }
}
