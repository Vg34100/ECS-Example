using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Systems;

namespace ECS_Base.Mechanics.VectorArena.Story.Systems
{
    public class UplinkSystem
    {
        public void Update(World world, float deltaTime)
        {
            Vector2 playerPos = Vector2.Zero;
            bool hasPlayer = false;

            foreach (var playerEntity in world.Query<PlayerComponent, PositionComponent>())
            {
                playerPos = world.GetComponent<PositionComponent>(playerEntity).Value + new Vector2(14f, 14f);
                hasPlayer = true;
                break;
            }

            if (!hasPlayer) return;

            foreach (var entity in world.Query<UplinkZoneComponent, PositionComponent>())
            {
                var uplink = world.GetComponent<UplinkZoneComponent>(entity);
                if (!uplink.IsActive || uplink.IsCaptured) continue;

                Vector2 pylonCenter = world.GetComponent<PositionComponent>(entity).Value + new Vector2(12f, 12f);
                float distSq = Vector2.DistanceSquared(playerPos, pylonCenter);
                float radiusSq = uplink.Radius * uplink.Radius;

                if (distSq <= radiusSq)
                {
                    // Player is inside capture zone!
                    uplink.Progress += uplink.ChargeRate * deltaTime;
                    uplink.PulseTimer -= deltaTime;
                    if (uplink.PulseTimer <= 0f)
                    {
                        uplink.PulseTimer = 1.25f;
                        VectorAudioService.PlayUplinkPulse();
                    }

                    if (uplink.Progress >= 100f)
                    {
                        uplink.Progress = 100f;
                        uplink.IsCaptured = true;
                        VectorAudioService.PlayUplinkComplete();

                        // Visual highlight on capture
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual))
                        {
                            visual.FillColor = new Color(255, 235, 120);
                            visual.OutlineColor = Color.White;
                            world.AddComponent(entity, visual);
                        }
                    }
                }
                else
                {
                    // Player left zone, gradual decay
                    uplink.Progress = Math.Max(0f, uplink.Progress - uplink.DecayRate * deltaTime);
                }

                world.AddComponent(entity, uplink);
            }
        }
    }
}
