using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Shields an entity while its links live (see <see cref="LinkedShieldComponent"/>). A link counts while it exists
    /// and its StatsComponent (if any) is not dead. The shield sets StatsComponent.IsInvulnerable on changes only,
    /// so it never fights other systems over that flag while nothing changes.
    /// </summary>
    public class LinkedShieldSystem
    {
        public void Update(World world)
        {
            var alive = CountLinks(world);
            foreach (var owner in world.Query<LinkedShieldComponent>().ToList())
            {
                var shield = world.GetComponent<LinkedShieldComponent>(owner);
                alive.TryGetValue(owner.Id, out int links);
                bool shielded = links > 0;
                if (shield.Shielded && !shielded) shield.TimesBroken++;
                bool changed = shield.Shielded != shielded || shield.LinksAlive != links;
                shield.LinksAlive = links;
                shield.Shielded = shielded;
                if (world.TryGetComponent<StatsComponent>(owner, out var stats) && !stats.IsDead && stats.IsInvulnerable != shielded)
                {
                    stats.IsInvulnerable = shielded;
                    world.AddComponent(owner, stats);
                }
                if (changed) world.AddComponent(owner, shield);
            }
        }

        /// <summary>Living links per owner id.</summary>
        public static Dictionary<int, int> CountLinks(World world)
        {
            var counts = new Dictionary<int, int>();
            foreach (var link in world.Query<ShieldLinkComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(link, out var stats) && (stats.IsDead || stats.Health <= 0f)) continue;
                int owner = world.GetComponent<ShieldLinkComponent>(link).OwnerId;
                counts[owner] = counts.TryGetValue(owner, out int n) ? n + 1 : 1;
            }
            return counts;
        }
    }
}
