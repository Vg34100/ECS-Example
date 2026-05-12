using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigBombSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            bool terrainChanged = false;
            var bombsToRemove = new List<Entity>();
            var batsToRemove = new List<Entity>();

            foreach (var entity in world.Query<DigBombComponent, PositionComponent>())
            {
                var bomb = world.GetComponent<DigBombComponent>(entity);
                bomb.Fuse -= deltaTime;
                if (bomb.Fuse > 0f)
                {
                    world.AddComponent(entity, bomb);
                    continue;
                }

                var pos = world.GetComponent<PositionComponent>(entity);
                Vector2 center = pos.Value + new Vector2(2f, 2f);
                Explode(ref digWorld, center, bomb.Radius, world, batsToRemove);
                terrainChanged = true;
                bombsToRemove.Add(entity);
            }

            foreach (var bat in batsToRemove)
                world.RemoveEntity(bat);
            foreach (var bomb in bombsToRemove)
                world.RemoveEntity(bomb);

            if (terrainChanged)
                world.AddComponent(worldEntity, digWorld);
        }

        private static void Explode(ref DigWorldComponent digWorld, Vector2 center, int radius, World world, List<Entity> batsToRemove)
        {
            int cx = (int)center.X;
            int cy = (int)center.Y;
            int radiusSq = radius * radius;

            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>())
            {
                var pos = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var bounds = DigWorldUtils.GetBounds(pos, collider);
                if (Vector2.DistanceSquared(new Vector2(bounds.Center.X, bounds.Center.Y), center) <= radiusSq)
                {
                    world.RemoveEntity(entity);
                }
            }

            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx;
                    int dy = y - cy;
                    if ((dx * dx) + (dy * dy) > radiusSq)
                        continue;

                    DigCellType cell = DigWorldUtils.GetCell(digWorld, x, y);
                    if (cell == DigCellType.Empty || cell == DigCellType.Bedrock)
                        continue;
                    DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                }
            }

            foreach (var bat in world.Query<DigBatComponent, PositionComponent, ColliderComponent>())
            {
                var batPos = world.GetComponent<PositionComponent>(bat);
                var batCollider = world.GetComponent<ColliderComponent>(bat);
                var batBounds = DigWorldUtils.GetBounds(batPos, batCollider);
                Vector2 batCenter = new Vector2(batBounds.Center.X, batBounds.Center.Y);
                if (Vector2.DistanceSquared(batCenter, center) <= radiusSq)
                    batsToRemove.Add(bat);
            }
        }
    }
}
