using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.Hike.Data
{
    public class FeatherPickupSystem
    {
        private readonly List<Entity> _collectedFeathers = new List<Entity>();

        public void Update(World world, float deltaTime)
        {
            _collectedFeathers.Clear();

            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, ColliderComponent, StaminaComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos) ||
                    !world.TryGetComponent<ColliderComponent>(playerEntity, out var playerCol) ||
                    !world.TryGetComponent<StaminaComponent>(playerEntity, out var stamina))
                    continue;

                Rectangle playerBounds = new Rectangle(
                    (int)playerPos.Value.X,
                    (int)playerPos.Value.Y,
                    playerCol.Bounds.Width,
                    playerCol.Bounds.Height
                );

                foreach (var featherEntity in world.Query<CollectibleComponent, PositionComponent, ColliderComponent>())
                {
                    if (!world.TryGetComponent<PositionComponent>(featherEntity, out var featherPos) ||
                        !world.TryGetComponent<ColliderComponent>(featherEntity, out var featherCol))
                        continue;

                    Rectangle featherBounds = new Rectangle(
                        (int)featherPos.Value.X,
                        (int)featherPos.Value.Y,
                        featherCol.Bounds.Width,
                        featherCol.Bounds.Height
                    );

                    if (playerBounds.Intersects(featherBounds))
                    {
                        // Permanently add a Golden Feather stamina socket
                        stamina.SegmentCount++;
                        stamina.CurrentStamina += stamina.StaminaPerSegment;
                        world.AddComponent(playerEntity, stamina);

                        _collectedFeathers.Add(featherEntity);
                    }
                }
            }

            foreach (var feather in _collectedFeathers)
            {
                world.RemoveEntity(feather);
            }
        }
    }
}
