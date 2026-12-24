using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Moves <see cref="SurfaceCrawlerComponent"/> bodies one pixel at a time along the terrain surface: a wall ahead
    /// turns it up the wall (inner corner), losing the surface wraps it round the edge (outer corner). A crawler that
    /// lost every surface sticks to the nearest one again. Bodies without an intent (knocked out) are skipped.
    /// </summary>
    public sealed class SurfaceCrawlerSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public SurfaceCrawlerSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            foreach (var e in world.Query<SurfaceCrawlerComponent, SideScrollerBodyComponent>().ToList())
            {
                if (!world.HasComponent<SideScrollerIntentComponent>(e)) continue;
                var c = world.GetComponent<SurfaceCrawlerComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                Step(ref c, ref body, map, deltaTime);
                world.AddComponent(e, c);
                world.AddComponent(e, body);
            }
        }

        public static Point Tangent(Point normal, int spin) => new Point(spin * normal.Y, -spin * normal.X);

        public static void Step(ref SurfaceCrawlerComponent c, ref SideScrollerBodyComponent body, TileCollisionMap map, float dt)
        {
            var grid = new SideScrollerGrid(map, int.MaxValue, true);
            body.Velocity = Vector2.Zero;
            body.GravityScale = 0f;
            if (!c.Attached && !Attach(ref c, ref body, map)) return;
            if (c.Home == Point.Zero) c.Home = body.Pixel;
            c.LeashCooldown = Math.Max(0f, c.LeashCooldown - dt);
            if (c.Leash > 0f && c.LeashCooldown <= 0f)
            {
                float dx = body.Pixel.X - c.Home.X, dy = body.Pixel.Y - c.Home.Y;
                if (dx * dx + dy * dy > c.Leash * c.Leash)
                {
                    c.Spin = -c.Spin; // wander back the way it came
                    c.LeashCooldown = 2f;
                }
            }
            c.Remainder += c.Speed * dt;
            int steps = (int)c.Remainder;
            c.Remainder -= steps;
            var pos = body.Pixel;
            for (int i = 0; i < steps; i++)
            {
                int turns = 0;
                while (true)
                {
                    var t = Tangent(c.Normal, c.Spin);
                    if (PixelMover.Overlaps(grid, Add(pos, t), body.Box))
                    {
                        c.Normal = t; // inner corner: the wall ahead becomes the surface
                        if (++turns >= 4) { c.Attached = false; break; }
                        continue;
                    }
                    pos = Add(pos, t);
                    if (!PixelMover.Overlaps(grid, Add(pos, c.Normal), body.Box))
                    {
                        // Outer corner: step round the edge onto the next face.
                        pos = Add(pos, c.Normal);
                        c.Normal = new Point(-t.X, -t.Y);
                        if (!PixelMover.Overlaps(grid, Add(pos, c.Normal), body.Box))
                        {
                            // Nothing there either (a lone pixel, or it fell off): look for a surface again.
                            body.Pixel = pos;
                            c.Attached = false;
                            Attach(ref c, ref body, map);
                            pos = body.Pixel;
                        }
                    }
                    break;
                }
                if (!c.Attached) break;
            }
            body.Pixel = pos;
            body.Remainder = Vector2.Zero;
            body.Facing = c.Spin;
            float target = MathF.Atan2(-c.Normal.X, c.Normal.Y);
            float diff = MathF.IEEERemainder(target - c.DrawAngle, MathF.PI * 2f);
            c.DrawAngle += diff * Math.Min(1f, dt * 10f);
        }

        /// <summary>Sticks the body to the closest surface within 48 px (down, up, left, right). False if there is none.</summary>
        public static bool Attach(ref SurfaceCrawlerComponent c, ref SideScrollerBodyComponent body, TileCollisionMap map)
        {
            var grid = new SideScrollerGrid(map, int.MaxValue, true);
            var dirs = new[] { new Point(0, 1), new Point(-1, 0), new Point(1, 0), new Point(0, -1) };
            int best = int.MaxValue;
            Point bestDir = default, bestPos = default;
            foreach (var d in dirs)
            {
                var p = body.Pixel;
                for (int k = 0; k <= 48; k++)
                {
                    if (PixelMover.Overlaps(grid, Add(p, d), body.Box))
                    {
                        if (k < best) { best = k; bestDir = d; bestPos = p; }
                        break;
                    }
                    p = Add(p, d);
                }
            }
            if (best == int.MaxValue) return false;
            body.Pixel = bestPos;
            c.Normal = bestDir;
            c.Attached = true;
            c.DrawAngle = MathF.Atan2(-bestDir.X, bestDir.Y);
            return true;
        }

        private static Point Add(Point a, Point b) => new Point(a.X + b.X, a.Y + b.Y);
    }
}
