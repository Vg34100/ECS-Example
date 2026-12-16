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
    /// Bomb footage course (scenario key <c>bombcourse</c>, bot <c>bombs-shell</c> / <c>bombs-ceiling</c>), stamped into
    /// the first level at <see cref="Origin"/>. Two rooms (local coordinates, 270 x 110, floor row 90 in both):
    /// 1 SHELL: a hall whose right wall is a hard shell (granite, a gold ring, a gem core), the way DigPocketPlanner
    /// builds one; 2 CEILING: a 10 px stone slab with air above it, held up only by one stone pillar at its left end,
    /// an ore grub (guard) asleep on the floor under its far end. Enemies elsewhere are removed.
    /// </summary>
    public static class DigBombCourse
    {
        public static readonly Point Origin = new Point(170, 64);
        public const int Width = 270, Height = 110, Floor = 90;
        public static readonly Point ShellCenter = new Point(88, 86);
        public const int PillarLeft = 178, PillarRight = 185, SlabRight = 250, GuardX = 232;

        public static void Build(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var map)) return;
            Fill(ref map, 0, 0, Width - 1, Height - 1, DigCellType.Rock);

            // 1 SHELL.
            Fill(ref map, 6, 40, 82, Floor - 1, DigCellType.Empty);
            var hard = DigCellType.Granite;
            for (int y = ShellCenter.Y - 12; y <= ShellCenter.Y + 12; y++)
                for (int x = ShellCenter.X - 12; x <= ShellCenter.X + 12; x++)
                {
                    float d = MathF.Sqrt((x - ShellCenter.X) * (x - ShellCenter.X) + (y - ShellCenter.Y) * (y - ShellCenter.Y));
                    var cell = d <= 3.5f ? DigCellType.Gem : d <= 6.5f ? ((x * 7 + y * 3) % 5 < 3 ? DigCellType.Gold : hard) : d <= 11.5f ? hard : (DigCellType?)null;
                    if (cell.HasValue && y < Floor + 6) Set(ref map, x, y, cell.Value);
                }

            // 2 CEILING: hall, the slab with an air gap over it, the pillar.
            Fill(ref map, 140, 40, 262, Floor - 1, DigCellType.Empty);
            Fill(ref map, PillarLeft, 50, SlabRight, 59, DigCellType.Stone);
            Fill(ref map, PillarLeft, 60, PillarRight, Floor - 1, DigCellType.Stone);
            world.AddComponent(worldEntity, map);

            var region = new Rectangle(Origin.X - 60, Origin.Y - 60, Width + 120, Height + 120);
            var remove = new List<Entity>();
            foreach (var e in world.Query<DigEnemyComponent>()) remove.Add(e);
            foreach (var e in world.Query<DigResourceBarComponent, PositionComponent>())
                if (region.Contains(world.GetComponent<PositionComponent>(e).Value.ToPoint())) remove.Add(e);
            foreach (var e in remove) world.RemoveEntity(e);
            foreach (var e in world.Query<DigPlayerComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(e);
                player.LanternRadius = 150f;
                player.Bombs = Math.Max(player.Bombs, 3);
                world.AddComponent(e, player);
            }
            DigCritterFactory.Spawn(world, DigEnemyKind.Grub, World(GuardX, Floor), 1.5f);
        }

        public static Vector2 Stand(int localX, int hitboxHeight) => new Vector2(Origin.X + localX, Origin.Y + Floor - hitboxHeight);

        public static Vector2 World(float localX, float localY) => new Vector2(Origin.X + localX, Origin.Y + localY);

        private static void Set(ref DigWorldComponent map, int x, int y, DigCellType cell) => DigWorldUtils.SetCell(ref map, Origin.X + x, Origin.Y + y, cell);

        private static void Fill(ref DigWorldComponent map, int x0, int y0, int x1, int y1, DigCellType cell)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    Set(ref map, x, y, cell);
        }
    }
}
