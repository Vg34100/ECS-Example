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
    /// Creepers are kinematic and readable: they hold evenly spaced slots on an ellipse around the body that turns at a
    /// constant rate, travel back to their slot at a capped speed (after a teleport or a lunge), and lunge one at a
    /// time on a steady cadence: the ready creeper nearest the player winds up (AttackWindupComponent + lane
    /// telegraph, direction locked), then dashes straight along that lane.
    /// Everything here holds still while the game is paused or suspended (upgrade pick, home, game over).
    /// </summary>
    public class ArenaBrainSystem
    {
        public const float CreeperOrbitX = 118f, CreeperOrbitY = 84f, CreeperOrbitRate = 1.4f;
        public const float CreeperWindup = .4f, CreeperLungeTime = .45f, CreeperLungeSpeed = 220f;
        /// <summary>Top speed while a creeper travels back to its slot (after a teleport or a lunge).</summary>
        public const float CreeperReturnSpeed = 300f;
        /// <summary>Seconds between creeper lunges, and how close the player must be for one to start.</summary>
        public const float CreeperLungeInterval = .55f, CreeperLungeRange = 300f;
        private const float CreeperHalf = 9f;

        public void Update(World world, float deltaTime)
        {
            Vector2 playerPosition = Vector2.Zero;
            foreach (var player in world.Query<PlayerComponent, PositionComponent>()) { playerPosition = ArenaWorld.GetCenter(world, player, world.GetComponent<PositionComponent>(player).Value); break; }
            bool suspended = GameplayPause.IsActive(world) || ArenaEnemyAi.IsSuspended(world);
            float dt = suspended ? 0f : deltaTime;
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
                else if (state.Shielded && LeftShieldedPhase(world, brain))
                {
                    // The pattern was moved past the shielded phase from outside (sandbox NEXT PHASE): the shield and its
                    // creepers go with it, so the body is not left immune in a phase that expects it open.
                    foreach (var creeper in world.Query<ArenaBrainCreeperComponent, StatsComponent>().ToList())
                    {
                        if (world.GetComponent<ArenaBrainCreeperComponent>(creeper).BrainId != brain.Id) continue;
                        var creeperStats = world.GetComponent<StatsComponent>(creeper);
                        creeperStats.Health = 0f; creeperStats.IsDead = true;
                        world.AddComponent(creeper, creeperStats);
                        remove.Add(creeper);
                    }
                    DropShield(world, brain, ref state, requestClonePhase: false);
                }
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
                    if (!suspended) ScheduleLunge(world, brain, ref state, playerPosition, deltaTime);
                }
                else if (world.TryGetComponent<ArenaVisualComponent>(brain, out var visible)) { visible.FillColor = new Color(164, 92, 220); world.AddComponent(brain, visible); }
                world.AddComponent(brain, state);
            }
            UpdateCreepers(world, dt, remove);
            UpdateGhosts(world, dt);
            foreach (var entity in remove.Distinct()) if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        /// <summary>Every creeper is dead: lose the immunity, start chasing, and cut straight to the CLONES phase.</summary>
        /// <summary>The body's pattern is past the shielded phase (and no switch is pending).</summary>
        private static bool LeftShieldedPhase(World world, Entity brain) =>
            world.TryGetComponent<BossPatternRunnerComponent>(brain, out var runner) && runner.RequestedPhase < 0 &&
            runner.CurrentPhase != null && runner.CurrentPhase.Name != ArenaBossRecipes.MindShieldedPhase;

        private static void DropShield(World world, Entity brain, ref ArenaBrainStateComponent state, bool requestClonePhase = true)
        {
            state.Shielded = false;
            world.RemoveComponent<TimedDamageModifierComponent>(brain);
            world.AddComponent(brain, new ChaseTargetComponent(74f));
            if (requestClonePhase && world.TryGetComponent<BossPatternRunnerComponent>(brain, out var runner))
            {
                runner.RequestedPhase = runner.Recipe.PhaseIndex(ArenaBossRecipes.MindClonesPhase);
                runner.InterruptStep = true; // a telegraphed teleport is cancelled, not finished
                world.AddComponent(brain, runner);
            }
        }

        /// <summary>Where a creeper belongs right now: its slot on the ellipse around the body (top-left position).</summary>
        internal static Vector2 CreeperSlot(Vector2 brainCenter, float angle) =>
            brainCenter + new Vector2(MathF.Cos(angle) * CreeperOrbitX, MathF.Sin(angle) * CreeperOrbitY) - new Vector2(CreeperHalf, CreeperHalf);

        /// <summary>One creeper at a time: on a steady cadence, the ready creeper nearest the player winds up a lunge at it.</summary>
        private static void ScheduleLunge(World world, Entity brain, ref ArenaBrainStateComponent state, Vector2 playerPosition, float deltaTime)
        {
            state.LungeTimer -= deltaTime;
            if (state.LungeTimer > 0f) return;
            Entity best = null;
            float bestDistance = CreeperLungeRange;
            Vector2 brainCenter = ArenaWorld.GetCenter(world, brain, world.GetComponent<PositionComponent>(brain).Value);
            foreach (var creeper in world.Query<ArenaBrainCreeperComponent, PositionComponent, AttackWindupComponent>())
            {
                var creep = world.GetComponent<ArenaBrainCreeperComponent>(creeper);
                if (creep.BrainId != brain.Id || creep.ChargeRemaining > 0f || world.GetComponent<AttackWindupComponent>(creeper).IsWindingUp) continue;
                if (world.TryGetComponent<StatsComponent>(creeper, out var stats) && stats.IsDead) continue;
                Vector2 position = world.GetComponent<PositionComponent>(creeper).Value;
                if (Vector2.Distance(position, CreeperSlot(brainCenter, creep.Angle)) > 6f) continue; // still regrouping
                float distance = Vector2.Distance(position + new Vector2(CreeperHalf, CreeperHalf), playerPosition);
                if (distance < bestDistance) { bestDistance = distance; best = creeper; }
            }
            if (best == null) { state.LungeTimer = .1f; return; } // nobody in range: check again shortly
            state.LungeTimer = CreeperLungeInterval;
            var chosen = world.GetComponent<ArenaBrainCreeperComponent>(best);
            Vector2 from = world.GetComponent<PositionComponent>(best).Value + new Vector2(CreeperHalf, CreeperHalf);
            Vector2 direction = playerPosition - from;
            chosen.ChargeDirection = direction.LengthSquared() > .01f ? Vector2.Normalize(direction) : Vector2.UnitY;
            world.AddComponent(best, chosen);
            var windup = world.GetComponent<AttackWindupComponent>(best);
            windup.Duration = CreeperWindup;
            windup.Remaining = CreeperWindup;
            windup.AimDirection = chosen.ChargeDirection;
            world.AddComponent(best, windup);
            Lane(world, from, chosen.ChargeDirection, CreeperWindup + CreeperLungeTime, CreeperHalf + 2f, CreeperLungeSpeed * CreeperLungeTime + CreeperHalf, new Color(203, 104, 221));
        }

        private static void UpdateCreepers(World world, float deltaTime, List<Entity> remove)
        {
            foreach (var creeper in world.Query<ArenaBrainCreeperComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(creeper);
                if (stats.IsDead) { remove.Add(creeper); continue; }
                var creep = world.GetComponent<ArenaBrainCreeperComponent>(creeper);
                Entity brain = EntityLookup.Find(world, creep.BrainId);
                if (brain == null || !world.TryGetComponent<PositionComponent>(brain, out var brainPosition)) { remove.Add(creeper); continue; }
                // Hits may add knockback (shared projectile policy, Repulse): creepers own their movement, drop it.
                if (world.HasComponent<KnockbackComponent>(creeper)) world.RemoveComponent<KnockbackComponent>(creeper);
                Vector2 brainCenter = ArenaWorld.GetCenter(world, brain, brainPosition.Value);
                var position = world.GetComponent<PositionComponent>(creeper);
                creep.ContactCooldown = Math.Max(0f, creep.ContactCooldown - deltaTime);
                bool hasWindup = world.TryGetComponent<AttackWindupComponent>(creeper, out var windup);
                creep.Angle += deltaTime * CreeperOrbitRate;
                Vector2 slot = CreeperSlot(brainCenter, creep.Angle);
                if (!creep.Placed) { position.Value = slot; creep.Placed = true; }
                else if (hasWindup && windup.IsWindingUp)
                {
                    // Holds still while it winds up, then commits to the locked lane.
                    windup.Remaining = Math.Max(0f, windup.Remaining - deltaTime);
                    if (!windup.IsWindingUp) creep.ChargeRemaining = CreeperLungeTime;
                    world.AddComponent(creeper, windup);
                }
                else if (creep.ChargeRemaining > 0f)
                {
                    creep.ChargeRemaining = Math.Max(0f, creep.ChargeRemaining - deltaTime);
                    position.Value += creep.ChargeDirection * CreeperLungeSpeed * deltaTime;
                }
                else
                {
                    Vector2 toSlot = slot - position.Value;
                    float distance = toSlot.Length();
                    float step = CreeperReturnSpeed * deltaTime;
                    position.Value = distance <= step ? slot : position.Value + toSlot / distance * step;
                }
                world.AddComponent(creeper, position);
                world.AddComponent(creeper, creep);
            }
        }

        /// <summary>
        /// A shot ghost commits to one lunge at the player: it freezes, winds up (glow + lane) for
        /// <see cref="ArenaBossFactory.GhostLungeWindup"/>, then dashes along the locked lane. Called by ArenaCombatSystem.
        /// </summary>
        public static void StartGhostLunge(World world, Entity ghost, Vector2 toward)
        {
            if (!world.TryGetComponent<ArenaBrainGhostComponent>(ghost, out var data) || data.Lunged) return;
            Vector2 from = ArenaWorld.GetCenter(world, ghost, world.GetComponent<PositionComponent>(ghost).Value);
            Vector2 direction = toward - from;
            data.Lunged = true;
            data.DashDirection = direction.LengthSquared() > .001f ? Vector2.Normalize(direction) : Vector2.UnitX;
            // Lives long enough to finish what it telegraphed.
            data.Remaining = Math.Max(data.Remaining, ArenaBossFactory.GhostLungeWindup + ArenaBossFactory.GhostLungeTime + .1f);
            world.AddComponent(ghost, data);
            var windup = world.TryGetComponent<AttackWindupComponent>(ghost, out var existing) ? existing : new AttackWindupComponent(ArenaBossFactory.GhostLungeWindup);
            windup.Duration = ArenaBossFactory.GhostLungeWindup;
            windup.Remaining = ArenaBossFactory.GhostLungeWindup;
            windup.AimDirection = data.DashDirection;
            world.AddComponent(ghost, windup);
            Color color = world.TryGetComponent<ArenaVisualComponent>(ghost, out var visual) ? visual.FillColor : new Color(164, 92, 220);
            color.A = 255;
            Lane(world, from, data.DashDirection, ArenaBossFactory.GhostLungeWindup + ArenaBossFactory.GhostLungeTime, ArenaBossFactory.BrainHalf,
                ArenaBossFactory.GhostLungeSpeed * ArenaBossFactory.GhostLungeTime + ArenaBossFactory.BrainHalf, color);
        }

        private static void UpdateGhosts(World world, float deltaTime)
        {
            foreach (var ghost in world.Query<ArenaBrainGhostComponent, PositionComponent>().ToList())
            {
                var ghostData = world.GetComponent<ArenaBrainGhostComponent>(ghost);
                Entity brain = EntityLookup.Find(world, ghostData.BrainId);
                if (brain == null || !world.TryGetComponent<PositionComponent>(brain, out var brainPosition)) continue;
                var position = world.GetComponent<PositionComponent>(ghost);
                if (ghostData.Lunged)
                {
                    // Detached from the body for good: wind up in place, lunge, then stay where it stopped until it fades.
                    if (world.TryGetComponent<AttackWindupComponent>(ghost, out var windup) && windup.IsWindingUp)
                    {
                        windup.Remaining = Math.Max(0f, windup.Remaining - deltaTime);
                        if (!windup.IsWindingUp) ghostData.DashRemaining = ArenaBossFactory.GhostLungeTime;
                        world.AddComponent(ghost, windup);
                    }
                    else if (ghostData.DashRemaining > 0f)
                    {
                        ghostData.DashRemaining = Math.Max(0f, ghostData.DashRemaining - deltaTime);
                        position.Value += ghostData.DashDirection * ArenaBossFactory.GhostLungeSpeed * deltaTime;
                        if (ghostData.DashRemaining <= 0f) ghostData.Remaining = Math.Min(ghostData.Remaining, .35f);
                    }
                }
                else position.Value = ArenaWorld.GetCenter(world, brain, brainPosition.Value) + ghostData.Offset - new Vector2(ArenaBossFactory.BrainHalf, ArenaBossFactory.BrainHalf);
                world.AddComponent(ghost, position);
                world.AddComponent(ghost, ghostData);
            }
        }

        private static void Lane(World world, Vector2 from, Vector2 direction, float lifetime, float halfWidth, float length, Color color)
        {
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(from.X, from.Y));
            world.AddComponent(telegraph, new ArenaBossTelegraphComponent(ArenaBossTelegraphShape.Lane, lifetime, halfWidth, color, direction, length));
        }
    }
}
