using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaRaySystem
    {
        private readonly StatsSystem _stats;
        public ArenaRaySystem(StatsSystem stats) { _stats = stats; }
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            var removals = new List<Entity>();
            var cues = new List<(Vector2 center, Vector2 direction, float radius, bool blocked, Entity target)>();
            foreach (var entity in world.Query<ArenaRayComponent, PositionComponent>())
            {
                var ray = world.GetComponent<ArenaRayComponent>(entity);
                if (!ray.HasHit)
                {
                    Vector2 rayStart = world.GetComponent<PositionComponent>(entity).Value;
                    Vector2 rayDir = ray.Direction;
                    if (rayDir.LengthSquared() > 0.001f) rayDir.Normalize();
                    float range = ray.Range;
                    float halfThick = 14f;
                    if (world.TryGetComponent<LineDamageComponent>(entity, out var lineComp))
                    {
                        halfThick = lineComp.HalfWidth;
                        lineComp.HasApplied = true;
                        world.AddComponent(entity, lineComp);
                    }

                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != Faction.Enemy) continue;
                        var stats = world.GetComponent<StatsComponent>(target);
                        if (stats.IsDead) continue;

                        Vector2 enemyPos = world.GetComponent<PositionComponent>(target).Value;
                        Vector2 center = ArenaWorld.GetCenter(world, target, enemyPos);
                        float bodyRadius = 12f;
                        if (world.TryGetComponent<ColliderComponent>(target, out var col))
                            bodyRadius = MathF.Max(col.Bounds.Width, col.Bounds.Height) * 0.5f;

                        Vector2 toCenter = center - rayStart;
                        float proj = Vector2.Dot(toCenter, rayDir);
                        if (proj >= -bodyRadius && proj <= range + bodyRadius)
                        {
                            float clampedProj = Math.Clamp(proj, 0f, range);
                            Vector2 closest = rayStart + rayDir * clampedProj;
                            float distSq = (center - closest).LengthSquared();
                            float hitRadius = bodyRadius + halfThick;
                            if (distSq <= hitRadius * hitRadius)
                            {
                                // StatsSystem applies Shielder/Warder protection; don't pre-scale here.
                                float dealt = _stats.ApplyDamage(world, target, ray.Damage, entity);
                                VectorAudioService.PlayEnemyHit();
                                // vr3-bossfeel: a beam into a shield says so; a beam into a boss marks where it landed.
                                if (ray.Damage > 0f && dealt <= 0f) cues.Add((center, rayDir, bodyRadius, true, target));
                                else if (dealt > 0f && ArenaBossParts.IsBossPart(world, target)) cues.Add((center, rayDir, bodyRadius, false, target));
                            }
                        }
                    }
                    ray.HasHit = true;
                }

                ray.Lifetime -= deltaTime;
                if (ray.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, ray);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
            foreach (var (center, direction, radius, blocked, target) in cues) // created after the queries
            {
                if (blocked) ArenaImpactFeedback.Blocked(world, center, direction, radius);
                else ArenaImpactFeedback.BossHit(world, center, direction, radius, ArenaBossParts.CueColor(world, target), playSound: false);
            }
        }
    }
}
