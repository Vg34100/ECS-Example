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

        /// <summary>Entities <paramref name="converterId"/> has won over (every member of every group).</summary>
        public static int Units(World world, int converterId) => Groups(world, converterId).Sum(g => g.Count);

        /// <summary>
        /// Groups that must go so that <paramref name="incoming"/> more entities fit under <paramref name="cap"/> (oldest
        /// first). The cap counts entities, not groups: a linked pair converted together takes two places. The caller
        /// removes them (with its own effect) before converting the new ones.
        /// </summary>
        public static List<List<Entity>> OverCap(World world, int converterId, int cap, int incoming = 1)
        {
            var groups = Groups(world, converterId);
            int units = groups.Sum(g => g.Count);
            var evicted = new List<List<Entity>>();
            foreach (var group in groups)
            {
                if (units + incoming <= cap) break;
                evicted.Add(group);
                units -= group.Count;
            }
            return evicted;
        }
    }
}
