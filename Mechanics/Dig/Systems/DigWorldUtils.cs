using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public static class DigWorldUtils
    {
        public static bool TryGetWorld(World world, out Entity worldEntity, out DigWorldComponent digWorld)
        {
            foreach (var entity in world.Query<DigWorldComponent>())
            {
                worldEntity = entity;
                digWorld = world.GetComponent<DigWorldComponent>(entity);
                return true;
            }

            worldEntity = null;
            digWorld = default;
            return false;
        }

        public static bool TryGetRun(World world, out Entity entity, out DigRunComponent run)
        {
            foreach (var e in world.Query<DigRunComponent>())
            {
                entity = e;
                run = world.GetComponent<DigRunComponent>(e);
                return true;
            }
            entity = null;
            run = default;
            return false;
        }

        public static DigCellType GetCell(in DigWorldComponent world, int x, int y)
        {
            if (x < 0 || y < 0 || x >= world.Width || y >= world.Height)
                return DigCellType.Stone;
            return (DigCellType)world.Cells[world.Index(x, y)];
        }

        public static void SetCell(ref DigWorldComponent world, int x, int y, DigCellType value)
        {
            if (x < 0 || y < 0 || x >= world.Width || y >= world.Height)
                return;

            int index = world.Index(x, y);
            if (world.Cells[index] == (byte)value)
                return;

            world.Cells[index] = (byte)value;
            if (world.CellDamage != null) world.CellDamage[index] = 0; // a new cell starts uncracked
            world.MarkChunkDirty(x, y);
            world.MarkSettle(x, y);
        }

        public static bool IsSolid(in DigWorldComponent world, int x, int y)
        {
            return GetCell(world, x, y) != DigCellType.Empty;
        }

        public static bool IsStoneLike(DigCellType cell)
        {
            return cell == DigCellType.Rock ||
                   cell == DigCellType.Stone ||
                   cell == DigCellType.Andesite ||
                   cell == DigCellType.Diorite ||
                   cell == DigCellType.Granite;
        }

        public static bool CollidesWithTerrain(in DigWorldComponent world, Rectangle bounds)
        {
            return CollidesWithTerrain(world, bounds, ignoreLooseDebris: false);
        }

        public static bool CollidesWithTerrain(in DigWorldComponent world, Rectangle bounds, bool ignoreLooseDebris)
        {
            int left = bounds.Left;
            int right = bounds.Right - 1;
            int top = bounds.Top;
            int bottom = bounds.Bottom - 1;

            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    if (IsSolid(world, x, y) && !(ignoreLooseDebris && IsLooseDebrisCell(world, x, y)))
                        return true;
                }
            }

            return false;
        }

        public static bool TryFindNearestFreeSpot(in DigWorldComponent world, Rectangle bounds, int maxRadius, out Point freeOffset)
        {
            return TryFindNearestFreeSpot(world, bounds, maxRadius, ignoreLooseDebris: false, out freeOffset);
        }

        public static bool TryFindNearestFreeSpot(in DigWorldComponent world, Rectangle bounds, int maxRadius, bool ignoreLooseDebris, out Point freeOffset)
        {
            for (int radius = 1; radius <= maxRadius; radius++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        var shifted = bounds;
                        shifted.Offset(x, y);
                        if (!CollidesWithTerrain(world, shifted, ignoreLooseDebris))
                        {
                            freeOffset = new Point(x, y);
                            return true;
                        }
                    }
                }
            }

            freeOffset = Point.Zero;
            return false;
        }

        public static bool IsLooseDebrisCell(in DigWorldComponent world, int x, int y)
        {
            DigCellType cell = GetCell(world, x, y);
            if (cell == DigCellType.Empty || cell == DigCellType.Bedrock)
                return false;

            var cluster = new List<Point>();
            var queue = new Queue<Point>();
            var visited = new HashSet<Point>();
            var start = new Point(x, y);
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                var point = queue.Dequeue();
                cluster.Add(point);
                if (cluster.Count > 6)
                    return false;

                foreach (var neighbor in GetFourNeighbors(point))
                {
                    if (visited.Contains(neighbor))
                        continue;

                    if (GetCell(world, neighbor.X, neighbor.Y) != cell)
                        continue;

                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }

            foreach (var point in cluster)
            {
                var below = new Point(point.X, point.Y + 1);
                DigCellType belowCell = GetCell(world, below.X, below.Y);
                if (belowCell != DigCellType.Empty && !visited.Contains(below))
                    return false;
            }

            return true;
        }

        private static IEnumerable<Point> GetFourNeighbors(Point point)
        {
            yield return new Point(point.X + 1, point.Y);
            yield return new Point(point.X - 1, point.Y);
            yield return new Point(point.X, point.Y + 1);
            yield return new Point(point.X, point.Y - 1);
        }

        public static bool TryRaycastSolid(in DigWorldComponent world, Vector2 origin, Vector2 direction, float maxDistance, out Point hit)
        {
            hit = Point.Zero;
            if (direction.LengthSquared() < 0.0001f)
                return false;

            direction.Normalize();
            for (float d = 1f; d <= maxDistance; d += 1f)
            {
                int x = (int)MathF.Round(origin.X + direction.X * d);
                int y = (int)MathF.Round(origin.Y + direction.Y * d);
                if (IsSolid(world, x, y))
                {
                    hit = new Point(x, y);
                    return true;
                }
            }

            return false;
        }

        public static Rectangle GetBounds(PositionComponent position, ColliderComponent collider)
        {
            return new Rectangle(
                (int)MathF.Floor(position.Value.X + collider.Bounds.X),
                (int)MathF.Floor(position.Value.Y + collider.Bounds.Y),
                collider.Bounds.Width,
                collider.Bounds.Height);
        }
    }
}
