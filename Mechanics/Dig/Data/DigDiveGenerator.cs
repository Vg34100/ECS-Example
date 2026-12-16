using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// The DIVE pass over a generated room-template level (called from <see cref="DigLevelGenerator.Generate"/> when
    /// <see cref="DigLevelSpec.DiveSegment"/> is set, so prefetched segments get it too). From the segment's
    /// <see cref="DigDiveTier"/>: hardens rock in noise patches, adds the biome's creatures, sets the number of fuel
    /// canisters (some on the route rooms), drops the relic and rescue detours (nothing to bank in a dive) and cuts
    /// the drop shaft from the lift bay floor out through the bottom. Deterministic: own Random from the spec's seed.
    /// </summary>
    public static class DigDiveGenerator
    {
        public static void Finish(DigLevelResult level, DigLevelSpec spec)
        {
            var tier = DigDiveRules.Tier(spec.DiveSegment);
            var random = new Random(unchecked(spec.Seed * 7 + 0x2545F49));
            Harden(level, tier, spec.Seed);
            CarveDrop(level);
            AddCritters(level, random, tier);
            SetFuel(level, random, tier);
            level.Relic = null;
            level.RescueSpots.Clear();
        }

        /// <summary>The cell one step harder (dirt -> rock -> stone; stone -> diorite only from the loop that allows
        /// very hard rock). Ores, bedrock and magma stay.</summary>
        public static DigCellType Harder(DigCellType cell, bool veryHard) => cell switch
        {
            DigCellType.Dirt => DigCellType.Rock,
            DigCellType.Rock => DigCellType.Stone,
            DigCellType.Stone or DigCellType.Andesite when veryHard => DigCellType.Diorite,
            _ => cell,
        };

        private static void Harden(DigLevelResult level, DigDiveTier tier, int seed)
        {
            if (tier.HardRockShare <= 0f) return;
            int w = level.Width, h = level.Height;
            var cells = level.Cells;
            for (int y = level.SurfaceY; y < h - DigLevelGenerator.Border; y++)
                for (int x = DigLevelGenerator.Border; x < w - DigLevelGenerator.Border; x++)
                {
                    int i = y * w + x;
                    var cell = (DigCellType)cells[i];
                    var harder = Harder(cell, tier.VeryHardRock);
                    if (harder == cell) continue;
                    // Noise mostly sits in 0.2..0.8: stretch it to 0..1 so the share is about the hardened area.
                    float n = (DigWorldGenerator.FractalNoise(x * 0.03f, y * 0.03f, seed + 71, 3, 0.5f) - 0.2f) / 0.6f;
                    if (n < tier.HardRockShare) cells[i] = (byte)harder;
                }
        }

        /// <summary>Opens the lift bay floor and everything under it: falling out of the bottom is the way on.</summary>
        private static void CarveDrop(DigLevelResult level)
        {
            int w = level.Width, h = level.Height;
            int cx = (int)level.Lift.X, top = (int)level.Lift.Y - 1;
            for (int y = Math.Max(level.SurfaceY, top); y < h; y++)
                for (int x = cx - DigDiveRules.DropHalfWidth; x <= cx + DigDiveRules.DropHalfWidth; x++)
                    if (x >= 0 && x < w) level.Cells[y * w + x] = (byte)DigCellType.Empty;
        }

        private static void AddCritters(DigLevelResult level, Random random, DigDiveTier tier)
        {
            if (tier.ExtraCritters <= 0) return;
            var c = level.Cells;
            int w = level.Width, h = level.Height;
            int minY = level.SurfaceY + 30, maxY = h - DigLevelGenerator.Border - 10;
            bool Far(Vector2 p) => Vector2.Distance(p, level.Spawn) > 100f && Math.Abs(p.X - level.Lift.X) > DigDiveRules.DropHalfWidth + 12;
            var kinds = level.BiomeIndex switch
            {
                0 => new[] { DigEnemyKind.Tick, DigEnemyKind.Thief },
                1 => new[] { DigEnemyKind.Spitter, DigEnemyKind.Mole },
                _ => new[] { DigEnemyKind.FireBat, DigEnemyKind.Slug, DigEnemyKind.Worm },
            };
            for (int n = 0; n < tier.ExtraCritters; n++)
            {
                var kind = kinds[n % kinds.Length];
                Vector2? at = null;
                switch (kind)
                {
                    case DigEnemyKind.Tick: // hangs from a ceiling
                        if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY + 10, maxY, 4, 4, out var p))
                        {
                            int x = (int)p.X, y = (int)p.Y;
                            for (int k = 0; k < 60 && y > level.SurfaceY + 2 && c[(y - 1) * w + x] == 0; k++) y--;
                            if (c[(y - 1) * w + x] != 0) at = new Vector2(x, y);
                        }
                        break;
                    case DigEnemyKind.Mole:
                    case DigEnemyKind.Worm: // in the rock
                        for (int attempt = 0; attempt < 40 && at == null; attempt++)
                        {
                            int x = random.Next(level.OffsetX + 24, w - DigLevelGenerator.Border - 24), y = random.Next(minY + 30, maxY - 10);
                            byte cell = c[y * w + x];
                            if (cell != 0 && !DigLevelSolver.IsBlocking(cell) && Vector2.Distance(new Vector2(x, y), level.Spawn) >= 160f) at = new Vector2(x, y);
                        }
                        break;
                    case DigEnemyKind.FireBat: // open air
                        if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, maxY, 8, 6, out var o)) at = o;
                        break;
                    default: // walks a floor
                        if (DigWorldGenerator.TryFindOpenPocket(c, w, h, random, minY, maxY, 5, 4, out var f)) at = DigWorldGenerator.DropToFloor(c, w, h, f, 60);
                        break;
                }
                if (at.HasValue && Far(at.Value)) level.Critters.Add(new DigCritterSpawn(kind, at.Value));
            }
        }

        /// <summary>Exactly the tier's canister count: the generator's (shuffled, seeded) first, topped up on the
        /// route rooms so the way down always passes some.</summary>
        private static void SetFuel(DigLevelResult level, Random random, DigDiveTier tier)
        {
            var list = level.FuelCanisters;
            list.RemoveAll(p => Math.Abs(p.X - level.Lift.X) <= DigDiveRules.DropHalfWidth + 4 && p.Y >= level.Lift.Y - 8); // not in the drop
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            if (list.Count > tier.FuelCanisters) list.RemoveRange(tier.FuelCanisters, list.Count - tier.FuelCanisters);
            int w = level.Width, h = level.Height;
            for (int guard = 0; list.Count < tier.FuelCanisters && guard < 60; guard++)
            {
                var room = level.Route[random.Next(level.Route.Count)];
                int x0 = level.OffsetX + room.X * DigRoomTemplates.RoomCellsX, y0 = level.SurfaceY + room.Y * DigRoomTemplates.RoomCellsY;
                int x = random.Next(x0 + 12, x0 + DigRoomTemplates.RoomCellsX - 12), y = random.Next(y0 + 12, y0 + DigRoomTemplates.RoomCellsY - 12);
                if (!Open(level.Cells, w, h, x, y)) continue;
                var floor = DigWorldGenerator.DropToFloor(level.Cells, w, h, new Vector2(x, y), 80);
                if (Math.Abs(floor.X - level.Lift.X) <= DigDiveRules.DropHalfWidth + 4 || floor.Y >= h - DigLevelGenerator.Border - 2) continue; // not down the drop
                list.Add(floor);
            }
        }

        private static bool Open(byte[] cells, int w, int h, int x, int y)
        {
            for (int yy = y - 3; yy <= y + 3; yy++)
                for (int xx = x - 2; xx <= x + 2; xx++)
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h || cells[yy * w + xx] != 0) return false;
            return true;
        }
    }
}
