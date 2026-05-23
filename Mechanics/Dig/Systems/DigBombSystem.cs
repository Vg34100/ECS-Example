using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Rendering.Components;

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

            foreach (var entity in world.Query<DigBombComponent, PositionComponent, ColliderComponent, ShapeComponent>())
            {
                var bomb = world.GetComponent<DigBombComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);

                SimulateBomb(ref bomb, ref position, collider, digWorld, deltaTime);
                bomb.Fuse -= deltaTime;
                if (bomb.Fuse > 0f)
                {
                    world.AddComponent(entity, bomb);
                    world.AddComponent(entity, position);
                    shape.Color = bomb.Fuse < 0.28f
                        ? Color.Lerp(new Color(32, 32, 32), new Color(255, 160, 80), 0.75f)
                        : (bomb.Fuse < 0.6f ? new Color(76, 48, 36) : new Color(32, 32, 32));
                    world.AddComponent(entity, shape);
                    continue;
                }

                Vector2 center = position.Value + new Vector2(2f, 2f);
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

            var explosion = world.CreateEntity();
            world.AddComponent(explosion, new PositionComponent(center.X, center.Y));
            world.AddComponent(explosion, new ExplosionComponent(center, duration: 0.32f, maxRadius: radius, color: new Color(255, 160, 80)));
            world.AddComponent(explosion, new ShapeComponent(ShapeComponent.ShapeType.Circle, new Color(255, 160, 80), new Vector2(8, 8)));
        }

        private static void SimulateBomb(ref DigBombComponent bomb, ref PositionComponent position, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            bomb.Velocity.Y = System.MathF.Min(bomb.Velocity.Y + (92f * deltaTime), 88f);

            bomb.Remainder.X += bomb.Velocity.X * deltaTime;
            int moveX = (int)System.MathF.Round(bomb.Remainder.X);
            if (moveX != 0)
            {
                bomb.Remainder.X -= moveX;
                int step = System.Math.Sign(moveX);
                while (moveX != 0)
                {
                    position.Value.X += step;
                    if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                    {
                        position.Value.X -= step;
                        bomb.Velocity.X *= -0.28f;
                        bomb.Remainder.X = 0f;
                        break;
                    }
                    moveX -= step;
                }
            }

            bomb.Remainder.Y += bomb.Velocity.Y * deltaTime;
            int moveY = (int)System.MathF.Round(bomb.Remainder.Y);
            if (moveY != 0)
            {
                bomb.Remainder.Y -= moveY;
                int step = System.Math.Sign(moveY);
                while (moveY != 0)
                {
                    position.Value.Y += step;
                    if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                    {
                        position.Value.Y -= step;
                        if (step > 0)
                            bomb.Velocity.X *= 0.82f;
                        bomb.Velocity.Y = step > 0 ? -System.MathF.Abs(bomb.Velocity.Y) * 0.18f : 0f;
                        bomb.Remainder.Y = 0f;
                        break;
                    }
                    moveY -= step;
                }
            }
        }
    }
}
