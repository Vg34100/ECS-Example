using System;
using ECS_Base.Mechanics.PixelTerrain.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Systems
{
    /// <summary>Moves <see cref="PixelProjectileComponent"/>s on a pixel grid (pure: the caller owns the entities).</summary>
    public static class PixelProjectiles
    {
        /// <summary>
        /// One step: gravity, then the move in steps of at most one pixel. Stops on the first solid pixel and returns
        /// true with <paramref name="hit"/> set (the projectile stays on the last free spot). Also true when it expires
        /// (<paramref name="hit"/> = its position).
        /// </summary>
        public static bool Step(ref PixelProjectileComponent p, IPixelSolidGrid grid, float deltaTime, out Point hit)
        {
            hit = Point.Zero;
            p.Age += deltaTime;
            p.Velocity.Y += p.Gravity * deltaTime;
            var move = p.Velocity * deltaTime;
            int steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(MathF.Abs(move.X), MathF.Abs(move.Y))));
            var step = move / steps;
            for (int i = 0; i < steps; i++)
            {
                var next = p.Position + step;
                int x = (int)MathF.Floor(next.X), y = (int)MathF.Floor(next.Y);
                if (grid != null && grid.IsSolid(x, y))
                {
                    hit = new Point(x, y);
                    return true;
                }
                p.Position = next;
            }
            if (p.Age >= p.Lifetime)
            {
                hit = new Point((int)p.Position.X, (int)p.Position.Y);
                return true;
            }
            return false;
        }
    }
}
