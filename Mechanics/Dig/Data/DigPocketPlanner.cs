using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>One ore pocket the generator placed (DigShiftFactory turns it into a DigOrePocketComponent entity).</summary>
    public sealed class DigPocketSpawn
    {
        public Vector2 Center;
        public int Radius;
        public DigPocketKind Kind;
        public Point Room;
        public bool OnRouteRoom;
        public int OreCells;
        public int Value;
        public bool Gem;
    }

    /// <summary>An enemy the generator placed for the reasons-to-dig set (DigCritterSystem kinds).</summary>
    public struct DigCritterSpawn
    {
        public DigEnemyKind Kind;
        public Vector2 At;
        /// <summary>threat:new only: damage override (0 = the kind's own), hunts by sound, placed on the route.</summary>
        public float Damage;
        public bool Hunter;
        public bool Threat;

        public DigCritterSpawn(DigEnemyKind kind, Vector2 at)
        {
            Kind = kind;
            At = at;
            Damage = 0f;
            Hunter = false;
            Threat = false;
        }
    }

    /// <summary>
    /// Places the ore pockets that make leaving the route worth it (2-4 per level) and the biome's new enemies.
    /// Pockets go in rooms off the guaranteed route (route rooms only as a fallback, and then far from the room's
    /// middle), never near the spawn or the lift, never touching bedrock or magma, and only where the pickaxe can reach
    /// (one flood from the spawn, <see cref="DigLevelSolver.Flood"/>). Each is one of:
    /// HARD SHELL (gem core + gold ring sealed in the biome's hard stone), THIN CEILING (the vein is the roof of a
    /// sealed chamber with air above it: mine it and the slab comes down), GUARDED (an open side chamber whose wall is a
    /// vein, with a grub / mimics / fire bat living on it) or NEST (the same with a nest heart). Uses its own random so
    /// the rest of the level keeps its layout.
    /// </summary>
    public static class DigPocketPlanner
    {
        public static void Place(DigLevelResult level, int seed)
        {
            var random = new Random(unchecked(seed * 7 + 0x2f6b));
            var reach = DigLevelSolver.Flood(level.Cells, level.Width, level.Height, level.Spawn);
            int target = random.Next(DigReasonsRules.MinPockets, DigReasonsRules.MaxPockets + 1);
            var kinds = KindsFor(level.BiomeIndex, random);

            var rooms = new List<DigLevelRoom>();
            var routeRooms = new List<DigLevelRoom>();
            var entry = level.Route.Count > 0 ? level.Route[0] : new Point(-1, -1);
            var lift = level.Route.Count > 0 ? level.Route[^1] : new Point(-1, -1);
            foreach (var room in level.Rooms)
            {
                if (room.Template == null || room.Template.Kind == DigRoomKind.Shop) continue;
                if (!room.OnRoute) rooms.Add(room);
                else if (room.Grid != entry && room.Grid != lift) routeRooms.Add(room);
            }
            Shuffle(rooms, random);
            Shuffle(routeRooms, random);

            bool nestUsed = level.Nest.HasValue;
            foreach (var room in rooms)
            {
                if (level.Pockets.Count >= target) break;
                TryPlace(level, room, false, kinds, random, reach, ref nestUsed, seed);
            }
            foreach (var room in routeRooms)
            {
                if (level.Pockets.Count >= DigReasonsRules.MinPockets) break;
                TryPlace(level, room, true, kinds, random, reach, ref nestUsed, seed);
            }
            // Still short (cramped layouts): any off-route room again, a second pocket in it.
            foreach (var room in rooms)
            {
                if (level.Pockets.Count >= DigReasonsRules.MinPockets) break;
                TryPlace(level, room, false, kinds, random, reach, ref nestUsed, seed);
            }
            PlaceCritters(level, random);
        }

        private static List<DigPocketKind> KindsFor(int biome, Random random)
        {
            var list = biome switch
            {
                0 => new List<DigPocketKind> { DigPocketKind.Guarded, DigPocketKind.ThinCeiling, DigPocketKind.HardShell, DigPocketKind.Nest },
                1 => new List<DigPocketKind> { DigPocketKind.Guarded, DigPocketKind.ThinCeiling, DigPocketKind.HardShell, DigPocketKind.Guarded },
                _ => new List<DigPocketKind> { DigPocketKind.Guarded, DigPocketKind.HardShell, DigPocketKind.ThinCeiling, DigPocketKind.Nest },
            };
            // The first stays a guarded one (a reason to fight); the rest in random order.
            var rest = list.GetRange(1, list.Count - 1);
            Shuffle(rest, random);
            rest.Insert(0, list[0]);
            return rest;
        }

        private static bool TryPlace(DigLevelResult level, DigLevelRoom room, bool routeRoom, List<DigPocketKind> kinds, Random random, DigLevelSolver.ReachMap reach, ref bool nestUsed, int seed)
        {
            var kind = kinds[level.Pockets.Count % kinds.Count];
            if (kind == DigPocketKind.Nest && nestUsed) kind = DigPocketKind.Guarded;
            int x0 = level.OffsetX + room.Grid.X * DigRoomTemplates.RoomCellsX, y0 = level.SurfaceY + room.Grid.Y * DigRoomTemplates.RoomCellsY;
            var roomCenter = new Vector2(x0 + DigRoomTemplates.RoomCellsX / 2f, y0 + DigRoomTemplates.RoomCellsY / 2f);
            int outer = kind switch { DigPocketKind.ThinCeiling => 24, DigPocketKind.HardShell => DigReasonsRules.GemCoreMax + DigReasonsRules.VeinRing + DigReasonsRules.ShellThickness + 1, _ => 22 };
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int cx = random.Next(x0 + DigReasonsRules.PocketMarginX, x0 + DigRoomTemplates.RoomCellsX - DigReasonsRules.PocketMarginX);
                int cy = random.Next(y0 + DigReasonsRules.PocketMarginY, y0 + DigRoomTemplates.RoomCellsY - DigReasonsRules.PocketMarginY);
                var c = new Vector2(cx, cy);
                if (Vector2.Distance(c, level.Spawn) < DigReasonsRules.PocketClearance || Vector2.Distance(c, level.Lift) < DigReasonsRules.PocketClearance) continue;
                if (routeRoom && Vector2.Distance(c, roomCenter) < 90f) continue; // route rooms: corners only
                bool clash = false;
                foreach (var p in level.Pockets) if (Vector2.Distance(p.Center, c) < p.Radius + outer + 24) { clash = true; break; }
                foreach (var s in level.ShopSlots) if (Vector2.Distance(s, c) < outer + 30) clash = true;
                if (level.Relic.HasValue && Vector2.Distance(level.Relic.Value, c) < outer + 24) clash = true;
                if (level.Nest.HasValue && Vector2.Distance(level.Nest.Value, c) < outer + 24) clash = true;
                foreach (var s in level.RescueSpots) if (Vector2.Distance(s, c) < outer + 20) clash = true;
                if (clash) continue;
                if (HasUncuttable(level, cx, cy, outer + 4)) continue;
                float solid = SolidShare(level, cx, cy, outer);
                if (solid < (kind == DigPocketKind.Guarded || kind == DigPocketKind.Nest ? 0.55f : 0.8f)) continue;
                if (!reach.CanReach(c, outer + 6)) continue;

                var spawn = new DigPocketSpawn { Center = c, Kind = kind, Radius = outer, Room = room.Grid, OnRouteRoom = routeRoom };
                switch (kind)
                {
                    case DigPocketKind.HardShell: BuildHardShell(level, spawn, random, seed); break;
                    case DigPocketKind.ThinCeiling: BuildThinCeiling(level, spawn, random, seed); break;
                    default: BuildChamber(level, spawn, random, seed); break;
                }
                if (kind == DigPocketKind.Nest) nestUsed = true;
                spawn.Value = Value(level, spawn);
                if (spawn.Value < DigReasonsRules.MinPocketValue * level.Biome.GoldPerCell)
                {
                    // Came out thin (it met open cave): a gem cluster at its heart makes it worth the trip.
                    GemCore(level, cx, cy, 3);
                    spawn.Gem = true;
                    spawn.Value = Value(level, spawn);
                }
                level.Pockets.Add(spawn);
                return true;
            }
            return false;
        }

        // ---------- shapes ----------

        private static float Wobble(int x, int y, int seed) => 0.85f + 0.3f * DigWorldGenerator.FractalNoise(x * 0.18f, y * 0.18f, seed + 911, 2, 0.5f);

        private static void BuildHardShell(DigLevelResult level, DigPocketSpawn p, Random random, int seed)
        {
            int core = random.Next(DigReasonsRules.GemCoreMin, DigReasonsRules.GemCoreMax + 1);
            int ring = core + DigReasonsRules.VeinRing, shell = ring + DigReasonsRules.ShellThickness;
            var hard = DigLevelGenerator.HardStone(level.BiomeIndex);
            int cx = (int)p.Center.X, cy = (int)p.Center.Y;
            for (int y = cy - shell - 2; y <= cy + shell + 2; y++)
                for (int x = cx - shell - 2; x <= cx + shell + 2; x++)
                {
                    if (!InArea(level, x, y)) continue;
                    float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / Wobble(x, y, seed);
                    int i = y * level.Width + x;
                    if (d <= core + 0.5f) Set(level, i, DigCellType.Gem, p);
                    else if (d <= ring) Set(level, i, random.NextDouble() < DigEconomy.ShellRingGold ? DigCellType.Gold : hard, p);
                    else if (d <= shell && level.Cells[i] != (byte)DigCellType.Empty) Set(level, i, hard, p);
                }
            p.Gem = true;
            p.Radius = shell;
        }

        private static void GemCore(DigLevelResult level, int cx, int cy, int r)
        {
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (InArea(level, x, y) && (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r + 1)
                        level.Cells[y * level.Width + x] = DigLevelSolver.IsBlocking(level.Cells[y * level.Width + x]) ? level.Cells[y * level.Width + x] : (byte)DigCellType.Gem;
        }

        private static void BuildThinCeiling(DigLevelResult level, DigPocketSpawn p, Random random, int seed)
        {
            // Chamber (sealed) under a 6-row vein; an air gap over the vein's middle so the vein is a bridge.
            int cx = (int)p.Center.X, cy = (int)p.Center.Y;
            int halfW = 20, chamberH = 14, band = 5, gap = 6;
            var hard = DigLevelGenerator.HardStone(level.BiomeIndex);
            for (int y = cy - band - gap; y <= cy + chamberH; y++)
                for (int x = cx - halfW - 2; x <= cx + halfW + 2; x++)
                {
                    if (!InArea(level, x, y)) continue;
                    int i = y * level.Width + x;
                    int dx = Math.Abs(x - cx);
                    float edge = halfW * Wobble(x, y, seed);
                    if (y > cy) { if (dx <= edge && y < cy + chamberH - (dx > edge - 4 ? 2 : 0)) level.Cells[i] = (byte)DigCellType.Empty; }
                    else if (y > cy - band)
                    {
                        if (dx > edge + 2) continue;
                        // The vein: gem in the middle third, rich gold either side.
                        var ore = dx < 4 ? DigCellType.Gem : random.NextDouble() < DigEconomy.ChamberVeinGold ? DigCellType.Gold : hard;
                        Set(level, i, ore, p);
                    }
                    else if (dx <= edge - 6) level.Cells[i] = (byte)DigCellType.Empty; // the gap above
                }
            p.Gem = true;
            p.Radius = halfW + 2;
        }

        private static void BuildChamber(DigLevelResult level, DigPocketSpawn p, Random random, int seed)
        {
            int cx = (int)p.Center.X, cy = (int)p.Center.Y;
            int rx = 17, ry = 9;
            // Open chamber with a flat-ish floor, a vein all round its wall, a gem cluster in the back wall.
            for (int y = cy - ry - 5; y <= cy + ry + 5; y++)
                for (int x = cx - rx - 5; x <= cx + rx + 5; x++)
                {
                    if (!InArea(level, x, y)) continue;
                    int i = y * level.Width + x;
                    float nx = (x - cx) / (float)rx, ny = (y - cy) / (float)ry;
                    float d = MathF.Sqrt(nx * nx + ny * ny) / Wobble(x, y, seed);
                    if (d <= 1f && y <= cy + ry - 3) level.Cells[i] = (byte)DigCellType.Empty;
                    else if (d <= 1.2f && y < cy + ry / 3 && level.Cells[i] != (byte)DigCellType.Empty && random.NextDouble() < 0.7)
                        Set(level, i, DigCellType.Gold, p); // the vein: walls and roof
                }
            int side = random.Next(2) == 0 ? -1 : 1;
            int gx = cx + side * (rx + 2), gy = cy - 2;
            for (int y = gy - 3; y <= gy + 3; y++)
                for (int x = gx - 3; x <= gx + 3; x++)
                    if (InArea(level, x, y) && (x - gx) * (x - gx) + (y - gy) * (y - gy) <= 9 && level.Cells[y * level.Width + x] != (byte)DigCellType.Empty)
                        Set(level, y * level.Width + x, DigCellType.Gem, p);
            p.Gem = true;
            p.Radius = rx + 4;
            OpenToNearestAir(level, cx, cy, rx, ry);

            var floor = DigWorldGenerator.DropToFloor(level.Cells, level.Width, level.Height, new Vector2(cx, cy), ry + 6);
            var floorLeft = DigWorldGenerator.DropToFloor(level.Cells, level.Width, level.Height, new Vector2(cx - rx / 2, cy), ry + 6);
            var floorRight = DigWorldGenerator.DropToFloor(level.Cells, level.Width, level.Height, new Vector2(cx + rx / 2, cy), ry + 6);
            if (p.Kind == DigPocketKind.Nest)
            {
                level.ExtraNests.Add(new Vector2(cx, floor.Y - 6));
                return;
            }
            switch (level.BiomeIndex)
            {
                case 0: level.Critters.Add(new DigCritterSpawn(DigEnemyKind.Grub, floor)); break;
                case 1:
                    level.Critters.Add(new DigCritterSpawn(DigEnemyKind.Mimic, side < 0 ? floorLeft : floorRight));
                    level.Critters.Add(new DigCritterSpawn(DigEnemyKind.Mimic, side < 0 ? floorRight : floorLeft));
                    break;
                default:
                    level.Critters.Add(new DigCritterSpawn(DigEnemyKind.FireBat, new Vector2(cx, cy - ry / 2)));
                    level.Critters.Add(new DigCritterSpawn(DigEnemyKind.Slug, floorLeft));
                    break;
            }
        }

        /// <summary>A short tunnel from a guarded chamber to the nearest open air within 40 px (a side room off a cave, not a sealed box).</summary>
        private static void OpenToNearestAir(DigLevelResult level, int cx, int cy, int rx, int ry)
        {
            Vector2? best = null;
            float bestD = float.MaxValue;
            for (int a = 0; a < 16; a++)
            {
                float angle = a / 16f * MathF.Tau;
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.6f);
                for (int r = rx + 6; r < rx + 46; r += 2)
                {
                    int x = cx + (int)(dir.X * r), y = cy + (int)(dir.Y * r);
                    if (!InArea(level, x, y)) break;
                    var cell = (DigCellType)level.Cells[y * level.Width + x];
                    if (DigLevelSolver.IsBlocking((byte)cell)) break;
                    if (cell == DigCellType.Empty && Open(level, x, y))
                    {
                        if (r < bestD) { bestD = r; best = new Vector2(x, y); }
                        break;
                    }
                }
            }
            if (!best.HasValue) return;
            var from = new Vector2(cx, cy + ry / 2f);
            float length = Vector2.Distance(from, best.Value);
            for (float t = 0; t <= length; t += 1.5f)
            {
                var at = Vector2.Lerp(from, best.Value, t / Math.Max(1f, length));
                for (int y = (int)at.Y - 4; y <= (int)at.Y + 3; y++)
                    for (int x = (int)at.X - 4; x <= (int)at.X + 4; x++)
                        if (InArea(level, x, y) && !DigLevelSolver.IsBlocking(level.Cells[y * level.Width + x])) level.Cells[y * level.Width + x] = (byte)DigCellType.Empty;
            }
        }

        private static bool Open(DigLevelResult level, int x, int y)
        {
            for (int dy = -3; dy <= 3; dy += 3)
                for (int dx = -3; dx <= 3; dx += 3)
                    if (!InArea(level, x + dx, y + dy) || level.Cells[(y + dy) * level.Width + x + dx] != 0) return false;
            return true;
        }

        private static void Set(DigLevelResult level, int i, DigCellType type, DigPocketSpawn p)
        {
            if (DigLevelSolver.IsBlocking(level.Cells[i])) return;
            // Vein gold is half the biome's signature ore (COPPER / COBALT / EMBERITE, DigOres), in coherent patches.
            if (type == DigCellType.Gold)
                type = DigOres.GoldOrSignature(level.BiomeIndex, i % level.Width, i / level.Width, (int)p.Center.X * 31 + (int)p.Center.Y, DigOres.SignatureShareVein);
            level.Cells[i] = (byte)type;
        }

        // ---------- checks ----------

        private static bool InArea(DigLevelResult level, int x, int y) =>
            x >= level.OffsetX && y >= level.SurfaceY && x < level.Width - DigLevelGenerator.Border && y < level.Height - DigLevelGenerator.Border;

        private static bool HasUncuttable(DigLevelResult level, int cx, int cy, int r)
        {
            for (int y = cy - r; y <= cy + r; y += 2)
                for (int x = cx - r; x <= cx + r; x += 2)
                {
                    if (!InArea(level, x, y)) return true;
                    if (DigLevelSolver.IsBlocking(level.Cells[y * level.Width + x])) return true;
                }
            return false;
        }

        private static float SolidShare(DigLevelResult level, int cx, int cy, int r)
        {
            int solid = 0, total = 0;
            for (int y = cy - r; y <= cy + r; y += 2)
                for (int x = cx - r; x <= cx + r; x += 2)
                {
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) > r * r || !InArea(level, x, y)) continue;
                    total++;
                    if (level.Cells[y * level.Width + x] != 0) solid++;
                }
            return total == 0 ? 0f : solid / (float)total;
        }

        /// <summary>Gold the pocket's ore is worth (cells x the biome's prices) and how many ore cells it holds.</summary>
        public static int Value(DigLevelResult level, DigPocketSpawn p)
        {
            var biome = level.Biome ?? DigShiftRules.Biomes[level.BiomeIndex];
            int value = 0, cells = 0;
            int cx = (int)p.Center.X, cy = (int)p.Center.Y, r = p.Radius + 8;
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (!InArea(level, x, y)) continue;
                    var cell = (DigCellType)level.Cells[y * level.Width + x];
                    int v = DigOres.GoldValue(cell, biome);
                    if (v > 0) { value += v; cells++; }
                }
            p.OreCells = cells;
            return value;
        }

        // ---------- critters ----------

        /// <summary>The biome's roaming new enemies (pocket guards are placed with their pockets).</summary>
        private static void PlaceCritters(DigLevelResult level, Random random)
        {
            var c = level.Cells;
            int w = level.Width, h = level.Height;
            int minY = level.SurfaceY + 30, maxY = h - DigLevelGenerator.Border - 10;
            bool Far(Vector2 p) => Vector2.Distance(p, level.Spawn) > 100f && Vector2.Distance(p, level.Lift) > 50f;
            void Floor(DigEnemyKind kind, int count)
            {
                for (int i = 0; i < count; i++)
                    if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, maxY, 5, 4, out var p))
                    {
                        var f = DigWorldGenerator.DropToFloor(c, w, h, p, 60);
                        if (Far(f)) level.Critters.Add(new DigCritterSpawn(kind, f));
                    }
            }
            void Ceiling(DigEnemyKind kind, int count)
            {
                for (int i = 0; i < count; i++)
                    if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY + 10, maxY, 4, 4, out var p))
                    {
                        int x = (int)p.X, y = (int)p.Y;
                        for (int k = 0; k < 60 && y > level.SurfaceY + 2 && c[(y - 1) * w + x] == 0; k++) y--;
                        var at = new Vector2(x, y);
                        if (Far(at) && c[(y - 1) * w + x] != 0) level.Critters.Add(new DigCritterSpawn(kind, at));
                    }
            }
            void InRock(DigEnemyKind kind, int count)
            {
                for (int i = 0; i < count; i++)
                    for (int attempt = 0; attempt < 40; attempt++)
                    {
                        int x = random.Next(level.OffsetX + 24, w - DigLevelGenerator.Border - 24), y = random.Next(minY + 30, maxY - 10);
                        var at = new Vector2(x, y);
                        if (!Far(at) || Vector2.Distance(at, level.Spawn) < 160f || c[y * w + x] == 0 || DigLevelSolver.IsBlocking(c[y * w + x])) continue;
                        level.Critters.Add(new DigCritterSpawn(kind, at));
                        break;
                    }
            }
            void Open(DigEnemyKind kind, int count)
            {
                for (int i = 0; i < count; i++)
                    if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, maxY, 8, 6, out var p) && Far(p))
                        level.Critters.Add(new DigCritterSpawn(kind, p));
            }
            switch (level.BiomeIndex)
            {
                case 0: Floor(DigEnemyKind.Thief, 2); Ceiling(DigEnemyKind.Tick, 3); break;
                case 1: Floor(DigEnemyKind.Spitter, 3); InRock(DigEnemyKind.Mole, 2); break;
                default: Open(DigEnemyKind.FireBat, 2); InRock(DigEnemyKind.Worm, 1); Floor(DigEnemyKind.Slug, 2); break;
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
    }
}
