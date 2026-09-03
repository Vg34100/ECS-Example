using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Camera.Systems;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class BreakableWallSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var wallEntity in world.Query<BreakableWallComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(wallEntity, out var wallPos) ||
                    !world.TryGetComponent<BreakableWallComponent>(wallEntity, out var wall))
                    continue;

                if (wall.IsBroken) continue;

                Rectangle wallRect = new Rectangle((int)wallPos.Value.X, (int)wallPos.Value.Y, wall.Width, wall.Height);

                foreach (var pEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(pEntity, out var pPos) ||
                        !world.TryGetComponent<VelocityComponent>(pEntity, out var vel))
                        continue;

                    Rectangle pRect = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y, 26, 34);

                    // Shatter breakable wall when hit with heavy air dash, ground pound, or high speed (> 450f)
                    if (pRect.Intersects(wallRect))
                    {
                        bool isAirDashing = world.TryGetComponent<AirDashComponent>(pEntity, out var dash) && dash.IsDashing;
                        bool isGroundPounding = world.TryGetComponent<GroundPoundComponent>(pEntity, out var pound) && pound.IsGroundPounding;
                        bool isHighSpeed = vel.Value.Length() > 450f;

                        if (isAirDashing || isGroundPounding || isHighSpeed)
                        {
                            wall.IsBroken = true;
                            CameraShakeSystem.TriggerShake(world, 0.40f);
                            HitStopSystem.TriggerHitStop(0.05f);
                            world.AddComponent(wallEntity, wall);

                            // Remove static collider component
                            world.RemoveComponent<Collision.Components.ColliderComponent>(wallEntity);
                        }
                    }
                }
            }
        }
    }
}
