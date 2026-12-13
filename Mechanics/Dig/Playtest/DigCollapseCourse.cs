using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// The cave-in test course (scenario key <c>collapse</c>, bot <c>collapse</c>), stamped into a run map at
    /// <see cref="Origin"/> so before/after footage shows the same rock. Four rooms (local coordinates, 300 x 130):
    /// 1 HANGER: a 10 px dirt slab over a 30 px drop, hanging from the roof by a 4 px dirt column (stand on the slab,
    /// cut the column: the slab cracks and falls with you on it);
    /// 2 PROP: a dirt ceiling over a 12 px hall, held in the middle by a dirt pillar (prop one side, dig the pillar
    /// out: the far side falls, the prop holds your side);
    /// 3 LEDGE: a 4 px dirt roof over a trench with a crawler in it, held only at its right end (cut the end, it drops
    /// on the crawler);
    /// 4 BOMB: a 10 px stone ceiling over a hall, far wider than stone spans but settled (a bomb shakes it loose).
    /// Enemies elsewhere are removed.
    /// </summary>
    public static class DigCollapseCourse
    {
        public static readonly Point Origin = new Point(170, 64);
        public const int Width = 300, Height = 130;

        /// <summary>Local floor rows (first solid row under each standing spot).</summary>
        public const int HangerSlabTop = 42, PropFloor = 64, LedgeTop = 56, BombFloor = 122;

        public static void Build(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var map)) return;

            Fill(ref map, 0, 0, Width - 1, Height - 1, DigCellType.Rock);

            // 1 HANGER: room above, open drop below, a dirt slab hanging from the roof on a thin dirt column.
            Fill(ref map, 6, 12, 96, 81, DigCellType.Empty);
            Fill(ref map, 26, 12, 29, 41, DigCellType.Dirt);
            Fill(ref map, 26, 42, 66, 51, DigCellType.Dirt);

            // 2 PROP: room above, a dirt ceiling, a 12 px hall below with a dirt pillar in the middle.
            Fill(ref map, 120, 20, 190, 41, DigCellType.Empty);
            Fill(ref map, 114, 42, 196, 51, DigCellType.Dirt);
            Fill(ref map, 120, 52, 190, 63, DigCellType.Empty);
            Fill(ref map, 153, 52, 157, 63, DigCellType.Dirt);

            // 3 LEDGE: room above, a thin dirt roof held only by the rock on its right, the crawler's trench below.
            Fill(ref map, 214, 26, 294, 55, DigCellType.Empty);
            Fill(ref map, 230, 56, 239, 59, DigCellType.Empty);
            Fill(ref map, 240, 56, 264, 59, DigCellType.Dirt);
            Fill(ref map, 236, 60, 264, 81, DigCellType.Empty);

            // 4 BOMB: a sealed gap, a stone ceiling, a 12 px hall below.
            Fill(ref map, 20, 96, 86, 99, DigCellType.Empty);
            Fill(ref map, 12, 100, 94, 109, DigCellType.Stone);
            Fill(ref map, 18, 110, 88, 121, DigCellType.Empty);
            world.AddComponent(worldEntity, map);

            // Clear enemies and pickups near the course, widen the lantern, then the crawler for room 3.
            var region = new Rectangle(Origin.X - 40, Origin.Y - 40, Width + 80, Height + 80);
            var remove = new List<Entity>();
            foreach (var e in world.Query<DigEnemyComponent>()) remove.Add(e);
            foreach (var e in world.Query<DigResourceBarComponent, PositionComponent>())
                if (region.Contains(world.GetComponent<PositionComponent>(e).Value.ToPoint())) remove.Add(e);
            foreach (var e in remove) world.RemoveEntity(e);
            foreach (var e in world.Query<DigPlayerComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                player.LanternRadius = 140f;
                player.Bombs = Math.Max(player.Bombs, 3);
                world.AddComponent(e, player);
            }
            DigRunFactory.SpawnCrawler(world, World(250, 82), 1, 1f);
        }

        public static Vector2 Stand(int localX, int floorRow, int hitboxHeight) => new Vector2(Origin.X + localX, Origin.Y + floorRow - hitboxHeight);

        public static Vector2 World(float localX, float localY) => new Vector2(Origin.X + localX, Origin.Y + localY);

        private static void Fill(ref DigWorldComponent map, int x0, int y0, int x1, int y1, DigCellType cell)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    DigWorldUtils.SetCell(ref map, Origin.X + x, Origin.Y + y, cell);
        }
    }
}
