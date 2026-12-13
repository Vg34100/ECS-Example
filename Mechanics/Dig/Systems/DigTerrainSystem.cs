using System;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Cave-ins. Rule (20 times a second): a cell with air below falls one cell if it is unsupported. Dirt is supported
    /// when at least 11 of the 24 cells within 2 of it are solid; stone and ore when at least 18 of the 48 within 3.
    /// Dirt with air beside and diagonally below also slides. Bedrock and magma never move. So thin dirt overhangs and
    /// lone chunks drop, thick roofs hold, and undercutting stone needs a lot of digging. Only chunks where something
    /// changed are scanned (DigWorldComponent.SettleChunks), so a still map costs nothing. Three or more cells landing
    /// inside the player in one tick hurt (a cave-in).
    /// </summary>
    public class DigTerrainSystem
    {
        public const float Tick = 0.05f;
        public const int DirtSupport = 11;
        public const int StoneSupport = 18;
        public const int CrushCells = 6; // cells breaking on the player in one tick to hurt (1 HP, then the usual 0.9 s i-frames)
        private readonly StatsSystem _stats;
        private bool _leftToRight = true;
        private bool[] _scan = Array.Empty<bool>();

        public DigTerrainSystem(StatsSystem stats = null) { _stats = stats; }

        public void Update(World world, float deltaTime)
        {
            if (deltaTime <= 0f || DigFlowSystem.BlocksGameplay(world))
                return;
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            digWorld.SettleTimer += deltaTime;
            if (digWorld.SettleTimer < Tick)
            {
                world.AddComponent(worldEntity, digWorld);
                return;
            }
            digWorld.SettleTimer = 0f;

            Entity player = null;
            Rectangle playerBounds = Rectangle.Empty;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                player = e;
                playerBounds = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(e), world.GetComponent<ColliderComponent>(e));
                break;
            }

            var result = Settle(ref digWorld, ref _leftToRight, ref _scan, playerBounds);
            world.AddComponent(worldEntity, digWorld);

            if (result.Moved > 0 && player != null)
            {
                var near = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);
                if (Vector2.Distance(result.LastMoved, near) < 160f)
                    DigFeedbackUtils.TriggerCollapseDust(world, result.LastMoved, result.Moved / 4 + 1);
            }
            if (result.IntoPlayer >= CrushCells && player != null && _stats != null)
                DigCombat.HurtPlayer(world, _stats, player, 1f, "a cave-in");
        }

        public struct SettleResult
        {
            public int Moved;
            public int IntoPlayer;
            public Vector2 LastMoved;
        }

        /// <summary>One collapse tick over the marked chunks (public for tests).</summary>
        public static SettleResult Settle(ref DigWorldComponent digWorld, ref bool leftToRight, ref bool[] scan, Rectangle playerBounds)
        {
            var result = new SettleResult();
            int columns = digWorld.ChunkColumns, rows = digWorld.ChunkRows;
            if (digWorld.SettleChunks == null || digWorld.SettleChunks.Length != columns * rows)
            {
                digWorld.SettleChunks = new bool[columns * rows];
                Array.Fill(digWorld.SettleChunks, true);
            }
            if (scan.Length != digWorld.SettleChunks.Length) scan = new bool[digWorld.SettleChunks.Length];
            bool any = false;
            for (int i = 0; i < scan.Length; i++) { scan[i] = digWorld.SettleChunks[i]; any |= scan[i]; digWorld.SettleChunks[i] = false; }
            if (!any) return result;

            bool ltr = leftToRight;
            leftToRight = !leftToRight;
            int size = DigWorldComponent.ChunkSize;
            for (int y = digWorld.Height - 2; y >= digWorld.SurfaceY; y--)
            {
                int row = y / size;
                for (int ci = 0; ci < columns; ci++)
                {
                    int c = ltr ? ci : columns - 1 - ci;
                    if (!scan[row * columns + c]) continue;
                    int x0 = Math.Max(1, c * size), x1 = Math.Min(digWorld.Width - 2, (c + 1) * size - 1);
                    int start = ltr ? x0 : x1, end = ltr ? x1 + 1 : x0 - 1, step = ltr ? 1 : -1;
                    for (int x = start; x != end; x += step)
                    {
                        DigCellType cell = DigWorldUtils.GetCell(digWorld, x, y);
                        if (cell == DigCellType.Empty || cell == DigCellType.Bedrock || cell == DigCellType.Magma)
                            continue;

                        bool belowEmpty = DigWorldUtils.GetCell(digWorld, x, y + 1) == DigCellType.Empty;
                        bool lowerLeftEmpty = DigWorldUtils.GetCell(digWorld, x - 1, y + 1) == DigCellType.Empty;
                        bool lowerRightEmpty = DigWorldUtils.GetCell(digWorld, x + 1, y + 1) == DigCellType.Empty;
                        bool leftEmpty = DigWorldUtils.GetCell(digWorld, x - 1, y) == DigCellType.Empty;
                        bool rightEmpty = DigWorldUtils.GetCell(digWorld, x + 1, y) == DigCellType.Empty;

                        if (!belowEmpty && !(cell == DigCellType.Dirt && ((leftEmpty && lowerLeftEmpty) || (rightEmpty && lowerRightEmpty))))
                            continue;
                        if (IsStable(digWorld, x, y, cell))
                            continue;

                        int tx = x, ty = y + 1;
                        if (!belowEmpty)
                            tx = (leftEmpty && lowerLeftEmpty) ? x - 1 : x + 1;
                        // A cell landing on the player breaks into dust on them (counted as crush load):
                        // nobody gets buried inside the terrain, and a resting pile can't keep hurting.
                        bool intoPlayer = playerBounds.Contains(tx, ty);
                        if (!intoPlayer) DigWorldUtils.SetCell(ref digWorld, tx, ty, cell);
                        DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                        result.Moved++;
                        result.LastMoved = new Vector2(tx, ty);
                        if (intoPlayer) result.IntoPlayer++;
                    }
                }
            }
            return result;
        }

        public static bool IsStable(DigWorldComponent world, int x, int y, DigCellType cell)
        {
            if (cell == DigCellType.Dirt)
                return CountSolidNeighbors(world, x, y, 2) >= DirtSupport;

            if (DigWorldUtils.IsStoneLike(cell) || cell == DigCellType.Iron || cell == DigCellType.Gold || cell == DigCellType.Crystal)
                return CountSolidNeighbors(world, x, y, 3) >= StoneSupport;

            return true;
        }

        private static int CountSolidNeighbors(DigWorldComponent world, int x, int y, int radius)
        {
            int count = 0;
            for (int oy = -radius; oy <= radius; oy++)
            {
                for (int ox = -radius; ox <= radius; ox++)
                {
                    if (ox == 0 && oy == 0)
                        continue;

                    if (DigWorldUtils.GetCell(world, x + ox, y + oy) != DigCellType.Empty)
                        count++;
                }
            }

            return count;
        }
    }
}
