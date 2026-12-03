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
    public class ArenaFeedbackSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaMuzzleFlashComponent>())
            {
                var flash = world.GetComponent<ArenaMuzzleFlashComponent>(entity);
                flash.Lifetime -= deltaTime;
                if (flash.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, flash);
            }
            foreach (var entity in world.Query<ArenaSpawnTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaSpawnTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in world.Query<ArenaDashTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaDashTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in world.Query<ArenaShardComponent, PositionComponent>())
            {
                var shard = world.GetComponent<ArenaShardComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                shard.Lifetime -= deltaTime;
                position.Value += shard.Direction * shard.Speed * deltaTime;
                if (shard.Lifetime <= 0f) removals.Add(entity); else { world.AddComponent(entity, shard); world.AddComponent(entity, position); }
            }
            foreach (var entity in world.Query<ArenaSplatterComponent>())
            {
                var splatter = world.GetComponent<ArenaSplatterComponent>(entity);
                splatter.Lifetime -= deltaTime;
                if (splatter.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, splatter);
            }
            foreach (var entity in world.Query<ArenaDeathFragmentComponent, PositionComponent, ArenaVisualComponent>())
            {
                var fragment = world.GetComponent<ArenaDeathFragmentComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                fragment.Lifetime -= deltaTime;
                position.Value += fragment.Velocity * deltaTime;
                fragment.Velocity *= MathF.Exp(-deltaTime * 6f);
                float fade = MathHelper.Clamp(fragment.Lifetime / fragment.InitialLifetime, 0f, 1f);
                visual.FillColor = new Color(fragment.Color.R, fragment.Color.G, fragment.Color.B, (byte)(fade * 255f));
                visual.Rotation += deltaTime * 5f;
                if (fragment.Lifetime <= 0f) removals.Add(entity); else { world.AddComponent(entity, fragment); world.AddComponent(entity, position); world.AddComponent(entity, visual); }
            }
            foreach (var entity in world.Query<ArenaDeathRingComponent>())
            {
                var ring = world.GetComponent<ArenaDeathRingComponent>(entity);
                ring.Lifetime -= deltaTime;
                ring.Radius += ring.Growth * deltaTime;
                if (ring.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, ring);
            }
            foreach (var entity in world.Query<ArenaHurtFeedbackComponent>())
            {
                var hurt = world.GetComponent<ArenaHurtFeedbackComponent>(entity);
                hurt.Lifetime -= deltaTime;
                if (hurt.Lifetime <= 0f) world.RemoveComponent<ArenaHurtFeedbackComponent>(entity); else world.AddComponent(entity, hurt);
            }
            foreach (var entity in world.Query<ArenaBrainGhostComponent>())
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(entity);
                ghost.Remaining -= deltaTime;
                ghost.ContactCooldown = Math.Max(0f, ghost.ContactCooldown - deltaTime);
                if (ghost.Remaining <= 0f) removals.Add(entity); else world.AddComponent(entity, ghost);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }
}
