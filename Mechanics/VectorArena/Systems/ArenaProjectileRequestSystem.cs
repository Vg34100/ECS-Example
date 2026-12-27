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
using ECS_Base.Mechanics.Navigation.Systems;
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
    /// <summary>Vector Arena presentation adapter for reusable combat projectile requests.</summary>
    public class ArenaProjectileRequestSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();

            NavigationFieldSystem.TryGetField(world, out var field);

            // This adapter spawns a projectile for each request, so it must snapshot the live entity list first.
            foreach (var requestEntity in world.Query<ProjectileSpawnRequestComponent, PositionComponent>().ToList())
            {
                var request = world.GetComponent<ProjectileSpawnRequestComponent>(requestEntity);
                Vector2 spawnPos = world.GetComponent<PositionComponent>(requestEntity).Value;

                // Do not fire blindly into a wall
                if (request.OwnerFaction == Faction.Enemy && field != null && field.Walls.Count > 0)
                {
                    float maxCheckDist = 45f;
                    if (ArenaWorld.TryGetPlayer(world, out _, out var playerPos))
                    {
                        maxCheckDist = Vector2.Distance(spawnPos, playerPos) + 12f;
                        if (ArenaAttachedHazardSystem.TryGetStoryRelayCenter(world, out var relayCenter))
                        {
                            float distToRelay = Vector2.Distance(spawnPos, relayCenter);
                            if (distToRelay < maxCheckDist) maxCheckDist = distToRelay + 12f;
                        }
                    }

                    if (!field.HasLineOfSight(spawnPos, spawnPos + request.Direction * MathF.Max(30f, maxCheckDist)))
                    {
                        remove.Add(requestEntity);
                        continue;
                    }
                }

                Color color = request.OwnerFaction == Faction.Enemy ? new Color(238, 72, 82) : Color.White;
                var spawnedShot = ArenaWorld.SpawnProjectile(world, spawnPos, request.Direction, request.OwnerFaction == Faction.Player, color, request.Damage, request.Speed, 0, request.Lifetime > 0f ? request.Lifetime : 3.6f);
                // Run log: name the shot after whoever fired it (the nearest body at the muzzle).
                if (spawnedShot != null) ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.TagShooter(world, spawnedShot, spawnPos);
                remove.Add(requestEntity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
