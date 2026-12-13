using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.PixelTerrain.Components;
using ECS_Base.Mechanics.PixelTerrain.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Systems
{
    /// <summary>
    /// Falling pieces of pixel terrain (<see cref="DetachedPixelBodyComponent"/>): build one from a set of cells, let
    /// it fall under gravity one pixel at a time against an <see cref="IPixelSolidGrid"/> (never tunnels, lands on the
    /// first pixel it would hit), test it against rectangles, crumble columns off it, split wide ones. No game types:
    /// the game decides what the cell bytes mean, removes the cells from its grid and stamps them back on landing.
    /// </summary>
    public static class PixelBodies
    {
        /// <summary>A body from world cells (x, y, value). The mask is their bounding box; it starts at rest.</summary>
        public static DetachedPixelBodyComponent FromCells(IReadOnlyList<(int X, int Y, byte Value)> cells, float gravity, float maxFallSpeed)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var c in cells)
            {
                if (c.X < minX) minX = c.X;
                if (c.Y < minY) minY = c.Y;
                if (c.X > maxX) maxX = c.X;
                if (c.Y > maxY) maxY = c.Y;
            }
            var body = new DetachedPixelBodyComponent
            {
                Width = Math.Max(1, maxX - minX + 1),
                Height = Math.Max(1, maxY - minY + 1),
                TopLeft = new Point(minX, minY),
                Gravity = gravity,
                MaxFallSpeed = maxFallSpeed,
            };
            body.Cells = new byte[body.Width * body.Height];
            foreach (var c in cells)
                body.Cells[(c.Y - minY) * body.Width + (c.X - minX)] = c.Value == 0 ? (byte)1 : c.Value;
            Refresh(ref body);
            return body;
        }

        /// <summary>Recounts the mass and the bottom edge; bumps the version.</summary>
        public static void Refresh(ref DetachedPixelBodyComponent body)
        {
            var edge = new List<int>();
            int mass = 0;
            for (int y = 0; y < body.Height; y++)
                for (int x = 0; x < body.Width; x++)
                {
                    int i = y * body.Width + x;
                    if (body.Cells[i] == 0) continue;
                    mass++;
                    if (y == body.Height - 1 || body.Cells[i + body.Width] == 0) edge.Add(i);
                }
            body.Mass = mass;
            body.BottomEdge = edge.ToArray();
            body.Version++;
        }

        /// <summary>Would the body hit something if it were moved down by <paramref name="dy"/> pixels?</summary>
        public static bool BlockedBelow<TGrid>(in DetachedPixelBodyComponent body, in TGrid grid, int dy = 1) where TGrid : struct, IPixelSolidGrid
        {
            foreach (int i in body.BottomEdge)
            {
                int x = body.TopLeft.X + i % body.Width, y = body.TopLeft.Y + i / body.Width;
                if (grid.IsSolid(x, y + dy)) return true;
            }
            return false;
        }

        /// <summary>
        /// One frame of falling: gravity (capped), then whole-pixel moves down, each checked against the grid. Returns
        /// the pixels moved; <paramref name="landed"/> is true when something is directly below (the velocity is then 0).
        /// </summary>
        public static int Fall<TGrid>(ref DetachedPixelBodyComponent body, in TGrid grid, float deltaTime, out bool landed) where TGrid : struct, IPixelSolidGrid
        {
            landed = false;
            body.Age += deltaTime;
            body.VelocityY = Math.Min(body.VelocityY + body.Gravity * deltaTime, body.MaxFallSpeed);
            body.Remainder += body.VelocityY * deltaTime;
            int steps = (int)body.Remainder;
            body.Remainder -= steps;
            int moved = 0;
            for (int s = 0; s < steps; s++)
            {
                if (BlockedBelow(body, grid)) break;
                body.TopLeft.Y++;
                moved++;
            }
            if (BlockedBelow(body, grid))
            {
                landed = true;
                body.Remainder = 0f;
                body.VelocityY = 0f;
            }
            return moved;
        }

        /// <summary>How many body cells lie inside <paramref name="rect"/> (world pixels).</summary>
        public static int CountInRect(in DetachedPixelBodyComponent body, Rectangle rect)
        {
            var overlap = Rectangle.Intersect(body.Bounds, rect);
            if (overlap.Width <= 0 || overlap.Height <= 0) return 0;
            int count = 0;
            for (int y = overlap.Top; y < overlap.Bottom; y++)
                for (int x = overlap.Left; x < overlap.Right; x++)
                    if (body.Cells[(y - body.TopLeft.Y) * body.Width + (x - body.TopLeft.X)] != 0) count++;
            return count;
        }

        /// <summary>Removes every cell in world columns <paramref name="x0"/>..<paramref name="x1"/>, adding them to <paramref name="removed"/> (world x, y, value). Refreshes the body.</summary>
        public static int RemoveColumns(ref DetachedPixelBodyComponent body, int x0, int x1, List<(int X, int Y, byte Value)> removed)
        {
            int from = Math.Max(0, x0 - body.TopLeft.X), to = Math.Min(body.Width - 1, x1 - body.TopLeft.X);
            int count = 0;
            for (int lx = from; lx <= to; lx++)
                for (int ly = 0; ly < body.Height; ly++)
                {
                    int i = ly * body.Width + lx;
                    if (body.Cells[i] == 0) continue;
                    removed?.Add((body.TopLeft.X + lx, body.TopLeft.Y + ly, body.Cells[i]));
                    body.Cells[i] = 0;
                    count++;
                }
            if (count > 0) Refresh(ref body);
            return count;
        }

        /// <summary>Splits cells into vertical slices at most <paramref name="maxWidth"/> wide (big collapses break into a few pieces).</summary>
        public static List<List<(int X, int Y, byte Value)>> SplitByWidth(IReadOnlyList<(int X, int Y, byte Value)> cells, int maxWidth)
        {
            var result = new List<List<(int X, int Y, byte Value)>>();
            if (cells.Count == 0) return result;
            int minX = int.MaxValue, maxX = int.MinValue;
            foreach (var c in cells) { minX = Math.Min(minX, c.X); maxX = Math.Max(maxX, c.X); }
            int width = maxX - minX + 1;
            int pieces = Math.Max(1, (width + maxWidth - 1) / maxWidth);
            int slice = (width + pieces - 1) / pieces; // even slices
            for (int p = 0; p < pieces; p++) result.Add(new List<(int, int, byte)>());
            foreach (var c in cells) result[Math.Min(pieces - 1, (c.X - minX) / slice)].Add(c);
            result.RemoveAll(l => l.Count == 0);
            return result;
        }
    }
}
