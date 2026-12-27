using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// HALO's rule, COVER (round 2, the medal ship): a hit that would land on HALO breaks its oldest REWRITE ally instead
    /// and HALO blinks for <see cref="ArenaShipTuning.HaloCoverSeconds"/>. No ally, normal hit. Installed as the
    /// <see cref="StatsSystem.Intercept"/> hook (VectorArenaConfig, the simulator pipeline).
    /// </summary>
    public static class ArenaHalo
    {
        public static bool IsOn(World world) => ArenaShips.Is(world, ArenaShip.Halo);

        /// <summary>The ally that would take the next hit (oldest first), or null.</summary>
        public static Entity Cover(World world, Entity player)
        {
            Entity best = null;
            float oldest = -1f;
            var center = world.TryGetComponent<PositionComponent>(player, out var pos) ? pos.Value : default;
            foreach (var ally in world.Query<ArenaRewrittenComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(ally, out var stats) && stats.IsDead) continue;
                if (world.HasComponent<ArenaStoryCourierComponent>(ally)) continue; // a mission's payload never covers
                if (ArenaShipTuning.HaloCoverRange > 0f && world.TryGetComponent<PositionComponent>(ally, out var at) &&
                    (at.Value - center).Length() > ArenaShipTuning.HaloCoverRange) continue;
                float age = world.GetComponent<ArenaRewrittenComponent>(ally).Age;
                if (age > oldest) { oldest = age; best = ally; }
            }
            return best;
        }

        /// <summary>StatsSystem.Intercept: the damage that still lands (0 when an ally covered it).</summary>
        public static float Intercept(World world, Entity target, float damage, Entity source)
        {
            if (damage <= 0f || !world.HasComponent<PlayerComponent>(target)) return damage;
            if (!world.TryGetComponent<ArenaShipComponent>(target, out var ship) || ship.Ship != ArenaShip.Halo) return damage;
            var ally = Cover(world, target);
            if (ally == null) return damage;
            ArenaRewrite.Release(world, ally, "covered");
            InvulnerabilitySystem.Grant(world, target, ArenaShipTuning.HaloCoverSeconds);
            ArenaImpactFeedback.Shake(world, .08f);
            System.Console.WriteLine("[halo] an ally covered a hit");
            return 0f;
        }
    }
}
