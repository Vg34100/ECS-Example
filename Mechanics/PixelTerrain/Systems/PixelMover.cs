using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Systems
{
    /// <summary>
    /// TowerFall/Celeste-style "actor" mover on a pixel grid. Float velocity, a sub-pixel remainder, whole-pixel moves
    /// one pixel at a time: it never tunnels (every pixel on the way is checked) and never moves into terrain (a move
    /// only happens if the target is free). On top: step-up over small bumps, snap-down on descents, head-bump corner
    /// correction, air step onto ledge lips, rounded hitbox corners and a gentle un-embed for terrain that appears
    /// inside the body. Positions are the hitbox's top-left pixel. No game types: adapt your world to <see cref="IPixelSolidGrid"/>.
    /// </summary>
    public static class PixelMover
    {
        public static bool Overlaps<TGrid>(in TGrid grid, Point at, in PixelHitbox box) where TGrid : struct, IPixelSolidGrid
        {
            for (int y = 0; y < box.Height; y++)
                for (int x = 0; x < box.Width; x++)
                    if (grid.IsSolid(at.X + x, at.Y + y) && box.Contains(x, y))
                        return true;
            return false;
        }

        /// <summary>How many solid pixels lie inside the hitbox at <paramref name="at"/>.</summary>
        public static int CountOverlap<TGrid>(in TGrid grid, Point at, in PixelHitbox box) where TGrid : struct, IPixelSolidGrid
        {
            int count = 0;
            for (int y = 0; y < box.Height; y++)
                for (int x = 0; x < box.Width; x++)
                    if (box.Contains(x, y) && grid.IsSolid(at.X + x, at.Y + y))
                        count++;
            return count;
        }

        public static bool IsGrounded<TGrid>(in TGrid grid, Point at, in PixelHitbox box) where TGrid : struct, IPixelSolidGrid
            => Overlaps(grid, new Point(at.X, at.Y + 1), box);

        /// <summary>
        /// Solid pixels in the column just beside the body (<paramref name="direction"/> -1 left, +1 right), counted
        /// over its middle rows (feet and head rows skipped, so a step or a speck is not a wall).
        /// </summary>
        public static int WallContact<TGrid>(in TGrid grid, Point at, in PixelHitbox box, int direction) where TGrid : struct, IPixelSolidGrid
        {
            int x = direction < 0 ? at.X - 1 : at.X + box.Width;
            int count = 0;
            for (int y = 2; y < box.Height - 3; y++)
                if (grid.IsSolid(x, at.Y + y)) count++;
            return count;
        }

        /// <summary>
        /// Moves by <paramref name="velocity"/> * <paramref name="deltaTime"/> (plus the stored remainder), X first,
        /// then Y. Zeroes the velocity component that hits something. <paramref name="wasGrounded"/> enables step-up
        /// and snap-down (pass false while jumping up).
        /// </summary>
        public static PixelMoveResult Move<TGrid>(in TGrid grid, ref Point at, ref Vector2 remainder, ref Vector2 velocity, in PixelHitbox box,
            in PixelMoveSettings settings, bool wasGrounded, float deltaTime) where TGrid : struct, IPixelSolidGrid
        {
            var result = new PixelMoveResult();
            var start = at;
            remainder += velocity * deltaTime;

            int moveX = (int)MathF.Round(remainder.X);
            if (moveX != 0)
            {
                remainder.X -= moveX;
                MoveX(grid, ref at, ref remainder, ref velocity, box, settings, wasGrounded, moveX, ref result);
            }

            int moveY = (int)MathF.Round(remainder.Y);
            if (moveY != 0)
            {
                remainder.Y -= moveY;
                MoveY(grid, ref at, ref remainder, ref velocity, box, settings, moveY, ref result);
            }

            // Walking down a slope or off a small step: stay on the ground instead of a string of tiny falls.
            if (wasGrounded && velocity.Y >= 0f && at.X != start.X && !result.Landed && !IsGrounded(grid, at, box))
            {
                for (int k = 1; k <= settings.SnapDown; k++)
                {
                    if (Overlaps(grid, new Point(at.X, at.Y + k), box))
                    {
                        at.Y += k - 1;
                        result.SnappedDown = k - 1;
                        remainder.Y = Math.Min(remainder.Y, 0f);
                        velocity.Y = 0f;
                        break;
                    }
                }
            }

            result.Grounded = IsGrounded(grid, at, box);
            result.Moved = new Point(at.X - start.X, at.Y - start.Y);
            return result;
        }

        private static void MoveX<TGrid>(in TGrid grid, ref Point at, ref Vector2 remainder, ref Vector2 velocity, in PixelHitbox box,
            in PixelMoveSettings settings, bool wasGrounded, int move, ref PixelMoveResult result) where TGrid : struct, IPixelSolidGrid
        {
            int step = Math.Sign(move);
            int maxUp = wasGrounded ? settings.StepUp
                : velocity.Y <= settings.AirStepMaxFallSpeed ? settings.AirStepUp : 0;
            while (move != 0)
            {
                var next = new Point(at.X + step, at.Y);
                if (!Overlaps(grid, next, box))
                {
                    at = next;
                }
                else
                {
                    int climbed = 0;
                    for (int k = 1; k <= maxUp; k++)
                    {
                        if (Overlaps(grid, new Point(at.X, at.Y - k), box)) break; // no room to rise
                        if (!Overlaps(grid, new Point(at.X + step, at.Y - k), box)) { climbed = k; break; }
                    }
                    if (climbed == 0)
                    {
                        result.HitWall = true;
                        velocity.X = 0f;
                        remainder.X = 0f;
                        return;
                    }
                    at = new Point(at.X + step, at.Y - climbed);
                    result.SteppedUp += climbed;
                    if (velocity.Y > 0f) velocity.Y = 0f;
                }
                move -= step;
            }
        }

        private static void MoveY<TGrid>(in TGrid grid, ref Point at, ref Vector2 remainder, ref Vector2 velocity, in PixelHitbox box,
            in PixelMoveSettings settings, int move, ref PixelMoveResult result) where TGrid : struct, IPixelSolidGrid
        {
            int step = Math.Sign(move);
            while (move != 0)
            {
                var next = new Point(at.X, at.Y + step);
                if (!Overlaps(grid, next, box))
                {
                    at = next;
                    move -= step;
                    continue;
                }

                if (step < 0 && TryCornerCorrect(grid, ref at, box, settings.CornerCorrection, velocity.X, ref result))
                {
                    move -= step;
                    continue;
                }

                if (step > 0) result.Landed = true;
                else result.HitCeiling = true;
                velocity.Y = 0f;
                remainder.Y = 0f;
                return;
            }
        }

        /// <summary>Head bump: slide sideways (up to <paramref name="maxShift"/> px, along the motion first, nearest first) if that clears the way up.</summary>
        private static bool TryCornerCorrect<TGrid>(in TGrid grid, ref Point at, in PixelHitbox box, int maxShift, float velocityX, ref PixelMoveResult result) where TGrid : struct, IPixelSolidGrid
        {
            int preferred = velocityX > 1f ? 1 : velocityX < -1f ? -1 : 0;
            for (int d = 1; d <= maxShift; d++)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    int dir = pass == 0 ? (preferred != 0 ? preferred : -1) : (preferred != 0 ? -preferred : 1);
                    // Moving against the motion only when standing still sideways: never shove a runner backwards.
                    if (preferred != 0 && dir != preferred) continue;
                    bool pathFree = true;
                    for (int s = 1; s <= d && pathFree; s++)
                        pathFree = !Overlaps(grid, new Point(at.X + dir * s, at.Y), box);
                    if (!pathFree) continue;
                    var up = new Point(at.X + dir * d, at.Y - 1);
                    if (Overlaps(grid, up, box)) continue;
                    at = up;
                    result.CornerCorrected += d;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// If the body overlaps terrain, finds the nearest free position within <paramref name="searchRadius"/> px
        /// (ties: up first, then sideways, then down) and moves toward it by at most <paramref name="maxStep"/> px per
        /// axis, so a collapse pushes you out over a few frames instead of teleporting you. Returns false if the body
        /// is not embedded; <paramref name="buried"/> is true when no free spot is in range (the caller decides what
        /// to do, e.g. clear the cells).
        /// </summary>
        public static bool Unembed<TGrid>(in TGrid grid, ref Point at, in PixelHitbox box, int searchRadius, int maxStep, out bool buried) where TGrid : struct, IPixelSolidGrid
        {
            buried = false;
            if (!Overlaps(grid, at, box)) return false;
            foreach (var offset in OffsetsByDistance(searchRadius))
            {
                if (Overlaps(grid, new Point(at.X + offset.X, at.Y + offset.Y), box)) continue;
                at = new Point(at.X + Math.Clamp(offset.X, -maxStep, maxStep), at.Y + Math.Clamp(offset.Y, -maxStep, maxStep));
                return true;
            }
            buried = true;
            return true;
        }

        private static readonly Dictionary<int, Point[]> OffsetCache = new Dictionary<int, Point[]>();
        private static readonly object OffsetLock = new object();

        /// <summary>Offsets within <paramref name="radius"/> (excluding zero) sorted by distance, then up, sideways, down.</summary>
        public static Point[] OffsetsByDistance(int radius)
        {
            lock (OffsetLock)
            {
                if (OffsetCache.TryGetValue(radius, out var cached)) return cached;
                var list = new List<Point>();
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                        if ((x != 0 || y != 0) && x * x + y * y <= radius * radius) list.Add(new Point(x, y));
                list.Sort((a, b) =>
                {
                    int da = a.X * a.X + a.Y * a.Y, db = b.X * b.X + b.Y * b.Y;
                    if (da != db) return da.CompareTo(db);
                    int ra = a.Y < 0 ? 0 : a.Y == 0 ? 1 : 2, rb = b.Y < 0 ? 0 : b.Y == 0 ? 1 : 2;
                    if (ra != rb) return ra.CompareTo(rb);
                    return a.X.CompareTo(b.X);
                });
                var array = list.ToArray();
                OffsetCache[radius] = array;
                return array;
            }
        }
    }
}
