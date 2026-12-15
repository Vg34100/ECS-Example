using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>What one generated shift level holds (gold, gems, iron by source) and how long its direct route takes.</summary>
    public sealed class DigLevelIncome
    {
        public int Level;
        public int BiomeIndex;
        /// <summary>Gold in ore cells outside pockets (route specks, template veins), incl. signature ore and crystal.</summary>
        public int LooseGold;
        /// <summary>The part of <see cref="LooseGold"/> that sits in rooms on the guaranteed route.</summary>
        public int RouteRoomGold;
        public int PocketGold;
        /// <summary>Gem cells in the level (pocket cores) and the gold they pay in gems:gold mode.</summary>
        public int GemCells;
        public int GemGold;
        public int CrystalGold;
        public int SignatureGold;
        public int LooseIron;
        public int RouteRoomIron;
        public int BarGold, BarIron;
        public int NestGold, NestIron;
        public int RelicIron;
        public int Pockets;
        public Dictionary<DigPocketKind, int> PocketGoldByKind = new Dictionary<DigPocketKind, int>();
        public Dictionary<DigPocketKind, int> PocketCountByKind = new Dictionary<DigPocketKind, int>();
        public float RouteSeconds;

        /// <summary>Everything gold-paying the level holds (cells, bars, nests), gems counted as gold.</summary>
        public int TotalGold => LooseGold + PocketGold + BarGold + NestGold;
        public int TotalIron => LooseIron + BarIron + NestIron + RelicIron;
    }

    /// <summary>A realistic player's take from one level (see <see cref="DigIncomeModel.Take"/>).</summary>
    public struct DigLevelTake
    {
        public int Gold;
        /// <summary>Gems mined (cells x <see cref="DigEconomy.GemsPerCell"/>); in gems:gold mode their gold is in <see cref="Gold"/>.</summary>
        public int Gems;
        public int GemGold;
        public int Iron;
        public float Seconds;
    }

    /// <summary>
    /// Dev-only income model (2026-12-15, economy pass): builds real shift levels with <see cref="DigLevelGenerator"/>
    /// (the same specs the shift uses) and sums what is in them, per biome, per pocket kind and per full shift, plus a
    /// "realistic take" estimate: the player walks the direct route (<see cref="DigLevelSolver.EstimateRoute"/>), picks up
    /// a share of the loose ore in the route rooms, detours to most pockets and mines them out, breaks the bars on the way.
    /// The shares/times are the assumptions in <see cref="Assumptions"/> (calibrated against the user's own run:
    /// ~400 gold + ~75 iron per TOPSOIL level in ~2 min with the 2026-12-15 numbers). No graphics, no saves.
    /// </summary>
    public static class DigIncomeModel
    {
        public sealed class Assumptions
        {
            /// <summary>Share of the loose ore in route rooms a player mines on the way (glints, short side bites).</summary>
            public float RouteOreShare = 0.10f;
            /// <summary>Share of loose ore in off-route rooms picked up (only what lies near a pocket detour).</summary>
            public float OffRouteOreShare = 0.02f;
            /// <summary>Share of the pockets a player detours to, and the share of each pocket's ore they get out.</summary>
            public float PocketsVisited = 0.4f, PocketOreShare = 0.85f;
            /// <summary>Share of bars broken; nests destroyed (when present).</summary>
            public float BarsBroken = 0.4f, NestsDestroyed = 0.3f;
            /// <summary>Seconds a pocket detour costs (walk there and back, open the shell, fight the guard).</summary>
            public float PocketSeconds = 40f;
            /// <summary>Real players are slower than the solver's "knows the way" route (looking around, fights).</summary>
            public float RouteSlowdown = 4f;
        }

        public static readonly Assumptions Default = new Assumptions();

        /// <summary>Measures shift level <paramref name="level"/> (0..8) of the shift with seed <paramref name="shiftSeed"/>.</summary>
        public static DigLevelIncome Measure(int shiftSeed, int level)
        {
            var shift = DigShiftState.New(shiftSeed, level);
            var map = DigLevelGenerator.Generate(new DigLevelSpec
            {
                Seed = shift.LevelSeed,
                BiomeIndex = DigShiftRules.BiomeIndexOf(level),
                Station = DigShiftRules.IsStation(level),
                Richness = DigShiftRules.Richness(level),
            });
            var income = new DigLevelIncome { Level = level, BiomeIndex = map.BiomeIndex, Pockets = map.Pockets.Count };
            var biome = map.Biome;
            int w = map.Width;

            // Which pocket (if any) owns each cell: the planner's own value box (radius + 8 around the centre).
            for (int i = 0; i < map.Cells.Length; i++)
            {
                var cell = (DigCellType)map.Cells[i];
                int gold = DigOres.GoldValue(cell, biome), iron = DigOres.IronValue(cell, biome);
                if (gold <= 0 && iron <= 0) continue;
                int x = i % w, y = i / w;
                var pocket = PocketAt(map, x, y);
                bool routeRoom = RouteRoomAt(map, x, y);
                if (cell == DigCellType.Gem) { income.GemCells++; income.GemGold += gold; }
                if (cell == DigCellType.Crystal) income.CrystalGold += gold;
                if (DigOres.Of(cell) is { } ore && ore.Biome >= 0) income.SignatureGold += gold;
                if (pocket != null)
                {
                    income.PocketGold += gold;
                    income.PocketGoldByKind[pocket.Kind] = income.PocketGoldByKind.GetValueOrDefault(pocket.Kind) + gold;
                    income.LooseIron += iron; // iron in a pocket box is incidental: count it as loose
                    if (routeRoom) income.RouteRoomIron += iron;
                    continue;
                }
                income.LooseGold += gold;
                income.LooseIron += iron;
                if (routeRoom) { income.RouteRoomGold += gold; income.RouteRoomIron += iron; }
            }
            foreach (var p in map.Pockets) income.PocketCountByKind[p.Kind] = income.PocketCountByKind.GetValueOrDefault(p.Kind) + 1;
            foreach (var bar in map.Bars)
            {
                income.BarGold += bar.Type == DigResourceBarType.Gold ? DigEconomy.BarGold(level) : 0;
                income.BarIron += bar.Type == DigResourceBarType.Iron ? DigEconomy.BarIron(level) : 0;
            }
            int nests = (map.Nest.HasValue ? 1 : 0) + map.ExtraNests.Count;
            income.NestGold = nests * DigReasonsRules.NestGold;
            income.NestIron = nests * DigShiftRules.NestIron;
            income.RelicIron = map.Relic.HasValue ? DigRunRules.ObjectiveIron(DigObjectiveType.Relic) : 0;
            var route = DigLevelSolver.EstimateRoute(map);
            income.RouteSeconds = route.Found ? route.Seconds : 0f;
            return income;
        }

        private static DigPocketSpawn PocketAt(DigLevelResult map, int x, int y)
        {
            foreach (var p in map.Pockets)
            {
                int r = p.Radius + 8;
                if (Math.Abs(x - (int)p.Center.X) <= r && Math.Abs(y - (int)p.Center.Y) <= r) return p;
            }
            return null;
        }

        private static bool RouteRoomAt(DigLevelResult map, int x, int y)
        {
            int gx = (x - map.OffsetX) / DigRoomTemplates.RoomCellsX, gy = (y - map.SurfaceY) / DigRoomTemplates.RoomCellsY;
            if (gx < 0 || gy < 0 || gx >= map.Rooms.GetLength(0) || gy >= map.Rooms.GetLength(1)) return false;
            return map.Rooms[gx, gy].OnRoute;
        }

        /// <summary>A realistic player's take from <paramref name="income"/> under <paramref name="a"/> (expected values).</summary>
        public static DigLevelTake Take(DigLevelIncome income, Assumptions a = null)
        {
            a ??= Default;
            float loose = (income.LooseGold - income.RouteRoomGold) * a.OffRouteOreShare + income.RouteRoomGold * a.RouteOreShare;
            float pockets = income.PocketGold * a.PocketsVisited * a.PocketOreShare;
            float gold = loose + pockets + income.BarGold * a.BarsBroken + income.NestGold * a.NestsDestroyed;
            float gemGold = income.GemGold * a.PocketsVisited * a.PocketOreShare; // gems live in pocket cores
            float iron = (income.LooseIron - income.RouteRoomIron) * a.OffRouteOreShare + income.RouteRoomIron * a.RouteOreShare
                         + income.BarIron * a.BarsBroken + income.NestIron * a.NestsDestroyed + income.RelicIron * 0.5f;
            return new DigLevelTake
            {
                Gold = (int)MathF.Round(gold),
                GemGold = (int)MathF.Round(gemGold),
                Gems = (int)MathF.Round(income.GemCells * a.PocketsVisited * a.PocketOreShare * DigEconomy.GemsPerCell),
                Iron = (int)MathF.Round(iron),
                Seconds = income.RouteSeconds * a.RouteSlowdown + income.Pockets * a.PocketsVisited * a.PocketSeconds,
            };
        }

        /// <summary>Averages over <paramref name="seeds"/> shifts: one row per level (0..8).</summary>
        public static List<(DigLevelIncome avg, DigLevelTake take)> Survey(int seeds, int firstSeed = 1, Assumptions a = null)
        {
            var rows = new List<(DigLevelIncome, DigLevelTake)>();
            for (int level = 0; level < DigShiftRules.LevelCount; level++)
            {
                var sum = new DigLevelIncome { Level = level, BiomeIndex = DigShiftRules.BiomeIndexOf(level) };
                float tg = 0, tgem = 0, tgg = 0, ti = 0, ts = 0;
                for (int s = 0; s < seeds; s++)
                {
                    var m = Measure(firstSeed + s * 7919, level);
                    Add(sum, m);
                    var t = Take(m, a);
                    tg += t.Gold; tgem += t.Gems; tgg += t.GemGold; ti += t.Iron; ts += t.Seconds;
                }
                Divide(sum, seeds);
                rows.Add((sum, new DigLevelTake
                {
                    Gold = (int)MathF.Round(tg / seeds), Gems = (int)MathF.Round(tgem / seeds), GemGold = (int)MathF.Round(tgg / seeds),
                    Iron = (int)MathF.Round(ti / seeds), Seconds = ts / seeds,
                }));
            }
            return rows;
        }

        private static void Add(DigLevelIncome s, DigLevelIncome m)
        {
            s.LooseGold += m.LooseGold; s.RouteRoomGold += m.RouteRoomGold; s.PocketGold += m.PocketGold; s.GemCells += m.GemCells;
            s.GemGold += m.GemGold; s.CrystalGold += m.CrystalGold; s.SignatureGold += m.SignatureGold; s.LooseIron += m.LooseIron;
            s.RouteRoomIron += m.RouteRoomIron; s.BarGold += m.BarGold; s.BarIron += m.BarIron; s.NestGold += m.NestGold;
            s.NestIron += m.NestIron; s.RelicIron += m.RelicIron; s.Pockets += m.Pockets; s.RouteSeconds += m.RouteSeconds;
            foreach (var kv in m.PocketGoldByKind) s.PocketGoldByKind[kv.Key] = s.PocketGoldByKind.GetValueOrDefault(kv.Key) + kv.Value;
            foreach (var kv in m.PocketCountByKind) s.PocketCountByKind[kv.Key] = s.PocketCountByKind.GetValueOrDefault(kv.Key) + kv.Value;
        }

        private static void Divide(DigLevelIncome s, int n)
        {
            s.LooseGold /= n; s.RouteRoomGold /= n; s.PocketGold /= n; s.GemCells /= n; s.GemGold /= n; s.CrystalGold /= n;
            s.SignatureGold /= n; s.LooseIron /= n; s.RouteRoomIron /= n; s.BarGold /= n; s.BarIron /= n; s.NestGold /= n;
            s.NestIron /= n; s.RelicIron /= n; s.RouteSeconds /= n;
            // Pockets and per-kind values stay summed; the report divides per pocket.
        }

        /// <summary>
        /// A typical shift for the pacing table: the player goes <paramref name="levels"/> levels deep and clocks out
        /// (satchel cap and depth bonus applied). Returns banked gold (debt), gems, iron and minutes.
        /// </summary>
        public static (int gold, int gems, int iron, float minutes) Shift(List<(DigLevelIncome avg, DigLevelTake take)> rows, int levels, int carryCap, DigGemMode mode)
        {
            int gold = 0, gems = 0, iron = 0;
            float seconds = 0f;
            for (int l = 0; l < levels && l < rows.Count; l++)
            {
                var t = rows[l].take;
                int g = mode == DigGemMode.Gold ? t.Gold : t.Gold - t.GemGold;
                gold = Math.Min(carryCap, gold + g);
                gems += mode == DigGemMode.Resource ? t.Gems : 0;
                iron += t.Iron;
                seconds += t.Seconds;
            }
            gold += DigShiftRules.DepthBonus(gold, levels);
            return (gold, gems, iron, seconds / 60f);
        }

        /// <summary>The model as a text table (dev tool output, the economy pass report).</summary>
        public static string Report(int seeds = 40, Assumptions a = null)
        {
            var inv = CultureInfo.InvariantCulture;
            var rows = Survey(seeds, 1, a);
            var sb = new StringBuilder();
            sb.AppendLine($"DIG INCOME MODEL ({seeds} shifts per level; averages)");
            sb.AppendLine("lvl biome   | loose(route) pocket(n)  gems(cells) crystal sig | ironLoose(route) | bars g/i nest g/i relicI | TOTAL g / i | route s | TAKE gold gemGold gems iron  secs");
            foreach (var (m, t) in rows)
            {
                sb.AppendLine(string.Format(inv,
                    "{0,3} {1,-7} | {2,5}({3,4}) {4,5}({5,4:0.0}) {6,5}({7,3}) {8,6} {9,4} | {23,5}({24,4})      | {10,4}/{11,3} {12,3}/{13,3} {14,3}   | {15,5} / {16,4} | {17,6:0} | {18,9} {19,7} {20,4} {21,4} {22,5:0}",
                    m.Level + 1, ShortBiome(m.BiomeIndex), m.LooseGold, m.RouteRoomGold, m.PocketGold, m.Pockets / (float)seeds, m.GemGold, m.GemCells,
                    m.CrystalGold, m.SignatureGold, m.BarGold, m.BarIron, m.NestGold, m.NestIron, m.RelicIron, m.TotalGold, m.TotalIron,
                    m.RouteSeconds, t.Gold, t.GemGold, t.Gems, t.Iron, t.Seconds, m.LooseIron, m.RouteRoomIron));
            }
            sb.AppendLine("REFERENCE (the user's own play, 2026-12-15 numbers): ~400 gold + ~75 iron per TOPSOIL level, ~2 min a level;");
            sb.AppendLine("  800 gold + 150 iron from one 4-minute shift two levels deep. The TAKE player above is calibrated to that.");
            sb.AppendLine();
            sb.AppendLine("Per pocket kind (gold per pocket, all levels):");
            var kindGold = new Dictionary<DigPocketKind, int>();
            var kindCount = new Dictionary<DigPocketKind, int>();
            foreach (var (m, _) in rows)
            {
                foreach (var kv in m.PocketGoldByKind) kindGold[kv.Key] = kindGold.GetValueOrDefault(kv.Key) + kv.Value;
                foreach (var kv in m.PocketCountByKind) kindCount[kv.Key] = kindCount.GetValueOrDefault(kv.Key) + kv.Value;
            }
            // PocketGoldByKind was averaged per shift (Divide does not touch it, Add summed over seeds): per pocket = sum / count.
            foreach (var kv in kindCount)
                sb.AppendLine(string.Format(inv, "  {0,-11} {1,5} pockets  {2,5} gold each", kv.Key, kv.Value, kv.Value == 0 ? 0 : kindGold.GetValueOrDefault(kv.Key) / kv.Value));
            sb.AppendLine();
            sb.Append(ShiftTable(rows));
            return sb.ToString();
        }

        /// <summary>The play styles the pacing is judged by: SAFE clocks out at the first lift every shift, PUSHER goes
        /// 3 levels deeper (into the caverns), DEEP goes 7 levels down. Debt shifts = first sentence / banked per shift.</summary>
        public static readonly (string name, int levels)[] Styles = { ("SAFE", 1), ("STEADY", 3), ("PUSHER", 4), ("DEEP", 7) };

        public static string ShiftTable(List<(DigLevelIncome avg, DigLevelTake take)> rows)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            var loadout = new DigLoadout();
            int baseCap = loadout.CarryCap * DigShiftRules.CarryCapMultiplier;
            var satchel = DigUpgrades.Get("satchel");
            int rank2Cap = baseCap;
            if (satchel != null) { var l2 = new DigLoadout(); satchel.Apply(l2, Math.Min(2, satchel.MaxRank)); rank2Cap = l2.CarryCap * DigShiftRules.CarryCapMultiplier; }
            sb.AppendLine($"Shifts by play style (debt {DigMetaState.FirstSentenceDebt}; satchel {baseCap}, or {rank2Cap} with ORE SATCHEL rank 2):");
            foreach (var mode in new[] { DigGemMode.Gold, DigGemMode.Resource })
                foreach (var (name, levels) in Styles)
                    foreach (int cap in new[] { baseCap, rank2Cap })
                    {
                        var s = Shift(rows, levels, cap, mode);
                        float shifts = s.gold <= 0 ? 0f : DigMetaState.FirstSentenceDebt / (float)s.gold;
                        sb.AppendLine(string.Format(inv, "  gems:{0,-8} {1,-6} ({2} lvl, cap {3,4}): {4,5} gold {5,4} gems {6,4} iron {7,5:0.0} min | debt in {8,5:0.0} shifts = {9,5:0} min",
                            DigEconomy.GemModeId(mode), name, levels, cap, s.gold, s.gems, s.iron, s.minutes, shifts, shifts * s.minutes));
                    }
            return sb.ToString();
        }

        private static string ShortBiome(int biome) => biome switch { 0 => "TOPSOIL", 1 => "CAVERNS", _ => "DEEP" };
    }
}
