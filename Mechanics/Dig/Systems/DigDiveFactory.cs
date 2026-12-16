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
    /// Builds one DIVE segment (entities only, no graphics, so tests build real segments): the room-template map of
    /// <see cref="DigDiveRules.SpecFor"/> (prefetched when the host queued it), the run (fresh, or carried with its
    /// air, perks and clock), the player (DIVE's full kit with a fuel tank on the first segment, the carried snapshot
    /// after), creatures scaled by the tier, pickups, ore, shop nooks and the lit drop shaft at the bottom.
    /// </summary>
    public static class DigDiveFactory
    {
        public static Entity BuildSegment(World world, DigDiveState state, DigMetaState meta, DigLevelPrefetcher prefetch = null)
        {
            meta ??= new DigMetaState();
            state ??= DigDiveState.New(1337);
            state.Segment = Math.Max(0, state.Segment);
            var tier = DigDiveRules.Tier(state.Segment);
            var spec = DigDiveRules.SpecFor(state.Seed, state.Segment);
            DigLevelResult map;
            DigTerrainRaster prebuiltRaster = null;
            if (prefetch != null)
            {
                var taken = prefetch.Take(spec, out _, out _);
                map = taken.Map;
                prebuiltRaster = taken.Raster;
            }
            else map = DigLevelGenerator.Generate(spec);
            float offset = DigDiveRules.DepthOffset(state.Segment);
            var random = new Random(state.SegmentSeed ^ 0x5bd1e995);

            DigRunComponent run;
            if (state.Run is DigRunComponent carried) run = carried;
            else
            {
                run = new DigRunComponent(DigMode.Dive, state.Seed)
                {
                    OxygenMax = DigDiveRules.Oxygen,
                    Oxygen = DigDiveRules.Oxygen,
                    NextPerkDepth = DigDiveRules.NextPerkDepthAfter(offset),
                    DiveBestBefore = meta.DiveBestMetres,
                };
            }
            run.MaxDepth = Math.Max(run.MaxDepth, offset);
            var runEntity = world.CreateEntity();
            world.AddComponent(runEntity, run);
            world.AddComponent(runEntity, new DigScreenComponent(DigScreen.Run, DigMode.Dive));
            world.AddComponent(runEntity, new DigDiveComponent { State = state, Tier = tier, DepthOffset = offset, Exit = map.Lift });
            world.AddComponent(runEntity, new DigThreatComponent { Mode = spec.Threat });

            var terrain = world.CreateEntity();
            world.AddComponent(terrain, new DigWorldComponent(map.Width, map.Height, map.SurfaceY, map.Cells, map.Walls, spec.Seed) { FixedBiome = map.Biome });
            if (prebuiltRaster != null) world.AddComponent(terrain, new DigPrebuiltRasterComponent { Raster = prebuiltRaster });
            world.AddComponent(world.CreateEntity(), new DigFeedbackStateComponent());
            DigRunFactory.AddCamera(world, DigRunFactory.DefaultZoom);
            DigRunFactory.AddModals(world);
            world.AddComponent(world.CreateEntity(), new DarknessComponent(map.Biome.Darkness, viewerRadius: 30f, viewerMaxDarkness: 0.25f, tint: new Color(6, 4, 10), cellSize: 6f));

            // Player on the entry floor (no landing hit on the first frame).
            var spawn = map.Spawn - new Vector2(3, 5);
            var spawnMap = world.GetComponent<DigWorldComponent>(terrain);
            for (int i = 0; i < 60 && !DigWorldUtils.CollidesWithTerrain(spawnMap, new Rectangle((int)spawn.X, (int)spawn.Y + 1, 6, 10)); i++) spawn.Y += 1f;
            var player = DigRunFactory.SpawnPlayer(world, spawn, DigUpgrades.BuildLoadout(null)); // DIVE: the full kit, no hub upgrades
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var stats = world.GetComponent<StatsComponent>(player);
            var snapshot = new DigShiftState { Player = state.Player, Health = state.Health, MaxHealth = state.MaxHealth };
            DigShiftRules.Restore(snapshot, ref dig, ref stats, DigDiveRules.FuelTank); // fresh: fuel tank + shift satchel
            world.AddComponent(player, dig);
            world.AddComponent(player, stats);
            if (world.TryGetComponent<LightSourceComponent>(player, out var lantern)) { lantern.Radius = dig.LanternRadius; world.AddComponent(player, lantern); }

            foreach (var p in map.Bats) DigRunFactory.SpawnBat(world, p, tier.EnemyToughness);
            foreach (var p in map.Crawlers) DigRunFactory.SpawnCrawler(world, p, random.Next(2) == 0 ? -1 : 1, tier.EnemyToughness);
            foreach (var p in map.Burrowers) DigRunFactory.SpawnBurrower(world, p, tier.EnemyToughness);
            foreach (var p in map.MagmaGlows) DigMagmaLights.Spawn(world, p);
            if (map.Nest.HasValue) DigRunFactory.SpawnNestHeart(world, map.Nest.Value + new Vector2(0, 4), tier.EnemyToughness);
            foreach (var p in map.ExtraNests) DigRunFactory.SpawnNestHeart(world, p + new Vector2(0, 4), tier.EnemyToughness);
            foreach (var pocket in map.Pockets) DigCritterFactory.SpawnPocket(world, pocket);
            foreach (var critter in map.Critters) DigHunters.Apply(world, DigCritterFactory.Spawn(world, critter.Kind, critter.At, tier.EnemyToughness), critter);
            foreach (var p in map.FuelCanisters) DigShiftFactory.SpawnPickup(world, p, DigPickupKind.Fuel, DigDiveRules.CanisterFuel);
            foreach (var p in map.BombCharges) DigShiftFactory.SpawnPickup(world, p, DigPickupKind.BombCharge, DigShiftRules.BombChargePickup);

            foreach (var bar in map.Bars)
            {
                var entity = world.CreateEntity();
                Color color = bar.Type == DigResourceBarType.Gold ? new Color(255, 200, 70) : new Color(170, 120, 95);
                int level = tier.BiomeIndex * DigShiftRules.LevelsPerBiome;
                int goldReward = bar.Type == DigResourceBarType.Gold ? DigEconomy.BarGold(level) : 0;
                int ironReward = bar.Type == DigResourceBarType.Iron ? DigEconomy.BarIron(level) : 0;
                world.AddComponent(entity, new PositionComponent(bar.Position.X, bar.Position.Y));
                world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, bar.Size.X, bar.Size.Y), ColliderComponent.ColliderType.Static));
                world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(bar.Size.X, bar.Size.Y)));
                world.AddComponent(entity, new DigResourceBarComponent(bar.Type, 4, goldReward, ironReward));
            }

            // Shop nooks: gold buys fuel and kit on the way down (a canister first).
            if (map.ShopSlots.Count > 0)
            {
                var pool = new List<DigShopItemType>((DigShopItemType[])Enum.GetValues(typeof(DigShopItemType)));
                foreach (var slot in map.ShopSlots)
                {
                    if (pool.Count == 0) break;
                    var type = slot == map.ShopSlots[0] && pool.Contains(DigShopItemType.FuelCanister) ? DigShopItemType.FuelCanister : pool[random.Next(pool.Count)];
                    pool.Remove(type);
                    DigRunFactory.SpawnShopItem(world, slot.X - 2, slot.Y - 6, type, DigRunFactory.ShopCost(type));
                }
                var keeper = world.CreateEntity();
                world.AddComponent(keeper, new PositionComponent(map.ShopSlots[0].X - 15, map.ShopSlots[0].Y - 12));
                world.AddComponent(keeper, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(65, 85, 100), new Vector2(5, 8)));
                world.AddComponent(keeper, new DigShopkeeperComponent());
                var lamp = world.CreateEntity();
                world.AddComponent(lamp, new PositionComponent(map.ShopSlots[map.ShopSlots.Count / 2].X, map.ShopSlots[0].Y - 20));
                world.AddComponent(lamp, new LightSourceComponent(56f, 0.9f, 0.4f));
            }

            // The drop: a lamp over the shaft so it reads as the way on.
            var dropLamp = world.CreateEntity();
            world.AddComponent(dropLamp, new PositionComponent(map.Lift.X, map.Lift.Y - 6));
            world.AddComponent(dropLamp, new LightSourceComponent(48f, 0.9f, 0.35f));

            DigRunFactory.AddRunHud(world, player);
            if (state.Segment > 0)
                DigFeedbackUtils.Announce(world, DigDiveRules.ArrivalText(tier, DigBiomes.Metres(offset)));
            return runEntity;
        }
    }
}
