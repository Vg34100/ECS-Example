using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigTerrainSystem
    {
        private bool _leftToRight = true;

        public void Update(World world, float deltaTime)
        {
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            digWorld.SettleTimer += deltaTime;
            if (digWorld.SettleTimer < 0.05f)
            {
                world.AddComponent(worldEntity, digWorld);
                return;
            }

            digWorld.SettleTimer = 0f;
            bool changed = false;
            int startX = _leftToRight ? 1 : digWorld.Width - 2;
            int endX = _leftToRight ? digWorld.Width - 1 : 0;
            int stepX = _leftToRight ? 1 : -1;
            _leftToRight = !_leftToRight;

            for (int y = digWorld.Height - 2; y >= digWorld.SurfaceY; y--)
            {
                for (int x = startX; x != endX; x += stepX)
                {
                    DigCellType cell = DigWorldUtils.GetCell(digWorld, x, y);
                    if (cell == DigCellType.Empty || cell == DigCellType.Bedrock)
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

                    if (belowEmpty)
                    {
                        DigWorldUtils.SetCell(ref digWorld, x, y + 1, cell);
                        DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                        changed = true;
                    }
                    else if (cell == DigCellType.Dirt && leftEmpty && lowerLeftEmpty)
                    {
                        DigWorldUtils.SetCell(ref digWorld, x - 1, y + 1, cell);
                        DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                        changed = true;
                    }
                    else if (cell == DigCellType.Dirt && rightEmpty && lowerRightEmpty)
                    {
                        DigWorldUtils.SetCell(ref digWorld, x + 1, y + 1, cell);
                        DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                        changed = true;
                    }
                }
            }

            if (changed)
                digWorld.TextureDirty = true;

            world.AddComponent(worldEntity, digWorld);
        }

        private static bool IsStable(DigWorldComponent world, int x, int y, DigCellType cell)
        {
            if (cell == DigCellType.Dirt)
                return CountSolidNeighbors(world, x, y, 2) >= 11;

            if (DigWorldUtils.IsStoneLike(cell) || cell == DigCellType.Iron || cell == DigCellType.Gold)
                return CountSolidNeighbors(world, x, y, 3) >= 18;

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
