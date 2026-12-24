using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Squad.Systems
{
    /// <summary>
    /// Latched attackers ride on their target and hurt it every second (armor: members without Heavy hit for
    /// <see cref="SwarmTargetComponent.LightHitMultiplier"/>). Targets shake latched members off on a timer with a tell;
    /// shaken-off members fly off and go back to the same target when they land (<see cref="SquadMovementSystem"/>).
    /// A target that dies or rises out of reach drops everyone.
    /// </summary>
    public class SquadAttackSystem
    {
        private readonly Func<World, bool> _isSuspended;

        public SquadAttackSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended?.Invoke(world) ?? false) return;
            var byTarget = new Dictionary<int, List<Entity>>();
            foreach (var e in world.Query<SquadMemberComponent>())
            {
                var m = world.GetComponent<SquadMemberComponent>(e);
                if (m.State != SquadState.Working || m.Job != SquadJob.Attack) continue;
                if (!byTarget.TryGetValue(m.TargetId, out var list)) byTarget[m.TargetId] = list = new List<Entity>();
                list.Add(e);
            }

            foreach (var targetEntity in world.Query<SwarmTargetComponent>().ToList())
            {
                var target = world.GetComponent<SwarmTargetComponent>(targetEntity);
                byTarget.TryGetValue(targetEntity.Id, out var attackers);
                attackers ??= new List<Entity>();
                byTarget.Remove(targetEntity.Id);
                var tt = world.GetComponent<Transform3DComponent>(targetEntity);
                bool dead = world.TryGetComponent<StatsComponent>(targetEntity, out var stats) && stats.IsDead;
                bool airborne = tt.Position.Y - Terrain3D.Data.TerrainGround.Height(world, tt.Position) > target.AirborneHeight;

                int latched = 0;
                float damage = 0f;
                foreach (var e in attackers)
                {
                    var m = world.GetComponent<SquadMemberComponent>(e);
                    var a = world.GetComponent<SquadAbilitiesComponent>(e);
                    var mt = world.GetComponent<Transform3DComponent>(e);
                    if (dead || world.HasComponent<SquadIgnoredComponent>(targetEntity))
                    {
                        Drop(world, e, ref m, mt, -1);
                        continue;
                    }
                    if (airborne && !a.Can(SquadAbility.Fly) && !a.Can(SquadAbility.Reach))
                    {
                        Drop(world, e, ref m, mt, targetEntity.Id);
                        continue;
                    }
                    if (!m.Arrived) continue;
                    if (world.HasComponent<SquadRangedComponent>(e)) continue; // shoots from range (SquadRangedSystem)
                    latched++;
                    float mult = a.Can(SquadAbility.Heavy) || target.LightHitMultiplier <= 0f ? 1f : target.LightHitMultiplier;
                    damage += a.AttackDamagePerSecond * mult * deltaTime;
                    mt.Position = tt.Position + m.Anchor + new Vector3(0f, MathF.Sin(m.StateTime * 20f + m.Slot) * .04f, 0f);
                    mt.Rotation.Y = MathF.Atan2(m.Anchor.X, m.Anchor.Z);
                    world.AddComponent(e, mt);
                }

                if (!dead && damage > 0f && world.TryGetComponent<StatsComponent>(targetEntity, out stats))
                {
                    stats.TakeDamage(damage);
                    world.AddComponent(targetEntity, stats);
                    dead = stats.IsDead;
                }

                // Shake-off with a tell.
                target.Latched = latched;
                target.ShakeTelegraph = false;
                if (!dead && target.ShakeInterval > 0f && latched > 0)
                {
                    target.ShakeTimer -= deltaTime;
                    target.ShakeTelegraph = target.ShakeTimer <= target.ShakeWindup;
                    if (target.ShakeTimer <= 0f)
                    {
                        int count = 0;
                        foreach (var e in attackers)
                        {
                            var m = world.GetComponent<SquadMemberComponent>(e);
                            if (!m.Arrived || m.State != SquadState.Working || world.HasComponent<SquadRangedComponent>(e)) continue;
                            var mt = world.GetComponent<Transform3DComponent>(e);
                            Vector3 outward = new Vector3(m.Anchor.X, 0f, m.Anchor.Z);
                            if (outward.LengthSquared() < 1e-4f) outward = Vector3.UnitX;
                            outward.Normalize();
                            m.State = SquadState.Knocked;
                            m.Job = SquadJob.None;
                            m.Arrived = false;
                            m.StateTime = 0f;
                            m.RetargetId = targetEntity.Id;
                            m.Velocity = outward * (3.5f + (e.Id % 5) * .4f) + new Vector3(0f, 5.5f, 0f);
                            world.AddComponent(e, m);
                            count++;
                        }
                        target.Latched = 0;
                        target.ShakeTimer = target.ShakeInterval;
                        if (count > 0) SquadRules.Raise(world, SquadEventType.ShakenOff, tt.Position, -1, targetEntity.Id, -1, count);
                    }
                }
                else if (latched == 0) target.ShakeTimer = target.ShakeInterval;

                if (dead)
                    foreach (var e in attackers)
                    {
                        var m = world.GetComponent<SquadMemberComponent>(e);
                        if (m.State == SquadState.Working) Drop(world, e, ref m, world.GetComponent<Transform3DComponent>(e), -1);
                    }
                world.AddComponent(targetEntity, target);
            }

            // Attackers whose target is gone.
            foreach (var orphans in byTarget.Values)
                foreach (var e in orphans)
                {
                    var m = world.GetComponent<SquadMemberComponent>(e);
                    Drop(world, e, ref m, world.GetComponent<Transform3DComponent>(e), -1);
                }
        }

        private static void Drop(World world, Entity e, ref SquadMemberComponent m, Transform3DComponent mt, int retarget)
        {
            if (m.Arrived && mt.Position.Y - Terrain3D.Data.TerrainGround.Height(world, mt.Position) > .6f)
            {
                m.State = SquadState.Knocked;
                m.Job = SquadJob.None;
                m.Arrived = false;
                m.StateTime = 0f;
                m.Velocity = new Vector3(0f, 1.5f, 0f);
                m.RetargetId = retarget;
            }
            else
            {
                SquadRules.MakeIdle(ref m, mt.Position);
                m.RetargetId = retarget;
            }
            world.AddComponent(e, m);
        }
    }
}
