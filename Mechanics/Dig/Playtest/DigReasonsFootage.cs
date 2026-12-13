using System;
using System.Linq;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>
    /// Footage setups for the reasons-to-dig pass (scenario keys <c>critters</c>, <c>nearpocket</c>). Never gameplay:
    /// they move the player or spawn enemies so a short close-up clip shows them.
    /// </summary>
    public static class DigReasonsFootage
    {
        /// <summary>The biome's three new enemies a short walk from the player (floor, ceiling or rock spots).</summary>
        public static void SpawnBiomeCritters(World world)
        {
            if (!DigShiftSystem.TryGetLevel(world, out _, out var level) || !DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            var kinds = level.BiomeIndex switch
            {
                0 => new[] { DigEnemyKind.Grub, DigEnemyKind.Thief, DigEnemyKind.Tick },
                1 => new[] { DigEnemyKind.Mimic, DigEnemyKind.Spitter, DigEnemyKind.Mole },
                _ => new[] { DigEnemyKind.FireBat, DigEnemyKind.Worm, DigEnemyKind.Slug },
            };
            var random = new Random(level.Level * 31 + 7);
            int side = 1;
            foreach (var kind in kinds)
            {
                side = -side;
                var at = player.Center + new Vector2(side * (34 + random.Next(30)), 0f);
                switch (kind)
                {
                    case DigEnemyKind.Tick:
                    {
                        // On the ceiling right over the player's way.
                        int x = (int)player.Center.X + 22, y = (int)player.Center.Y;
                        for (int k = 0; k < 80 && !DigWorldUtils.IsSolid(map, x, y - 1); k++) y--;
                        at = new Vector2(x, y);
                        break;
                    }
                    case DigEnemyKind.Mole:
                    case DigEnemyKind.Worm:
                        at = player.Center + new Vector2(side * 60f, 30f); // in the rock below and aside
                        break;
                    case DigEnemyKind.FireBat:
                        at = player.Center + new Vector2(side * 40f, -20f);
                        break;
                    default:
                        at = FloorNear(map, at);
                        break;
                }
                if (kind == DigEnemyKind.Thief || kind == DigEnemyKind.Grub || kind == DigEnemyKind.Spitter || kind == DigEnemyKind.Slug || kind == DigEnemyKind.Mimic)
                    ClearBay(ref map, at, 8, 9);
                DigCritterFactory.Spawn(world, kind, at, 1f);
            }
            world.AddComponent(mapEntity, map);
        }

        /// <summary>Teleports the player beside the nearest ore pocket (carving a small standing bay if it is sealed in rock).</summary>
        public static void MoveNearPocket(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            DigOrePocketComponent? best = null;
            float bestD = float.MaxValue;
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                var p = world.GetComponent<DigOrePocketComponent>(e);
                float d = Vector2.Distance(p.Center, player.Center);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (!best.HasValue) return;
            var pocket = best.Value;
            int side = player.Center.X < pocket.Center.X ? -1 : 1;
            var spot = new Vector2(pocket.Center.X + side * (pocket.Radius + 22), pocket.Center.Y + 4);
            ClearBay(ref map, spot, 9, 9);
            world.AddComponent(mapEntity, map);
            world.AddComponent(player.Entity, new PositionComponent(spot.X - 3, spot.Y - 5));
            var dig = world.GetComponent<DigPlayerComponent>(player.Entity);
            dig.FallStartY = spot.Y - 5;
            dig.Facing = -side;
            world.AddComponent(player.Entity, dig);
        }

        private static Vector2 FloorNear(in DigWorldComponent map, Vector2 at)
        {
            int x = (int)at.X, y = (int)at.Y;
            for (int k = 0; k < 40 && !DigWorldUtils.IsSolid(map, x, y + 1); k++) y++;
            return new Vector2(x, y);
        }

        /// <summary>An open pocket (half width x height) standing on a floor at <paramref name="feet"/> (footage only, through SetCell).</summary>
        public static void ClearBay(ref DigWorldComponent map, Vector2 feet, int halfWidth, int height)
        {
            int fx = (int)feet.X, fy = (int)feet.Y;
            for (int y = fy - height; y <= fy; y++)
                for (int x = fx - halfWidth; x <= fx + halfWidth; x++)
                {
                    var cell = DigWorldUtils.GetCell(map, x, y);
                    if (cell == DigCellType.Empty || DigLevelSolver.IsBlocking((byte)cell) || cell == DigCellType.Gem || cell == DigCellType.Gold) continue;
                    DigWorldUtils.SetCell(ref map, x, y, DigCellType.Empty);
                }
            var floor = DigLevelGenerator.HardStone(0);
            for (int x = fx - halfWidth; x <= fx + halfWidth; x++)
                if (!DigWorldUtils.IsSolid(map, x, fy + 1)) DigWorldUtils.SetCell(ref map, x, fy + 1, floor);
        }
    }
}
