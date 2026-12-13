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
        /// <summary>Floor spots for crawlers (CAVERNS and below).</summary>
        public List<Vector2> CrawlerSpawns { get; init; } = new();
        /// <summary>Points inside rock for burrowers (MAGMA DEEP).</summary>
        public List<Vector2> BurrowerSpawns { get; init; } = new();
        /// <summary>Magma pocket centres (they glow in the dark).</summary>
        public List<Vector2> MagmaPockets { get; init; } = new();
        public Vector2? NestHeart { get; init; }
        public Vector2? Relic { get; init; }
    }

    /// <summary>What to generate: size, seed, mode and objective (which decides whether a nest or relic chamber is cut).</summary>
    public sealed class DigWorldSpec
    {
        public int Width { get; init; } = 640;
        public int Height { get; init; } = 1440;
        public int SurfaceY { get; init; } = 28;
        public int Seed { get; init; } = 1337;
        public DigMode Mode { get; init; } = DigMode.Main;
        public DigObjectiveType Objective { get; init; } = DigObjectiveType.None;
    }

    /// <summary>
    /// Procedural Dig map. One world pixel = one cell. Three depth biomes (DigBiomes): TOPSOIL dirt, STONE CAVERNS,
    /// MAGMA DEEP (granite, magma pockets, crystal). Same seed = same map (System.Random from the seed, never shared).
    /// </summary>
    public static class DigWorldGenerator
    {
        public static DigWorldGenerationResult Generate(int width, int height, int surfaceY, int seed) =>
            Generate(new DigWorldSpec { Width = width, Height = height, SurfaceY = surfaceY, Seed = seed });

        public static DigWorldGenerationResult Generate(DigWorldSpec spec)
        {
            int width = spec.Width, height = spec.Height, surfaceY = spec.SurfaceY, seed = spec.Seed;
            var random = new Random(seed);
            var cells = new byte[width * height];
            var wallCells = new byte[width * height];
            int cavernsY = DigBiomes.BandStartY(DigBiomes.CavernsStart, surfaceY, height);
            int deepY = DigBiomes.BandStartY(DigBiomes.DeepStart, surfaceY, height);
            int dirtDepth = Math.Min(height - 32, cavernsY);
            // Counts were tuned on the old 960x520 map; scale them with the area.
            float scale = (width * (float)height) / (960f * 520f);
            int Scaled(int count) => Math.Max(1, (int)MathF.Round(count * scale));

            for (int y = surfaceY; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    cells[(y * width) + x] = y < dirtDepth ? (byte)DigCellType.Dirt : (byte)DigCellType.Stone;
            }

            AssignStoneRegions(cells, width, height, surfaceY, dirtDepth, seed);
            // MAGMA DEEP is mostly granite.
            for (int y = deepY; y < height; y++)
                for (int x = 1; x < width - 1; x++)
                {
                    int i = (y * width) + x;
                    if (IsStoneLike((DigCellType)cells[i]) && FractalNoise(x * 0.02f, y * 0.02f, seed + 991, 2, 0.5f) > 0.32f)
                        cells[i] = (byte)DigCellType.Granite;
                }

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

            for (int i = 0; i < Scaled(34); i++)
            {
                CarveWorm(open, width, height, random,
                    random.Next(22, width - 22),
                    random.Next(surfaceY + 18, Math.Max(surfaceY + 19, dirtDepth - 12)),
                    random.Next(72, 148),
                    5, 10,
                    0.76f);
            }

            for (int i = 0; i < Scaled(20); i++)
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
            CleanStrayPixels(cells, width, height, surfaceY, 2);
            AddBedrockBounds(cells, width, height, surfaceY);
            AddBedrockVeins(cells, width, height, random, surfaceY + 120, Scaled(18)); // none in the first ~15 m

            // Magma pockets: replace rock (not air) in MAGMA DEEP; their centres glow.
            var magma = new List<Vector2>();
            for (int i = 0; i < Scaled(12) && deepY < height - 20; i++)
            {
                int cx = random.Next(16, width - 16);
                int cy = random.Next(deepY + 6, height - 14);
                int r = random.Next(4, 9);
                bool touchesAir = false;
                for (int yy = cy - r - 1; yy <= cy + r + 1 && !touchesAir; yy++)
                    for (int xx = cx - r - 1; xx <= cx + r + 1; xx++)
                        if (xx > 0 && yy > 0 && xx < width && yy < height && cells[(yy * width) + xx] == (byte)DigCellType.Empty) { touchesAir = true; break; }
                if (!touchesAir) continue;
                PaintMaterialCircle(cells, width, height, cx, cy, r, DigCellType.Magma);
                magma.Add(new Vector2(cx, cy));
            }

            // Objective chambers (cut before settling so they settle with the rest).
            Vector2? nest = null, relic = null;
            if (spec.Mode == DigMode.Main && spec.Objective == DigObjectiveType.NestHeart && deepY < height - 40)
            {
                int nx = random.Next(60, width - 60), ny = random.Next(deepY + 20, Math.Max(deepY + 21, height - 50));
                CarveChamber(cells, width, height, nx, ny, 26, 12);
                nest = new Vector2(nx, ny + 6);
            }
            if (spec.Mode == DigMode.Main && spec.Objective == DigObjectiveType.Relic)
            {
                int bottomBand = height - 4 - (int)((height - 4 - surfaceY) * 0.16f);
                int rx = random.Next(40, width - 40), ry = random.Next(bottomBand, Math.Max(bottomBand + 1, height - 24));
                CarveChamber(cells, width, height, rx, ry, 9, 6);
                relic = new Vector2(rx, ry + 2);
            }

            PreSettleTerrain(cells, width, height, surfaceY, 70);

            var shops = new List<DigShopSpawn>();
            // One shop around the TOPSOIL / CAVERNS line, more below.
            TryAddShop(cells, wallCells, width, height, random, Math.Max(surfaceY + 40, cavernsY - 60), Math.Min(height - 90, cavernsY + 60), shops);
            for (int i = 1; i < Math.Max(2, Scaled(2)); i++)
                TryAddShop(cells, wallCells, width, height, random, cavernsY, height - 90, shops);

            for (int i = 0; i < Scaled(4); i++)
                TryAddOreVault(cells, width, height, random, surfaceY + 54, height - 70);

            GenerateWallLayer(wallCells, cells, width, height, surfaceY, dirtDepth, seed, shops);

            var relayDeposits = new List<Vector2>();
            foreach (var shop in shops)
                relayDeposits.Add(new Vector2(shop.RoomTopLeft.X + shop.RoomSize.X - 10, shop.RoomTopLeft.Y + shop.RoomSize.Y - 7));
            int relayTarget = relayDeposits.Count + Math.Max(2, Scaled(2));
            for (int attempt = 0; attempt < 12 && relayDeposits.Count < relayTarget; attempt++)
            {
                // Spread the extra relays over the depth (one per band slice), on a floor.
                float slice = (relayDeposits.Count + 0.5f) / relayTarget;
                int minY = surfaceY + 40 + (int)((height - 80 - surfaceY) * slice * 0.8f);
                if (TryFindOpenPocket(cells, width, height, random, minY, Math.Min(height - 40, minY + 140), 8, 5, out var point))
                    relayDeposits.Add(DropToFloor(cells, width, height, point, 10));
                else
                    break;
            }

            for (int i = 0; i < Scaled(132); i++)
            {
                int cx = random.Next(12, width - 12);
                int cy = random.Next(surfaceY + 20, height - 14);
                // Iron is richer in the CAVERNS band.
                bool inCaverns = cy >= cavernsY && cy < deepY;
                if (!inCaverns && random.NextDouble() < 0.35) continue;
                if (!HasAdjacentOpen(cells, width, height, cx, cy))
                    continue;
                PaintOreCluster(cells, width, height, cx, cy, random.Next(3, 7), random, DigCellType.Iron, 0.93);
            }

            for (int i = 0; i < Scaled(196); i++)
            {
                int cx = random.Next(12, width - 12);
                int cy = random.Next(surfaceY + 16, height - 14);
                if (!HasAdjacentOpen(cells, width, height, cx, cy))
                    continue;
                PaintOreCluster(cells, width, height, cx, cy, random.Next(3, 8), random, DigCellType.Gold, 0.90);
            }

            for (int i = 0; i < Scaled(40) && deepY < height - 20; i++)
            {
                int cx = random.Next(12, width - 12);
                int cy = random.Next(deepY, height - 14);
                if (!HasAdjacentOpen(cells, width, height, cx, cy))
                    continue;
                PaintOreCluster(cells, width, height, cx, cy, random.Next(2, 5), random, DigCellType.Crystal, 0.85);
            }

            var resourceBars = new List<DigResourceBarSpawn>();
            AddResourceBars(cells, width, height, random, surfaceY + 22, resourceBars, DigResourceBarType.Gold, Scaled(18));
            AddResourceBars(cells, width, height, random, surfaceY + 28, resourceBars, DigResourceBarType.Iron, Scaled(14));

            var bats = new List<Vector2>();
            for (int i = 0; i < Scaled(22); i++)
            {
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    int x = random.Next(18, width - 18);
                    int y = random.Next(surfaceY + 40, Math.Max(surfaceY + 41, deepY));
                    if (IsOpenPocket(cells, width, height, x, y, 10, 6))
                    {
                        bats.Add(new Vector2(x, y));
                        break;
                    }
                }
            }

            var crawlers = new List<Vector2>();
            for (int i = 0; i < Scaled(14); i++)
            {
                if (TryFindOpenPocket(cells, width, height, random, cavernsY, height - 20, 4, 4, out var point))
                    crawlers.Add(DropToFloor(cells, width, height, point, 40));
            }
            if (nest.HasValue)
                for (int i = 0; i < 3; i++)
                    crawlers.Add(nest.Value + new Vector2(-14 + i * 14, 0));

            var burrowers = new List<Vector2>();
            for (int i = 0; i < Scaled(6) && deepY < height - 20; i++)
                burrowers.Add(new Vector2(random.Next(20, width - 20), random.Next(deepY + 10, height - 16)));

            return new DigWorldGenerationResult
            {
                Cells = cells,
                WallCells = wallCells,
                PlayerSpawn = new Vector2(spawnX, spawnY),
                BatSpawns = bats,
                ResourceBars = resourceBars,
                Shops = shops,
                RelayDeposits = relayDeposits,
                CrawlerSpawns = crawlers,
                BurrowerSpawns = burrowers,
                MagmaPockets = magma,
                NestHeart = nest,
                Relic = relic,
            };
        }

        private static void PaintMaterialCircle(byte[] cells, int width, int height, int cx, int cy, int radius, DigCellType type)
        {
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 9 || y < 1 || x >= width - 9 || y >= height - 4) continue;
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy > radius * radius) continue;
                    int i = (y * width) + x;
                    var cell = (DigCellType)cells[i];
                    if (cell != DigCellType.Empty && cell != DigCellType.Bedrock) cells[i] = (byte)type;
                }
        }

        /// <summary>Cuts an elliptical room with a flat bedrock floor (so it never collapses away under the objective).</summary>
        internal static void CarveChamber(byte[] cells, int width, int height, int cx, int cy, int halfWidth, int halfHeight)
        {
            for (int y = cy - halfHeight; y <= cy + halfHeight + 2; y++)
                for (int x = cx - halfWidth; x <= cx + halfWidth; x++)
                {
                    if (x < 9 || y < 2 || x >= width - 9 || y >= height - 4) continue;
                    float nx = (x - cx) / (float)halfWidth, ny = (y - cy) / (float)halfHeight;
                    int i = (y * width) + x;
                    if (y >= cy + halfHeight - 1) { if (nx * nx < 1f) cells[i] = (byte)DigCellType.Bedrock; }
                    else if (nx * nx + ny * ny <= 1f) cells[i] = (byte)DigCellType.Empty;
                }
        }

        internal static Vector2 DropToFloor(byte[] cells, int width, int height, Vector2 point, int maxDrop)
        {
            int x = (int)point.X, y = (int)point.Y;
            for (int i = 0; i < maxDrop && y < height - 2; i++, y++)
                if (cells[((y + 1) * width) + x] != (byte)DigCellType.Empty) break;
            return new Vector2(x, y);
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

        private static void GenerateWallLayer(byte[] walls, byte[] cells, int width, int height, int surfaceY, int dirtDepth, int seed, List<DigShopSpawn> shops)
        {
            for (int i = 0; i < walls.Length; i++)
                walls[i] = (byte)DigWallType.Empty;

            for (int y = surfaceY + 6; y < height - 3; y++)
            {
                for (int x = 3; x < width - 3; x++)
                {
                    int index = (y * width) + x;
                    if ((DigCellType)cells[index] == DigCellType.Bedrock)
                        continue;

                    float coverage = FractalNoise(x * 0.0085f, y * 0.0075f, seed + 701, 3, 0.56f);
                    float breakup = FractalNoise(x * 0.021f, y * 0.018f, seed + 719, 2, 0.62f);
                    float depthT = Math.Clamp((float)(y - surfaceY) / Math.Max(1, height - surfaceY), 0f, 1f);
                    float threshold = y < dirtDepth ? 0.53f : 0.47f;
                    threshold -= depthT * 0.05f;
                    threshold += (breakup - 0.5f) * 0.08f;

                    if (coverage >= threshold)
                        walls[index] = (byte)PickWallForSample(cells, width, height, x, y, dirtDepth);
                }
            }

            for (int pass = 0; pass < 2; pass++)
                SmoothWalls(walls, width, height, surfaceY);

            foreach (var shop in shops)
                PaintShopWalls(walls, width, height, shop.RoomTopLeft.X, shop.RoomTopLeft.Y, shop.RoomSize.X, shop.RoomSize.Y);
        }

        private static DigWallType PickWallForSample(byte[] cells, int width, int height, int x, int y, int dirtDepth)
        {
            DigCellType type = (DigCellType)cells[(y * width) + x];

            if (type == DigCellType.Empty)
            {
                for (int radius = 1; radius <= 3 && type == DigCellType.Empty; radius++)
                {
                    for (int oy = -radius; oy <= radius; oy++)
                    {
                        for (int ox = -radius; ox <= radius; ox++)
                        {
                            int xx = x + ox;
                            int yy = y + oy;
                            if (xx < 0 || yy < 0 || xx >= width || yy >= height)
                                continue;

                            var neighbor = (DigCellType)cells[(yy * width) + xx];
                            if (neighbor != DigCellType.Empty && neighbor != DigCellType.Bedrock)
                            {
                                type = neighbor;
                                break;
                            }
                        }
                        if (type != DigCellType.Empty)
                            break;
                    }
                }
            }

            if (type == DigCellType.Empty)
                return y < dirtDepth ? DigWallType.Dirt : DigWallType.Stone;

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

        private static void AssignStoneRegions(byte[] cells, int width, int height, int surfaceY, int dirtDepth, int seed)
        {
            for (int y = Math.Max(surfaceY + 6, dirtDepth - 24); y < height; y++)
            {
                float depthT = Math.Clamp((float)(y - dirtDepth) / Math.Max(1, height - dirtDepth), 0f, 1f);
                for (int x = 1; x < width - 1; x++)
                {
                    int index = (y * width) + x;
                    var cell = (DigCellType)cells[index];
                    if (!IsStoneLike(cell))
                        continue;

                    float macro = FractalNoise(x * 0.0065f, y * 0.0055f, seed + 101, 4, 0.52f);
                    float ridge = 1f - MathF.Abs((FractalNoise(x * 0.013f, y * 0.011f, seed + 131, 3, 0.5f) * 2f) - 1f);
                    float swirl = FractalNoise((x + (ridge * 28f)) * 0.010f, (y - (macro * 18f)) * 0.0095f, seed + 151, 2, 0.58f);
                    float graniteNoise = FractalNoise(x * 0.009f, y * 0.008f, seed + 181, 3, 0.61f);

                    float andesite = macro * 0.45f + ridge * 0.55f + (1f - depthT) * 0.20f;
                    float diorite = swirl * 0.80f + ridge * 0.18f + MathF.Max(0f, 0.18f - MathF.Abs(depthT - 0.42f));
                    float granite = graniteNoise + depthT * 0.30f;

                    DigCellType material = DigCellType.Stone;
                    float best = 0.64f;
                    if (andesite > best)
                    {
                        best = andesite;
                        material = DigCellType.Andesite;
                    }
                    if (diorite > best + 0.02f)
                    {
                        best = diorite;
                        material = DigCellType.Diorite;
                    }
                    if (granite > best + 0.02f)
                        material = DigCellType.Granite;

                    cells[index] = (byte)material;
                }
            }

            DistortStoneRegions(cells, width, height, surfaceY, seed);
            SmoothStoneRegions(cells, width, height, surfaceY, 2);
        }

        private static void DistortStoneRegions(byte[] cells, int width, int height, int surfaceY, int seed)
        {
            for (int i = 0; i < 24; i++)
            {
                int startX = 18 + ((i * 37) % Math.Max(32, width - 36));
                int startY = surfaceY + 30 + ((i * 53) % Math.Max(40, height - surfaceY - 44));
                var type = (i % 3) switch
                {
                    0 => DigCellType.Andesite,
                    1 => DigCellType.Diorite,
                    _ => DigCellType.Granite
                };
                PaintMaterialWorm(cells, width, height, seed + (i * 97), startX, startY, 72 + (i % 5) * 18, 4f + (i % 3), type);
            }
        }

        private static void PaintMaterialWorm(byte[] cells, int width, int height, int seed, int startX, int startY, int steps, float radius, DigCellType type)
        {
            float x = startX;
            float y = startY;
            float angle = SampleNoise01(startX * 0.11f, startY * 0.11f, seed) * MathF.Tau;

            for (int step = 0; step < steps; step++)
            {
                int r = Math.Max(2, (int)MathF.Round(radius + (SampleNoise01(x * 0.17f, y * 0.17f, seed + 17) - 0.5f) * 2.8f));
                for (int yy = (int)y - r; yy <= (int)y + r; yy++)
                {
                    for (int xx = (int)x - r; xx <= (int)x + r; xx++)
                    {
                        if (xx < 1 || yy < 1 || xx >= width - 1 || yy >= height - 1)
                            continue;

                        int dx = xx - (int)x;
                        int dy = yy - (int)y;
                        if ((dx * dx) + (dy * dy) > r * r)
                            continue;

                        int index = (yy * width) + xx;
                        if (IsStoneLike((DigCellType)cells[index]))
                            cells[index] = (byte)type;
                    }
                }

                angle += (SampleNoise01(x * 0.09f, y * 0.09f, seed + 23) - 0.5f) * 0.55f;
                x += MathF.Cos(angle) * 3.6f;
                y += MathF.Sin(angle) * 2.2f + 0.35f;
                x = Math.Clamp(x, 3, width - 4);
                y = Math.Clamp(y, startY - 16, height - 4);
            }
        }

        private static void SmoothStoneRegions(byte[] cells, int width, int height, int surfaceY, int passes)
        {
            for (int pass = 0; pass < passes; pass++)
            {
                var copy = (byte[])cells.Clone();
                for (int y = surfaceY + 3; y < height - 3; y++)
                {
                    for (int x = 3; x < width - 3; x++)
                    {
                        int index = (y * width) + x;
                        var cell = (DigCellType)copy[index];
                        if (!IsStoneLike(cell))
                            continue;

                        var counts = new int[10];
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                var neighbor = (DigCellType)copy[((y + oy) * width) + (x + ox)];
                                if (IsStoneLike(neighbor))
                                    counts[(int)neighbor]++;
                            }

                        int bestType = (int)cell;
                        int bestCount = counts[bestType];
                        for (int i = (int)DigCellType.Stone; i <= (int)DigCellType.Granite; i++)
                        {
                            if (counts[i] > bestCount)
                            {
                                bestCount = counts[i];
                                bestType = i;
                            }
                        }

                        if (bestCount >= 5)
                            cells[index] = (byte)bestType;
                    }
                }
            }
        }

        internal static void CleanStrayPixels(byte[] cells, int width, int height, int surfaceY, int passes)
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

        private static bool TryAddOreVault(byte[] cells, int width, int height, Random random, int minY, int maxY)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                int roomWidth = random.Next(18, 28);
                int roomHeight = random.Next(10, 16);
                int x = random.Next(20, width - roomWidth - 20);
                int y = random.Next(minY, maxY);
                if (!CanPlaceShop(cells, width, height, x, y, roomWidth, roomHeight))
                    continue;

                for (int yy = y; yy < y + roomHeight; yy++)
                    for (int xx = x; xx < x + roomWidth; xx++)
                        cells[(yy * width) + xx] = (byte)DigCellType.Empty;

                for (int i = 0; i < 4; i++)
                {
                    int cx = random.Next(x + 3, x + roomWidth - 3);
                    int cy = random.Next(y + 2, y + roomHeight - 2);
                    PaintOreCluster(cells, width, height, cx, cy, random.Next(2, 4), random, random.NextDouble() < 0.65 ? DigCellType.Gold : DigCellType.Iron, 0.96);
                }

                return true;
            }

            return false;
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

        private static bool TryAddShop(byte[] cells, byte[] walls, int width, int height, Random random, int minY, int maxY, List<DigShopSpawn> shops)
        {
            for (int attempt = 0; attempt < 80; attempt++)
            {
                int roomWidth = 54;
                int roomHeight = 22;
                int x = random.Next(30, width - roomWidth - 30);
                int y = random.Next(minY, maxY);
                if (!CanPlaceShop(cells, width, height, x, y, roomWidth, roomHeight))
                    continue;
                BuildShop(cells, walls, width, height, x, y, roomWidth, roomHeight);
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

        private static void BuildShop(byte[] cells, byte[] walls, int width, int height, int x, int y, int roomWidth, int roomHeight)
        {
            for (int yy = y; yy < y + roomHeight; yy++)
                for (int xx = x; xx < x + roomWidth; xx++)
                {
                    cells[(yy * width) + xx] = (byte)DigCellType.Empty;
                    walls[(yy * width) + xx] = (byte)DigWallType.Shop;
                }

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

        private static void PaintShopWalls(byte[] walls, int width, int height, int x, int y, int roomWidth, int roomHeight)
        {
            for (int yy = y; yy < y + roomHeight; yy++)
                for (int xx = x; xx < x + roomWidth; xx++)
                    if (xx >= 1 && yy >= 1 && xx < width - 1 && yy < height - 1)
                        walls[(yy * width) + xx] = (byte)DigWallType.Shop;
        }

        internal static void PreSettleTerrain(byte[] cells, int width, int height, int surfaceY, int maxPasses)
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

        internal static bool IsStoneLike(DigCellType cell)
        {
            return cell == DigCellType.Rock ||
                   cell == DigCellType.Stone ||
                   cell == DigCellType.Andesite ||
                   cell == DigCellType.Diorite ||
                   cell == DigCellType.Granite;
        }

        internal static bool TryFindOpenPocket(byte[] cells, int width, int height, Random random, int minY, int maxY, int halfWidth, int halfHeight, out Vector2 point)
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

        internal static bool HasAdjacentOpen(byte[] cells, int width, int height, int x, int y)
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
                // Short enough that a vein never walls off a narrow map (DIVE is 360 px wide).
                int maxSteps = Math.Max(14, width / 12);
                int steps = random.Next(maxSteps / 2, maxSteps);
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

        internal static bool IsOpenPocket(byte[] cells, int width, int height, int cx, int cy, int halfWidth, int halfHeight)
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

        internal static float FractalNoise(float x, float y, int seed, int octaves, float persistence)
        {
            float total = 0f;
            float amplitude = 1f;
            float frequency = 1f;
            float maxValue = 0f;

            for (int i = 0; i < octaves; i++)
            {
                total += SampleNoise01(x * frequency, y * frequency, seed + (i * 97)) * amplitude;
                maxValue += amplitude;
                amplitude *= persistence;
                frequency *= 2f;
            }

            return maxValue <= 0f ? 0f : total / maxValue;
        }

        private static float SampleNoise01(float x, float y, int seed)
        {
            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            int x1 = x0 + 1;
            int y1 = y0 + 1;

            float tx = x - x0;
            float ty = y - y0;

            float v00 = ValueNoise(x0, y0, seed);
            float v10 = ValueNoise(x1, y0, seed);
            float v01 = ValueNoise(x0, y1, seed);
            float v11 = ValueNoise(x1, y1, seed);

            float sx = tx * tx * (3f - (2f * tx));
            float sy = ty * ty * (3f - (2f * ty));

            float ix0 = MathHelper.Lerp(v00, v10, sx);
            float ix1 = MathHelper.Lerp(v01, v11, sx);
            return MathHelper.Lerp(ix0, ix1, sy);
        }

        private static float ValueNoise(int x, int y, int seed)
        {
            unchecked
            {
                int hash = seed;
                hash = (hash * 374761393) + (x * 668265263);
                hash = (hash * 1274126177) + (y * 1442695041);
                hash ^= hash >> 13;
                hash *= 1274126177;
                hash ^= hash >> 16;
                return (hash & 0x7fffffff) / (float)int.MaxValue;
            }
        }
    }
}
