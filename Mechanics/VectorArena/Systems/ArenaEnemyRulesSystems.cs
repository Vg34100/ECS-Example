using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Vector Arena's rules for when enemy AI holds still. Enemy movement and attacks come from the
    /// shared AI/Combat systems (see VectorArenaConfig); this is the gate they are given.
    /// </summary>
    public static class ArenaEnemyAi
    {
        public static bool IsSuspended(World world) =>
            ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) ||
            ArenaPauseSystem.IsPaused(world) || ArenaRunSystem.IsGameOver(world) || ArenaSandboxTools.IsAiFrozen(world) || ArenaFinale.IsModalOpen(world);

        /// <summary>Shielders/Warders guard fighters, not edge hazards (Spikes, Sweepers) or bosses.</summary>
        public static bool CanBeEscorted(World world, Entity ally) =>
            !world.HasComponent<ArenaBossComponent>(ally) &&
            !(world.TryGetComponent<ArenaEnemyComponent>(ally, out var enemy) && (enemy.Role == ArenaEnemyRole.Spikes || enemy.Role == ArenaEnemyRole.Sweeper));
    }

    /// <summary>Story relay siege: marked attackers aim at the relay instead of the player while it stands.</summary>
    public class ArenaRelayTargetSystem
    {
        public void Update(World world)
        {
            bool hasRelay = ArenaAttachedHazardSystem.TryGetStoryRelayCenter(world, out var relayCenter);
            foreach (var entity in world.Query<ArenaStoryRelayTargetComponent>())
            {
                if (hasRelay) world.AddComponent(entity, new MoveTargetOverrideComponent(relayCenter));
                else if (world.HasComponent<MoveTargetOverrideComponent>(entity)) world.RemoveComponent<MoveTargetOverrideComponent>(entity);
            }
        }
    }

    /// <summary>Ticks the per-enemy contact damage cooldown that ArenaCombatSystem sets after a body hit.</summary>
    public class ArenaContactCooldownSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world)) return;
            foreach (var entity in world.Query<ArenaEnemyComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.ContactCooldown <= 0f) continue;
                // Bosses always tick; regular enemies pause their cooldown while locked or dead (original rule).
                if (!world.HasComponent<ArenaBossComponent>(entity) &&
                    (world.HasComponent<ActionLockComponent>(entity) || (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)))
                    continue;
                enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                world.AddComponent(entity, enemy);
            }
        }
    }
}
