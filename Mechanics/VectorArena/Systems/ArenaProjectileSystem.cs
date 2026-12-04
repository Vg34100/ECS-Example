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
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaProjectileSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            var removals = new List<Entity>();
            var expiredSplits = new List<(Entity Entity, SplitOnHitComponent Split)>();
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                projectile.PreviousPosition = position.Value;
                projectile.Lifetime -= deltaTime;
                if (world.TryGetComponent<VelocityComponent>(entity, out var velocity) && velocity.Value.LengthSquared() < 1f)
                    projectile.StationaryTime += deltaTime;
                else
                    projectile.StationaryTime = 0f;
                if (projectile.Lifetime <= 0f || projectile.StationaryTime > 0.04f)
                {
                    removals.Add(entity);
                    if (projectile.Lifetime <= 0f && world.TryGetComponent<SplitOnHitComponent>(entity, out var split) && split.SplitOnExpire)
                        expiredSplits.Add((entity, split));
                }
                else
                    world.AddComponent(entity, projectile);
            }
            // Splitter shots burst at the end of their range (requests create entities, so after the live query).
            foreach (var (entity, split) in expiredSplits)
                ProjectileHitModifiers.RequestSplit(world, entity, ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value),
                    Vector2.Zero /* follow the current velocity (homing may have bent it) */, world.GetComponent<ArenaProjectileComponent>(entity).Damage, split);
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }
}
