using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Builds one CONTRACT day (entities only, no graphics, so tests build real days): a room-template site from
    /// <see cref="DigLevelGenerator"/> (<see cref="DigContractRules.SiteColumns"/> x <see cref="DigContractRules.SiteRows"/>
    /// rooms, the Main shift's room scale), the site lift at the top where the miner arrives, the supply rack beside it,
    /// the seam of gold bars in the bottom room, creatures, pockets and the run HUD.
    /// </summary>
    public static class DigContractFactory
    {
        public static DigLevelSpec SpecFor(DigContractState state) => new DigLevelSpec
        {
            Seed = state.SiteSeed,
            BiomeIndex = DigContractRules.BiomeIndex(state.Contract),
            Station = false,
            Richness = DigContractRules.Richness(state.Contract),
            Columns = DigContractRules.SiteColumns,
            Rows = DigContractRules.SiteRows,
        };

        public static Entity BuildDay(World world, DigContractState state, DigMetaState meta = null)
        {
            state ??= DigContractState.New(1337);
            state.DayClosed = false;
            state.BankedToday = 0;
            state.LostToday = 0;
            state.SpentToday = 0;
            state.Verdict = DigContractVerdict.Running;
            state.LastDay = DigContractDayEnd.None;
            if (state.Quota <= 0) state.Quota = DigContractRules.Quota(state.Contract);

            var map = DigLevelGenerator.Generate(SpecFor(state));
            float toughness = DigContractRules.Toughness(state.Contract);
            var random = new Random(state.SiteSeed ^ 0x5bd1e995);

            // The lift is where the miner arrives: find the floor under the entry, then carve the rack nook beside it.
            int floorY = FloorBelow(map, (int)map.Spawn.X, (int)map.Spawn.Y);
            var liftFloor = new Vector2(map.Spawn.X, floorY);
            int side = map.Spawn.X < map.Width / 2f ? 1 : -1;
            var rackSlots = CarveRackNook(map, liftFloor, side);

            var run = new DigRunComponent(DigMode.Contract, state.Seed)
            {
                ContractLevel = state.Contract,
                Quota = state.Quota,
                TimeLimit = DigContractRules.DaySeconds,
                GoldBanked = state.Banked,
                ContractDay = state.Day,
                ContractDays = state.Days,
                Contract = state,
            };
            var runEntity = world.CreateEntity();
            world.AddComponent(runEntity, run);
            world.AddComponent(runEntity, new DigScreenComponent(DigScreen.Run, DigMode.Contract));
            world.AddComponent(runEntity, new DigContractComponent { State = state, LiftFloor = liftFloor });

            var terrain = world.CreateEntity();
            world.AddComponent(terrain, new DigWorldComponent(map.Width, map.Height, map.SurfaceY, map.Cells, map.Walls, state.SiteSeed) { FixedBiome = map.Biome });
            world.AddComponent(world.CreateEntity(), new DigFeedbackStateComponent());
            DigRunFactory.AddCamera(world, DigRunFactory.DefaultZoom);
            DigRunFactory.AddModals(world);
            world.AddComponent(world.CreateEntity(), new DarknessComponent(map.Biome.Darkness, viewerRadius: 30f, viewerMaxDarkness: 0.25f, tint: new Color(6, 4, 10), cellSize: 6f));

            // Player: in the cage, on its floor. The kit carries over from the last day (health full every morning).
            var spawn = new Vector2(liftFloor.X - 3, liftFloor.Y - 10);
            var player = DigRunFactory.SpawnPlayer(world, spawn, DigUpgrades.BuildLoadout(null));
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var stats = world.GetComponent<StatsComponent>(player);
            DigContractRules.Restore(state, ref dig, ref stats);
            world.AddComponent(player, dig);
            world.AddComponent(player, stats);
            if (world.TryGetComponent<LightSourceComponent>(player, out var lantern)) { lantern.Radius = dig.LanternRadius; world.AddComponent(player, lantern); }

            DigShiftFactory.SpawnLift(world, liftFloor, station: false);

            foreach (var p in map.Bats) DigRunFactory.SpawnBat(world, p, toughness);
            foreach (var p in map.Crawlers) DigRunFactory.SpawnCrawler(world, p, random.Next(2) == 0 ? -1 : 1, toughness);
            foreach (var p in map.Burrowers) DigRunFactory.SpawnBurrower(world, p, toughness);
            foreach (var p in map.MagmaGlows) DigMagmaLights.Spawn(world, p);
            if (map.Nest.HasValue) DigRunFactory.SpawnNestHeart(world, map.Nest.Value + new Vector2(0, 4), toughness);
            foreach (var p in map.ExtraNests) DigRunFactory.SpawnNestHeart(world, p + new Vector2(0, 4), toughness);
            foreach (var pocket in map.Pockets) DigCritterFactory.SpawnPocket(world, pocket);
            foreach (var critter in map.Critters) DigHunters.Apply(world, DigCritterFactory.Spawn(world, critter.Kind, critter.At, toughness), critter);

            // Bars pay more the deeper their room; the bottom room (the shift's lift bay) holds the seam.
            foreach (var bar in map.Bars)
            {
                int row = RowOf(map, bar.Position.Y);
                SpawnBar(world, bar.Position, bar.Size, bar.Type, bar.Type == DigResourceBarType.Gold ? DigContractRules.BarGold(row) : 0, bar.Type == DigResourceBarType.Iron ? DigContractRules.BarIron(row) : 0);
            }
            foreach (var at in SeamSpots(map))
                SpawnBar(world, at, new Point(8, 4), DigResourceBarType.Gold, DigContractRules.SeamBarGold(state.Contract), 0);
            var seamLamp = world.CreateEntity();
            world.AddComponent(seamLamp, new PositionComponent(map.Lift.X, map.Lift.Y - 14));
            world.AddComponent(seamLamp, new LightSourceComponent(36f, 0.8f, 0.3f));

            // The supply rack: wares paid from the banked haul (DigShopSystem's counter, priced from DigContractRules.Wares).
            var rack = DigContractRules.Rack(state);
            for (int i = 0; i < rack.Count && i < rackSlots.Count; i++)
                DigRunFactory.SpawnShopItem(world, rackSlots[i].X - 2, rackSlots[i].Y - 6, rack[i].Type, rack[i].Price);
            if (rackSlots.Count > 0)
            {
                var lamp = world.CreateEntity();
                world.AddComponent(lamp, new PositionComponent(rackSlots[rackSlots.Count / 2].X, rackSlots[0].Y - 14));
                world.AddComponent(lamp, new LightSourceComponent(40f, 0.85f, 0.35f));
            }

            DigRunFactory.AddRunHud(world, player);
            return runEntity;
        }

        /// <summary>Room row (0 = top) of a world y.</summary>
        public static int RowOf(DigLevelResult map, float y) =>
            Math.Clamp((int)((y - map.SurfaceY) / DigRoomTemplates.RoomCellsY), 0, Math.Max(0, map.Rooms.GetLength(1) - 1));

        /// <summary>The seam: gold bars on the floor of the bottom room's bay.</summary>
        public static List<Vector2> SeamSpots(DigLevelResult map)
        {
            var spots = new List<Vector2>();
            int n = DigContractRules.SeamBars;
            for (int i = 0; i < n; i++)
            {
                float x = map.Lift.X + (i - (n - 1) / 2f) * 10f;
                spots.Add(new Vector2(x - 4, map.Lift.Y - 4));
            }
            return spots;
        }

        private static void SpawnBar(World world, Vector2 at, Point size, DigResourceBarType type, int gold, int iron)
        {
            var entity = world.CreateEntity();
            Color color = type == DigResourceBarType.Gold ? new Color(255, 200, 70) : new Color(170, 120, 95);
            world.AddComponent(entity, new PositionComponent(at.X, at.Y));
            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, size.X, size.Y), ColliderComponent.ColliderType.Static));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(size.X, size.Y)));
            world.AddComponent(entity, new DigResourceBarComponent(type, 4, gold, iron));
        }

        /// <summary>First solid cell at or below (x, y); the map's bottom if none.</summary>
        public static int FloorBelow(DigLevelResult map, int x, int y)
        {
            x = Math.Clamp(x, 0, map.Width - 1);
            for (int yy = Math.Max(0, y); yy < map.Height; yy++)
                if (map.Cells[yy * map.Width + x] != (byte)DigCellType.Empty) return yy;
            return map.Height - 1;
        }

        /// <summary>Carves the rack nook beside the lift (open space, a bedrock shelf) and returns the ware floor points.</summary>
        public static List<Vector2> CarveRackNook(DigLevelResult map, Vector2 liftFloor, int side)
        {
            const int start = 22, width = 50, height = 18;
            int floor = (int)liftFloor.Y;
            int x0 = side > 0 ? (int)liftFloor.X + start : (int)liftFloor.X - start - width;
            x0 = Math.Clamp(x0, DigLevelGenerator.Border, map.Width - DigLevelGenerator.Border - width);
            for (int y = floor - height; y < floor; y++)
                for (int x = x0 - (side > 0 ? start : 0); x < x0 + width + (side < 0 ? start : 0); x++)
                    Set(map, x, y, DigCellType.Empty);
            for (int y = floor; y < floor + 4; y++)
                for (int x = x0 - 2; x < x0 + width + 2; x++)
                    Set(map, x, y, DigCellType.Bedrock);
            var slots = new List<Vector2>();
            for (int i = 0; i < DigContractRules.RackSize; i++)
                slots.Add(new Vector2(x0 + 10 + i * 10, floor));
            return slots;
        }

        private static void Set(DigLevelResult map, int x, int y, DigCellType type)
        {
            if (x < DigLevelGenerator.Border || x >= map.Width - DigLevelGenerator.Border || y < map.SurfaceY || y >= map.Height - DigLevelGenerator.Border) return;
            map.Cells[y * map.Width + x] = (byte)type;
        }
    }
}
