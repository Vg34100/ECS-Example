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
    /// <summary>Resolves temporary player-created world effects without coupling their creation to weapon input.</summary>
    public class ArenaAbilityEffectSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removeEffects = new List<Entity>();
            foreach (var field in world.Query<ArenaFreezeFieldComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                freeze.Remaining -= deltaTime;
                Entity owner = EntityLookup.Find(world, freeze.OwnerId);
                if (owner != null && world.TryGetComponent<PositionComponent>(owner, out var ownerPosition))
                {
                    Vector2 ownerCenter = ArenaEnemySystem.GetCenter(world, owner, ownerPosition.Value);
                    world.AddComponent(field, new PositionComponent(ownerCenter.X, ownerCenter.Y));
                }
                if (freeze.Remaining <= 0f) removeEffects.Add(field); else world.AddComponent(field, freeze);
            }
            foreach (var field in world.Query<ArenaTimeSlowFieldComponent>())
            {
                var slow = world.GetComponent<ArenaTimeSlowFieldComponent>(field);
                slow.Remaining -= deltaTime;
                if (slow.Remaining <= 0f) removeEffects.Add(field); else world.AddComponent(field, slow);
            }
            foreach (var field in world.Query<ArenaFreezeFieldComponent, PositionComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                Vector2 center = world.GetComponent<PositionComponent>(field).Value;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
                {
                    Vector2 enemyCenter = ArenaEnemySystem.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                    if (Vector2.DistanceSquared(center, enemyCenter) <= freeze.Radius * freeze.Radius)
                    {
                        world.AddComponent(enemy, new ActionLockComponent(.14f));
                        if (world.TryGetComponent<VelocityComponent>(enemy, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(enemy, velocity); }
                    }
                }
            }

            foreach (var hole in world.Query<ArenaBlackHoleComponent, PositionComponent>())
            {
                var effect = world.GetComponent<ArenaBlackHoleComponent>(hole);
                effect.Remaining -= deltaTime;
                if (effect.Remaining <= 0f) { removeEffects.Add(hole); continue; }
                world.AddComponent(hole, effect);
            }
            foreach (var entity in removeEffects.Distinct()) world.RemoveEntity(entity);
        }
    }
}
