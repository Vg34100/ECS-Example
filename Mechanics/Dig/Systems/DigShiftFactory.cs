using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Builds one level of a shift (entities only, no graphics, so tests build real levels): the room-template map
    /// from <see cref="DigLevelGenerator"/>, the player (fresh loadout on level 1, the carried snapshot after), the
    /// lift, pickups, enemies, ore bars, the station shop, relic / nest / rescue detours and the run HUD.
    /// </summary>
    public static class DigShiftFactory
    {
        /// <summary>What level <paramref name="level"/> of the shift <paramref name="shiftSeed"/> is generated from (the
        /// same spec every time: DigLevelPrefetcher builds it ahead from this).</summary>
        public static DigLevelSpec SpecFor(int shiftSeed, int level, DigThreatMode threat = DigThreatMode.Classic)
        {
            level = Math.Clamp(level, 0, DigShiftRules.LevelCount - 1);
            return new DigLevelSpec
            {
                Seed = DigShiftState.New(shiftSeed, level).LevelSeed,
                BiomeIndex = DigShiftRules.BiomeIndexOf(level),
                Station = DigShiftRules.IsStation(level),
                Richness = DigShiftRules.Richness(level),
                Threat = threat,
                LevelInBiome = level % DigShiftRules.LevelsPerBiome,
            };
        }

        /// <param name="prefetch">Optional: takes the level from a background build (DigLevelPrefetcher) when one is
        /// queued for it; null or no job = generate here. Same seed, same level either way.</param>
        public static Entity BuildLevel(World world, DigShiftState shift, DigMetaState meta, DigReasonsPreference reasons = null, DigLevelPrefetcher prefetch = null, DigThreatMode threat = DigThreatMode.Classic)
        {
            meta ??= new DigMetaState();
            reasons ??= new DigReasonsPreference();
            shift ??= DigShiftState.New(1337);
            int level = Math.Clamp(shift.Level, 0, DigShiftRules.LevelCount - 1);
            shift.Level = level;
            int biome = DigShiftRules.BiomeIndexOf(level);
            bool station = DigShiftRules.IsStation(level);
            long perf = DigPerf.Start();
            var spec = SpecFor(shift.Seed, level, threat);
            DigLevelResult map;
            DigTerrainRaster prebuiltRaster = null;
            if (prefetch != null)
            {
                var taken = prefetch.Take(spec, out bool prefetched, out double waited);
                map = taken.Map;
                prebuiltRaster = taken.Raster;
                DigPerf.Lap(ref perf, prefetched ? $"generate (prefetched, waited {waited:0.0})" : "generate");
            }
            else
            {
                map = DigLevelGenerator.Generate(spec);
                DigPerf.Lap(ref perf, "generate");
            }
            float toughness = DigRunRules.SentenceScale(meta.Sentence) * (1f + 0.08f * level);
            var random = new Random(shift.LevelSeed ^ 0x5bd1e995);

            var run = new DigRunComponent(DigMode.Main, shift.Seed)
            {
                Time = shift.Time,
                Kills = shift.Kills,
                MaxDepth = shift.DepthOffset,
                ShiftLevel = level,
                LevelsDescended = level,
            };
            var runEntity = world.CreateEntity();
            world.AddComponent(runEntity, run);
            world.AddComponent(runEntity, new DigScreenComponent(DigScreen.Run, DigMode.Main));
            world.AddComponent(runEntity, new DigLevelComponent
            {
                Shift = shift,
                Level = level,
                BiomeIndex = biome,
                Station = station,
                Last = DigShiftRules.IsLast(level),
                LevelHeight = map.Height - map.SurfaceY,
                PanelNotice = string.Empty,
            });
            world.AddComponent(runEntity, new DigReasonsSwitchComponent { HeavyPockets = reasons.HeavyPockets });
            world.AddComponent(runEntity, new DigTremorComponent { StartAt = reasons.TremorStart, Style = reasons.TremorStyle, FrontGap = reasons.FrontGap, FailEvery = reasons.FailEvery });
            world.AddComponent(runEntity, new DigThreatComponent { Mode = threat });

            var terrain = world.CreateEntity();
            world.AddComponent(terrain, new DigWorldComponent(map.Width, map.Height, map.SurfaceY, map.Cells, map.Walls, shift.LevelSeed) { FixedBiome = map.Biome });
            if (prebuiltRaster != null) world.AddComponent(terrain, new DigPrebuiltRasterComponent { Raster = prebuiltRaster });
            world.AddComponent(world.CreateEntity(), new DigFeedbackStateComponent());
            DigRunFactory.AddCamera(world, DigRunFactory.DefaultZoom);
            DigRunFactory.AddModals(world);
            world.AddComponent(world.CreateEntity(), new DarknessComponent(map.Biome.Darkness, viewerRadius: 30f, viewerMaxDarkness: 0.25f, tint: new Color(6, 4, 10), cellSize: 6f));

            // Player: spawn on the entry floor (no landing hit on the first frame).
            var spawn = map.Spawn - new Vector2(3, 5);
            var spawnMap = world.GetComponent<DigWorldComponent>(terrain);
            for (int i = 0; i < 60 && !DigWorldUtils.CollidesWithTerrain(spawnMap, new Rectangle((int)spawn.X, (int)spawn.Y + 1, 6, 10)); i++) spawn.Y += 1f;
            var loadout = DigUpgrades.BuildLoadout(meta);
            var player = DigRunFactory.SpawnPlayer(world, spawn, loadout);
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var stats = world.GetComponent<StatsComponent>(player);
            DigShiftRules.Restore(shift, ref dig, ref stats, DigShiftRules.TankSize(loadout));
            if (shift.Player == null) DigLicenses.ApplyToPlayer(ref dig, DigLicenses.Of(meta)); // a fresh shift: the save's licenses (later levels carry them)
            if (shift.Player == null) dig.GemsAsResource = DigEconomy.GemModeOf(meta) == DigGemMode.Resource; // gem mode (DigEconomy), carried with the player
            var held = dig.Licenses;
            var levelState = world.GetComponent<DigLevelComponent>(runEntity);
            levelState.FuelLocked = (held & DigLicense.Drill) == 0; // a station offers no fuel before the drill license
            world.AddComponent(runEntity, levelState);
            world.AddComponent(player, dig);
            world.AddComponent(player, stats);
            if (world.TryGetComponent<LightSourceComponent>(player, out var lantern)) { lantern.Radius = dig.LanternRadius; world.AddComponent(player, lantern); }

            SpawnLiftCage(world, map.Spawn + new Vector2(0, 4), arrived: true, station: false);
            SpawnLift(world, map.Lift, station);

            foreach (var p in map.Bats) DigRunFactory.SpawnBat(world, p, toughness);
            foreach (var p in map.Crawlers) DigRunFactory.SpawnCrawler(world, p, random.Next(2) == 0 ? -1 : 1, toughness);
            foreach (var p in map.Burrowers) DigRunFactory.SpawnBurrower(world, p, toughness);
            foreach (var p in map.MagmaGlows) DigMagmaLights.Spawn(world, p); // lit only while exposed
            if (map.Nest.HasValue) DigRunFactory.SpawnNestHeart(world, map.Nest.Value + new Vector2(0, 4), toughness);
            foreach (var p in map.ExtraNests) DigRunFactory.SpawnNestHeart(world, p + new Vector2(0, 4), toughness);
            foreach (var pocket in map.Pockets) DigCritterFactory.SpawnPocket(world, pocket);
            foreach (var critter in map.Critters) DigHunters.Apply(world, DigCritterFactory.Spawn(world, critter.Kind, critter.At, toughness), critter);
            if (DigHunters.Log != null)
            {
                var kinds = new Dictionary<DigEnemyKind, int>();
                foreach (var c in map.Critters) if (c.Threat) kinds[c.Kind] = (kinds.TryGetValue(c.Kind, out int n) ? n : 0) + 1;
                DigHunters.Log($"level {level + 1} built ({threat}): {map.Critters.Count} creatures, {map.Critters.FindAll(c => c.Threat).Count} on the route [{string.Join(", ", kinds)}]");
            }
            if (map.Relic.HasValue) DigRunFactory.SpawnRelic(world, map.Relic.Value + new Vector2(0, 2));
            foreach (var p in map.RescueSpots) SpawnRescueSpot(world, p);
            // Pickups for tools not licensed yet are left out (no tank to fill, no charges to carry).
            if ((held & DigLicense.Drill) != 0) foreach (var p in map.FuelCanisters) SpawnPickup(world, p, DigPickupKind.Fuel, DigShiftRules.CanisterFuel);
            if ((held & DigLicense.Bombs) != 0) foreach (var p in map.BombCharges) SpawnPickup(world, p, DigPickupKind.BombCharge, DigShiftRules.BombChargePickup);

            foreach (var bar in map.Bars)
            {
                var entity = world.CreateEntity();
                Color color = bar.Type == DigResourceBarType.Gold ? new Color(255, 200, 70) : new Color(170, 120, 95);
                int goldReward = bar.Type == DigResourceBarType.Gold ? DigEconomy.BarGold(level) : 0;
                int ironReward = bar.Type == DigResourceBarType.Iron ? DigEconomy.BarIron(level) : 0;
                world.AddComponent(entity, new PositionComponent(bar.Position.X, bar.Position.Y));
                world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, bar.Size.X, bar.Size.Y), ColliderComponent.ColliderType.Static));
                world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(bar.Size.X, bar.Size.Y)));
                world.AddComponent(entity, new DigResourceBarComponent(bar.Type, 4, goldReward, ironReward));
            }

            // Shop wares: the station's (no canisters there: the refill is free) or a shop nook's.
            if (map.ShopSlots.Count > 0)
            {
                // Wares for locked tools are left out (DigLicenses.ForShopItem).
                var pool = new List<DigShopItemType>((DigShopItemType[])Enum.GetValues(typeof(DigShopItemType)));
                if (station) pool.Remove(DigShopItemType.FuelCanister);
                pool.RemoveAll(t => !DigLicenses.AllowsShopItem(held, t));
                bool canisterFirst = !station && pool.Contains(DigShopItemType.FuelCanister);
                foreach (var slot in map.ShopSlots)
                {
                    if (pool.Count == 0) break;
                    var type = canisterFirst && slot == map.ShopSlots[0] ? DigShopItemType.FuelCanister : pool[random.Next(pool.Count)];
                    pool.Remove(type);
                    DigRunFactory.SpawnShopItem(world, slot.X - 2, slot.Y - 6, type, DigRunFactory.ShopCost(type));
                }
                var keeper = world.CreateEntity(); // stands left of the first ware, under the SHOP board
                world.AddComponent(keeper, new PositionComponent(map.ShopSlots[0].X - 15, map.ShopSlots[0].Y - 12));
                world.AddComponent(keeper, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(65, 85, 100), new Vector2(5, 8)));
                world.AddComponent(keeper, new DigShopkeeperComponent());
                var lamp = world.CreateEntity();
                world.AddComponent(lamp, new PositionComponent(map.ShopSlots[map.ShopSlots.Count / 2].X, map.ShopSlots[0].Y - 20));
                world.AddComponent(lamp, new LightSourceComponent(56f, 0.9f, 0.4f));
            }

            DigRunFactory.AddRunHud(world, player);
            DigPerf.Lap(ref perf, "spawn");
            return runEntity;
        }

        /// <summary>The lift: a cage on the bedrock bay floor, lit. Styled looks draw it from <see cref="DigLiftCageComponent"/>
        /// (a STATION lift gets lamp posts, running lights and a sign); CLASSIC keeps the plain shapes.</summary>
        public static Entity SpawnLift(World world, Vector2 floor, bool station)
        {
            SpawnLiftCage(world, floor, arrived: false, station);
            var lift = world.CreateEntity();
            world.AddComponent(lift, new PositionComponent(floor.X - 5, floor.Y - 14));
            world.AddComponent(lift, new ColliderComponent(new Rectangle(0, 0, 10, 14), ColliderComponent.ColliderType.Static));
            world.AddComponent(lift, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, station ? new Color(120, 230, 180, 120) : new Color(110, 205, 255, 110), new Vector2(10, 14)));
            world.AddComponent(lift, new DigLiftComponent { Station = station });
            world.AddComponent(lift, new LightSourceComponent(station ? 70f : 52f, 0.95f, 0.35f));
            return lift;
        }

        private static void SpawnLiftCage(World world, Vector2 floor, bool arrived, bool station)
        {
            // Styled looks draw the cage from this marker (DigActorPainter); the rectangles below are CLASSIC's.
            var cage = world.CreateEntity();
            world.AddComponent(cage, new PositionComponent(floor.X, floor.Y));
            world.AddComponent(cage, new DigLiftCageComponent { Arrived = arrived, Station = station });
            var frame = new Color(78, 86, 100);
            DigRunFactory.SpawnRectangle(world, floor.X - 8, floor.Y - 17, 16, 2, frame);           // roof
            DigRunFactory.SpawnRectangle(world, floor.X - 8, floor.Y - 15, 1, 15, frame);           // sides
            DigRunFactory.SpawnRectangle(world, floor.X + 7, floor.Y - 15, 1, 15, frame);
            DigRunFactory.SpawnRectangle(world, floor.X - 1, floor.Y - 40, 2, 23, new Color(60, 64, 74)); // cable
            if (!arrived) DigRunFactory.SpawnRectangle(world, floor.X - 8, floor.Y - 1, 16, 1, new Color(150, 160, 175));
        }

        public static Entity SpawnPickup(World world, Vector2 floor, DigPickupKind kind, float amount)
        {
            var e = world.CreateEntity();
            var size = kind == DigPickupKind.Fuel ? new Vector2(4, 6) : new Vector2(4, 4);
            var color = kind == DigPickupKind.Fuel ? new Color(120, 230, 255) : new Color(255, 140, 80);
            world.AddComponent(e, new PositionComponent(floor.X - size.X / 2f, floor.Y - size.Y + 1));
            world.AddComponent(e, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Static));
            world.AddComponent(e, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, size));
            world.AddComponent(e, new DigPickupComponent(kind, amount));
            world.AddComponent(e, new LightSourceComponent(18f, 0.7f, 0.2f));
            return e;
        }

        private static void SpawnRescueSpot(World world, Vector2 floor)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new PositionComponent(floor.X - 3, floor.Y - 9));
            world.AddComponent(e, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(250, 220, 120, 160), new Vector2(6, 10)));
            world.AddComponent(e, new DigRescueSpotComponent());
            world.AddComponent(e, new LightSourceComponent(26f, 0.8f, 0.25f));
        }
    }
}
