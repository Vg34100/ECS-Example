using System;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Systems
{
    /// <summary>What happened during one <see cref="PixelSlideMover.Move{TGrid}"/> call.</summary>
    public struct PixelSlideResult
    {
        public bool HitX;
        public bool HitY;
        /// <summary>Pixels the body was nudged sideways around a corner this call.</summary>
        public int Nudged;
        public Point Moved;
    }

    /// <summary>
    /// Top-down sibling of <see cref="PixelMover"/> (no gravity): whole-pixel moves one pixel at a time over an
    /// <see cref="IPixelSolidGrid"/>, X then Y, never tunnelling and never entering terrain. Walking into a wall edge
    /// that a sideways nudge of up to <c>cornerNudge</c> pixels would clear slides the body around the corner instead
    /// of stopping it (on every side: the classic "slip into a one-tile doorway" feel). Positions are the hitbox's
    /// top-left pixel. No game types.
    /// </summary>
    public static class PixelSlideMover
    {
        public static PixelSlideResult Move<TGrid>(in TGrid grid, ref Point at, ref Vector2 remainder, ref Vector2 velocity,
            in PixelHitbox box, int cornerNudge, float deltaTime) where TGrid : struct, IPixelSolidGrid
        {
            var result = new PixelSlideResult();
            remainder += velocity * deltaTime;
            int moveX = (int)MathF.Round(remainder.X);
            int moveY = (int)MathF.Round(remainder.Y);
            remainder.X -= moveX;
            remainder.Y -= moveY;
            var start = at;

            if (moveX != 0 && !Step(grid, ref at, box, moveX, horizontal: true, cornerNudge, velocity.Y, ref result.Nudged))
            {
                result.HitX = true;
                velocity.X = 0f;
                remainder.X = 0f;
            }
            if (moveY != 0 && !Step(grid, ref at, box, moveY, horizontal: false, cornerNudge, velocity.X, ref result.Nudged))
            {
                result.HitY = true;
                velocity.Y = 0f;
                remainder.Y = 0f;
            }
            result.Moved = new Point(at.X - start.X, at.Y - start.Y);
            return result;
        }

        /// <summary>Moves <paramref name="amount"/> pixels along one axis. False if it was stopped before the end.</summary>
        private static bool Step<TGrid>(in TGrid grid, ref Point at, in PixelHitbox box, int amount, bool horizontal, int cornerNudge,
            float crossVelocity, ref int nudged) where TGrid : struct, IPixelSolidGrid
        {
            int sign = Math.Sign(amount);
            for (int i = 0; i < Math.Abs(amount); i++)
            {
                var next = horizontal ? new Point(at.X + sign, at.Y) : new Point(at.X, at.Y + sign);
                if (!PixelMover.Overlaps(grid, next, box)) { at = next; continue; }
                // Blocked: try a corner slide (only when not already steering along the other axis, so a diagonal
                // push into a wall still slides along it the normal way).
                if (cornerNudge > 0 && MathF.Abs(crossVelocity) < 1f && TryNudge(grid, ref at, box, sign, horizontal, cornerNudge))
                {
                    nudged++;
                    continue;
                }
                return false;
            }
            return true;
        }

        /// <summary>Looks for the smallest sideways shift (up to <paramref name="maxNudge"/>) after which the forward pixel is free,
        /// and takes one pixel of it (the next frames keep nudging until the corner is cleared).</summary>
        private static bool TryNudge<TGrid>(in TGrid grid, ref Point at, in PixelHitbox box, int sign, bool horizontal, int maxNudge)
            where TGrid : struct, IPixelSolidGrid
        {
            for (int n = 1; n <= maxNudge; n++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var shifted = horizontal ? new Point(at.X, at.Y + side * n) : new Point(at.X + side * n, at.Y);
                    var forward = horizontal ? new Point(shifted.X + sign, shifted.Y) : new Point(shifted.X, shifted.Y + sign);
                    if (PixelMover.Overlaps(grid, forward, box)) continue;
                    // The path to the shifted spot must be free too.
                    var oneStep = horizontal ? new Point(at.X, at.Y + side) : new Point(at.X + side, at.Y);
                    if (PixelMover.Overlaps(grid, oneStep, box)) continue;
                    at = oneStep;
                    return true;
                }
            }
            return false;
        }
    }
}
