using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The run's rules each frame: clock, deepest point, the depth objective, the relic pickup, magma burns, falling out
    /// of the map, SECOND WIND, death (DigRunRules.Die) and the variant clocks (DIVE air and perks, CONTRACT timer).
    /// The flow system turns an ended run into the summary screen.
    /// </summary>
    public class DigRunSystem
    {
        public const float MagmaDamageInterval = 0.8f;
        private readonly StatsSystem _stats;
        private readonly Func<DigMetaState> _meta;

        public DigRunSystem(StatsSystem stats, Func<DigMetaState> meta)
        {
            _stats = stats;
            _meta = meta;
        }

        public void Update(World world, float deltaTime)
        {
            if (!DigWorldUtils.TryGetRun(world, out var runEntity, out var run) || run.Ended) return;
            if (DigFlowSystem.BlocksGameplay(world)) return;
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;

            Entity playerEntity = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent, StatsComponent>()) { playerEntity = e; break; }
            if (playerEntity == null) return;

            run.Time += deltaTime;
            var player = world.GetComponent<DigPlayerComponent>(playerEntity);
            var position = world.GetComponent<PositionComponent>(playerEntity);
            var bounds = DigWorldUtils.GetBounds(position, world.GetComponent<ColliderComponent>(playerEntity));
            var center = new Vector2(bounds.Center.X, bounds.Center.Y);
            float depth = Math.Max(0f, center.Y - map.SurfaceY) + DigDive.DepthOffset(world); // DIVE: the segments above count
            run.MaxDepth = Math.Max(run.MaxDepth, depth);

            if (run.Objective == DigObjectiveType.Depth && !run.ObjectiveDone && depth >= run.ObjectiveDepth)
            {
                run.ObjectiveDone = true;
                DigFeedbackUtils.Announce(world, "TARGET DEPTH REACHED  -  EXTRACT TO GET PAID");
                DigFeedbackUtils.TriggerRewardBurst(world, center, new Color(140, 255, 215), 14);
            }

            // Relic: picked up on touch.
            foreach (var relic in world.Query<DigRelicComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var rb = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(relic), world.GetComponent<ColliderComponent>(relic));
                rb.Inflate(3, 3);
                if (!rb.Intersects(bounds)) continue;
                player.CarryingRelic = true;
                world.RemoveEntity(relic);
                DigFeedbackUtils.TriggerRewardBurst(world, center, new Color(140, 255, 230), 16);
                DigFeedbackUtils.Announce(world, run.Mode == DigMode.Main ? "RELIC RECOVERED  -  CLOCK OUT WITH IT" : "RELIC RECOVERED  -  CARRY IT TO THE SURFACE LIFT");
            }

            // Magma burns on touch.
            player.HazardTimer = Math.Max(0f, player.HazardTimer - deltaTime);
            var touch = bounds;
            touch.Inflate(1, 1);
            if (player.HazardTimer <= 0f && Touches(map, touch, DigCellType.Magma))
            {
                player.HazardTimer = MagmaDamageInterval;
                world.AddComponent(playerEntity, player);
                world.AddComponent(runEntity, run);
                DigCombat.HurtPlayer(world, _stats, playerEntity, 1f, "magma");
                DigWorldUtils.TryGetRun(world, out _, out run);
                player = world.GetComponent<DigPlayerComponent>(playerEntity);
            }

            var meta = run.Mode == DigMode.Main ? _meta?.Invoke() : null;
            var stats = world.GetComponent<StatsComponent>(playerEntity);

            if (center.Y > map.Height + 16 && !DigDive.IsLeaving(world)) stats.Health = 0f; // DIVE drops out of the bottom on purpose

            if (run.Mode == DigMode.Dive)
            {
                bool outOfAir = DigVariantRules.StepDive(ref run, depth, deltaTime, DigDive.AirDrain(world));
                if (run.PerkPending)
                {
                    var (a, b, c) = DigVariantRules.Roll(WorldRandom.Get(world), player, run);
                    run.PerkOptionA = (int)a; run.PerkOptionB = (int)b; run.PerkOptionC = (int)c;
                }
                if (outOfAir) { run.LastHurtCause = "no air"; stats.Health = 0f; }
            }
            else if (run.Mode == DigMode.Contract && DigVariantRules.ContractTimeLeft(run) <= 0f)
            {
                DigVariantRules.TimeUp(ref player, ref run);
                DigFeedbackUtils.Announce(world, "TIME UP  -  CONTRACT FAILED");
            }

            if (stats.Health <= 0f && !run.Ended)
            {
                if (player.SecondWind && center.Y <= map.Height)
                {
                    player.SecondWind = false;
                    stats.Health = 1f;
                    stats.IsDead = false;
                    world.AddComponent(playerEntity, stats);
                    InvulnerabilitySystemGrant(world, playerEntity, 1.5f);
                    DigFeedbackUtils.TriggerRewardBurst(world, center, new Color(255, 240, 160), 18);
                    DigFeedbackUtils.Announce(world, "SECOND WIND");
                }
                else
                {
                    DigRunRules.Die(meta, ref player, ref run, run.LastHurtCause);
                    if (center.Y > map.Height) run.Cause = "fell into the void";
                    DigFeedbackUtils.TriggerPlayerDeath(world, center);
                    world.AddComponent(playerEntity, stats);
                }
            }

            world.AddComponent(playerEntity, player);
            world.AddComponent(runEntity, run);
        }

        private static void InvulnerabilitySystemGrant(World world, Entity player, float seconds) =>
            ECS_Base.Mechanics.Stats.Systems.InvulnerabilitySystem.Grant(world, player, seconds);

        public static bool Touches(DigWorldComponent map, Rectangle area, DigCellType type)
        {
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                    if (DigWorldUtils.GetCell(map, x, y) == type) return true;
            return false;
        }
    }
}
