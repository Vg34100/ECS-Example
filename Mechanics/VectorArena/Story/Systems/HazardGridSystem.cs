using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.Audio;

namespace ECS_Base.Mechanics.VectorArena.Story.Systems
{
    public class HazardGridSystem
    {
        private readonly StatsSystem _statsSystem;

        public HazardGridSystem(StatsSystem statsSystem = null)
        {
            _statsSystem = statsSystem;
        }

        public void Update(World world, float deltaTime)
        {
            Vector2 playerCenter = Vector2.Zero;
            Entity playerEntity = null;
            bool hasPlayer = false;

            foreach (var player in world.Query<PlayerComponent, PositionComponent>())
            {
                playerEntity = player;
                playerCenter = world.GetComponent<PositionComponent>(player).Value + new Vector2(14f, 14f);
                hasPlayer = true;
                break;
            }

            foreach (var entity in world.Query<HazardLaserComponent>())
            {
                var laser = world.GetComponent<HazardLaserComponent>(entity);
                if (laser.CycleDuration > 0f)
                {
                    laser.CycleTimer = (laser.CycleTimer + deltaTime) % laser.CycleDuration;
                    laser.IsActive = laser.CycleTimer < (laser.CycleDuration * 0.65f);
                }

                if (laser.SweepSpeed != 0f)
                {
                    laser.SweepAngle += laser.SweepSpeed * deltaTime;
                    // Rotate end point around start
                    Vector2 baseDir = laser.End - laser.Start;
                    float length = baseDir.Length();
                    float baseAngle = MathF.Atan2(baseDir.Y, baseDir.X);
                    float curAngle = baseAngle + laser.SweepAngle;
                    laser.End = laser.Start + new Vector2(MathF.Cos(curAngle), MathF.Sin(curAngle)) * length;
                }

                if (laser.IsActive && hasPlayer)
                {
                    // Check segment-to-point distance
                    if (DistancePointToSegment(playerCenter, laser.Start, laser.End) <= 16f)
                    {
                        if (_statsSystem != null && playerEntity != null)
                        {
                            if (_statsSystem.ApplyDamage(world, playerEntity, laser.Damage * deltaTime * 3f, entity) > 0f)
                            {
                                VectorAudioService.PlayHit();
                            }
                        }
                    }
                }

                world.AddComponent(entity, laser);
            }
        }

        private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 0.0001f) return Vector2.Distance(point, a);
            float t = MathHelper.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
            Vector2 projection = a + ab * t;
            return Vector2.Distance(point, projection);
        }
    }
}
