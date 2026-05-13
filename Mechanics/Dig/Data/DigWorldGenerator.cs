using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Data
{
    public sealed class DigResourceBarSpawn
    {
        public Vector2 Position { get; init; }
        public Point Size { get; init; }
        public DigResourceBarType Type { get; init; }
    }

    public sealed class DigShopSpawn
    {
        public Point RoomTopLeft { get; init; }
        public Point RoomSize { get; init; }
    }

    public sealed class DigWorldGenerationResult
    {
        public byte[] Cells { get; init; }
        public byte[] WallCells { get; init; }
        public Vector2 PlayerSpawn { get; init; }
        public List<Vector2> BatSpawns { get; init; } = new();
        public List<DigResourceBarSpawn> ResourceBars { get; init; } = new();
        public List<DigShopSpawn> Shops { get; init; } = new();
        public List<Vector2> RelayDeposits { get; init; } = new();
    }

    public static class DigWorldGenerator
    {
        public static DigWorldGenerationResult Generate(int width, int height, int surfaceY, int seed)
        {
            var random = new Random(seed);
            var cells = new byte[width * height];
            var wallCells = new byte[width * height];
            int dirtDepth = Math.Min(height - 32, surfaceY + 220);

            for (int y = surfaceY; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    cells[(y * width) + x] = y < dirtDepth ? (byte)DigCellType.Dirt : (byte)DigCellType.Stone;
            }

            AddStoneMaterialBlobs(cells, width, height, random, dirtDepth - 18, DigCellType.Andesite, 22, 18, 46);
            AddStoneMaterialBlobs(cells, width, height, random, dirtDepth + 8, DigCellType.Diorite, 18, 16, 40);
            AddStoneMaterialBlobs(cells, width, height, random, dirtDepth + 34, DigCellType.Granite, 20, 18, 48);

            int caveStartY = surfaceY + 10;
            bool[] open = new bool[width * height];
            for (int y = caveStartY; y < height - 4; y++)
            {
                for (int x = 3; x < width - 3; x++)
                {
                    float depthT = (float)(y - caveStartY) / Math.Max(1, height - caveStartY);
                    int chance = y < dirtDepth ? 46 : 41;
                    chance += depthT > 0.55f ? -3 : 0;
                    open[(y * width) + x] = random.Next(100) < chance;
                }
            }

            for (int i = 0; i < 5; i++)
                open = Smooth(open, width, height, caveStartY);

            for (int i = 0; i < 34; i++)
            {
                CarveWorm(open, width, height, random,
                    random.Next(22, width - 22),
                    random.Next(surfaceY + 18, dirtDepth - 12),
                    random.Next(72, 148),
                    5, 10,
                    0.76f);
            }

            for (int i = 0; i < 20; i++)
            {
                CarveWorm(open, width, height, random,
                    random.Next(22, width - 22),
                    random.Next(dirtDepth - 24, height - 24),
                    random.Next(56, 116),
                    4, 8,
                    0.60f);
            }

            int spawnX = width / 2;
            int spawnY = surfaceY - 10;
            CarveRect(open, width, height, spawnX - 26, surfaceY - 8, 52, 18);
            CarveWorm(open, width, height, random, spawnX, surfaceY + 8, 44, 2, 5, 0.35f);

            ApplyOpenMap(cells, open);
            GenerateWallLayer(wallCells, cells, width, height, random, surfaceY, dirtDepth);
            CleanStrayPixels(cells, width, height, surfaceY, 2);
            AddBedrockBounds(cells, width, height, surfaceY);
            AddBedrockVeins(cells, width, height, random, surfaceY + 18, 26);
            PreSettleTerrain(cells, width, height, surfaceY, 160);

            var shops = new List<DigShopSpawn>();
            for (int i = 0; i < 2; i++)
                TryAddShop(cells, width, height, random, surfaceY + 40, height - 90, shops);

            var relayDeposits = new List<Vector2>();
            foreach (var shop in shops)
                relayDeposits.Add(new Vector2(shop.RoomTopLeft.X + shop.RoomSize.X - 10, shop.RoomTopLeft.Y + shop.RoomSize.Y - 7));
            while (relayDeposits.Count < 4)
            {
                if (TryFindOpenPocket(cells, width, height, random, surfaceY + 40, height - 40, 8, 5, out var point))
                    relayDeposits.Add(point);
                else
                    break;
            }

            for (int i = 0; i < 88; i++)
            {
                int cx = random.Next(12, width - 12);
                int cy = random.Next(surfaceY + 20, height - 14);
                if (!HasAdjacentOpen(cells, width, height, cx, cy))
                    continue;
                PaintOreCluster(cells, width, height, cx, cy, random.Next(3, 7), random, DigCellType.Iron, 0.93);
            }

            for (int i = 0; i < 132; i++)
            {
                int cx = random.Next(12, width - 12);
                int cy = random.Next(surfaceY + 16, height - 14);
                if (!HasAdjacentOpen(cells, width, height, cx, cy))
                    continue;
                PaintOreCluster(cells, width, height, cx, cy, random.Next(3, 8), random, DigCellType.Gold, 0.90);
            }

            var resourceBars = new List<DigResourceBarSpawn>();
            AddResourceBars(cells, width, height, random, surfaceY + 22, resourceBars, DigResourceBarType.Gold, 12);
            AddResourceBars(cells, width, height, random, surfaceY + 28, resourceBars, DigResourceBarType.Iron, 10);

            var bats = new List<Vector2>();
            for (int i = 0; i < 22; i++)
            {
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    int x = random.Next(18, width - 18);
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
                WallCells = wallCells,
                PlayerSpawn = new Vector2(spawnX, spawnY),
                BatSpawns = bats,
                ResourceBars = resourceBars,
                Shops = shops,
                RelayDeposits = relayDeposits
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
                for (int xx = x; xx < x + w; xx++)
                    if (xx >= 0 && yy >= 0 && xx < width && yy < height)
                        open[(yy * width) + xx] = true;
        }

        private static void ApplyOpenMap(byte[] cells, bool[] open)
        {
            for (int i = 0; i < cells.Length; i++)
                if (open[i])
                    cells[i] = (byte)DigCellType.Empty;
        }

        private static void GenerateWallLayer(byte[] walls, byte[] cells, int width, int height, Random random, int surfaceY, int dirtDepth)
        {
            for (int i = 0; i < walls.Length; i++)
                walls[i] = (byte)DigWallType.Empty;

            for (int y = surfaceY + 8; y < height - 4; y++)
            {
                for (int x = 4; x < width - 4; x++)
                {
                    float depthT = (float)(y - surfaceY) / Math.Max(1, height - surfaceY);
                    int chance = y < dirtDepth ? 8 : 12;
                    chance += depthT > 0.65f ? 4 : 0;
                    if (random.Next(100) < chance)
                        PaintWallBlob(walls, cells, width, height, x, y, random.Next(9, 24), random.Next(6, 18), PickWallForCell(cells[(y * width) + x], y, dirtDepth));
                }
            }

            for (int pass = 0; pass < 3; pass++)
                SmoothWalls(walls, width, height, surfaceY);
        }

        private static DigWallType PickWallForCell(byte cell, int y, int dirtDepth)
        {
            var type = (DigCellType)cell;
            if (type == DigCellType.Dirt || y < dirtDepth)
                return DigWallType.Dirt;

            return type switch
            {
                DigCellType.Andesite => DigWallType.Andesite,
                DigCellType.Diorite => DigWallType.Diorite,
                DigCellType.Granite => DigWallType.Granite,
                _ => DigWallType.Stone
            };
        }

        private static void PaintWallBlob(byte[] walls, byte[] cells, int width, int height, int cx, int cy, int radiusX, int radiusY, DigWallType type)
        {
            int minX = Math.Max(1, cx - radiusX);
            int maxX = Math.Min(width - 2, cx + radiusX);
            int minY = Math.Max(1, cy - radiusY);
            int maxY = Math.Min(height - 2, cy + radiusY);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float nx = (float)(x - cx) / Math.Max(1, radiusX);
                    float ny = (float)(y - cy) / Math.Max(1, radiusY);
                    if ((nx * nx) + (ny * ny) > 1f)
                        continue;

                    if ((DigCellType)cells[(y * width) + x] == DigCellType.Bedrock)
                        continue;

                    walls[(y * width) + x] = (byte)type;
                }
            }
        }

        private static void SmoothWalls(byte[] walls, int width, int height, int surfaceY)
        {
            var copy = (byte[])walls.Clone();
            for (int y = surfaceY + 2; y < height - 2; y++)
            {
                for (int x = 2; x < width - 2; x++)
                {
                    int index = (y * width) + x;
                    if (copy[index] == (byte)DigWallType.Empty)
                        continue;

                    int same = 0;
                    int solid = 0;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            if (ox == 0 && oy == 0)
                                continue;

                            byte neighbor = copy[((y + oy) * width) + (x + ox)];
                            if (neighbor != (byte)DigWallType.Empty)
                                solid++;
                            if (neighbor == copy[index])
                                same++;
                        }
                    }

                    if (solid <= 2)
                        walls[index] = (byte)DigWallType.Empty;
                    else if (same <= 1)
                        walls[index] = MostCommonWall(copy, width, x, y);
                }
            }
        }

        private static byte MostCommonWall(byte[] walls, int width, int x, int y)
        {
            Span<int> counts = stackalloc int[7];
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                    counts[walls[((y + oy) * width) + (x + ox)]]++;

            int best = 0;
            for (int i = 1; i < counts.Length; i++)
                if (counts[i] > counts[best])
                    best = i;
            return (byte)best;
        }

        private static void AddStoneMaterialBlobs(byte[] cells, int width, int height, Random random, int startY, DigCellType type, int count, int minRadius, int maxRadius)
        {
            for (int i = 0; i < count; i++)
            {
                int cx = random.Next(20, width - 20);
                int cy = random.Next(Math.Clamp(startY, 4, height - 24), height - 16);
                PaintStoneBlob(cells, width, height, cx, cy, random.Next(minRadius, maxRadius + 1), random.Next(minRadius / 2, maxRadius), type);
            }
        }

        private static void PaintStoneBlob(byte[] cells, int width, int height, int cx, int cy, int radiusX, int radiusY, DigCellType type)
        {
            for (int y = cy - radiusY; y <= cy + radiusY; y++)
            {
                for (int x = cx - radiusX; x <= cx + radiusX; x++)
                {
                    if (x < 1 || y < 1 || x >= width - 1 || y >= height - 1)
                        continue;

                    float nx = (float)(x - cx) / Math.Max(1, radiusX);
                    float ny = (float)(y - cy) / Math.Max(1, radiusY);
                    if ((nx * nx) + (ny * ny) > 1f)
                        continue;

                    var cell = (DigCellType)cells[(y * width) + x];
                    if (cell == DigCellType.Stone || cell == DigCellType.Rock || cell == DigCellType.Andesite || cell == DigCellType.Diorite || cell == DigCellType.Granite)
                        cells[(y * width) + x] = (byte)type;
                }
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
                            for (int ox = -1; ox <= 1; ox++)
                                if (!(ox == 0 && oy == 0) && copy[((y + oy) * width) + (x + ox)] != (byte)DigCellType.Empty)
                                    solidNeighbors++;
                        if (solidNeighbors <= 1)
                            cells[index] = (byte)DigCellType.Empty;
                    }
                }
            }
        }

        private static void PaintOreCluster(byte[] cells, int width, int height, int cx, int cy, int radius, Random random, DigCellType oreType, double density)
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
                    if (cells[index] == (byte)DigCellType.Empty || cells[index] == (byte)DigCellType.Bedrock)
                        continue;
                    if (!HasAdjacentOpen(cells, width, height, x, y) && random.NextDouble() < 0.55)
                        continue;
                    if (random.NextDouble() < density)
                        cells[index] = (byte)oreType;
                }
            }
        }

        private static void AddResourceBars(byte[] cells, int width, int height, Random random, int startY, List<DigResourceBarSpawn> bars, DigResourceBarType type, int count)
        {
            int tries = 0;
            while (bars.Count < count && tries < count * 60)
            {
                tries++;
                int barWidth = random.Next(7, 12);
                int barHeight = random.Next(3, 5);
                int x = random.Next(12, width - barWidth - 12);
                int y = random.Next(startY, height - barHeight - 16);
                if (!CanPlaceBar(cells, width, height, x, y, barWidth, barHeight))
                    continue;
                bars.Add(new DigResourceBarSpawn { Position = new Vector2(x, y), Size = new Point(barWidth, barHeight), Type = type });
            }
        }

        private static bool CanPlaceBar(byte[] cells, int width, int height, int x, int y, int barWidth, int barHeight)
        {
            bool touchesOpen = false;
            for (int yy = y - 1; yy <= y + barHeight; yy++)
            {
                for (int xx = x - 1; xx <= x + barWidth; xx++)
                {
                    if (xx < 1 || yy < 1 || xx >= width - 1 || yy >= height - 1)
                        return false;
                    var cell = (DigCellType)cells[(yy * width) + xx];
                    if (xx >= x && xx < x + barWidth && yy >= y && yy < y + barHeight)
                    {
                        if (cell == DigCellType.Empty || cell == DigCellType.Bedrock)
                            return false;
                    }
                    else if (cell == DigCellType.Empty)
                    {
                        touchesOpen = true;
                    }
                }
            }
            return touchesOpen;
        }

        private static bool TryAddShop(byte[] cells, int width, int height, Random random, int minY, int maxY, List<DigShopSpawn> shops)
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                int roomWidth = 54;
                int roomHeight = 22;
                int x = random.Next(30, width - roomWidth - 30);
                int y = random.Next(minY, maxY);
                if (!CanPlaceShop(cells, width, height, x, y, roomWidth, roomHeight))
                    continue;
                BuildShop(cells, width, height, x, y, roomWidth, roomHeight);
                shops.Add(new DigShopSpawn { RoomTopLeft = new Point(x, y), RoomSize = new Point(roomWidth, roomHeight) });
                return true;
            }
            return false;
        }

        private static bool CanPlaceShop(byte[] cells, int width, int height, int x, int y, int roomWidth, int roomHeight)
        {
            for (int yy = y - 2; yy < y + roomHeight + 2; yy++)
            {
                for (int xx = x - 2; xx < x + roomWidth + 2; xx++)
                {
                    if (xx < 1 || yy < 1 || xx >= width - 1 || yy >= height - 1)
                        return false;
                    if (cells[(yy * width) + xx] == (byte)DigCellType.Bedrock)
                        return false;
                }
            }
            return true;
        }

        private static void BuildShop(byte[] cells, int width, int height, int x, int y, int roomWidth, int roomHeight)
        {
            for (int yy = y; yy < y + roomHeight; yy++)
                for (int xx = x; xx < x + roomWidth; xx++)
                    cells[(yy * width) + xx] = (byte)DigCellType.Empty;

            for (int i = 0; i < 3; i++)
            {
                int pedestalX = x + 9 + (i * 14);
                for (int py = y + roomHeight - 5; py < y + roomHeight - 2; py++)
                    for (int px = pedestalX; px < pedestalX + 4; px++)
                        cells[(py * width) + px] = (byte)DigCellType.Bedrock;
            }

            for (int xx = x - 10; xx < x + 4; xx++)
                for (int yy = y + roomHeight - 8; yy < y + roomHeight - 3; yy++)
                    if (xx >= 1 && yy >= 1 && xx < width - 1 && yy < height - 1)
                        cells[(yy * width) + xx] = (byte)DigCellType.Empty;

            for (int xx = x + roomWidth - 4; xx < x + roomWidth + 10; xx++)
                for (int yy = y + roomHeight - 8; yy < y + roomHeight - 3; yy++)
                    if (xx >= 1 && yy >= 1 && xx < width - 1 && yy < height - 1)
                        cells[(yy * width) + xx] = (byte)DigCellType.Empty;
        }

        private static void PreSettleTerrain(byte[] cells, int width, int height, int surfaceY, int maxPasses)
        {
            bool leftToRight = true;
            for (int pass = 0; pass < maxPasses; pass++)
            {
                bool changed = false;
                int startX = leftToRight ? 1 : width - 2;
                int endX = leftToRight ? width - 1 : 0;
                int stepX = leftToRight ? 1 : -1;
                leftToRight = !leftToRight;

                for (int y = height - 2; y >= surfaceY; y--)
                {
                    for (int x = startX; x != endX; x += stepX)
                    {
                        var cell = (DigCellType)cells[(y * width) + x];
                        if (cell == DigCellType.Empty || cell == DigCellType.Bedrock)
                            continue;

                        bool belowEmpty = cells[((y + 1) * width) + x] == (byte)DigCellType.Empty;
                        bool lowerLeftEmpty = cells[((y + 1) * width) + x - 1] == (byte)DigCellType.Empty;
                        bool lowerRightEmpty = cells[((y + 1) * width) + x + 1] == (byte)DigCellType.Empty;
                        bool leftEmpty = cells[(y * width) + x - 1] == (byte)DigCellType.Empty;
                        bool rightEmpty = cells[(y * width) + x + 1] == (byte)DigCellType.Empty;

                        if (!belowEmpty && !(cell == DigCellType.Dirt && ((leftEmpty && lowerLeftEmpty) || (rightEmpty && lowerRightEmpty))))
                            continue;

                        if (IsStable(cells, width, height, x, y, cell))
                            continue;

                        if (belowEmpty)
                        {
                            cells[((y + 1) * width) + x] = (byte)cell;
                            cells[(y * width) + x] = (byte)DigCellType.Empty;
                            changed = true;
                        }
                        else if (cell == DigCellType.Dirt && leftEmpty && lowerLeftEmpty)
                        {
                            cells[((y + 1) * width) + x - 1] = (byte)cell;
                            cells[(y * width) + x] = (byte)DigCellType.Empty;
                            changed = true;
                        }
                        else if (cell == DigCellType.Dirt && rightEmpty && lowerRightEmpty)
                        {
                            cells[((y + 1) * width) + x + 1] = (byte)cell;
                            cells[(y * width) + x] = (byte)DigCellType.Empty;
                            changed = true;
                        }
                    }
                }

                if (!changed)
                    break;
            }
        }

        private static bool IsStable(byte[] cells, int width, int height, int x, int y, DigCellType cell)
        {
            if (cell == DigCellType.Dirt)
                return CountSolidNeighbors(cells, width, height, x, y, 2) >= 11;

            if (IsStoneLike(cell) || cell == DigCellType.Iron || cell == DigCellType.Gold)
                return CountSolidNeighbors(cells, width, height, x, y, 3) >= 18;

            return true;
        }

        private static int CountSolidNeighbors(byte[] cells, int width, int height, int x, int y, int radius)
        {
            int count = 0;
            for (int oy = -radius; oy <= radius; oy++)
            {
                for (int ox = -radius; ox <= radius; ox++)
                {
                    if (ox == 0 && oy == 0)
                        continue;

                    int xx = x + ox;
                    int yy = y + oy;
                    if (xx < 0 || yy < 0 || xx >= width || yy >= height)
                    {
                        count++;
                        continue;
                    }

                    if (cells[(yy * width) + xx] != (byte)DigCellType.Empty)
                        count++;
                }
            }
            return count;
        }

        private static bool IsStoneLike(DigCellType cell)
        {
            return cell == DigCellType.Rock ||
                   cell == DigCellType.Stone ||
                   cell == DigCellType.Andesite ||
                   cell == DigCellType.Diorite ||
                   cell == DigCellType.Granite;
        }

        private static bool TryFindOpenPocket(byte[] cells, int width, int height, Random random, int minY, int maxY, int halfWidth, int halfHeight, out Vector2 point)
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                int x = random.Next(18, width - 18);
                int y = random.Next(minY, maxY);
                if (IsOpenPocket(cells, width, height, x, y, halfWidth, halfHeight))
                {
                    point = new Vector2(x, y);
                    return true;
                }
            }
            point = Vector2.Zero;
            return false;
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

        private static void AddBedrockBounds(byte[] cells, int width, int height, int surfaceY)
        {
            for (int x = 0; x < width; x++)
            {
                cells[x] = (byte)DigCellType.Empty;
                cells[((height - 1) * width) + x] = (byte)DigCellType.Bedrock;
                cells[((height - 2) * width) + x] = (byte)DigCellType.Bedrock;
                cells[((height - 3) * width) + x] = (byte)DigCellType.Bedrock;
            }
            for (int y = surfaceY; y < height; y++)
            {
                for (int i = 0; i < 8; i++)
                {
                    cells[(y * width) + i] = (byte)DigCellType.Bedrock;
                    cells[(y * width) + width - 1 - i] = (byte)DigCellType.Bedrock;
                }
            }
        }

        private static void AddBedrockVeins(byte[] cells, int width, int height, Random random, int startY, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float x = random.Next(24, width - 24);
                float y = random.Next(startY, height - 24);
                float angle = (float)(random.NextDouble() * Math.PI * 2.0);
                int steps = random.Next(44, 92);
                for (int step = 0; step < steps; step++)
                {
                    PaintSolidCircle(cells, width, height, (int)x, (int)y, random.Next(3, 6), DigCellType.Bedrock);
                    x += MathF.Cos(angle) * 2.6f;
                    y += MathF.Sin(angle) * 1.4f;
                    angle += (float)((random.NextDouble() - 0.5) * 0.50);
                    x = Math.Clamp(x, 10, width - 11);
                    y = Math.Clamp(y, startY, height - 10);
                }
            }
        }

        private static void PaintSolidCircle(byte[] cells, int width, int height, int cx, int cy, int radius, DigCellType type)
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
                        cells[(y * width) + x] = (byte)type;
                }
            }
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
