using System;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Reactions for the vr2 round upgrades that happen in play: a DEFLECTOR block (sound, and the AEGIS bolt ring).
    /// Runs after the generic HitShieldSystem, which flags the block.
    /// </summary>
    public class ArenaRoundUpgradeSystem
    {
        public void Update(World world)
        {
            foreach (var player in world.Query<PlayerComponent, HitShieldRechargeComponent, PositionComponent>())
            {
                if (!world.GetComponent<HitShieldRechargeComponent>(player).JustBlocked) continue;
                VectorAudioService.PlayThunk(.7f);
                Console.WriteLine("[vector-upgrade] deflector blocked a hit");
                if (!ArenaEvolutionRules.Has(world, player, ArenaEvolutionKind.Aegis)) continue;
                Vector2 center = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value);
                FireAegisRing(world, center);
                return; // one player; the ring spawns entities, so stop iterating the live query
            }
        }

        internal static void FireAegisRing(World world, Vector2 center)
        {
            int count = ArenaEvolutionTuning.AegisBolts;
            for (int i = 0; i < count; i++)
            {
                float angle = i * MathF.Tau / count;
                var bolt = ArenaWorld.SpawnProjectile(world, center, new Vector2(MathF.Cos(angle), MathF.Sin(angle)), true, ArenaEvolutionTuning.Accent,
                    ArenaEvolutionTuning.AegisBoltDamage, ArenaEvolutionTuning.AegisBoltSpeed, 1, ArenaEvolutionTuning.AegisBoltLifetime);
                Telemetry.ArenaTelemetry.Tag(world, bolt, "Aegis");
            }
        }
    }
}
