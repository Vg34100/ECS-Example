using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// LOAD-BEARING rock. Every solid cell gets a stress: how far sideways (px) it is from the nearest grounded column,
    /// moving through connected rock (up and down is free, sideways costs 1 px). A cell is grounded when it has
    /// <see cref="DigStressTable.PillarDepth"/> solid pixels under it or sits on bedrock / magma; a prop's head plate
    /// is as grounded as its foot. A cell fails when its stress is longer than its material's span for the thickness
    /// of its layer (<see cref="DigStressTable.Span"/>) and it hangs over air (rock resting on rock that holds stays).
    /// Untouched rock is settled: the map as made keeps its starting stress as a tolerance
    /// (<see cref="DigCollapseState.Baseline"/>), so it only fails when digging makes its support path longer than
    /// both its span and that baseline (you cut what held it), or after a bomb shakes it (the blast clears the
    /// baseline out to <see cref="DigStressTable.BlastShakeRadii"/> radii). Failing cells crack first (0.5-1.5 s by
    /// size), then fall as bodies (DigRubble); what they held is re-checked, so a weak span can go in waves.
    /// Only chunks where cells changed are recomputed (DigWorldComponent.SettleChunks, a window around each).
    /// With the hook off (<see cref="DigCollapseState.LoadBearing"/> false) the old rule decides instead: dirt needs 11
    /// of the 24 cells within 2 to be solid, stone and ore 18 of the 48 within 3; it still falls as bodies, at once.
    /// </summary>
    public static class DigCollapse
    {
        public const int DirtSupport = 11;
        public const int StoneSupport = 18;
        /// <summary>How far a recompute window reaches past the changed chunk (sideways spans, layer and pillar depth, disturb radius).</summary>
        public const int MarginX = 34, MarginUp = DigStressTable.PillarDepth + DigStressTable.RowCap + 4, MarginDown = 24;
        private static readonly Random Cosmetic = new Random(); // dust and creak timing only

        // ---------- state ----------

        public static DigCollapseState GetState(World world, DigCollapsePreference preference = null)
        {
            foreach (var e in world.Query<DigCollapseComponent>())
                return world.GetComponent<DigCollapseComponent>(e).State;
            var state = new DigCollapseState { LoadBearing = preference?.LoadBearing ?? true };
            world.AddComponent(world.CreateEntity(), new DigCollapseComponent(state));
            return state;
        }

        public static bool TryGetState(World world, out DigCollapseState state)
        {
            foreach (var e in world.Query<DigCollapseComponent>())
            {
                state = world.GetComponent<DigCollapseComponent>(e).State;
                return state != null;
            }
            state = null;
            return false;
        }

        /// <summary>Turns the hook on or off (the next tick re-reads the whole map: everything standing counts as settled).</summary>
        public static void SetLoadBearing(DigCollapseState state, bool on)
        {
            if (state == null || state.LoadBearing == on) return;
            state.LoadBearing = on;
            state.Initialized = false;
        }

        public static List<DigSupportComponent> Supports(World world)
        {
            var list = new List<DigSupportComponent>();
            foreach (var e in world.Query<DigSupportComponent>()) list.Add(world.GetComponent<DigSupportComponent>(e));
            return list;
        }

        /// <summary>Whole-map pass: stress for every cell, and everything solid is settled (the map as made, or as edited before the first tick, stands).</summary>
        public static void Initialize(ref DigWorldComponent map, DigCollapseState state, IReadOnlyList<DigSupportComponent> supports)
        {
            int n = map.Width * map.Height;
            state.Cells = map.Cells;
            state.Width = map.Width;
            state.Height = map.Height;
            state.Stress = new byte[n];
            Array.Fill(state.Stress, DigCollapseState.Air);
            state.Flags = new byte[n];
            state.Baseline = new byte[n];
            state.Pending.Clear();
            state.Owner.Clear();
            if (state.LoadBearing)
                Recompute(ref map, state, new Rectangle(0, 0, map.Width, map.Height), supports, null);
            var cells = map.Cells;
            for (int i = 0; i < n; i++)
                if (cells[i] != 0) state.Baseline[i] = state.Stress[i]; // what stands, stands (until you make it worse)
            state.Initialized = true;
            if (map.SettleChunks != null) Array.Fill(map.SettleChunks, false);
        }

        // ---------- the tick ----------

        /// <summary>One collapse tick: (re)initialize, bombs, recompute the changed windows, fire groups whose warning ran out, telegraph the rest.</summary>
        public static void Tick(World world, ref DigWorldComponent map, DigCollapseState state)
        {
            state.LastRecomputeCells = 0;
            var supports = Supports(world);
            if (!state.Initialized || state.Cells != map.Cells || state.Stress == null || state.Stress.Length != map.Width * map.Height)
            {
                Initialize(ref map, state, supports);
                return;
            }

            HandleExplosions(world, ref map, state);
            RecomputeDirty(ref map, state, supports);
            FireReady(world, ref map, state);
            Telegraph(world, map, state);
        }

        /// <summary>
        /// Recomputes one window per cluster of touching changed chunks (their bounding box plus margins), at most
        /// <see cref="DigCollapseState.MaxWindowsPerTick"/> windows a tick; the rest stay marked for the next tick.
        /// </summary>
        public static void RecomputeDirty(ref DigWorldComponent map, DigCollapseState state, IReadOnlyList<DigSupportComponent> supports)
        {
            var dirty = map.SettleChunks;
            if (dirty == null) return;
            int size = DigWorldComponent.ChunkSize, columns = map.ChunkColumns, rows = map.ChunkRows, done = 0;
            var failing = new HashSet<int>();
            var stack = new Stack<int>();
            for (int c = 0; c < dirty.Length && done < state.MaxWindowsPerTick; c++)
            {
                if (!dirty[c]) continue;
                // Flood the touching dirty chunks (8-neighbours), clearing them, into one bounding box.
                int cx0 = int.MaxValue, cy0 = int.MaxValue, cx1 = -1, cy1 = -1;
                dirty[c] = false;
                stack.Push(c);
                while (stack.Count > 0)
                {
                    int k = stack.Pop();
                    int kx = k % columns, ky = k / columns;
                    cx0 = Math.Min(cx0, kx); cx1 = Math.Max(cx1, kx); cy0 = Math.Min(cy0, ky); cy1 = Math.Max(cy1, ky);
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = kx + dx, ny = ky + dy;
                            if (nx < 0 || ny < 0 || nx >= columns || ny >= rows) continue;
                            int nk = ny * columns + nx;
                            if (dirty[nk]) { dirty[nk] = false; stack.Push(nk); }
                        }
                }
                done++;
                var window = new Rectangle(cx0 * size - MarginX, cy0 * size - MarginUp,
                    (cx1 - cx0 + 1) * size + 2 * MarginX, (cy1 - cy0 + 1) * size + MarginUp + MarginDown);
                window = Rectangle.Intersect(window, new Rectangle(0, 0, map.Width, map.Height));
                failing.Clear();
                if (state.LoadBearing) Recompute(ref map, state, window, supports, failing);
                else SimpleFailing(map, state, window, failing);
                UpdatePending(map, state, window, failing);
                state.LastRecomputeCells += window.Width * window.Height;
            }
        }

        // ---------- stress ----------

        private sealed class Scratch
        {
            public int[] Cost = Array.Empty<int>();
            public byte[] Down = Array.Empty<byte>();
            public byte[] Up = Array.Empty<byte>();
            public readonly List<int>[] Buckets = Enumerable.Range(0, DigStressTable.MaxCost + 2).Select(_ => new List<int>()).ToArray();
            public readonly Dictionary<int, List<int>> FootToCaps = new Dictionary<int, List<int>>();

            public void Ensure(int n)
            {
                if (Cost.Length < n) { Cost = new int[n]; Down = new byte[n]; Up = new byte[n]; }
            }
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DigCollapseState, Scratch> Scratches = new();

        /// <summary>
        /// Recomputes stress inside <paramref name="window"/> (cells just outside seed it with their stored stress),
        /// stores it, and when <paramref name="failing"/> is given fills it with the cells that fail and hang over air.
        /// </summary>
        public static void Recompute(ref DigWorldComponent map, DigCollapseState state, Rectangle window, IReadOnlyList<DigSupportComponent> supports, HashSet<int> failing)
        {
            int W = map.Width, H = map.Height;
            var cells = map.Cells;
            var stress = state.Stress;
            var flags = state.Flags;
            int x0 = Math.Max(0, window.Left), x1 = Math.Min(W - 1, window.Right - 1);
            int y0 = Math.Max(0, window.Top), y1 = Math.Min(H - 1, window.Bottom - 1);
            if (x1 < x0 || y1 < y0) return;
            int w = x1 - x0 + 1, h = y1 - y0 + 1, n = w * h;
            var s = Scratches.GetValue(state, _ => new Scratch());
            s.Ensure(n);
            var baseline = state.Baseline;

            // 1. Empty cells forget everything (a cell that appears later starts with no tolerance).
            for (int y = y0; y <= y1; y++)
                for (int x = x0, i = y * W + x0; x <= x1; x++, i++)
                    if (cells[i] == 0) { flags[i] = 0; baseline[i] = 0; }

            // 2. Solid runs: down (grounded at PillarDepth or on an anchor / the map bottom) and up (layer thickness).
            int cap = DigStressTable.PillarDepth, rowCap = DigStressTable.RowCap;
            for (int x = x0; x <= x1; x++)
            {
                int prev = DownRun(cells, flags, W, H, x, y1 + 1, out bool hang);
                for (int y = y1; y >= y0; y--)
                {
                    byte c = cells[y * W + x];
                    if (c == 0) hang = false;
                    int run = c == 0 ? 0 : DigStressTable.IsAnchor((DigCellType)c) ? cap : RunOver(prev, flags[y * W + x], ref hang);
                    s.Down[(y - y0) * w + (x - x0)] = (byte)run;
                    prev = run;
                }
                int prevUp = UpRun(cells, W, x, y0 - 1);
                for (int y = y0; y <= y1; y++)
                {
                    int run = cells[y * W + x] == 0 ? 0 : Math.Min(rowCap, prevUp + 1);
                    s.Up[(y - y0) * w + (x - x0)] = (byte)run;
                    prevUp = run;
                }
            }

            // 3. Stress: bucketed search from grounded cells (up/down free, sideways +1), seeded from outside the window.
            var cost = s.Cost;
            const int Inf = int.MaxValue;
            Array.Fill(cost, Inf, 0, n);
            foreach (var b in s.Buckets) b.Clear();
            void Relax(int local, int c)
            {
                if (c < cost[local] && c <= DigStressTable.MaxCost) { cost[local] = c; s.Buckets[c].Add(local); }
            }
            for (int local = 0; local < n; local++)
                if (s.Down[local] >= cap) Relax(local, 0);
            for (int y = y0; y <= y1; y++)
            {
                if (x0 > 0 && cells[y * W + x0] != 0) Seed(stress[y * W + x0 - 1], 1, (y - y0) * w);
                if (x1 < W - 1 && cells[y * W + x1] != 0) Seed(stress[y * W + x1 + 1], 1, (y - y0) * w + w - 1);
            }
            for (int x = x0; x <= x1; x++)
            {
                if (y0 > 0 && cells[y0 * W + x] != 0) Seed(stress[(y0 - 1) * W + x], 0, x - x0);
                if (y1 < H - 1 && cells[y1 * W + x] != 0) Seed(stress[(y1 + 1) * W + x], 0, (h - 1) * w + x - x0);
            }
            void Seed(byte outside, int step, int local)
            {
                if (outside < DigCollapseState.Unsupported) Relax(local, outside + step);
            }

            // Props: the head plate rests on the foot (feet inside the window pass their stress on during the search).
            s.FootToCaps.Clear();
            if (supports != null)
                foreach (var prop in supports)
                {
                    int footY = prop.Bottom + 1, capY = prop.Top - 1;
                    if (capY < 0 || footY >= H) continue;
                    var caps = new List<int>();
                    for (int cx = prop.X - DigStressTable.SupportCapHalfWidth; cx <= prop.X + DigStressTable.SupportCapHalfWidth; cx++)
                        if (cx >= x0 && cx <= x1 && capY >= y0 && capY <= y1 && cells[capY * W + cx] != 0)
                            caps.Add((capY - y0) * w + (cx - x0));
                    if (caps.Count == 0) continue;
                    int outsideBest = Inf;
                    for (int fx = prop.X - DigStressTable.SupportFootHalfWidth; fx <= prop.X + DigStressTable.SupportFootHalfWidth; fx++)
                    {
                        if (fx < 0 || fx >= W || cells[footY * W + fx] == 0) continue;
                        if (fx >= x0 && fx <= x1 && footY >= y0 && footY <= y1)
                        {
                            int foot = (footY - y0) * w + (fx - x0);
                            if (!s.FootToCaps.TryGetValue(foot, out var list)) s.FootToCaps[foot] = list = new List<int>();
                            list.AddRange(caps);
                        }
                        else if (stress[footY * W + fx] < DigCollapseState.Unsupported)
                            outsideBest = Math.Min(outsideBest, stress[footY * W + fx]);
                    }
                    if (outsideBest != Inf)
                        foreach (int capLocal in caps) Relax(capLocal, outsideBest);
                }

            for (int c = 0; c <= DigStressTable.MaxCost; c++)
            {
                var bucket = s.Buckets[c];
                for (int k = 0; k < bucket.Count; k++)
                {
                    int local = bucket[k];
                    if (cost[local] != c) continue;
                    int lx = local % w, ly = local / w;
                    int wi = (y0 + ly) * W + x0 + lx;
                    if (ly > 0 && cells[wi - W] != 0) Relax(local - w, c);
                    if (ly < h - 1 && cells[wi + W] != 0) Relax(local + w, c);
                    if (lx > 0 && cells[wi - 1] != 0) Relax(local - 1, c + 1);
                    if (lx < w - 1 && cells[wi + 1] != 0) Relax(local + 1, c + 1);
                    if (s.FootToCaps.Count > 0 && s.FootToCaps.TryGetValue(local, out var capsOfFoot))
                        foreach (int capLocal in capsOfFoot) Relax(capLocal, c);
                }
            }

            // 4. Store.
            for (int ly = 0; ly < h; ly++)
                for (int lx = 0; lx < w; lx++)
                {
                    int i = (y0 + ly) * W + x0 + lx, local = ly * w + lx;
                    if (cells[i] == 0) { stress[i] = DigCollapseState.Air; continue; }
                    stress[i] = cost[local] == Inf ? DigCollapseState.Unsupported : (byte)Math.Min(cost[local], 253);
                }

            if (failing == null) return;

            // 5. Failing: over its span and its baseline, and hanging (the run of failing cells has air under it).
            for (int x = x0; x <= x1; x++)
            {
                int runStart = -1;
                for (int y = y0; y <= y1 + 1; y++)
                {
                    bool over = false;
                    if (y <= y1)
                    {
                        int i = y * W + x;
                        byte c = cells[i];
                        if (c != 0 && stress[i] > baseline[i] && !DigStressTable.IsAnchor((DigCellType)c))
                        {
                            int local = (y - y0) * w + (x - x0);
                            int layer = Math.Min(rowCap, s.Up[local] + Math.Min(rowCap, (int)s.Down[local]) - 1);
                            bool loose = (flags[i] & DigCollapseState.Loose) != 0;
                            float span = DigStressTable.Span((DigCellType)c, layer, loose);
                            if ((flags[i] & DigCollapseState.Shaken) != 0) span *= DigStressTable.BlastSpanScale; // fractured by a bomb
                            over = stress[i] > span;
                        }
                    }
                    if (over) { if (runStart < 0) runStart = y; continue; }
                    if (runStart >= 0)
                    {
                        int below = y; // first row after the run
                        bool hanging = below < H && cells[below * W + x] == 0;
                        if (hanging)
                            for (int yy = runStart; yy < y; yy++) failing.Add(yy * W + x);
                        runStart = -1;
                    }
                }
            }
        }

        /// <summary>
        /// Solid run of a cell over a cell with run <paramref name="below"/>. A cell a bomb fractured
        /// (<see cref="DigCollapseState.Shaken"/>) adds nothing to the run and, when it is not itself on ground, leaves
        /// the rest of its solid stretch above it hanging (<paramref name="hang"/>: never deep enough to count as ground).
        /// So a pillar whose foot was blasted away stops holding up what hangs from it, however tall what is left.
        /// </summary>
        private static int RunOver(int below, byte flags, ref bool hang)
        {
            int cap = DigStressTable.PillarDepth;
            if ((flags & DigCollapseState.Shaken) != 0)
            {
                if (below >= cap && !hang) return cap;
                hang = true;
                return Math.Min(below, cap - 1);
            }
            int run = Math.Min(cap, below + 1);
            return hang ? Math.Min(run, cap - 1) : run;
        }

        private static int DownRun(byte[] cells, byte[] flags, int W, int H, int x, int y, out bool hang)
        {
            int cap = DigStressTable.PillarDepth;
            hang = false;
            // Walk down to the end of the solid run (far enough to know), then fold it back up with RunOver.
            int end = y, counted = 0, bottom;
            for (; ; end++)
            {
                if (end >= H) { bottom = cap; break; } // the map floor holds
                byte c = cells[end * W + x];
                if (c == 0) { bottom = 0; break; }
                if (DigStressTable.IsAnchor((DigCellType)c)) { bottom = cap; break; }
                if ((flags[end * W + x] & DigCollapseState.Shaken) == 0 && ++counted > cap) { bottom = cap; break; } // deep enough
                if (end - y > 4 * cap) { bottom = cap; break; }
            }
            int run = bottom;
            for (int yy = end - 1; yy >= y; yy--) run = RunOver(run, flags[yy * W + x], ref hang);
            return run;
        }

        private static int UpRun(byte[] cells, int W, int x, int y)
        {
            int count = 0;
            for (int yy = y; yy >= 0 && count < DigStressTable.RowCap; yy--)
            {
                if (cells[yy * W + x] == 0) break;
                count++;
            }
            return count;
        }

        /// <summary>The old rule (hook off): cells without enough solid neighbours fail, if they hang over air. Summed-area table, so it is cheap.</summary>
        public static void SimpleFailing(in DigWorldComponent map, DigCollapseState state, Rectangle window, HashSet<int> failing)
        {
            int W = map.Width, H = map.Height;
            var cells = map.Cells;
            int x0 = Math.Max(0, window.Left), x1 = Math.Min(W - 1, window.Right - 1), y0 = Math.Max(0, window.Top), y1 = Math.Min(H - 1, window.Bottom - 1);
            if (x1 < x0 || y1 < y0) return;
            // Integral image over the window + 3 (outside the map counts as solid, like GetCell).
            int ex0 = x0 - 3, ey0 = y0 - 3, ew = (x1 - x0 + 7), eh = (y1 - y0 + 7);
            var sat = new int[(ew + 1) * (eh + 1)];
            for (int ly = 0; ly < eh; ly++)
            {
                int rowSum = 0;
                for (int lx = 0; lx < ew; lx++)
                {
                    int x = ex0 + lx, y = ey0 + ly;
                    bool solid = x < 0 || y < 0 || x >= W || y >= H || cells[y * W + x] != 0;
                    rowSum += solid ? 1 : 0;
                    sat[(ly + 1) * (ew + 1) + lx + 1] = sat[ly * (ew + 1) + lx + 1] + rowSum;
                }
            }
            int Count(int x, int y, int r)
            {
                int ax = x - r - ex0, ay = y - r - ey0, bx = x + r - ex0 + 1, by = y + r - ey0 + 1;
                return sat[by * (ew + 1) + bx] - sat[ay * (ew + 1) + bx] - sat[by * (ew + 1) + ax] + sat[ay * (ew + 1) + ax] - 1; // minus the cell itself
            }
            bool Unstable(int x, int y)
            {
                var c = (DigCellType)cells[y * W + x];
                if (c == DigCellType.Empty || DigStressTable.IsAnchor(c)) return false;
                if (c == DigCellType.Dirt) return Count(x, y, 2) < DirtSupport;
                return Count(x, y, 3) < StoneSupport;
            }
            for (int x = x0; x <= x1; x++)
            {
                int runStart = -1;
                for (int y = y0; y <= y1 + 1; y++)
                {
                    if (y <= y1 && Unstable(x, y)) { if (runStart < 0) runStart = y; continue; }
                    if (runStart >= 0)
                    {
                        if (y < H && cells[y * W + x] == 0)
                            for (int yy = runStart; yy < y; yy++) failing.Add(yy * W + x);
                        runStart = -1;
                    }
                }
            }
        }

        /// <summary>The old rule for one cell (kept for the generator's look and tests).</summary>
        public static bool IsStableSimple(in DigWorldComponent world, int x, int y, DigCellType cell)
        {
            if (cell == DigCellType.Dirt) return CountSolid(world, x, y, 2) >= DirtSupport;
            if (DigWorldUtils.IsStoneLike(cell) || DigOres.IsValuable(cell))
                return CountSolid(world, x, y, 3) >= StoneSupport;
            return true;
        }

        private static int CountSolid(in DigWorldComponent world, int x, int y, int radius)
        {
            int count = 0;
            for (int oy = -radius; oy <= radius; oy++)
                for (int ox = -radius; ox <= radius; ox++)
                    if ((ox != 0 || oy != 0) && DigWorldUtils.GetCell(world, x + ox, y + oy) != DigCellType.Empty) count++;
            return count;
        }

        // ---------- pending groups ----------

        /// <summary>Drops cells in the window that no longer fail, groups new failing cells (joining touching groups) and sets warning times.</summary>
        public static void UpdatePending(in DigWorldComponent map, DigCollapseState state, Rectangle window, HashSet<int> failing)
        {
            int W = map.Width;
            float now = state.Time;
            bool InWindow(int i) { int x = i % W, y = i / W; return x >= window.Left && x < window.Right && y >= window.Top && y < window.Bottom; }

            foreach (var group in state.Pending)
                group.Cells.RemoveAll(i =>
                {
                    if (!InWindow(i) || failing.Contains(i)) return false;
                    state.Owner.Remove(i);
                    return true;
                });
            state.Pending.RemoveAll(g => g.Cells.Count == 0);

            var visited = new HashSet<int>();
            var queue = new Queue<int>();
            var component = new List<int>();
            var touching = new List<DigPendingCollapse>();
            foreach (int start in failing)
            {
                if (state.Owner.ContainsKey(start) || !visited.Add(start)) continue;
                component.Clear();
                touching.Clear();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    component.Add(i);
                    int x = i % W;
                    foreach (int nb in new[] { i - W, i + W, x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1 })
                    {
                        if (nb < 0 || nb >= map.Cells.Length) continue;
                        if (state.Owner.TryGetValue(nb, out var g)) { if (!touching.Contains(g)) touching.Add(g); continue; }
                        if (failing.Contains(nb) && visited.Add(nb)) queue.Enqueue(nb);
                    }
                }

                DigPendingCollapse target;
                bool allLoose = component.All(i => (state.Flags[i] & DigCollapseState.Loose) != 0);
                var mapCells = map.Cells;
                float scale = component.Min(i => DigStressTable.Of((DigCellType)mapCells[i]).WarningScale);
                if (touching.Count == 0)
                {
                    target = new DigPendingCollapse { Start = now, LastAdd = now, Loose = allLoose, WarningScale = scale };
                    state.Pending.Add(target);
                }
                else
                {
                    target = touching.OrderBy(g => g.Start).First();
                    foreach (var other in touching)
                    {
                        if (other == target) continue;
                        foreach (int i in other.Cells) { target.Cells.Add(i); state.Owner[i] = target; }
                        target.Loose &= other.Loose;
                        target.Blasted |= other.Blasted;
                        state.Pending.Remove(other);
                    }
                    target.LastAdd = now;
                    target.Loose &= allLoose;
                    target.WarningScale = Math.Min(target.WarningScale, scale);
                }
                foreach (int i in component) { target.Cells.Add(i); state.Owner[i] = target; }
                if (!target.FromBlast && state.RecentBlasts.Count > 0)
                    target.FromBlast = component.Any(i =>
                    {
                        float x = i % W, y = i / W;
                        foreach (var b in state.RecentBlasts)
                            if ((x - b.Center.X) * (x - b.Center.X) + (y - b.Center.Y) * (y - b.Center.Y) <= b.Radius * b.Radius) return true;
                        return false;
                    });
            }

            foreach (var group in state.Pending) group.FireAt = FireTime(group, state.LoadBearing);
        }

        private static float FireTime(DigPendingCollapse g, bool loadBearing)
        {
            if (!loadBearing) return g.Start;
            if (g.Loose) return g.Start + DigStressTable.LooseWarning;
            float at = g.Start + DigStressTable.Warning(g.Cells.Count, g.WarningScale);
            if (g.LastAdd > g.Start) at = Math.Max(at, g.LastAdd + DigStressTable.AddedWarning * g.WarningScale);
            at = Math.Min(at, g.Start + (DigStressTable.WarningMax + DigStressTable.AddedWarning) * g.WarningScale); // growing cracks can't wait forever
            if (g.Blasted) at = Math.Min(at, g.BlastFireAt);
            return at;
        }

        /// <summary>Groups whose warning ran out fall (as bodies; a full body budget makes them wait a moment).</summary>
        public static void FireReady(World world, ref DigWorldComponent map, DigCollapseState state)
        {
            float now = state.Time;
            foreach (var group in state.Pending.ToList())
            {
                if (now < group.FireAt) continue;
                if (!DigRubble.Detach(world, ref map, state, group.Cells))
                {
                    group.FireAt = now + 0.1f; // body budget full
                    continue;
                }
                foreach (int i in group.Cells) state.Owner.Remove(i);
                ReleaseHangers(map, state, group.Cells);
                state.Pending.Remove(group);
                state.CollapsesFired++;
            }
        }

        /// <summary>
        /// Rock touching a group that just fell, which had no support path even when the map was made (a settled
        /// overhang beyond <see cref="DigStressTable.MaxCost"/>), loses its tolerance: what hung from the fallen rock
        /// follows it down instead of floating.
        /// </summary>
        private static void ReleaseHangers(in DigWorldComponent map, DigCollapseState state, List<int> fell)
        {
            int W = map.Width, n = map.Cells.Length;
            foreach (int i in fell)
            {
                int x = i % W;
                foreach (int nb in new[] { i - W, i + W, x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1 })
                    if (nb >= 0 && nb < n && map.Cells[nb] != 0 && state.Baseline[nb] >= DigCollapseState.Unsupported) state.Baseline[nb] = 0;
            }
        }

        /// <summary>
        /// After a shake: rock connected to the shaken box that had no support path even as made (baseline Unsupported:
        /// a settled overhang) loses its tolerance too, so a slab whose pillar was blasted falls as one piece instead of
        /// leaving its far end floating. Bounded flood (<see cref="DigStressTable.BlastReleaseCells"/>).
        /// </summary>
        private static void ReleaseUnsupportedFrom(ref DigWorldComponent map, DigCollapseState state, int x0, int y0, int x1, int y1)
        {
            int W = map.Width, n = map.Cells.Length, budget = DigStressTable.BlastReleaseCells;
            var queue = new Queue<int>();
            var seen = new HashSet<int>();
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * W + x;
                    if (map.Cells[i] != 0 && state.Stress[i] != 0 && seen.Add(i)) queue.Enqueue(i);
                }
            while (queue.Count > 0 && budget > 0)
            {
                int i = queue.Dequeue();
                int x = i % W;
                foreach (int nb in new[] { i - W, i + W, x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1 })
                {
                    if (nb < 0 || nb >= n || map.Cells[nb] == 0 || !seen.Add(nb)) continue;
                    // Walk through rock that hangs within reach of support (it fails or holds on its own), stop at rock
                    // that stands on ground (stress 0: thick rock, the rest of the map).
                    if (state.Stress[nb] == 0) continue;
                    if (state.Baseline[nb] >= DigCollapseState.Unsupported)
                    {
                        state.Baseline[nb] = 0;
                        map.MarkSettle(nb % W, nb / W);
                    }
                    queue.Enqueue(nb);
                    budget--;
                }
            }
        }

        // ---------- bombs ----------

        /// <summary>Each new explosion shakes settled rock loose out to <see cref="DigStressTable.BlastShakeRadii"/> radii and cuts the warning of groups in reach.</summary>
        public static void HandleExplosions(World world, ref DigWorldComponent map, DigCollapseState state)
        {
            foreach (var e in world.Query<ExplosionComponent>())
            {
                if (!state.SeenExplosions.Add(e.Id)) continue;
                var blast = world.GetComponent<ExplosionComponent>(e);
                Shake(ref map, state, blast.Center, blast.MaxRadius * DigStressTable.BlastShakeRadii, blast.MaxRadius * DigStressTable.BlastWeakenRadii);
            }
            state.RecentBlasts.RemoveAll(b => state.Time - b.Time > DigStressTable.BlastMarkTime);
        }

        /// <summary>
        /// A bomb's shock: cells in the disc lose their settled tolerance, cells within <paramref name="weakenRadius"/>
        /// are fractured (<see cref="DigCollapseState.Shaken"/>: shorter span), their chunks get re-checked, and
        /// cracking groups in reach fall soon. Groups that fail in reach over the next moments are marked as the bomb's.
        /// </summary>
        public static void Shake(ref DigWorldComponent map, DigCollapseState state, Vector2 center, float radius, float weakenRadius = 0f)
        {
            if (!state.Initialized || state.Baseline == null) return;
            int W = map.Width, H = map.Height;
            int x0 = Math.Max(0, (int)(center.X - radius)), x1 = Math.Min(W - 1, (int)(center.X + radius));
            int y0 = Math.Max(0, (int)(center.Y - radius)), y1 = Math.Min(H - 1, (int)(center.Y + radius));
            float r2 = radius * radius;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - center.X, dy = y - center.Y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 > r2) continue;
                    int i = y * W + x;
                    state.Baseline[i] = 0;
                    if (d2 <= weakenRadius * weakenRadius && map.Cells[i] != 0) state.Flags[i] |= DigCollapseState.Shaken;
                }
            state.RecentBlasts.Add((center, radius, state.Time));
            ReleaseUnsupportedFrom(ref map, state, x0, y0, x1, y1);
            int size = DigWorldComponent.ChunkSize;
            for (int cy = y0 / size; cy <= y1 / size; cy++)
                for (int cx = x0 / size; cx <= x1 / size; cx++)
                    map.SettleChunks[cy * map.ChunkColumns + cx] = true;
            foreach (var group in state.Pending)
            {
                if (!group.Cells.Any(i => { float dx = i % W - center.X, dy = i / W - center.Y; return dx * dx + dy * dy <= r2; })) continue;
                group.Blasted = true;
                group.FromBlast = true;
                group.BlastFireAt = Math.Min(group.BlastFireAt <= 0f ? float.MaxValue : group.BlastFireAt, state.Time + DigStressTable.BlastWarning);
                group.FireAt = Math.Min(group.FireAt, group.BlastFireAt);
            }
        }

        // ---------- telegraph ----------

        /// <summary>Cracking groups: dust and pebbles trickle from their underside (more as the fall nears), a creak, and a shake for big ones near the player.</summary>
        public static void Telegraph(World world, in DigWorldComponent map, DigCollapseState state)
        {
            if (state.Pending.Count == 0) return;
            Vector2? player = null;
            foreach (var e in world.Query<DigPlayerComponent, Movement.Components.PositionComponent>())
            {
                player = world.GetComponent<Movement.Components.PositionComponent>(e).Value + new Vector2(3f, 5f);
                break;
            }
            int W = map.Width;
            foreach (var group in state.Pending)
            {
                if (group.Loose || !state.LoadBearing || group.Cells.Count == 0) continue;
                float p = group.Progress(state.Time);
                int sample = group.Cells[Cosmetic.Next(group.Cells.Count)];
                Vector2 at = new Vector2(sample % W, sample / W);
                bool near = player.HasValue && Vector2.DistanceSquared(player.Value, at) < 220f * 220f;
                if (!near) continue;
                if (!group.Creaked)
                {
                    group.Creaked = true;
                    DigCollapseFeedback.Creak(world, at, group.Cells.Count);
                }
                // Dust per tick: a trickle that thickens toward the fall.
                float rate = (2f + group.Cells.Count / 40f) * (0.3f + p * 1.4f) * DigTerrainSystem.Tick;
                int drops = (int)rate + (Cosmetic.NextDouble() < rate - (int)rate ? 1 : 0);
                for (int d = 0; d < Math.Min(drops, 4); d++)
                {
                    int i = group.Cells[Cosmetic.Next(group.Cells.Count)];
                    while (i + W < map.Cells.Length && state.Owner.TryGetValue(i + W, out var g) && g == group) i += W; // to the underside
                    DigCollapseFeedback.Trickle(world, new Vector2(i % W + 0.5f, i / W + 1f), (DigCellType)map.Cells[i], p);
                }
                if (p > 0.6f && group.Cells.Count >= 60) DigCollapseFeedback.Groan(world, p, group.Cells.Count);
            }
        }
    }
}
