using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Data
{
    /// <summary>
    /// Obstacle-aware steering for top-down agents: line-of-sight checks against static walls,
    /// a corner visibility graph (all-pairs shortest paths) for routing around them, and
    /// wall/bounds avoidance so agents slide along walls instead of sticking.
    /// Built once per wall layout by <see cref="Systems.NavigationFieldSystem"/>.
    /// </summary>
    public sealed class NavigationField
    {
        private const float CornerClearance = 54f;
        private const float CornerSafetyMargin = 6f;

        private int _layoutHash;
        private bool _built;
        private List<Vector2> _corners = new();
        private float[,] _graphDistance = new float[0, 0];

        public List<Rectangle> Walls { get; private set; } = new();
        /// <summary>Local-avoidance obstacles (<see cref="Components.NavigationObstacleComponent"/>): steered round, never routed or sight-blocking.</summary>
        public List<Rectangle> Obstacles { get; private set; } = new();
        public Rectangle Bounds { get; private set; }
        public IReadOnlyList<Vector2> Corners => _corners;

        /// <summary>Replaces the wall layout; the graph is rebuilt only when the layout actually changed.</summary>
        public void SetLayout(List<Rectangle> walls, Rectangle bounds)
        {
            int hash = walls.Count;
            for (int i = 0; i < walls.Count; i++)
            {
                var w = walls[i];
                hash = HashCode.Combine(hash, w.X, w.Y, w.Width, w.Height);
            }
            hash = HashCode.Combine(hash, bounds.X, bounds.Y, bounds.Width, bounds.Height);

            Walls = walls;
            Bounds = bounds;
            if (_built && hash == _layoutHash) return;
            _built = true;
            _layoutHash = hash;
            _corners = BuildCorners(walls, bounds);
            _graphDistance = BuildVisibilityGraph(_corners, walls);
        }

        /// <summary>Replaces the local-avoidance obstacles (cheap: no graph rebuild).</summary>
        public void SetObstacles(List<Rectangle> obstacles) => Obstacles = obstacles ?? new List<Rectangle>();

        public bool HasLineOfSight(Vector2 from, Vector2 to) => HasLineOfSight(from, to, Walls);

        /// <summary>
        /// Direction to move from <paramref name="position"/> toward <paramref name="target"/>:
        /// straight when visible, otherwise via the corner that gives the shortest route.
        /// Zero when already at the target.
        /// </summary>
        public Vector2 SteerToward(Vector2 position, Vector2 target, Vector2 currentVelocity, float bodyRadius)
        {
            Vector2 toTarget = target - position;
            if (toTarget.LengthSquared() < 0.000001f) return Vector2.Zero;
            Vector2 waypoint = NextWaypoint(position, target, currentVelocity);
            Vector2 toWaypoint = waypoint - position;
            Vector2 chosenDir = toWaypoint.LengthSquared() > 0.000001f ? Vector2.Normalize(toWaypoint) : Vector2.Normalize(toTarget);
            return AvoidWalls(position, chosenDir, bodyRadius, target);
        }

        /// <summary>
        /// Where to walk next on the way to <paramref name="target"/>: the target itself when it is in sight, otherwise
        /// the route corner that gives the shortest total route (with a small preference for the current heading).
        /// Agents that cache it can re-plan a few times a second instead of every frame.
        /// </summary>
        public Vector2 NextWaypoint(Vector2 position, Vector2 target, Vector2 currentVelocity)
        {
            Vector2 toTarget = target - position;
            float distToTarget = toTarget.Length();
            if (distToTarget < 0.001f) return target;
            Vector2 directDir = toTarget / distToTarget;

            if (HasLineOfSight(position, target, Walls)) return target;
            if (_corners.Count == 0 || _graphDistance.GetLength(0) != _corners.Count) return target;

            int n = _corners.Count;

            // Corners the target can see directly.
            Span<bool> targetVisible = n <= 512 ? stackalloc bool[n] : new bool[n];
            int targetVisibleCount = 0;
            for (int j = 0; j < n; j++)
            {
                targetVisible[j] = HasLineOfSight(_corners[j], target, Walls);
                if (targetVisible[j]) targetVisibleCount++;
            }

            // Among corners visible from here, pick the shortest total route to the target.
            Vector2 currentDir = currentVelocity.LengthSquared() > 1f ? Vector2.Normalize(currentVelocity) : directDir;
            int bestCornerIndex = -1;
            float bestTotalDist = float.MaxValue;

            for (int i = 0; i < n; i++)
            {
                if (!HasLineOfSight(position, _corners[i], Walls))
                    continue;

                float distToCornerI = Vector2.Distance(position, _corners[i]);
                float bestDistIToTarget = float.MaxValue;

                if (targetVisible[i])
                {
                    bestDistIToTarget = Vector2.Distance(_corners[i], target);
                }
                else
                {
                    // When the target sees no corner at all, fall back to any reachable corner.
                    bool requireTargetVisible = targetVisibleCount > 0;
                    for (int j = 0; j < n; j++)
                    {
                        if (requireTargetVisible && !targetVisible[j]) continue;
                        float dGraph = _graphDistance[i, j];
                        if (float.IsInfinity(dGraph)) continue;
                        float dTotal = dGraph + Vector2.Distance(_corners[j], target);
                        if (dTotal < bestDistIToTarget)
                            bestDistIToTarget = dTotal;
                    }
                }

                if (bestDistIToTarget < float.MaxValue)
                {
                    float totalPath = distToCornerI + bestDistIToTarget;

                    // Hysteresis: prefer corners in the current heading so agents don't flip-flop between symmetric routes.
                    Vector2 toCornerDir = (_corners[i] - position) / MathF.Max(0.001f, distToCornerI);
                    totalPath -= Vector2.Dot(currentDir, toCornerDir) * 30f;

                    if (totalPath < bestTotalDist)
                    {
                        bestTotalDist = totalPath;
                        bestCornerIndex = i;
                    }
                }
            }

            return bestCornerIndex >= 0 ? _corners[bestCornerIndex] : target;
        }

        /// <summary>Bends <paramref name="direction"/> along any wall or obstacle the agent is touching and keeps it inside the bounds.</summary>
        public Vector2 AvoidWalls(Vector2 position, Vector2 direction, float bodyRadius, Vector2 target)
        {
            if (direction.LengthSquared() < 0.001f) return direction;
            Vector2 result = direction;

            float touchDist = bodyRadius + 8f;
            int wallCount = Walls.Count;
            for (int i = 0; i < wallCount + Obstacles.Count; i++)
            {
                var wall = i < wallCount ? Walls[i] : Obstacles[i - wallCount];
                float nearX = MathHelper.Clamp(position.X, wall.Left, wall.Right);
                float nearY = MathHelper.Clamp(position.Y, wall.Top, wall.Bottom);
                Vector2 diff = position - new Vector2(nearX, nearY);
                float distSq = diff.LengthSquared();

                if (distSq < touchDist * touchDist && distSq > 0.0001f)
                {
                    float dist = MathF.Sqrt(distSq);
                    Vector2 normal = diff / dist;

                    if (position.X >= wall.Left && position.X <= wall.Right && position.Y >= wall.Top && position.Y <= wall.Bottom)
                    {
                        float dLeft = position.X - wall.Left;
                        float dRight = wall.Right - position.X;
                        float dTop = position.Y - wall.Top;
                        float dBottom = wall.Bottom - position.Y;
                        float minD = MathF.Min(MathF.Min(dLeft, dRight), MathF.Min(dTop, dBottom));
                        if (minD == dLeft) normal = -Vector2.UnitX;
                        else if (minD == dRight) normal = Vector2.UnitX;
                        else if (minD == dTop) normal = -Vector2.UnitY;
                        else normal = Vector2.UnitY;
                    }

                    float dot = Vector2.Dot(result, normal);
                    if (dot < 0f)
                    {
                        Vector2 tangent = result - normal * dot;
                        if (tangent.LengthSquared() < 0.01f)
                        {
                            Vector2 wallTangent = new Vector2(-normal.Y, normal.X);
                            if (Vector2.Dot(wallTangent, target - position) < 0f) wallTangent = -wallTangent;
                            tangent = wallTangent;
                        }
                        else
                        {
                            tangent = Vector2.Normalize(tangent);
                        }

                        result = Vector2.Normalize(tangent + normal * 0.35f);
                    }
                }
            }

            float margin = bodyRadius + 6f;
            if (position.X < Bounds.Left + margin && result.X < 0f) result.X = 0.4f;
            if (position.X > Bounds.Right - margin && result.X > 0f) result.X = -0.4f;
            if (position.Y < Bounds.Top + margin && result.Y < 0f) result.Y = 0.4f;
            if (position.Y > Bounds.Bottom - margin && result.Y > 0f) result.Y = -0.4f;

            if (result.LengthSquared() > 0.001f)
                result.Normalize();

            return result;
        }

        /// <summary>
        /// Free space around <paramref name="point"/>: the distance to the nearest wall or to the bounds edge (0 inside a wall
        /// or outside the bounds). Used to keep chosen standing spots off walls.
        /// </summary>
        public float ClearanceAt(Vector2 point)
        {
            float best = float.MaxValue;
            if (Bounds.Width > 0 && Bounds.Height > 0)
            {
                if (point.X < Bounds.Left || point.X > Bounds.Right || point.Y < Bounds.Top || point.Y > Bounds.Bottom) return 0f;
                best = MathF.Min(MathF.Min(point.X - Bounds.Left, Bounds.Right - point.X), MathF.Min(point.Y - Bounds.Top, Bounds.Bottom - point.Y));
            }
            for (int i = 0; i < Walls.Count; i++)
            {
                var wall = Walls[i];
                float dx = MathF.Max(MathF.Max(wall.Left - point.X, 0f), point.X - wall.Right);
                float dy = MathF.Max(MathF.Max(wall.Top - point.Y, 0f), point.Y - wall.Bottom);
                float d = MathF.Sqrt(dx * dx + dy * dy);
                if (d < best) best = d;
                if (best <= 0f) return 0f;
            }
            return best;
        }

        public static bool HasLineOfSight(Vector2 p0, Vector2 p1, List<Rectangle> walls)
        {
            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;
            if (dx * dx + dy * dy < 1f) return true;

            for (int i = 0; i < walls.Count; i++)
            {
                if (SegmentIntersectsBox(p0, p1, walls[i], 0.5f))
                    return false;
            }
            return true;
        }

        private static bool SegmentIntersectsBox(Vector2 p0, Vector2 p1, Rectangle rect, float inflation)
        {
            float minX = rect.Left - inflation;
            float maxX = rect.Right + inflation;
            float minY = rect.Top - inflation;
            float maxY = rect.Bottom + inflation;

            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;

            float tMin = 0f;
            float tMax = 1f;

            if (MathF.Abs(dx) < 1e-6f)
            {
                if (p0.X < minX || p0.X > maxX) return false;
            }
            else
            {
                float invDx = 1f / dx;
                float t1 = (minX - p0.X) * invDx;
                float t2 = (maxX - p0.X) * invDx;
                if (t1 > t2) (t1, t2) = (t2, t1);
                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) return false;
            }

            if (MathF.Abs(dy) < 1e-6f)
            {
                if (p0.Y < minY || p0.Y > maxY) return false;
            }
            else
            {
                float invDy = 1f / dy;
                float t1 = (minY - p0.Y) * invDy;
                float t2 = (maxY - p0.Y) * invDy;
                if (t1 > t2) (t1, t2) = (t2, t1);
                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) return false;
            }

            return !(tMax < 0.01f || tMin > 0.99f);
        }

        private static List<Vector2> BuildCorners(List<Rectangle> walls, Rectangle bounds)
        {
            var corners = new List<Vector2>();

            for (int i = 0; i < walls.Count; i++)
            {
                var w = walls[i];

                // Skip full-span perimeter walls.
                if (w.Width >= bounds.Width - 10 && (w.Top <= bounds.Top + 4 || w.Bottom >= bounds.Bottom - 4)) continue;
                if (w.Height >= bounds.Height - 10 && (w.Left <= bounds.Left + 4 || w.Right >= bounds.Right - 4)) continue;

                Vector2[] candidates =
                {
                    new Vector2(w.Left - CornerClearance, w.Top - CornerClearance),
                    new Vector2(w.Right + CornerClearance, w.Top - CornerClearance),
                    new Vector2(w.Right + CornerClearance, w.Bottom + CornerClearance),
                    new Vector2(w.Left - CornerClearance, w.Bottom + CornerClearance)
                };

                for (int c = 0; c < 4; c++)
                {
                    var p = candidates[c];
                    if (p.X < bounds.Left + 18f || p.X > bounds.Right - 18f ||
                        p.Y < bounds.Top + 18f || p.Y > bounds.Bottom - 18f)
                        continue;

                    bool insideSolid = false;
                    for (int j = 0; j < walls.Count; j++)
                    {
                        var other = walls[j];
                        if (p.X >= other.Left - CornerSafetyMargin && p.X <= other.Right + CornerSafetyMargin &&
                            p.Y >= other.Top - CornerSafetyMargin && p.Y <= other.Bottom + CornerSafetyMargin)
                        {
                            insideSolid = true;
                            break;
                        }
                    }

                    if (!insideSolid && !corners.Contains(p))
                        corners.Add(p);
                }
            }

            return corners;
        }

        private static float[,] BuildVisibilityGraph(List<Vector2> corners, List<Rectangle> walls)
        {
            int n = corners.Count;
            float[,] dist = new float[n, n];

            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    dist[i, j] = i == j ? 0f : float.PositiveInfinity;

            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (HasLineOfSight(corners[i], corners[j], walls))
                    {
                        float d = Vector2.Distance(corners[i], corners[j]);
                        dist[i, j] = d;
                        dist[j, i] = d;
                    }
                }
            }

            // Floyd-Warshall all-pairs shortest paths.
            for (int k = 0; k < n; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    float dik = dist[i, k];
                    if (float.IsInfinity(dik)) continue;
                    for (int j = 0; j < n; j++)
                    {
                        float dkj = dist[k, j];
                        if (float.IsInfinity(dkj)) continue;
                        if (dik + dkj < dist[i, j]) dist[i, j] = dik + dkj;
                    }
                }
            }

            return dist;
        }
    }
}
