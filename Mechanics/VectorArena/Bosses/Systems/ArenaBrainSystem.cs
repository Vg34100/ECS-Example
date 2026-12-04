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
using ECS_Base.Mechanics.VectorArena.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// The False Mind pieces its BossPatternRecipe cannot express: the creeper shield (damage immunity until every
    /// creeper is dead, which requests the recipe's CLONES phase), the slow drift during the SHIELDED drift step,
    /// and the creeper / ghost minions.
    /// </summary>
    public class ArenaBrainSystem
    {
        public void Update(World world, float deltaTime)
        {
            Vector2 playerPosition = Vector2.Zero;
            foreach (var player in world.Query<PlayerComponent, PositionComponent>()) { playerPosition = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value); break; }
            bool suspended = GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world);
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
                if (state.Shielded && alive == 0) DropShield(world, brain, ref state);
                if (state.Shielded)
                {
                    world.AddComponent(brain, new TimedDamageModifierComponent(0f, .22f));
                    if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visual)) { visual.FillColor = new Color(164, 92, 220, 110); world.AddComponent(brain, visual); }
                    if (!suspended && world.TryGetComponent<BossPatternRunnerComponent>(brain, out var runner) && runner.CurrentStep?.ActionId == ArenaBossRecipes.MindDrift)
                    {
                        var position = world.GetComponent<PositionComponent>(brain);
                        Vector2 toPlayer = playerPosition - ArenaWorld.GetCenter(world, brain, position.Value);
                        if (toPlayer.LengthSquared() > 36f) position.Value += Vector2.Normalize(toPlayer) * 18f * deltaTime;
                        world.AddComponent(brain, position);
                    }
                }
                else if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visible)) { visible.FillColor = new Color(164, 92, 220); world.AddComponent(brain, visible); }
                world.AddComponent(brain, state);
            }
            UpdateCreepers(world, playerPosition, deltaTime, remove);
            UpdateGhosts(world, deltaTime);
            foreach (var entity in remove.Distinct()) if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        /// <summary>Every creeper is dead: lose the immunity, start chasing, and cut straight to the CLONES phase.</summary>
        private static void DropShield(World world, Entity brain, ref ArenaBrainStateComponent state)
        {
            state.Shielded = false;
            world.RemoveComponent<TimedDamageModifierComponent>(brain);
            world.AddComponent(brain, new ChaseTargetComponent(74f));
            if (world.TryGetComponent<BossPatternRunnerComponent>(brain, out var runner))
            {
                runner.RequestedPhase = runner.Recipe.PhaseIndex(ArenaBossRecipes.MindClonesPhase);
                runner.InterruptStep = true; // a telegraphed teleport is cancelled, not finished
                world.AddComponent(brain, runner);
            }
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
                Vector2 brainCenter = ArenaWorld.GetCenter(world, brain, brainPosition.Value);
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
                else position.Value = ArenaWorld.GetCenter(world, brain, brainPosition.Value) + ghostData.Offset - new Vector2(46f, 46f);
                world.AddComponent(ghost, position);
                world.AddComponent(ghost, ghostData);
            }
        }
    }
}
