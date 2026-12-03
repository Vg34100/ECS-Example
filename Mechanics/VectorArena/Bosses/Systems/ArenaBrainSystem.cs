using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Owns the False Mind's creeper shield, telegraphs, and clone phase.</summary>
    public class ArenaBrainSystem
    {
        public void Update(World world, float deltaTime)
        {
            Vector2 playerPosition = Vector2.Zero;
            foreach (var player in world.Query<PlayerComponent, PositionComponent>()) { playerPosition = ArenaEnemySystem.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value); break; }
            var remove = new List<Entity>();
            foreach (var brain in world.Query<ArenaBrainStateComponent, PositionComponent, StatsComponent>().ToList())
            {
                var state = world.GetComponent<ArenaBrainStateComponent>(brain);
                int alive = 0;
                foreach (var creeper in world.Query<ArenaBrainCreeperComponent, StatsComponent>())
                {
                    var creep = world.GetComponent<ArenaBrainCreeperComponent>(creeper);
                    if (creep.BrainId != brain.Id) continue;
                    if (world.GetComponent<StatsComponent>(creeper).IsDead) remove.Add(creeper); else alive++;
                }
                if (!state.PhaseTwo && alive == 0)
                {
                    state.PhaseTwo = true;
                    world.RemoveComponent<TimedDamageModifierComponent>(brain);
                    world.RemoveComponent<BossPhaseSequenceComponent>(brain);
                    world.AddComponent(brain, new ChaseTargetComponent(74f));
                    state.TeleportTimer = 2.2f;
                    state.TeleportTellRemaining = 0f;
                }
                if (!state.PhaseTwo)
                {
                    world.AddComponent(brain, new TimedDamageModifierComponent(0f, .22f));
                    if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visual)) { visual.FillColor = new Color(164, 92, 220, 110); world.AddComponent(brain, visual); }
                    var position = world.GetComponent<PositionComponent>(brain);
                    Vector2 center = ArenaEnemySystem.GetCenter(world, brain, position.Value);
                    Vector2 toPlayer = playerPosition - center;
                    if (state.TeleportTellRemaining > 0f)
                    {
                        state.TeleportTellRemaining -= deltaTime;
                        if (state.TeleportTellRemaining <= 0f)
                        {
                            position.Value = state.PendingDestination - new Vector2(46f, 46f);
                            state.TeleportTimer = 4.0f + (float)Random.Shared.NextDouble() * .8f;
                        }
                    }
                    else
                    {
                        if (toPlayer.LengthSquared() > 36f) position.Value += Vector2.Normalize(toPlayer) * 18f * deltaTime;
                        state.TeleportTimer -= deltaTime;
                        if (state.TeleportTimer <= 0f) BeginBrainTeleportTell(world, ref state, playerPosition, 210f, 275f);
                    }
                    world.AddComponent(brain, position);
                }
                else
                {
                    if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visible)) { visible.FillColor = new Color(164, 92, 220); world.AddComponent(brain, visible); }
                    if (state.TeleportTellRemaining > 0f)
                    {
                        state.TeleportTellRemaining -= deltaTime;
                        if (world.TryGetComponent<VelocityComponent>(brain, out var frozenVelocity)) { frozenVelocity.Value = Vector2.Zero; world.AddComponent(brain, frozenVelocity); }
                        if (state.TeleportTellRemaining <= 0f)
                        {
                            ArenaBossFactory.SpawnBrainGhosts(world, brain, state.PendingDestination);
                            state.TeleportTimer = 3.1f + (float)Random.Shared.NextDouble() * .75f;
                            state.PendingDestination = Vector2.Zero;
                        }
                    }
                    else
                    {
                        state.TeleportTimer -= deltaTime;
                        if (state.TeleportTimer <= 0f) BeginBrainTeleportTell(world, ref state, playerPosition, 185f, 245f);
                    }
                }
                world.AddComponent(brain, state);
            }
            UpdateCreepers(world, playerPosition, deltaTime, remove);
            UpdateGhosts(world, deltaTime);
            foreach (var entity in remove.Distinct()) if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        private static void UpdateCreepers(World world, Vector2 playerPosition, float deltaTime, List<Entity> remove)
        {
            foreach (var creeper in world.Query<ArenaBrainCreeperComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(creeper);
                if (stats.IsDead) { remove.Add(creeper); continue; }
                var creep = world.GetComponent<ArenaBrainCreeperComponent>(creeper);
                Entity brain = EntityLookup.Find(world, creep.BrainId);
                if (brain == null || !world.TryGetComponent<PositionComponent>(brain, out var brainPosition)) { remove.Add(creeper); continue; }
                Vector2 brainCenter = ArenaEnemySystem.GetCenter(world, brain, brainPosition.Value);
                var position = world.GetComponent<PositionComponent>(creeper);
                creep.AttackTimer -= deltaTime;
                creep.ContactCooldown = Math.Max(0f, creep.ContactCooldown - deltaTime);
                if (creep.ChargeRemaining > 0f)
                {
                    creep.ChargeRemaining -= deltaTime;
                    Vector2 direction = playerPosition - (position.Value + new Vector2(9f, 9f));
                    if (direction.LengthSquared() > .01f) position.Value += Vector2.Normalize(direction) * 190f * deltaTime;
                }
                else
                {
                    creep.Angle += deltaTime * (1.4f + MathF.Sin(creep.Angle * 3f) * .45f);
                    Vector2 orbit = brainCenter + new Vector2(MathF.Cos(creep.Angle) * 118f, MathF.Sin(creep.Angle) * 84f);
                    position.Value = Vector2.Lerp(position.Value, orbit - new Vector2(9f, 9f), MathHelper.Clamp(deltaTime * 3.6f, 0f, 1f));
                    if (creep.AttackTimer <= 0f) { creep.ChargeRemaining = .42f; creep.AttackTimer = 1.25f + (float)Random.Shared.NextDouble() * .8f; }
                }
                world.AddComponent(creeper, position);
                world.AddComponent(creeper, creep);
            }
        }

        private static void UpdateGhosts(World world, float deltaTime)
        {
            foreach (var ghost in world.Query<ArenaBrainGhostComponent, PositionComponent>().ToList())
            {
                var ghostData = world.GetComponent<ArenaBrainGhostComponent>(ghost);
                Entity brain = EntityLookup.Find(world, ghostData.BrainId);
                if (brain == null || !world.TryGetComponent<PositionComponent>(brain, out var brainPosition)) continue;
                var position = world.GetComponent<PositionComponent>(ghost);
                if (ghostData.DashRemaining > 0f)
                {
                    ghostData.DashRemaining -= deltaTime;
                    position.Value += ghostData.DashDirection * 345f * deltaTime;
                }
                else position.Value = ArenaEnemySystem.GetCenter(world, brain, brainPosition.Value) + ghostData.Offset - new Vector2(46f, 46f);
                world.AddComponent(ghost, position);
                world.AddComponent(ghost, ghostData);
            }
        }

        private static void BeginBrainTeleportTell(World world, ref ArenaBrainStateComponent state, Vector2 playerPosition, float minimumDistance, float maximumDistance)
        {
            Vector2 destination = playerPosition;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = (float)Random.Shared.NextDouble() * MathF.Tau;
                float distance = minimumDistance + (float)Random.Shared.NextDouble() * (maximumDistance - minimumDistance);
                destination = playerPosition + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                destination.X = MathHelper.Clamp(destination.X, 60f, 900f);
                destination.Y = MathHelper.Clamp(destination.Y, 60f, 480f);
                if (Vector2.Distance(destination, playerPosition) >= minimumDistance * .75f) break;
            }
            state.PendingDestination = destination;
            state.TeleportTellRemaining = .72f;
            ArenaBossFactory.SpawnTelegraph(world, destination, 64f, .72f);
        }
    }
}
