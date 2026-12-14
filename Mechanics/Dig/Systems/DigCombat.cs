using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>Damage both ways: tools hitting enemies (pickaxe 2, drill 1, bomb 6) and anything hurting the player (records the cause).</summary>
    public static class DigCombat
    {
        public const float PickDamage = 2f;
        public const float DrillDamage = 1f;
        public const float BombDamage = 6f;

        /// <summary>Hurts the player and remembers why (the death cause if this hit kills).</summary>
        public static float HurtPlayer(World world, StatsSystem stats, Entity player, float damage, string cause, Entity source = null)
        {
            foreach (var e in world.Query<DigRunComponent>())
            {
                var run = world.GetComponent<DigRunComponent>(e);
                if (run.Ended) return 0f;
                float dealt = stats.ApplyDamage(world, player, damage, source);
                if (dealt > 0f)
                {
                    run.LastHurtCause = cause;
                    world.AddComponent(e, run);
                    DigFeedbackUtils.TriggerPlayerHurt(world, player);
                }
                return dealt;
            }
            return stats.ApplyDamage(world, player, damage, source);
        }

        /// <summary>Damages every enemy whose centre is within <paramref name="radius"/>; returns how many were hit. Safe inside other queries (no entity removal here).</summary>
        public static int DamageEnemiesInRadius(World world, Vector2 center, float radius, float damage, Vector2 direction)
        {
            int hits = 0;
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent, ColliderComponent>().ToList())
            {
                var bounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                var c = new Vector2(bounds.Center.X, bounds.Center.Y);
                float reach = radius + Math.Max(bounds.Width, bounds.Height) * 0.5f;
                if (Vector2.DistanceSquared(c, center) > reach * reach) continue;
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                if (enemy.Health <= 0f) continue;
                enemy.Health -= damage;
                enemy.HitFlash = 0.12f;
                world.AddComponent(e, enemy);
                hits++;
                if (direction.LengthSquared() > 0.001f && enemy.Kind != DigEnemyKind.NestHeart)
                {
                    var pos = world.GetComponent<PositionComponent>(e);
                    pos.Value += Vector2.Normalize(direction) * 2f;
                    world.AddComponent(e, pos);
                }
            }
            return hits;
        }

        /// <summary>
        /// What some enemies give back when they die: a pilferer drops the gold it stole back into the satchel, an ore
        /// mimic pays out like the vein it pretended to be.
        /// </summary>
        public static int PayOnDeath(World world, Entity e, DigEnemyComponent enemy, Vector2 at)
        {
            int gold = 0;
            if (world.TryGetComponent<DigThiefComponent>(e, out var thief) && thief.Stolen > 0) gold = thief.Stolen;
            else if (enemy.Kind == DigEnemyKind.Mimic) gold = DigReasonsRules.MimicGold;
            if (gold <= 0) return 0;
            foreach (var p in world.Query<DigPlayerComponent>().ToList())
            {
                var player = world.GetComponent<DigPlayerComponent>(p);
                int kept = DigRunRules.CollectGold(ref player, gold);
                world.AddComponent(p, player);
                DigFeedbackUtils.TriggerOrePop(world, at, new Color(255, 210, 90), Math.Min(20, kept));
                DigClaritySystem.Popup(world, at, kept, DigPopupKind.Gold);
                DigFeedbackUtils.Announce(world, enemy.Kind == DigEnemyKind.Thief ? $"GOLD RECOVERED  +{kept}" : $"THE MIMIC WAS RICH  +{kept} GOLD");
                return kept;
            }
            return 0;
        }

        /// <summary>Removes dead enemies (call outside queries): burst, sound, kill count, NEST HEART objective.</summary>
        public static void RemoveDead(World world)
        {
            List<Entity> dead = null;
            foreach (var e in world.Query<DigEnemyComponent>())
                if (world.GetComponent<DigEnemyComponent>(e).Health <= 0f) (dead ??= new List<Entity>()).Add(e);
            if (dead == null) return;
            foreach (var e in dead)
            {
                var enemy = world.GetComponent<DigEnemyComponent>(e);
                Vector2 center = Vector2.Zero;
                if (world.TryGetComponent<PositionComponent>(e, out var pos) && world.TryGetComponent<ColliderComponent>(e, out var col))
                {
                    var b = DigWorldUtils.GetBounds(pos, col);
                    center = new Vector2(b.Center.X, b.Center.Y);
                }
                DigFeedbackUtils.TriggerKill(world, center, enemy.BaseColor, enemy.Kind == DigEnemyKind.NestHeart);
                PayOnDeath(world, e, enemy, center);
                foreach (var r in world.Query<DigRunComponent>().ToList())
                {
                    var run = world.GetComponent<DigRunComponent>(r);
                    run.Kills++;
                    if (enemy.Kind == DigEnemyKind.NestHeart && run.Objective == DigObjectiveType.NestHeart)
                    {
                        run.ObjectiveDone = true;
                        DigFeedbackUtils.Announce(world, "NEST HEART DESTROYED  -  EXTRACT TO GET PAID");
                    }
                    else if (enemy.Kind == DigEnemyKind.NestHeart && DigShiftSystem.TryGetLevel(world, out _, out _))
                    {
                        // Shift detour: the nest pays iron into the satchel (banked at a lift, lost on death).
                        int gold = 0;
                        foreach (var p in world.Query<DigPlayerComponent>().ToList())
                        {
                            var player = world.GetComponent<DigPlayerComponent>(p);
                            player.Iron += DigShiftRules.NestIron;
                            gold = DigRunRules.CollectGold(ref player, DigReasonsRules.NestGold);
                            world.AddComponent(p, player);
                            DigClaritySystem.Popup(world, center, gold, DigPopupKind.Gold);
                            DigClaritySystem.Popup(world, center + new Vector2(0f, 8f), DigShiftRules.NestIron, DigPopupKind.Iron);
                            break;
                        }
                        DigFeedbackUtils.Announce(world, $"NEST HEART DESTROYED  +{DigShiftRules.NestIron} IRON  +{gold} GOLD");
                    }
                    world.AddComponent(r, run);
                }
                world.RemoveEntity(e);
            }
        }
    }
}
