using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    public sealed class DigWorldGenerationResult
    {
        public byte[] Cells { get; init; }
        public Vector2 PlayerSpawn { get; init; }
        public List<Vector2> BatSpawns { get; init; } = new();
    }

    public static class DigWorldGenerator
    {
        public static DigWorldGenerationResult Generate(int width, int height, int surfaceY, int seed)
        {
            var random = new Random(seed);
            var cells = new byte[width * height];
            int dirtDepth = Math.Min(height - 24, surfaceY + 140);

            for (int y = surfaceY; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    cells[(y * width) + x] = y < dirtDepth ? (byte)DigCellType.Dirt : (byte)DigCellType.Rock;
                }
            }

            int caveStartY = surfaceY + 10;
            bool[] open = new bool[width * height];
            for (int y = caveStartY; y < height - 4; y++)
            {
                for (int x = 3; x < width - 3; x++)
                {
                    float depthT = (float)(y - caveStartY) / Math.Max(1, height - caveStartY);
                    int chance = y < dirtDepth ? 42 : 36;
                    chance += depthT > 0.55f ? -4 : 0;
                    open[(y * width) + x] = random.Next(100) < chance;
                }
            }

            for (int i = 0; i < 5; i++)
            {
                open = Smooth(open, width, height, caveStartY);
            }

            for (int i = 0; i < 18; i++)
            {
                CarveWorm(open, width, height, random, random.Next(16, width - 16), random.Next(surfaceY + 18, dirtDepth - 8), random.Next(42, 96), 3, 7, horizontalBias: 0.72f);
            }

            for (int i = 0; i < 10; i++)
            {
                CarveWorm(open, width, height, random, random.Next(18, width - 18), random.Next(dirtDepth - 10, height - 18), random.Next(34, 72), 2, 5, horizontalBias: 0.55f);
            }

            int spawnX = width / 2;
            int spawnY = surfaceY - 10;
            CarveRect(open, width, height, spawnX - 18, surfaceY - 6, 36, 14);
            CarveWorm(open, width, height, random, spawnX, surfaceY + 6, 36, 2, 4, horizontalBias: 0.35f);

            ApplyOpenMap(cells, open);
            CleanStrayPixels(cells, width, height, surfaceY, passes: 2);

            for (int i = 0; i < 52; i++)
            {
                int cx = random.Next(10, width - 10);
                int cy = random.Next(surfaceY + 14, height - 12);
                if (!HasAdjacentOpen(cells, width, height, cx, cy))
                    continue;
                PaintGoldCluster(cells, width, height, cx, cy, random.Next(2, 5), random);
            }

            var bats = new List<Vector2>();
            for (int i = 0; i < 18; i++)
            {
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    int x = random.Next(16, width - 16);
                    int y = random.Next(surfaceY + 14, height - 12);
                    if (IsOpenPocket(cells, width, height, x, y, 10, 6))
                    {
                        bats.Add(new Vector2(x, y));
                        break;
                    }
                }
            }

            return new DigWorldGenerationResult
            {
                Cells = cells,
                PlayerSpawn = new Vector2(spawnX, spawnY),
                BatSpawns = bats
            };
        }

        private static bool[] Smooth(bool[] open, int width, int height, int caveStartY)
        {
            var next = new bool[open.Length];
            for (int y = caveStartY; y < height - 1; y++)
            {
                for (int x = 1; x < width - 1; x++)
                {
                    int openCount = 0;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            if (ox == 0 && oy == 0)
                                continue;
                            if (open[((y + oy) * width) + (x + ox)])
                                openCount++;
                        }
                    }

                    next[(y * width) + x] = openCount >= 5;
                }
            }

            return next;
        }

        private static void CarveWorm(bool[] open, int width, int height, Random random, int startX, int startY, int steps, int minRadius, int maxRadius, float horizontalBias)
        {
            float x = startX;
            float y = startY;
            float angle = random.NextSingle() * MathF.Tau;

            for (int i = 0; i < steps; i++)
            {
                int radius = random.Next(minRadius, maxRadius + 1);
                CarveOpenCircle(open, width, height, (int)x, (int)y, radius);

                float angleJitter = (random.NextSingle() - 0.5f) * 0.7f;
                angle += angleJitter;
                float speedX = 1.6f + (horizontalBias * 2.6f);
                float speedY = 0.9f + ((1f - horizontalBias) * 2.0f);
                x += MathF.Cos(angle) * speedX + ((random.NextSingle() - 0.5f) * 1.4f);
                y += MathF.Sin(angle) * speedY + 0.25f;

                x = Math.Clamp(x, 4, width - 5);
                y = Math.Clamp(y, 4, height - 5);
            }
        }

        private static void CarveOpenCircle(bool[] open, int width, int height, int cx, int cy, int radius)
        {
            int radiusSq = radius * radius;
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 1 || y < 1 || x >= width - 1 || y >= height - 1)
                        continue;

                    int dx = x - cx;
                    int dy = y - cy;
                    if ((dx * dx) + (dy * dy) <= radiusSq)
                        open[(y * width) + x] = true;
                }
            }
        }

        private static void CarveRect(bool[] open, int width, int height, int x, int y, int w, int h)
        {
            for (int yy = y; yy < y + h; yy++)
            {
                for (int xx = x; xx < x + w; xx++)
                {
                    if (xx < 0 || yy < 0 || xx >= width || yy >= height)
                        continue;
                    open[(yy * width) + xx] = true;
                }
            }
        }

        private static void ApplyOpenMap(byte[] cells, bool[] open)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (open[i])
                    cells[i] = (byte)DigCellType.Empty;
            }
        }

        private static void CleanStrayPixels(byte[] cells, int width, int height, int surfaceY, int passes)
        {
            for (int pass = 0; pass < passes; pass++)
            {
                var copy = (byte[])cells.Clone();
                for (int y = surfaceY + 1; y < height - 1; y++)
                {
                    for (int x = 1; x < width - 1; x++)
                    {
                        int index = (y * width) + x;
                        if (copy[index] == (byte)DigCellType.Empty)
                            continue;

                        int solidNeighbors = 0;
                        for (int oy = -1; oy <= 1; oy++)
                        {
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                if (ox == 0 && oy == 0)
                                    continue;
                                if (copy[((y + oy) * width) + (x + ox)] != (byte)DigCellType.Empty)
                                    solidNeighbors++;
                            }
                        }

                        if (solidNeighbors <= 1)
                            cells[index] = (byte)DigCellType.Empty;
                    }
                }
            }
        }

        private static void PaintGoldCluster(byte[] cells, int width, int height, int cx, int cy, int radius, Random random)
        {
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 1 || y < 1 || x >= width - 1 || y >= height - 1)
                        continue;

                    int dx = x - cx;
                    int dy = y - cy;
                    if ((dx * dx) + (dy * dy) > radius * radius)
                        continue;

                    int index = (y * width) + x;
                    if (cells[index] == (byte)DigCellType.Empty)
                        continue;
                    if (!HasAdjacentOpen(cells, width, height, x, y) && random.NextDouble() < 0.55)
                        continue;

                    if (random.NextDouble() < 0.82)
                        cells[index] = (byte)DigCellType.Gold;
                }
            }
        }

        private static bool HasAdjacentOpen(byte[] cells, int width, int height, int x, int y)
        {
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (ox == 0 && oy == 0)
                        continue;
                    int xx = x + ox;
                    int yy = y + oy;
                    if (xx < 0 || yy < 0 || xx >= width || yy >= height)
                        continue;
                    if (cells[(yy * width) + xx] == (byte)DigCellType.Empty)
                        return true;
                }
            }

            return false;
        }

        private static bool IsOpenPocket(byte[] cells, int width, int height, int cx, int cy, int halfWidth, int halfHeight)
        {
            for (int y = cy - halfHeight; y <= cy + halfHeight; y++)
            {
                for (int x = cx - halfWidth; x <= cx + halfWidth; x++)
                {
                    if (x < 1 || y < 1 || x >= width - 1 || y >= height - 1)
                        return false;
                    if (cells[(y * width) + x] != (byte)DigCellType.Empty)
                        return false;
                }
            }

            return true;
        }
    }
}
