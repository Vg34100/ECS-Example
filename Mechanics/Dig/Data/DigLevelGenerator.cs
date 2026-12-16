using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>What one shift level is built from.</summary>
    public sealed class DigLevelSpec
    {
        public int Seed { get; init; } = 1;
        /// <summary>0 TOPSOIL, 1 STONE CAVERNS, 2 MAGMA DEEP.</summary>
        public int BiomeIndex { get; init; }
        /// <summary>The station level of the biome: its lift room is a station (lift + shop).</summary>
        public bool Station { get; init; }
        /// <summary>Ore pocket multiplier (richer deeper inside a biome).</summary>
        public float Richness { get; init; } = 1f;
        public int Columns { get; init; } = DigLevelGenerator.DefaultColumns;
        public int Rows { get; init; } = DigLevelGenerator.DefaultRows;
        /// <summary>threat:new adds the route creatures (DigThreatPlanner); classic leaves the level as it was.</summary>
        public DigThreatMode Threat { get; init; }
        /// <summary>Which level of its biome this is (0..2): the creature counts grow with it.</summary>
        public int LevelInBiome { get; init; }
        /// <summary>DIVE: which segment of the endless shaft this is (-1 = a shift level). The dive pass
        /// (<see cref="DigDiveGenerator.Finish"/>) hardens rock, adds creatures, sets the fuel canisters and opens the
        /// drop shaft out of the bottom.</summary>
        public int DiveSegment { get; init; } = -1;
    }

    /// <summary>One room of the level grid: which template went there and whether the guaranteed route crosses it.</summary>
    public sealed class DigLevelRoom
    {
        public Point Grid;
        public DigRoomTemplate Template;
        public bool Mirrored;
        public bool OnRoute;
        /// <summary>Exits the route needs from this room (the template has at least these).</summary>
        public DigExits Needed;
    }

    public sealed class DigLevelResult
    {
        public int Width, Height, SurfaceY, OffsetX;
        public byte[] Cells;
        public byte[] Walls;
        public DigBiome Biome;
        public int BiomeIndex;
        public DigLevelRoom[,] Rooms;
        /// <summary>Room coordinates from the entry (top row) to the lift (bottom row).</summary>
        public List<Point> Route = new();
        public Vector2 Spawn;
        /// <summary>Where the player stands to use the lift (on its bedrock floor).</summary>
        public Vector2 Lift;
        public List<Vector2> ShopSlots = new();
        public List<Vector2> Bats = new(), Crawlers = new(), Burrowers = new(), MagmaGlows = new();
        public List<Vector2> FuelCanisters = new(), BombCharges = new(), RescueSpots = new();
        public List<DigResourceBarSpawn> Bars = new();
        public Vector2? Relic, Nest;
        /// <summary>Hook for level pressure (cave-ins next): spots where the ceiling is thin enough to come down.</summary>
        public List<Vector2> PressurePoints = new();
        /// <summary>Ore pockets worth a detour (DigPocketPlanner) and the biome's new enemies, extra nests (pocket nests).</summary>
        public List<DigPocketSpawn> Pockets = new();
        public List<DigCritterSpawn> Critters = new();
        public List<Vector2> ExtraNests = new();
    }

    /// <summary>
    /// Spelunky-style level generator: a grid of rooms (4 x 3) filled from <see cref="DigRoomTemplates"/>. First a
    /// guaranteed route walks from a random top room to the bottom row (sideways, or down), then every route room
    /// gets a template whose exits cover what the route needs (entry at the top, lift / station at the bottom), the
    /// other rooms get specials (shop, relic vault, rescue, cache, nest) or any room. Templates may be mirrored;
    /// <c>?</c> slots take random chunks. The char grid is rasterised with domain-warped noise (open/solid edges
    /// wobble about 6 cells, bedrock and magma only 2), so tunnels read as carved rock. Bedrock and magma never cut
    /// the route (DigShiftTests proves it on hundreds of seeds); everything else the pickaxe can dig.
    /// </summary>
    public static class DigLevelGenerator
    {
        public const int DefaultColumns = 4;
        public const int DefaultRows = 3;
        /// <summary>Bedrock frame on the sides and bottom.</summary>
        public const int Border = 8;
        /// <summary>Solid ceiling above the rooms (also the camera's sky margin: the view never shows past it).</summary>
        public const int Ceiling = 72;
        public const float WarpCells = 6f;
        public const float HardWarpCells = 2f;
        /// <summary>The clear bay around the lift (room for the cage, its sign and a station's lamp posts).</summary>
        public const int LiftBayHeight = 34, LiftBayHalfWidth = 20;

        public static Point LevelSize(int columns = DefaultColumns, int rows = DefaultRows) =>
            new Point(Border * 2 + columns * DigRoomTemplates.RoomCellsX, Ceiling + rows * DigRoomTemplates.RoomCellsY + Border);

        public static DigLevelResult Generate(DigLevelSpec spec)
        {
            var random = new Random(spec.Seed);
            int cols = Math.Max(2, spec.Columns), rows = Math.Max(3, spec.Rows);
            var size = LevelSize(cols, rows);
            var level = new DigLevelResult
            {
                Width = size.X,
                Height = size.Y,
                SurfaceY = Ceiling,
                OffsetX = Border,
                Cells = new byte[size.X * size.Y],
                Walls = new byte[size.X * size.Y],
                BiomeIndex = Math.Clamp(spec.BiomeIndex, 0, DigShiftRules.Biomes.Length - 1),
                Rooms = new DigLevelRoom[cols, rows],
            };
            level.Biome = DigShiftRules.Biomes[level.BiomeIndex];

            long perf = ECS_Base.Mechanics.Dig.Systems.DigPerf.Start();
            WalkRoute(level, random, cols, rows);
            PickTemplates(level, random, spec, cols, rows);
            var chars = BuildCharGrid(level, random, cols, rows);
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.rooms");
            Rasterize(level, chars, spec.Seed);
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.rasterize");
            PlaceMarkers(level, chars, random);
            ScatterOre(level, random, spec.Richness, spec.Seed);
            AddSignatureOre(level, spec.Seed);
            AddMagmaPockets(level, random);
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.ore");
            DigWorldGenerator.CleanStrayPixels(level.Cells, level.Width, level.Height, level.SurfaceY, 2);
            ClearLiftAndEntry(level);
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.clean");
            DigWorldGenerator.PreSettleTerrain(level.Cells, level.Width, level.Height, level.SurfaceY, 70);
            ClearLiftAndEntry(level); // settling may have dropped dirt into them
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.settle");
            DigPocketPlanner.Place(level, spec.Seed); // pockets worth a detour + the biome's new enemies (own random)
            if (spec.Threat == DigThreatMode.New) DigThreatPlanner.Place(level, spec.Seed, spec.LevelInBiome); // creatures along the route (own random)
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.pockets");
            PaintWalls(level, spec.Seed);
            PlaceEnemiesAndPickups(level, random);
            ECS_Base.Mechanics.Dig.Systems.DigPerf.Lap(ref perf, "gen.walls+spawns");
            if (spec.DiveSegment >= 0) DigDiveGenerator.Finish(level, spec); // DIVE: harder per segment, open bottom
            return level;
        }

        // ---------- route ----------

        private static void WalkRoute(DigLevelResult level, Random random, int cols, int rows)
        {
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                    level.Rooms[x, y] = new DigLevelRoom { Grid = new Point(x, y) };

            int cx = random.Next(cols), cy = 0;
            int dir = random.Next(2) == 0 ? -1 : 1;
            Mark(level, cx, cy);
            int guard = 0;
            while (guard++ < 200)
            {
                // Spelunky's walk: mostly sideways, sometimes down; bounce off the edges by going down.
                bool down = random.Next(5) < 2;
                if (!down)
                {
                    int nx = cx + dir;
                    if (nx < 0 || nx >= cols || level.Rooms[nx, cy].OnRoute) { down = true; dir = -dir; }
                    else
                    {
                        level.Rooms[cx, cy].Needed |= dir < 0 ? DigExits.Left : DigExits.Right;
                        cx = nx;
                        level.Rooms[cx, cy].Needed |= dir < 0 ? DigExits.Right : DigExits.Left;
                        Mark(level, cx, cy);
                        continue;
                    }
                }
                if (cy == rows - 1) break;
                level.Rooms[cx, cy].Needed |= DigExits.Down;
                cy++;
                level.Rooms[cx, cy].Needed |= DigExits.Up;
                Mark(level, cx, cy);
                dir = random.Next(2) == 0 ? -1 : 1;
            }
        }

        private static void Mark(DigLevelResult level, int x, int y)
        {
            level.Rooms[x, y].OnRoute = true;
            level.Route.Add(new Point(x, y));
        }

        // ---------- templates ----------

        private static void PickTemplates(DigLevelResult level, Random random, DigLevelSpec spec, int cols, int rows)
        {
            int biome = level.BiomeIndex;
            var entry = level.Route[0];
            var lift = level.Route[^1];
            foreach (var p in level.Route)
            {
                var room = level.Rooms[p.X, p.Y];
                var kind = p == entry ? DigRoomKind.Entry : p == lift ? (spec.Station ? DigRoomKind.Station : DigRoomKind.Lift) : DigRoomKind.Room;
                Assign(room, random, biome, kind, room.Needed, required: true);
            }

            var spare = new List<DigLevelRoom>();
            foreach (var room in level.Rooms)
                if (!room.OnRoute) spare.Add(room);
            Shuffle(spare, random);

            // Detours off the route: each special at most once per level.
            var specials = new List<(DigRoomKind kind, string name, double chance)>
            {
                (DigRoomKind.Special, "cache-den", 0.55),
                (DigRoomKind.Special, "relic-vault", 0.35),
                (DigRoomKind.Special, "nest-hollow", 0.45),
                (DigRoomKind.Special, "rescue-pit", 0.2),
            };
            if (!spec.Station) specials.Insert(0, (DigRoomKind.Shop, "shop-nook", 0.4));
            foreach (var (kind, name, chance) in specials)
            {
                if (spare.Count == 0) break;
                if (random.NextDouble() >= chance) continue;
                var template = Find(name);
                if (template == null || !template.AllowsBiome(biome)) continue;
                var room = spare[^1];
                spare.RemoveAt(spare.Count - 1);
                room.Template = template;
                room.Mirrored = random.Next(2) == 0;
            }
            foreach (var room in spare)
                Assign(room, random, biome, DigRoomKind.Room, DigExits.None, required: false);
        }

        public static DigRoomTemplate Find(string name)
        {
            foreach (var t in DigRoomTemplates.All)
                if (t.Name == name) return t;
            return null;
        }

        /// <summary>Picks a template of <paramref name="kind"/> for the biome whose exits (maybe mirrored) cover
        /// <paramref name="needed"/>; biome-only templates weigh double so each biome has its own flavour.</summary>
        private static void Assign(DigLevelRoom room, Random random, int biome, DigRoomKind kind, DigExits needed, bool required)
        {
            var options = new List<(DigRoomTemplate t, bool mirrored, int weight)>();
            foreach (var t in DigRoomTemplates.All)
            {
                if (t.Kind != kind || !t.AllowsBiome(biome)) continue;
                int weight = t.Biomes.Length == 1 ? 2 : 1;
                for (int m = 0; m < 2; m++)
                    if ((t.ExitsFor(m == 1) & needed) == needed) options.Add((t, m == 1, weight));
            }
            if (options.Count == 0)
            {
                if (required) throw new InvalidOperationException($"no {kind} template covers exits {needed} in biome {biome}");
                return;
            }
            int total = 0;
            foreach (var o in options) total += o.weight;
            int pick = random.Next(total);
            foreach (var o in options)
            {
                pick -= o.weight;
                if (pick >= 0) continue;
                room.Template = o.t;
                room.Mirrored = o.mirrored;
                return;
            }
        }

        private static void Shuffle<T>(List<T> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        // ---------- chars ----------

        private static char[,] BuildCharGrid(DigLevelResult level, Random random, int cols, int rows)
        {
            int w = cols * DigRoomTemplates.Width, h = rows * DigRoomTemplates.Height;
            var chars = new char[w, h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) chars[x, y] = '#';

            var chunks = new List<DigRoomTemplate>();
            foreach (var c in DigRoomTemplates.Chunks)
                if (c.AllowsBiome(level.BiomeIndex)) chunks.Add(c);

            foreach (var room in level.Rooms)
            {
                if (room.Template == null) continue;
                int ox = room.Grid.X * DigRoomTemplates.Width, oy = room.Grid.Y * DigRoomTemplates.Height;
                for (int y = 0; y < DigRoomTemplates.Height; y++)
                    for (int x = 0; x < DigRoomTemplates.Width; x++)
                        chars[ox + x, oy + y] = room.Template.At(x, y, room.Mirrored);

                // Chunk slots: each 5x3 block of '?' gets a random chunk (maybe mirrored).
                for (int y = 0; y < DigRoomTemplates.Height; y++)
                    for (int x = 0; x < DigRoomTemplates.Width; x++)
                    {
                        if (chars[ox + x, oy + y] != '?') continue;
                        var chunk = chunks[random.Next(chunks.Count)];
                        bool flip = random.Next(2) == 0;
                        for (int cy = 0; cy < DigRoomTemplates.ChunkHeight; cy++)
                            for (int cx = 0; cx < DigRoomTemplates.ChunkWidth; cx++)
                            {
                                int gx = ox + x + cx, gy = oy + y + cy;
                                if (gx < ox + DigRoomTemplates.Width && gy < oy + DigRoomTemplates.Height && chars[gx, gy] == '?')
                                    chars[gx, gy] = chunk.At(cx, cy, flip);
                            }
                    }
            }
            return chars;
        }

        // ---------- raster ----------

        private static void Rasterize(DigLevelResult level, char[,] chars, int seed)
        {
            int w = level.Width, h = level.Height;
            var cells = level.Cells;
            for (int i = 0; i < cells.Length; i++) cells[i] = (byte)DigCellType.Bedrock;

            int gw = chars.GetLength(0), gh = chars.GetLength(1);
            int areaW = gw * DigRoomTemplates.CellsPerChar, areaH = gh * DigRoomTemplates.CellsPerChar;
            // Warp offsets on a 4-cell lattice, bilinear in between (cheap enough to build hundreds of levels in tests).
            const int Lattice = 4;
            int lw = areaW / Lattice + 2, lh = areaH / Lattice + 2;
            var warpX = new float[lw * lh];
            var warpY = new float[lw * lh];
            for (int ly = 0; ly < lh; ly++)
                for (int lx = 0; lx < lw; lx++)
                {
                    float px = lx * Lattice, py = ly * Lattice;
                    warpX[ly * lw + lx] = DigWorldGenerator.FractalNoise(px * 0.055f, py * 0.055f, seed + 11, 3, 0.55f) - 0.5f;
                    warpY[ly * lw + lx] = DigWorldGenerator.FractalNoise(px * 0.055f, py * 0.055f, seed + 23, 3, 0.55f) - 0.5f;
                }

            char CharAt(float fx, float fy)
            {
                int cx = Math.Clamp((int)MathF.Floor(fx / DigRoomTemplates.CellsPerChar), 0, gw - 1);
                int cy = Math.Clamp((int)MathF.Floor(fy / DigRoomTemplates.CellsPerChar), 0, gh - 1);
                return chars[cx, cy];
            }

            // How much of the neighbourhood is of a kind: bilinear between char centres, so diagonals and corners come
            // out as smooth slopes, not 8-cell stairs (thresholded at 0.5 plus a little noise below).
            float Coverage(float fx, float fy, Func<char, bool> kind)
            {
                float u = fx / DigRoomTemplates.CellsPerChar - 0.5f, v = fy / DigRoomTemplates.CellsPerChar - 0.5f;
                int i0 = (int)MathF.Floor(u), j0 = (int)MathF.Floor(v);
                float tu = u - i0, tv = v - j0;
                float K(int i, int j) => kind(chars[Math.Clamp(i, 0, gw - 1), Math.Clamp(j, 0, gh - 1)]) ? 1f : 0f;
                return Lerp2(K(i0, j0), K(i0 + 1, j0), K(i0, j0 + 1), K(i0 + 1, j0 + 1), tu, tv);
            }
            Func<char, bool> isOpen = DigRoomTemplates.IsOpen, isBedrock = c => c == 'B', isMagma = c => c == 'm';

            var biome = level.BiomeIndex;
            for (int ay = 0; ay < areaH; ay++)
            {
                int y = level.SurfaceY + ay;
                if (y >= h - Border) break;
                int ly0 = ay / Lattice;
                float ty = (ay - ly0 * Lattice) / (float)Lattice;
                for (int ax = 0; ax < areaW; ax++)
                {
                    int x = level.OffsetX + ax;
                    if (x >= w - Border) break;
                    int lx0 = ax / Lattice;
                    float tx = (ax - lx0 * Lattice) / (float)Lattice;
                    int i00 = ly0 * lw + lx0;
                    float nx = Lerp2(warpX[i00], warpX[i00 + 1], warpX[i00 + lw], warpX[i00 + lw + 1], tx, ty);
                    float ny = Lerp2(warpY[i00], warpY[i00 + 1], warpY[i00 + lw], warpY[i00 + lw + 1], tx, ty);
                    float sx = ax + nx * 2f * WarpCells, sy = ay + ny * 2f * WarpCells;
                    float hx = ax + nx * 2f * HardWarpCells, hy = ay + ny * 2f * HardWarpCells;
                    // Edge grain: a little per-cell jitter on the thresholds (crunchy rims, still mostly smooth).
                    float grain = (nx - ny) * 0.18f;

                    DigCellType cell;
                    if (Coverage(hx, hy, isBedrock) > 0.5f + grain * 0.3f) cell = DigCellType.Bedrock;
                    else if (biome == 2 && Coverage(hx, hy, isMagma) > 0.5f + grain * 0.3f) cell = DigCellType.Magma;
                    else if (Coverage(sx, sy, isOpen) > 0.5f + grain) cell = DigCellType.Empty;
                    else
                    {
                        char soft = CharAt(sx, sy);
                        cell = Material(DigRoomTemplates.IsOpen(soft) || soft == 'B' || soft == 'm' ? '#' : soft, x, y, biome, seed);
                    }
                    cells[y * w + x] = (byte)cell;
                }
            }
        }

        private static float Lerp2(float a, float b, float c, float d, float tx, float ty)
        {
            float top = a + (b - a) * tx, bottom = c + (d - c) * tx;
            return top + (bottom - top) * ty;
        }

        private static float CellNoise(int x, int y, int seed, float scale) => DigWorldGenerator.FractalNoise(x * scale, y * scale, seed, 2, 0.5f);

        /// <summary>Solid cell for a template char: the biome's rock with regions of its other stones, dirt, hard stone or ore.</summary>
        private static DigCellType Material(char c, int x, int y, int biome, int seed)
        {
            switch (c)
            {
                case 'd': return DigCellType.Dirt;
                case 's': return HardStone(biome);
                case 'g': return CellNoise(x, y, seed + 61, 0.22f) > TemplateOre ? DigCellType.Gold : Fill(x, y, biome, seed);
                case 'i': return CellNoise(x, y, seed + 67, 0.22f) > TemplateOre ? DigCellType.Iron : Fill(x, y, biome, seed);
                case 'c': return CellNoise(x, y, seed + 71, 0.22f) > TemplateOre + 0.02f ? (biome == 2 ? DigCellType.Crystal : DigCellType.Gold) : Fill(x, y, biome, seed);
                case 'o':
                    if (CellNoise(x, y, seed + 73, 0.22f) <= TemplateOre) return Fill(x, y, biome, seed);
                    float pick = CellNoise(x, y, seed + 79, 0.05f);
                    return biome switch
                    {
                        0 => pick > 0.62f ? DigCellType.Iron : DigCellType.Gold,
                        1 => pick > 0.5f ? DigCellType.Iron : DigCellType.Gold,
                        _ => pick > 0.55f ? DigCellType.Crystal : DigCellType.Gold,
                    };
                default: return Fill(x, y, biome, seed);
            }
        }

        /// <summary>Noise threshold for the templates' ore chars (higher = sparser veins; 0.44 before the reasons pass,
        /// which moved most of a level's value into the pockets; 0.62 before the economy pass, see DigEconomy).</summary>
        public const float TemplateOre = DigEconomy.TemplateOre;

        public static DigCellType HardStone(int biome) => biome switch { 0 => DigCellType.Stone, 1 => DigCellType.Andesite, _ => DigCellType.Granite };

        private static DigCellType Fill(int x, int y, int biome, int seed)
        {
            float n = CellNoise(x, y, seed + 31, 0.03f);
            switch (biome)
            {
                case 0: return n > 0.66f ? DigCellType.Stone : DigCellType.Dirt;
                case 1:
                {
                    if (n < 0.24f) return DigCellType.Dirt;
                    float r = CellNoise(x, y, seed + 47, 0.02f);
                    return r < 0.36f ? DigCellType.Andesite : r > 0.66f ? DigCellType.Diorite : DigCellType.Stone;
                }
                default:
                {
                    if (n < 0.3f) return DigCellType.Stone;
                    float r = CellNoise(x, y, seed + 53, 0.02f);
                    return r > 0.72f ? DigCellType.Diorite : DigCellType.Granite;
                }
            }
        }

        // ---------- markers ----------

        private static Vector2 CellCenter(DigLevelResult level, int cx, int cy) =>
            new Vector2(level.OffsetX + cx * DigRoomTemplates.CellsPerChar + 4, level.SurfaceY + cy * DigRoomTemplates.CellsPerChar + 4);

        private static void PlaceMarkers(DigLevelResult level, char[,] chars, Random random)
        {
            int gw = chars.GetLength(0), gh = chars.GetLength(1);
            for (int cy = 0; cy < gh; cy++)
                for (int cx = 0; cx < gw; cx++)
                {
                    char c = chars[cx, cy];
                    var at = CellCenter(level, cx, cy);
                    switch (c)
                    {
                        case 'E': level.Spawn = at; break;
                        case 'L': level.Lift = new Vector2(at.X, level.SurfaceY + (cy + 1) * DigRoomTemplates.CellsPerChar); break;
                        case 'S': level.ShopSlots.Add(new Vector2(at.X, level.SurfaceY + (cy + 1) * DigRoomTemplates.CellsPerChar)); break;
                        case 'R': level.Relic = at; break;
                        case 'N': level.Nest = at; break;
                        case 'H': level.RescueSpots.Add(at); break;
                        case 'F': level.FuelCanisters.Add(at); break;
                        case '*': level.BombCharges.Add(at); break;
                        case 'b': level.Bats.Add(at); break;
                        case 'e':
                            if (level.BiomeIndex == 0) level.Bats.Add(at);
                            else if (level.BiomeIndex == 1 || random.Next(2) == 0) level.Crawlers.Add(at);
                            else level.Burrowers.Add(at);
                            break;
                        case '=':
                            int bw = random.Next(7, 11), bh = random.Next(3, 5);
                            level.Bars.Add(new DigResourceBarSpawn
                            {
                                Position = new Vector2(at.X - bw / 2, at.Y - bh / 2),
                                Size = new Point(bw, bh),
                                Type = random.Next(3) == 0 ? DigResourceBarType.Iron : DigResourceBarType.Gold,
                            });
                            break;
                    }
                }
            // The relic sits in a chamber the template drew; make sure it is open and lit at its spot.
            if (level.Relic.HasValue) CarveBox(level, (int)level.Relic.Value.X - 6, (int)level.Relic.Value.Y - 8, 12, 12);
            if (level.Nest.HasValue) CarveBox(level, (int)level.Nest.Value.X - 9, (int)level.Nest.Value.Y - 10, 18, 14);
            // Bars sit in solid rock: fill their footprint with the biome's rock so they are not floating.
            foreach (var bar in level.Bars)
                for (int y = (int)bar.Position.Y; y < bar.Position.Y + bar.Size.Y; y++)
                    for (int x = (int)bar.Position.X; x < bar.Position.X + bar.Size.X; x++)
                        if (InArea(level, x, y) && level.Cells[y * level.Width + x] != (byte)DigCellType.Bedrock)
                            level.Cells[y * level.Width + x] = (byte)HardStone(level.BiomeIndex);
        }

        private static bool InArea(DigLevelResult level, int x, int y) =>
            x >= level.OffsetX && y >= level.SurfaceY && x < level.Width - Border && y < level.Height - Border;

        private static void CarveBox(DigLevelResult level, int x0, int y0, int w, int h)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    if (InArea(level, x, y) && level.Cells[y * level.Width + x] != (byte)DigCellType.Bedrock)
                        level.Cells[y * level.Width + x] = (byte)DigCellType.Empty;
        }

        private static void Paint(DigLevelResult level, int x0, int y0, int w, int h, DigCellType type)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    if (InArea(level, x, y)) level.Cells[y * level.Width + x] = (byte)type;
        }

        /// <summary>The lift stands in a clear bay on a bedrock slab; the entry and the station shop are clear too.</summary>
        private static void ClearLiftAndEntry(DigLevelResult level)
        {
            int lx = (int)level.Lift.X, ly = (int)level.Lift.Y;
            for (int y = ly - LiftBayHeight; y < ly; y++)
                for (int x = lx - LiftBayHalfWidth; x <= lx + LiftBayHalfWidth; x++)
                    if (InArea(level, x, y)) level.Cells[y * level.Width + x] = (byte)DigCellType.Empty;
            Paint(level, lx - LiftBayHalfWidth - 2, ly, LiftBayHalfWidth * 2 + 5, 6, DigCellType.Bedrock);
            CarveBox(level, (int)level.Spawn.X - 7, (int)level.Spawn.Y - 8, 14, 16);
            // One shop counter per nook (DigShop.Counters): a clear bay for the keeper and the counter, a bedrock floor.
            foreach (var (floor, slots) in DigShop.Counters(level.ShopSlots))
            {
                int w = DigShop.CounterWidth(slots);
                int left = (int)MathF.Round(floor.X - w / 2f);
                CarveBox(level, left - 12, (int)floor.Y - 26, w + 24, 26); // room for the board over it
                Paint(level, left - 2, (int)floor.Y, w + 4, 4, DigCellType.Bedrock);
            }
        }

        // ---------- ore, magma ----------

        private static void ScatterOre(DigLevelResult level, Random random, float richness, int seed)
        {
            int area = (level.Width - Border * 2) * (level.Height - level.SurfaceY - Border);
            float scale = area / (1280f * 528f) * Math.Max(0.5f, richness) * DigReasonsRules.RouteOreShare; // pockets carry the value now
            int Count(int n) => Math.Max(1, (int)MathF.Round(n * scale));
            int gold = level.BiomeIndex switch { 0 => 70, 1 => 50, _ => 44 };
            int iron = level.BiomeIndex switch { 0 => 24, 1 => 52, _ => 26 };
            int crystal = level.BiomeIndex == 2 ? 26 : 0;
            Scatter(level, random, Count(gold), DigCellType.Gold, 2, 5, 0.85); // sparse route specks (was 3-7)
            Scatter(level, random, Count(iron), DigCellType.Iron, 3, 6, 0.92);
            if (crystal > 0) Scatter(level, random, Count(crystal), DigCellType.Crystal, 2, 5, 0.85);
        }

        /// <summary>Turns part of the level's gold (template veins and route specks) into the biome's signature ore
        /// (DigOres: COPPER / COBALT / EMBERITE, worth twice the gold), in coherent patches. No random draws.</summary>
        private static void AddSignatureOre(DigLevelResult level, int seed)
        {
            for (int i = 0; i < level.Cells.Length; i++)
                if (level.Cells[i] == (byte)DigCellType.Gold)
                    level.Cells[i] = (byte)DigOres.GoldOrSignature(level.BiomeIndex, i % level.Width, i / level.Width, seed, DigOres.SignatureShareRoute);
        }

        private static void Scatter(DigLevelResult level, Random random, int count, DigCellType ore, int minRadius, int maxRadius, double density)
        {
            int w = level.Width;
            for (int n = 0; n < count; n++)
            {
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    int cx = random.Next(level.OffsetX + 6, level.Width - Border - 6);
                    int cy = random.Next(level.SurfaceY + 6, level.Height - Border - 6);
                    var cell = (DigCellType)level.Cells[cy * w + cx];
                    if (cell == DigCellType.Empty || cell == DigCellType.Bedrock || cell == DigCellType.Magma) continue;
                    if (!DigWorldGenerator.HasAdjacentOpen(level.Cells, level.Width, level.Height, cx, cy) && random.Next(4) != 0) continue;
                    int r = random.Next(minRadius, maxRadius + 1);
                    for (int y = cy - r; y <= cy + r; y++)
                        for (int x = cx - r; x <= cx + r; x++)
                        {
                            if (!InArea(level, x, y) || (x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r) continue;
                            var c = (DigCellType)level.Cells[y * w + x];
                            if (c == DigCellType.Empty || c == DigCellType.Bedrock || c == DigCellType.Magma) continue;
                            if (random.NextDouble() < density) level.Cells[y * w + x] = (byte)ore;
                        }
                    break;
                }
            }
        }

        /// <summary>MAGMA DEEP: extra magma pockets in the rock of rooms off the route (never across it).</summary>
        private static void AddMagmaPockets(DigLevelResult level, Random random)
        {
            if (level.BiomeIndex != 2) return;
            foreach (var room in level.Rooms)
            {
                if (room.OnRoute) continue;
                int x0 = level.OffsetX + room.Grid.X * DigRoomTemplates.RoomCellsX, y0 = level.SurfaceY + room.Grid.Y * DigRoomTemplates.RoomCellsY;
                for (int k = 0; k < 2; k++)
                {
                    int cx = x0 + random.Next(30, DigRoomTemplates.RoomCellsX - 30), cy = y0 + random.Next(30, DigRoomTemplates.RoomCellsY - 30);
                    int r = random.Next(5, 10);
                    if (level.Cells[cy * level.Width + cx] == (byte)DigCellType.Empty) continue;
                    // A lumpy blob, not a perfect circle (a buried round pocket read as a disc floating in the rock).
                    // The wobble comes from the centre, not the random stream, so every other roll stays the same.
                    float p1 = (cx * 73 + cy * 37) % 628 * 0.01f, p2 = (cx * 19 + cy * 91) % 628 * 0.01f;
                    for (int y = cy - r; y <= cy + r; y++)
                        for (int x = cx - r; x <= cx + r; x++)
                        {
                            if (!InArea(level, x, y) || level.Cells[y * level.Width + x] == (byte)DigCellType.Empty) continue;
                            float a = MathF.Atan2(y - cy, x - cx);
                            float edge = r * (0.68f + 0.32f * (0.5f + 0.3f * MathF.Sin(3f * a + p1) + 0.2f * MathF.Sin(5f * a + p2)));
                            if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= edge * edge) level.Cells[y * level.Width + x] = (byte)DigCellType.Magma;
                        }
                    level.MagmaGlows.Add(new Vector2(cx, cy));
                }
            }
            // Template magma glows too (one light per pool, roughly).
            for (int y = level.SurfaceY; y < level.Height - Border; y += 24)
                for (int x = level.OffsetX; x < level.Width - Border; x += 24)
                    if (level.Cells[y * level.Width + x] == (byte)DigCellType.Magma) level.MagmaGlows.Add(new Vector2(x, y));
        }

        // ---------- walls ----------

        private static void PaintWalls(DigLevelResult level, int seed)
        {
            int w = level.Width;
            byte wall = (byte)(level.BiomeIndex switch { 0 => DigWallType.Dirt, 1 => DigWallType.Stone, _ => DigWallType.Granite });
            for (int y = level.SurfaceY; y < level.Height - Border; y++)
                for (int x = level.OffsetX; x < w - Border; x++)
                {
                    int i = y * w + x;
                    if (level.Cells[i] != (byte)DigCellType.Empty) continue;
                    if (CellNoise(x, y, seed + 701, 0.012f) > 0.42f) level.Walls[i] = wall;
                }
            foreach (var slot in level.ShopSlots)
                for (int y = (int)slot.Y - 40; y < slot.Y; y++)
                    for (int x = (int)slot.X - 24; x < slot.X + 24; x++)
                        if (InArea(level, x, y) && level.Cells[y * w + x] == (byte)DigCellType.Empty)
                            level.Walls[y * w + x] = (byte)DigWallType.Shop;
        }

        // ---------- enemies, pickups ----------

        private static void PlaceEnemiesAndPickups(DigLevelResult level, Random random)
        {
            var c = level.Cells;
            int w = level.Width, h = level.Height;
            int minY = level.SurfaceY + 30;
            bool FarFromStart(Vector2 p) => Vector2.Distance(p, level.Spawn) > 90f && Vector2.Distance(p, level.Lift) > 40f;

            int extraBats = level.BiomeIndex == 0 ? 5 : 2;
            int extraCrawlers = level.BiomeIndex == 0 ? 0 : 4;
            int extraBurrowers = level.BiomeIndex == 2 ? 3 : 0;
            for (int i = 0; i < extraBats; i++)
                if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, h - Border - 10, 8, 5, out var p) && FarFromStart(p)) level.Bats.Add(p);
            for (int i = 0; i < extraCrawlers; i++)
                if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, h - Border - 10, 4, 4, out var p) && FarFromStart(p)) level.Crawlers.Add(p);
            for (int i = 0; i < extraBurrowers; i++)
                level.Burrowers.Add(new Vector2(random.Next(level.OffsetX + 20, w - Border - 20), random.Next(minY + 40, h - Border - 16)));
            level.Bats.RemoveAll(p => !FarFromStart(p));
            for (int i = 0; i < level.Crawlers.Count; i++) level.Crawlers[i] = DigWorldGenerator.DropToFloor(c, w, h, level.Crawlers[i], 60);
            level.Crawlers.RemoveAll(p => !FarFromStart(p));

            // A couple of fuel canisters and a bomb charge lying about, besides the ones the templates place.
            for (int i = 0; i < 2; i++)
                if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, h - Border - 10, 4, 4, out var p)) level.FuelCanisters.Add(p);
            if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, h - Border - 10, 4, 4, out var b)) level.BombCharges.Add(b);
            for (int i = 0; i < level.FuelCanisters.Count; i++) level.FuelCanisters[i] = DigWorldGenerator.DropToFloor(c, w, h, level.FuelCanisters[i], 60);
            for (int i = 0; i < level.BombCharges.Count; i++) level.BombCharges[i] = DigWorldGenerator.DropToFloor(c, w, h, level.BombCharges[i], 60);
            for (int i = 0; i < level.RescueSpots.Count; i++) level.RescueSpots[i] = DigWorldGenerator.DropToFloor(c, w, h, level.RescueSpots[i], 30);

            // Pressure hook: wide open ceilings (air below, rock above) where a cave-in system can start.
            for (int y = level.SurfaceY + 16; y < h - Border - 16; y += 32)
                for (int x = level.OffsetX + 16; x < w - Border - 16; x += 32)
                    if (c[y * w + x] == (byte)DigCellType.Empty && c[(y - 8) * w + x] != (byte)DigCellType.Empty && c[(y - 8) * w + x] != (byte)DigCellType.Bedrock)
                        level.PressurePoints.Add(new Vector2(x, y - 8));
        }
    }
}
