using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Interactive.Systems
{
    public class CrumblingPlatformSystem
    {
        public void Update(World world, float deltaTime)
        {
            // Check player standing on crumbling platform
            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, GroundedComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var pPos) ||
                    !world.TryGetComponent<GroundedComponent>(playerEntity, out var grounded) ||
                    !grounded.IsGrounded)
                    continue;

                Rectangle feetBounds = new Rectangle((int)pPos.Value.X, (int)pPos.Value.Y + 30, 26, 10);

                foreach (var platEntity in world.Query<CrumblingPlatformComponent, PositionComponent, PlatformComponent>())
                {
                    if (!world.TryGetComponent<CrumblingPlatformComponent>(platEntity, out var crumble) ||
                        !world.TryGetComponent<PositionComponent>(platEntity, out var platPos) ||
                        !world.TryGetComponent<PlatformComponent>(platEntity, out var plat))
                        continue;

                    if (crumble.IsCrumbled) continue;

                    Rectangle platRect = new Rectangle((int)platPos.Value.X, (int)platPos.Value.Y, (int)plat.Width, (int)plat.Height);

                    if (feetBounds.Intersects(platRect))
                    {
                        crumble.IsSteppedOn = true;
                        world.AddComponent(platEntity, crumble);
                    }
                }
            }

            // Update crumble timers & respawn
            foreach (var entity in world.Query<CrumblingPlatformComponent, PlatformComponent>())
            {
                if (!world.TryGetComponent<CrumblingPlatformComponent>(entity, out var crumble) ||
                    !world.TryGetComponent<PlatformComponent>(entity, out var plat))
                    continue;

                if (crumble.IsCrumbled)
                {
                    crumble.RespawnTimer += deltaTime;

                    if (world.HasComponent<ColliderComponent>(entity))
                        world.RemoveComponent<ColliderComponent>(entity);

                    if (world.HasComponent<ShapeComponent>(entity))
                        world.RemoveComponent<ShapeComponent>(entity);

                    if (crumble.RespawnTimer >= crumble.RespawnDelay)
                    {
                        crumble.IsCrumbled = false;
                        crumble.IsSteppedOn = false;
                        crumble.Timer = 0f;
                        crumble.RespawnTimer = 0f;
                        world.AddComponent(entity, crumble);
                        world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, (int)plat.Width, (int)plat.Height), ColliderComponent.ColliderType.Static));
                        world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(240, 210, 80), new Vector2(plat.Width, plat.Height)));
                    }
                    else
                    {
                        world.AddComponent(entity, crumble);
                    }
                    continue;
                }

                if (crumble.IsSteppedOn)
                {
                    crumble.Timer += deltaTime;
                    if (crumble.Timer >= crumble.DelayBeforeCrumble)
                    {
                        crumble.IsCrumbled = true;
                        world.AddComponent(entity, crumble);
                        if (world.HasComponent<ColliderComponent>(entity))
                            world.RemoveComponent<ColliderComponent>(entity);
                        if (world.HasComponent<ShapeComponent>(entity))
                            world.RemoveComponent<ShapeComponent>(entity);
                    }
                    else
                    {
                        world.AddComponent(entity, crumble);
                    }
                }
            }
        }
    }
}
