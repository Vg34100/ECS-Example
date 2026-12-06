using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Conversion.Data
{
    /// <summary>Who a converter has won over, by conversion group, oldest first (for caps: "a fourth replaces the oldest").</summary>
    public static class ConversionRoster
    {
        /// <summary>Groups converted by <paramref name="converterId"/>, oldest first; each with its living members.</summary>
        public static List<List<Entity>> Groups(World world, int converterId) =>
            world.Query<ConvertedComponent>()
                .Where(e => world.GetComponent<ConvertedComponent>(e).ConverterId == converterId)
                .GroupBy(e => world.GetComponent<ConvertedComponent>(e).Group)
                .OrderBy(g => g.Key)
                .Select(g => g.ToList())
                .ToList();

        /// <summary>The next group number (higher = newer).</summary>
        public static int NextGroup(World world)
        {
            int max = 0;
            foreach (var entity in world.Query<ConvertedComponent>())
                max = System.Math.Max(max, world.GetComponent<ConvertedComponent>(entity).Group);
            return max + 1;
        }

        /// <summary>
        /// Groups that must go so that one more fits under <paramref name="cap"/> (oldest first). The caller removes them
        /// (with its own effect) before converting the new one.
        /// </summary>
        public static List<List<Entity>> OverCap(World world, int converterId, int cap)
        {
            var groups = Groups(world, converterId);
            int excess = groups.Count - (cap - 1);
            return excess > 0 ? groups.Take(excess).ToList() : new List<List<Entity>>();
        }
    }
}
