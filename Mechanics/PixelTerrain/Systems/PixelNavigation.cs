using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Systems
{
    /// <summary>
    /// One walker's route state (keep it inside the owner's component; the field and route are reused objects).
    /// Create with <see cref="Create"/>.
    /// </summary>
    public struct PixelNavAgent
    {
        public PixelNavField Field;
        /// <summary>Scratch field flooded from a threat when fleeing (made on first use).</summary>
        public PixelNavField ThreatField;
        public List<Point> Route;
        public int RouteIndex;
        /// <summary>Seconds until the next rebuild (also forced when stuck or when the goal kind changes).</summary>
        public float RepathTimer;
        public Vector2 Remainder;
        public float FallSpeed;
        public float StuckTimer;
        public Vector2 LastPosition;
        public bool Supported;
        /// <summary>Route length in px when it was last built (0 = there / none).</summary>
        public int RouteLength;
        public bool HasRoute;

        public static PixelNavAgent Create() => new PixelNavAgent { Field = new PixelNavField(), Route = new List<Point>() };

        public readonly bool IsReady => Field != null && Route != null;
    }

    /// <summary>
    /// Follows a <see cref="PixelNavField"/> route with simple pixel physics (generic, no game types): while standing
    /// or clinging (<see cref="PixelNavRules.ClimbWalls"/>) the body walks / climbs straight at the next route node;
    /// with nothing under or beside it, it falls (and drifts toward the node). Moves one pixel at a time against the
    /// grid, stepping over 2 px bumps. The owner decides the goal; <see cref="Repath{TGrid}"/> rebuilds the route.
    /// </summary>
    public static class PixelNavigation
    {
        public const float StuckSeconds = 0.5f;

        /// <summary>Rebuilds the route toward <paramref name="goalCenter"/> (or away from <paramref name="fleeFrom"/>). Returns whether a route exists.</summary>
        public static bool Repath<TGrid>(in TGrid grid, ref PixelNavAgent agent, Point topLeft, in PixelNavRules rules, Vector2? goalCenter, Vector2? fleeFrom, float avoidRadius, float maxMiss, float repathSeconds) where TGrid : struct, IPixelSolidGrid =>
            Repath(grid, ref agent, topLeft, rules, goalCenter, fleeFrom, avoidRadius, maxMiss, repathSeconds, null, default);

        /// <summary>
        /// As above; when fleeing with <paramref name="threatRules"/> (how the threat moves, body top-left at
        /// <paramref name="threatTopLeft"/>), the escape is chosen by who gets there first (PixelNavField.TryFleeFrom).
        /// </summary>
        public static bool Repath<TGrid>(in TGrid grid, ref PixelNavAgent agent, Point topLeft, in PixelNavRules rules, Vector2? goalCenter, Vector2? fleeFrom, float avoidRadius, float maxMiss, float repathSeconds, PixelNavRules? threatRules, Point threatTopLeft, int threatReachUp = 0) where TGrid : struct, IPixelSolidGrid
        {
            if (!agent.IsReady) agent = Create(agent);
            agent.RepathTimer = repathSeconds;
            agent.RouteIndex = 0;
            agent.HasRoute = false;
            agent.RouteLength = 0;
            agent.Route.Clear();
            if (!agent.Field.Build(grid, topLeft, rules, fleeFrom, fleeFrom.HasValue ? avoidRadius : 0f)) return false;
            PixelNavField threatField = null;
            if (fleeFrom.HasValue && threatRules.HasValue)
            {
                threatField = agent.ThreatField ??= new PixelNavField();
                if (!threatField.Build(grid, threatTopLeft, threatRules.Value)) threatField = null;
            }
            bool ok = fleeFrom.HasValue ? agent.Field.TryFleeFrom(fleeFrom.Value, agent.Route, threatField, 400f, threatReachUp) : goalCenter.HasValue && agent.Field.TryRouteTo(goalCenter.Value, maxMiss, agent.Route);
            agent.HasRoute = ok;
            agent.RouteLength = agent.Route.Count * rules.Node;
            return ok;
        }

        private static PixelNavAgent Create(PixelNavAgent old)
        {
            var fresh = PixelNavAgent.Create();
            fresh.Remainder = old.Remainder;
            fresh.FallSpeed = old.FallSpeed;
            return fresh;
        }

        public static bool Overlaps<TGrid>(in TGrid grid, int x, int y, int w, int h) where TGrid : struct, IPixelSolidGrid
        {
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                    if (grid.IsSolid(xx, yy)) return true;
            return false;
        }

        /// <summary>Standing on something, or (climbers) touching a wall within reach.</summary>
        public static bool IsSupported<TGrid>(in TGrid grid, Point at, in PixelNavRules rules) where TGrid : struct, IPixelSolidGrid
        {
            if (Overlaps(grid, at.X, at.Y + rules.BodyHeight, rules.BodyWidth, 1)) return true;
            if (!rules.ClimbWalls) return false;
            return Overlaps(grid, at.X - rules.Reach, at.Y, rules.Reach, rules.BodyHeight) || Overlaps(grid, at.X + rules.BodyWidth, at.Y, rules.Reach, rules.BodyHeight);
        }

        /// <summary>
        /// One frame along the route. <paramref name="position"/> is the body top-left (whole pixels). Returns true
        /// when the route is used up (arrived) or there is none.
        /// </summary>
        public static bool Follow<TGrid>(in TGrid grid, ref Vector2 position, ref PixelNavAgent agent, in PixelNavRules rules, float speed, float gravity, float maxFall, float dt) where TGrid : struct, IPixelSolidGrid
        {
            if (!agent.IsReady) agent = Create(agent);
            agent.RepathTimer -= dt;
            var at = new Point((int)position.X, (int)position.Y);
            agent.Supported = IsSupported(grid, at, rules);

            // Skip route nodes already reached.
            while (agent.RouteIndex < agent.Route.Count && Near(at, agent.Route[agent.RouteIndex], rules.Node - 1)) agent.RouteIndex++;
            bool done = agent.RouteIndex >= agent.Route.Count;
            Point target = done ? at : agent.Route[agent.RouteIndex];
            int dx = target.X - at.X, dy = target.Y - at.Y;

            var w = rules.BodyWidth;
            var h = rules.BodyHeight;
            int stepUp = Math.Max(2, rules.Node);
            // A route node two or more nodes straight up is a leap (PixelNavRules.JumpHeight): jump for it from the floor.
            if (agent.Supported && rules.JumpHeight > 0 && dy <= -2 * rules.Node && Math.Abs(dx) <= 1 && Overlaps(grid, at.X, at.Y + rules.BodyHeight, rules.BodyWidth, 1))
            {
                agent.FallSpeed = -MathF.Sqrt(2f * gravity * (-dy + 3));
                agent.Supported = false;
            }
            if (agent.Supported)
            {
                agent.FallSpeed = 0f;
                // Across first (walking, or onto a ledge lip), then up or down with what is left of this frame's step.
                float budget = speed * dt;
                float moveX = Math.Clamp(dx, -budget, budget);
                agent.Remainder.X += moveX;
                int mx = (int)agent.Remainder.X;
                agent.Remainder.X -= mx;
                bool blocked = !MoveX(grid, ref at, mx, w, h, stepUp);
                if (blocked) agent.Remainder.X = 0f;
                float left = blocked || dx == 0 ? budget : Math.Max(0f, budget - Math.Abs(moveX));
                float moveY = Math.Clamp(dy, -left, left);
                if (!rules.ClimbWalls && moveY < 0f) moveY = 0f; // walkers only go up by stepping
                agent.Remainder.Y += moveY;
                int my = (int)agent.Remainder.Y;
                agent.Remainder.Y -= my;
                if (!MoveY(grid, ref at, my, w, h)) agent.Remainder.Y = 0f;
            }
            else
            {
                agent.FallSpeed = Math.Min(agent.FallSpeed + gravity * dt, maxFall);
                float drift = speed * 0.6f * dt;
                agent.Remainder += new Vector2(Math.Clamp(dx, -drift, drift), agent.FallSpeed * dt);
                int mx = (int)agent.Remainder.X, my = (int)agent.Remainder.Y;
                agent.Remainder.X -= mx;
                agent.Remainder.Y -= my;
                if (!MoveX(grid, ref at, mx, w, h, 0)) agent.Remainder.X = 0f;
                if (!MoveY(grid, ref at, my, w, h)) { agent.Remainder.Y = 0f; agent.FallSpeed = 0f; }
            }

            var now = new Vector2(at.X, at.Y);
            if (!done && Vector2.DistanceSquared(now, agent.LastPosition) < 0.01f) agent.StuckTimer += dt;
            else agent.StuckTimer = 0f;
            if (agent.StuckTimer > StuckSeconds) { agent.RepathTimer = 0f; agent.StuckTimer = 0f; }
            agent.LastPosition = now;
            position = now;
            return done;
        }

        /// <summary>Moves across pixel by pixel, stepping over bumps up to <paramref name="stepUp"/> px. False if a wall stopped it.</summary>
        private static bool MoveX<TGrid>(in TGrid grid, ref Point at, int mx, int w, int h, int stepUp) where TGrid : struct, IPixelSolidGrid
        {
            while (mx != 0)
            {
                int s = Math.Sign(mx);
                if (Overlaps(grid, at.X + s, at.Y, w, h))
                {
                    bool stepped = false;
                    for (int up = 1; up <= stepUp && !stepped; up++)
                        if (!Overlaps(grid, at.X + s, at.Y - up, w, h)) { at.Y -= up; stepped = true; }
                    if (!stepped) return false;
                }
                at.X += s;
                mx -= s;
            }
            return true;
        }

        private static bool MoveY<TGrid>(in TGrid grid, ref Point at, int my, int w, int h) where TGrid : struct, IPixelSolidGrid
        {
            while (my != 0)
            {
                int s = Math.Sign(my);
                if (Overlaps(grid, at.X, at.Y + s, w, h)) return false;
                at.Y += s;
                my -= s;
            }
            return true;
        }

        private static bool Near(Point a, Point b, int slackY) => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Y - b.Y) <= Math.Max(1, slackY);
    }
}
