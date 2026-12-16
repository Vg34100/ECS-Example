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
        public static void MoveNearPocket(World world) => MoveNearPocket(world, null, null);

        /// <summary>
        /// Footage key <c>showcase</c> (the clarity explainer): starts beside the nearest pocket of <paramref name="kind"/>,
        /// on the side facing the nearest pocket of <paramref name="facing"/> (so the next detour is ahead, not behind).
        /// </summary>
        public static void MoveNearPocket(World world, DigPocketKind? kind, DigPocketKind? facing)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            DigOrePocketComponent? best = null;
            float bestD = float.MaxValue;
            foreach (var e in world.Query<DigOrePocketComponent>())
            {
                var p = world.GetComponent<DigOrePocketComponent>(e);
                if (kind.HasValue && p.Kind != kind.Value) continue;
                float d = Vector2.Distance(p.Center, player.Center);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (!best.HasValue) return;
            var pocket = best.Value;
            int side = player.Center.X < pocket.Center.X ? -1 : 1;
            if (facing.HasValue)
            {
                float nextD = float.MaxValue;
                foreach (var e in world.Query<DigOrePocketComponent>())
                {
                    var p = world.GetComponent<DigOrePocketComponent>(e);
                    if (p.Kind != facing.Value) continue;
                    float d = Vector2.Distance(p.Center, pocket.Center);
                    if (d < nextD) { nextD = d; side = p.Center.X < pocket.Center.X ? -1 : 1; }
                }
            }
            var spot = new Vector2(pocket.Center.X + side * (pocket.Radius + 22), pocket.Center.Y + 4);
            ClearBay(ref map, spot, 9, 9);
            world.AddComponent(mapEntity, map);
            world.AddComponent(player.Entity, new PositionComponent(spot.X - 3, spot.Y - 5));
            var dig = world.GetComponent<DigPlayerComponent>(player.Entity);
            dig.FallStartY = spot.Y - 5;
            dig.Facing = -side;
            world.AddComponent(player.Entity, dig);
        }

        /// <summary>
        /// Footage key <c>arena</c> (biome clips for the clarity pass): carves a 200 x 40 px stone room around the
        /// player and puts the biome's three new enemies where they do their jobs on camera: TOPSOIL a grub asleep on a
        /// gold seam, a pilferer, a tick on the ceiling; CAVERNS a mimic on the floor, a spitter at range, a mole in the
        /// rock over the room; DEEP a slug, a fire bat in the air, a worm in the rock under the floor. Never gameplay.
        /// </summary>
        public static void BuildCritterArena(World world)
        {
            if (!DigShiftSystem.TryGetLevel(world, out _, out var level) || !DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            // Deep enough under the level's top for 50 px of rock over the room (the mole lives in it).
            int cx = Math.Clamp((int)player.Center.X, 120, map.Width - 120), floor = Math.Clamp(Math.Max(player.Bounds.Bottom, map.SurfaceY + 100), 70, map.Height - 40);
            const int half = 100, height = 40;
            int top = floor - height;
            for (int y = top - 6; y <= floor + 6; y++)
                for (int x = cx - half - 6; x <= cx + half + 6; x++)
                {
                    bool inside = x >= cx - half && x <= cx + half && y >= top && y <= floor;
                    // Bedrock floor (a pacing bot must not dig itself out of shot), with a 4-deep dirt patch in the
                    // middle it can drill for noise (the listener worm comes for that).
                    bool patch = Math.Abs(x - cx) <= 16 && y > floor && y <= floor + 4;
                    var want = inside ? DigCellType.Empty : y > floor ? (patch ? DigCellType.Dirt : DigCellType.Bedrock) : DigCellType.Stone;
                    if (DigWorldUtils.GetCell(map, x, y) == DigCellType.Bedrock && !inside && want != DigCellType.Empty) continue;
                    DigWorldUtils.SetCell(ref map, x, y, want);
                }
            // Nothing else in the room.
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>().ToList())
            {
                var at = world.GetComponent<PositionComponent>(e).Value;
                if (MathF.Abs(at.X - cx) < half + 60 && at.Y > top - 60 && at.Y < floor + 60) world.RemoveEntity(e);
            }
            switch (level.BiomeIndex)
            {
                case 0:
                    for (int y = floor - 2; y <= floor; y++) for (int x = cx - 84; x <= cx - 66; x++) DigWorldUtils.SetCell(ref map, x, y, DigCellType.Gold);
                    for (int x = cx - 84; x <= cx - 66; x++) DigWorldUtils.SetCell(ref map, x, floor - 3, DigCellType.Empty);
                    DigCritterFactory.Spawn(world, DigEnemyKind.Grub, new Vector2(cx - 74, floor - 3), 1f);
                    DigCritterFactory.Spawn(world, DigEnemyKind.Thief, new Vector2(cx + 80, floor), 1f);
                    DigCritterFactory.Spawn(world, DigEnemyKind.Tick, new Vector2(cx + 24, top), 1f);
                    break;
                case 1:
                    DigCritterFactory.Spawn(world, DigEnemyKind.Mimic, new Vector2(cx - 66, floor), 1f);
                    DigCritterFactory.Spawn(world, DigEnemyKind.Spitter, new Vector2(cx + 88, floor), 1f);
                    // The mole lives in a thick stone roof over the room (it tunnels in rock, never through air).
                    for (int y = top - 44; y < top - 6; y++) for (int x = cx - 70; x <= cx + 100; x++) DigWorldUtils.SetCell(ref map, x, y, DigCellType.Stone);
                    // ...and a stone floor on the right it can dig back down into.
                    for (int y = floor + 1; y <= floor + 22; y++) for (int x = cx + 24; x <= cx + half; x++) DigWorldUtils.SetCell(ref map, x, y, DigCellType.Stone);
                    DigCritterFactory.Spawn(world, DigEnemyKind.Mole, new Vector2(cx + 60, top - 24), 1f);
                    Console.WriteLine($"[dig-footage] arena room x {cx - half}..{cx + half}, y {top}..{floor}; mole at ({cx + 60},{top - 24})");
                    break;
                default:
                    DigCritterFactory.Spawn(world, DigEnemyKind.Slug, new Vector2(cx - 70, floor), 1f);
                    DigCritterFactory.Spawn(world, DigEnemyKind.FireBat, new Vector2(cx + 60, top + 12), 1f);
                    // The worm waits in a stone pocket beside the room (it tunnels through stone, not bedrock).
                    for (int y = floor - 30; y <= floor; y++) for (int x = cx + half + 1; x <= cx + half + 40; x++) DigWorldUtils.SetCell(ref map, x, y, DigCellType.Stone);
                    DigCritterFactory.Spawn(world, DigEnemyKind.Worm, new Vector2(cx + half + 22, floor - 12), 1f);
                    break;
            }
            world.AddComponent(mapEntity, map);
            world.AddComponent(player.Entity, new PositionComponent(cx - 3, floor - 10));
            var dig = world.GetComponent<DigPlayerComponent>(player.Entity);
            dig.FallStartY = floor - 10;
            world.AddComponent(player.Entity, dig);
        }

        /// <summary>
        /// Footage key <c>molecourse</c> (mole tells): the <see cref="BuildCritterArena"/> room with only a mole, buried
        /// in a 22 px stone floor 90 px to the right of the miner, so it is tracked under the floor and breaks out beside
        /// them. Never gameplay.
        /// </summary>
        public static void BuildMoleCourse(World world)
        {
            BuildCritterArena(world);
            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            int cx = player.Bounds.Center.X, floor = player.Bounds.Bottom;
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>().ToList())
            {
                var at = world.GetComponent<PositionComponent>(e).Value;
                if (MathF.Abs(at.X - cx) < 200 && MathF.Abs(at.Y - floor) < 120) world.RemoveEntity(e);
            }
            for (int y = floor; y <= floor + 22; y++)
                for (int x = cx - 106; x <= cx + 106; x++)
                    DigWorldUtils.SetCell(ref map, x, y, DigCellType.Stone);
            world.AddComponent(mapEntity, map);
            DigCritterFactory.Spawn(world, DigEnemyKind.Mole, new Vector2(cx + 90, floor + 10), 1f);
            Console.WriteLine($"[dig-footage] mole course: floor y {floor}, miner x {cx}, mole at ({cx + 90},{floor + 10})");
        }

        /// <summary>
        /// Footage key <c>jittercourse</c> (creatures turning round): the <see cref="BuildCritterArena"/> room with a
        /// spitter backed against the left wall, a slug and a mole out on the floor, all close to where the critters bot
        /// paces. Never gameplay.
        /// </summary>
        public static void BuildJitterCourse(World world)
        {
            BuildCritterArena(world);
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            int cx = player.Bounds.Center.X, floor = player.Bounds.Bottom;
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>().ToList())
            {
                var at = world.GetComponent<PositionComponent>(e).Value;
                if (MathF.Abs(at.X - cx) < 200 && MathF.Abs(at.Y - floor) < 120) world.RemoveEntity(e);
            }
            DigCritterFactory.Spawn(world, DigEnemyKind.Spitter, new Vector2(cx - 94, floor), 1f);
            DigCritterFactory.Spawn(world, DigEnemyKind.Slug, new Vector2(cx + 30, floor), 1f);
            DigCritterFactory.Spawn(world, DigEnemyKind.Mole, new Vector2(cx + 70, floor - 4), 1f); // in the air: it starts out on the floor
            Console.WriteLine($"[dig-footage] jitter course: floor y {floor}, miner x {cx}");
        }

        /// <summary>
        /// Footage key <c>lineup</c> (before/after stills): a 260 x 34 px stone room with all nine creatures standing on
        /// the floor in a row, held still (<see cref="DigFootageHoldComponent"/>), the miner in the middle. Never gameplay.
        /// </summary>
        public static void BuildLineup(World world)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var mapEntity, out var map)) return;
            var player = DigCritterSystem.FindTarget(world);
            if (!player.Exists) return;
            int cx = Math.Clamp((int)player.Center.X, 140, map.Width - 140), floor = Math.Clamp(player.Bounds.Bottom, 60, map.Height - 40);
            const int half = 130, height = 34;
            int top = floor - height;
            for (int y = top - 8; y <= floor + 8; y++)
                for (int x = cx - half - 8; x <= cx + half + 8; x++)
                {
                    bool inside = x >= cx - half && x <= cx + half && y >= top && y <= floor;
                    DigWorldUtils.SetCell(ref map, x, y, inside ? DigCellType.Empty : y > floor ? DigCellType.Bedrock : DigCellType.Stone);
                }
            foreach (var e in world.Query<DigEnemyComponent, PositionComponent>().ToList())
            {
                var at = world.GetComponent<PositionComponent>(e).Value;
                if (MathF.Abs(at.X - cx) < half + 80 && at.Y > top - 80 && at.Y < floor + 80) world.RemoveEntity(e);
            }
            var kinds = new[]
            {
                DigEnemyKind.Grub, DigEnemyKind.Thief, DigEnemyKind.Tick, DigEnemyKind.Mimic, DigEnemyKind.Spitter,
                DigEnemyKind.Mole, DigEnemyKind.FireBat, DigEnemyKind.Worm, DigEnemyKind.Slug,
            };
            for (int i = 0; i < kinds.Length; i++)
            {
                float x = cx - 112 + i * 25 + (i >= 5 ? 24 : 0); // a gap in the middle for the miner
                var kind = kinds[i];
                var at = kind == DigEnemyKind.FireBat ? new Vector2(x, floor - 9) : kind == DigEnemyKind.Mole || kind == DigEnemyKind.Worm ? new Vector2(x, floor - 4) : new Vector2(x, floor);
                var e = DigCritterFactory.Spawn(world, kind, at, 1f);
                if (kind == DigEnemyKind.Tick)
                {
                    // Dropped: standing on the floor like the rest.
                    world.AddComponent(e, new PositionComponent(x - 2, floor - 4));
                    var t = world.GetComponent<DigTickComponent>(e);
                    t.Dropped = true;
                    t.Grounded = true;
                    world.AddComponent(e, t);
                }
                DigFootageHold.PrepareForLineup(world, e, kind);
                // Lit evenly and no first-sighting cards over the row.
                var lamp = world.CreateEntity();
                world.AddComponent(lamp, new PositionComponent(x, floor - 14));
                world.AddComponent(lamp, new ECS_Base.Mechanics.Lighting.Components.LightSourceComponent(30f, 1f, 0.6f));
                DigClaritySystem.Ensure(world);
                if (DigClaritySystem.TryGet(world, out var clarity)) clarity.Seen?.Add(DigClarityRules.Key(kind));
            }
            world.AddComponent(world.CreateEntity(), new DigFootageHoldComponent());
            world.AddComponent(mapEntity, map);
            world.AddComponent(player.Entity, new PositionComponent(cx + 13 - 3, floor - 10));
            var dig = world.GetComponent<DigPlayerComponent>(player.Entity);
            dig.FallStartY = floor - 10;
            dig.Facing = 1;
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
                    if (cell == DigCellType.Empty || DigLevelSolver.IsBlocking((byte)cell) || cell == DigCellType.Gem || DigOres.IsOre(cell)) continue;
                    DigWorldUtils.SetCell(ref map, x, y, DigCellType.Empty);
                }
            var floor = DigLevelGenerator.HardStone(0);
            for (int x = fx - halfWidth; x <= fx + halfWidth; x++)
                if (!DigWorldUtils.IsSolid(map, x, fy + 1)) DigWorldUtils.SetCell(ref map, x, fy + 1, floor);
        }
    }
}
