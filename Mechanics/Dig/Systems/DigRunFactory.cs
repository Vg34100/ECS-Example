using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>What a run is built from.</summary>
    public sealed class DigRunSetup
    {
        public DigMode Mode = DigMode.Main;
        public int Seed = 1337;
        public DigMetaState Meta;
        /// <summary>CONTRACT: which contract of the chain (quota and timer grow).</summary>
        public int ContractLevel = 1;
    }

    /// <summary>
    /// Builds Dig worlds (entities only, no graphics, so tests can build real runs): a run for any mode, the title
    /// backdrop, the hub. Map size per mode: MAIN 640x1440 (about 8 screens deep at the default zoom), DIVE one
    /// segment of the endless shaft (DigDiveFactory), CONTRACT a small 520x560 site.
    /// </summary>
    public static class DigRunFactory
    {
        public const int SurfaceY = 28;
        public const float DefaultZoom = 5f; // whole step (point-sampled art); 4 -> 5 on 2026-12-15 (user: slightly closer)
        public const float MaxZoom = 6f;

        public static Point MapSize(DigMode mode) => mode switch
        {
            DigMode.Dive => DigDiveRules.SegmentSize, // one segment of the endless shaft (DigDiveFactory)
            DigMode.Contract => new Point(520, 560),
            _ => new Point(640, 1440),
        };

        // DIVE
        public const float DiveOxygen = DigDiveRules.Oxygen;
        public static float DivePerkEvery => DigDiveRules.PerkEvery;
        // CONTRACT
        // More than one satchel (150): every contract needs at least one trip to a terminal or the lift.
        public static int ContractQuota(int level) => 220 + 110 * (Math.Max(1, level) - 1);
        public static float ContractTime(int level) => Math.Max(90f, 160f - 10f * (Math.Max(1, level) - 1));

        public static Entity BuildRun(World world, DigRunSetup setup)
        {
            // The main loop is a shift of room-template levels (no relays, no climb back to the surface).
            if (setup.Mode == DigMode.Main)
                return DigShiftFactory.BuildLevel(world, DigShiftState.New(setup.Seed), setup.Meta);
            // DIVE is an endless shaft of room-template segments.
            if (setup.Mode == DigMode.Dive)
                return DigDiveFactory.BuildSegment(world, DigDiveState.New(setup.Seed), setup.Meta);
            var meta = setup.Meta ?? new DigMetaState();
            var size = MapSize(setup.Mode);
            var objective = setup.Mode == DigMode.Main ? DigRunRules.PickObjective(setup.Seed) : DigObjectiveType.None;
            var generated = DigWorldGenerator.Generate(new DigWorldSpec
            {
                Width = size.X, Height = size.Y, SurfaceY = SurfaceY, Seed = setup.Seed, Mode = setup.Mode, Objective = objective,
            });
            var random = new Random(setup.Seed ^ 0x5bd1e995);
            float toughness = setup.Mode == DigMode.Main ? DigRunRules.SentenceScale(meta.Sentence)
                : setup.Mode == DigMode.Contract ? 1f + 0.15f * (setup.ContractLevel - 1) : 1f;

            var run = new DigRunComponent(setup.Mode, setup.Seed) { Objective = objective };
            if (objective == DigObjectiveType.Depth)
                run.ObjectiveDepth = (size.Y - SurfaceY) * 0.55f;
            if (setup.Mode == DigMode.Dive)
            {
                run.OxygenMax = DiveOxygen;
                run.Oxygen = DiveOxygen;
                run.NextPerkDepth = DivePerkEvery;
            }
            if (setup.Mode == DigMode.Contract)
            {
                run.ContractLevel = Math.Max(1, setup.ContractLevel);
                run.Quota = ContractQuota(run.ContractLevel);
                run.TimeLimit = ContractTime(run.ContractLevel);
            }
            var runEntity = world.CreateEntity();
            world.AddComponent(runEntity, run);
            world.AddComponent(runEntity, new DigScreenComponent(DigScreen.Run, setup.Mode));

            var terrain = world.CreateEntity();
            world.AddComponent(terrain, new DigWorldComponent(size.X, size.Y, SurfaceY, generated.Cells, generated.WallCells, setup.Seed));
            world.AddComponent(world.CreateEntity(), new DigFeedbackStateComponent());
            AddCamera(world, DefaultZoom);
            AddModals(world);

            var darkness = world.CreateEntity();
            world.AddComponent(darkness, new DarknessComponent(0f, viewerRadius: 30f, viewerMaxDarkness: 0.25f, tint: new Color(6, 4, 10), cellSize: 6f));

            // Stand on the outpost floor (no landing hit on the first frame).
            var spawn = generated.PlayerSpawn;
            var spawnMap = world.GetComponent<DigWorldComponent>(terrain);
            while (spawn.Y < SurfaceY + 40 && !DigWorldUtils.CollidesWithTerrain(spawnMap, new Rectangle((int)spawn.X, (int)spawn.Y + 1, 6, 10))) spawn.Y += 1f;
            var player = SpawnPlayer(world, spawn, DigUpgrades.BuildLoadout(setup.Mode == DigMode.Main ? meta : null));

            BuildSurfaceOutpost(world, generated.PlayerSpawn.X, SurfaceY);
            SpawnDeposit(world, generated.PlayerSpawn.X + 16, SurfaceY + 2, isSurface: true, conversionRate: DigRunRules.SurfaceRate);
            if (setup.Mode != DigMode.Dive)
            {
                float relayRate = setup.Mode == DigMode.Contract ? 1f : world.GetComponent<DigPlayerComponent>(player).RelayRate;
                foreach (var relay in generated.RelayDeposits)
                    SpawnDeposit(world, relay.X, relay.Y - 9, isSurface: false, conversionRate: relayRate);
            }

            foreach (var batSpawn in generated.BatSpawns)
                SpawnBat(world, batSpawn, toughness);
            foreach (var spot in generated.CrawlerSpawns)
                SpawnCrawler(world, spot, random.Next(2) == 0 ? -1 : 1, toughness);
            foreach (var spot in generated.BurrowerSpawns)
                SpawnBurrower(world, spot, toughness);
            foreach (var pocket in generated.MagmaPockets) DigMagmaLights.Spawn(world, pocket); // lit only while exposed
            if (generated.NestHeart.HasValue) SpawnNestHeart(world, generated.NestHeart.Value, toughness);
            if (generated.Relic.HasValue) SpawnRelic(world, generated.Relic.Value);

            foreach (var bar in generated.ResourceBars)
            {
                var entity = world.CreateEntity();
                Color color = bar.Type == DigResourceBarType.Gold ? new Color(255, 200, 70) : new Color(170, 120, 95);
                int goldReward = bar.Type == DigResourceBarType.Gold ? 30 : 0;
                int ironReward = bar.Type == DigResourceBarType.Iron ? 12 : 0;
                world.AddComponent(entity, new PositionComponent(bar.Position.X, bar.Position.Y));
                world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, bar.Size.X, bar.Size.Y), ColliderComponent.ColliderType.Static));
                world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(bar.Size.X, bar.Size.Y)));
                world.AddComponent(entity, new DigResourceBarComponent(bar.Type, 4, goldReward, ironReward));
            }

            var pool = new List<DigShopItemType>((DigShopItemType[])Enum.GetValues(typeof(DigShopItemType)));
            pool.Remove(DigShopItemType.FuelCanister); // no fuel tank outside a shift
            foreach (var shop in generated.Shops)
            {
                var keeper = world.CreateEntity();
                world.AddComponent(keeper, new PositionComponent(shop.RoomTopLeft.X + 5, shop.RoomTopLeft.Y + 10));
                world.AddComponent(keeper, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(65, 85, 100), new Vector2(5, 8)));
                world.AddComponent(keeper, new DigShopkeeperComponent());
                var lamp = world.CreateEntity();
                world.AddComponent(lamp, new PositionComponent(shop.RoomTopLeft.X + shop.RoomSize.X / 2f, shop.RoomTopLeft.Y + shop.RoomSize.Y / 2f));
                world.AddComponent(lamp, new LightSourceComponent(42f, 0.9f, 0.4f));

                // Three different wares per shop, from the seeded pool.
                var stock = new List<DigShopItemType>(pool);
                for (int i = 0; i < 3 && stock.Count > 0; i++)
                {
                    int pick = random.Next(stock.Count);
                    var type = stock[pick];
                    stock.RemoveAt(pick);
                    SpawnShopItem(world, shop.RoomTopLeft.X + 10 + i * 14, shop.RoomTopLeft.Y + 15, type, ShopCost(type));
                }
            }

            AddRunHud(world, player);
            return runEntity;
        }

        /// <summary>Title backdrop: a small generated site, no player, framed whole.</summary>
        public static void BuildBackdrop(World world, int seed, DigMode mode)
        {
            var size = MapSize(DigMode.Contract);
            var generated = DigWorldGenerator.Generate(new DigWorldSpec { Width = size.X, Height = size.Y, SurfaceY = SurfaceY, Seed = seed, Mode = DigMode.Contract });
            var terrain = world.CreateEntity();
            world.AddComponent(terrain, new DigWorldComponent(size.X, size.Y, SurfaceY, generated.Cells, generated.WallCells, seed));
            world.AddComponent(world.CreateEntity(), new DigFeedbackStateComponent());
            AddCamera(world, 0.1f); // clamped up to "whole map fits"
            BuildSurfaceOutpost(world, generated.PlayerSpawn.X, SurfaceY);
            foreach (var batSpawn in generated.BatSpawns) SpawnBat(world, batSpawn, 1f);
            var screen = world.CreateEntity();
            world.AddComponent(screen, new DigScreenComponent(DigScreen.Title, mode));
        }

        public static void BuildHub(World world, DigMode mode)
        {
            var screen = world.CreateEntity();
            world.AddComponent(screen, new DigScreenComponent(DigScreen.Hub, mode));
        }

        public static int ShopCost(DigShopItemType type) => type switch
        {
            DigShopItemType.DrillMod => 30,
            DigShopItemType.BombPack => 18,
            DigShopItemType.ReinforcedSuit => 26,
            DigShopItemType.PatchKit => 15,
            DigShopItemType.LanternOil => 14,
            DigShopItemType.SatchelStrap => 20,
            DigShopItemType.FuelCanister => DigShiftRules.ShopCanisterCost,
            _ => 20,
        };

        internal static void AddCamera(World world, float zoom)
        {
            var cameraEntity = world.CreateEntity();
            world.AddComponent(cameraEntity, new CameraComponent(Vector2.Zero, 0.82f, Vector2.Zero, zoom, 2f));
            world.AddComponent(cameraEntity, new FixedCameraZoomComponent()); // Game1's generic wheel zoom off: DigCameraSystem owns it
            world.AddComponent(cameraEntity, new DigCameraComponent(defaultZoom: zoom, maxZoom: MaxZoom));
            world.AddComponent(cameraEntity, new CameraShakeComponent(maxOffset: 3f, decayRate: 3.5f));
        }

        internal static void AddModals(World world)
        {
            world.AddComponent(world.CreateEntity(), new UIModalStateComponent("Shop", false, true));
            world.AddComponent(world.CreateEntity(), new UIModalStateComponent(DigShiftSystem.LiftModalId, false, true));
            // Pause, summary and the other full screens block gameplay through this one (DigFlowSystem keeps it in sync).
            world.AddComponent(world.CreateEntity(), new UIModalStateComponent(DigFlowSystem.ScreenModalId, false, true));
        }

        public static Entity SpawnPlayer(World world, Vector2 spawn, DigLoadout loadout)
        {
            var player = world.CreateEntity();
            var dig = new DigPlayerComponent(spawn);
            var stats = new StatsComponent(maxHealth: 5f, attack: 1f, defense: 0f, speed: 1f);
            DigRunRules.ApplyLoadout(ref dig, ref stats, loadout);
            world.AddComponent(player, new PositionComponent(spawn.X, spawn.Y));
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            world.AddComponent(player, new ColliderComponent(new Rectangle(0, 0, 6, 10), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(player, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(208, 226, 245), new Vector2(6, 10)));
            world.AddComponent(player, new CameraTargetComponent(true));
            world.AddComponent(player, dig);
            world.AddComponent(player, stats);
            world.AddComponent(player, new DamageFlashOnHitComponent(Color.White, 0.15f));
            world.AddComponent(player, new InvulnerabilityOnHitComponent(0.9f));
            world.AddComponent(player, new DigAimVisualComponent());
            world.AddComponent(player, new LightSourceComponent(dig.LanternRadius, 1f, 0.42f, isViewer: true));
            return player;
        }

        public static Entity SpawnBat(World world, Vector2 at, float toughness)
        {
            var bat = world.CreateEntity();
            world.AddComponent(bat, new PositionComponent(at.X, at.Y));
            world.AddComponent(bat, new VelocityComponent(0f, 0f));
            world.AddComponent(bat, new ColliderComponent(new Rectangle(0, 0, 6, 4), ColliderComponent.ColliderType.Dynamic));
            var color = new Color(150, 96, 205);
            world.AddComponent(bat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(6, 4)));
            var batComponent = new DigBatComponent(at);
            batComponent.Speed *= MathF.Sqrt(toughness);
            world.AddComponent(bat, batComponent);
            world.AddComponent(bat, new DigEnemyComponent(DigEnemyKind.Bat, 1f * toughness, 1f, "a cave bat", color));
            return bat;
        }

        public static Entity SpawnCrawler(World world, Vector2 floor, int direction, float toughness)
        {
            var crawler = world.CreateEntity();
            world.AddComponent(crawler, new PositionComponent(floor.X - 3, floor.Y - 4));
            world.AddComponent(crawler, new ColliderComponent(new Rectangle(0, 0, 7, 5), ColliderComponent.ColliderType.Dynamic));
            var color = new Color(214, 92, 72);
            world.AddComponent(crawler, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(7, 5)));
            world.AddComponent(crawler, new DigCrawlerComponent(direction, 13f * MathF.Sqrt(toughness)));
            world.AddComponent(crawler, new DigEnemyComponent(DigEnemyKind.Crawler, 3f * toughness, 1f, "a crawler", color));
            return crawler;
        }

        public static Entity SpawnBurrower(World world, Vector2 at, float toughness)
        {
            var burrower = world.CreateEntity();
            world.AddComponent(burrower, new PositionComponent(at.X - 3, at.Y - 3));
            world.AddComponent(burrower, new ColliderComponent(new Rectangle(0, 0, 6, 6), ColliderComponent.ColliderType.Dynamic));
            var color = new Color(232, 200, 120);
            world.AddComponent(burrower, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(6, 6)));
            world.AddComponent(burrower, new DigBurrowerComponent(11f * MathF.Sqrt(toughness), 80f));
            world.AddComponent(burrower, new DigEnemyComponent(DigEnemyKind.Burrower, 4f * toughness, 1f, "a burrower", color));
            return burrower;
        }

        public static Entity SpawnNestHeart(World world, Vector2 at, float toughness)
        {
            var heart = world.CreateEntity();
            world.AddComponent(heart, new PositionComponent(at.X - 5, at.Y - 10));
            world.AddComponent(heart, new ColliderComponent(new Rectangle(0, 0, 10, 10), ColliderComponent.ColliderType.Static));
            var color = new Color(255, 70, 120);
            world.AddComponent(heart, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(10, 10)));
            world.AddComponent(heart, new DigEnemyComponent(DigEnemyKind.NestHeart, 14f * toughness, 1f, "the nest heart", color));
            world.AddComponent(heart, new DigNestHeartComponent(5.5f, 4));
            world.AddComponent(heart, new LightSourceComponent(34f, 0.8f, 0.25f));
            return heart;
        }

        public static Entity SpawnRelic(World world, Vector2 at)
        {
            var relic = world.CreateEntity();
            world.AddComponent(relic, new PositionComponent(at.X - 2, at.Y - 6));
            world.AddComponent(relic, new ColliderComponent(new Rectangle(0, 0, 5, 6), ColliderComponent.ColliderType.Static));
            world.AddComponent(relic, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(140, 255, 230), new Vector2(5, 6)));
            world.AddComponent(relic, new DigRelicComponent());
            world.AddComponent(relic, new LightSourceComponent(30f, 0.9f, 0.3f));
            return relic;
        }

        internal static void AddRunHud(World world, Entity player)
        {
            var healthBar = world.CreateEntity();
            world.AddComponent(healthBar, new UISegmentedBarComponent(new Vector2(16, 16), player.Id, (int)world.GetComponent<StatsComponent>(player).MaxHealth));

            var goldDisplay = world.CreateEntity();
            world.AddComponent(goldDisplay, new UIResourceDisplayComponent(new Rectangle(16, 42, 132, 34), UIIconType.Coin, "Gold", "0", new Color(232, 190, 82)));
            var ironDisplay = world.CreateEntity();
            world.AddComponent(ironDisplay, new UIResourceDisplayComponent(new Rectangle(16, 82, 132, 34), UIIconType.Iron, "Iron", "0", new Color(176, 136, 112)));
            var debtDisplay = world.CreateEntity();
            world.AddComponent(debtDisplay, new UIResourceDisplayComponent(new Rectangle(1000, 16, 240, 42), UIIconType.Debt, "Debt", "0/0", new Color(128, 210, 184)));

            var toolPalette = world.CreateEntity();
            world.AddComponent(toolPalette, new UIToolPaletteComponent(
                new Rectangle(16, 628, 216, 52),
                new[] { UIIconType.Pickaxe, UIIconType.Drill, UIIconType.Grapple, UIIconType.Bomb, UIIconType.Prop },
                new[] { "Pickaxe", "Drill", "Grapple", "Bomb", "Prop" },
                0, string.Empty, string.Empty)); // Dig draws its own tool strip (keys from DigControls)

            world.AddComponent(world.CreateEntity(), new UIContextPromptComponent(new Rectangle(430, 628, 420, 44)));
            world.AddComponent(world.CreateEntity(), new UISelectionMenuComponent(new Rectangle(320, 188, 640, 220), "Shop") { HorizontalLayout = true });
            world.AddComponent(world.CreateEntity(), new UISelectionMenuComponent(new Rectangle(884, 404, 356, 224), "Inventory") { ShowControls = false });
            // Dig draws its own HUD (Presentation/Ui/DigHudRenderer): the shared UI keeps the data but skips drawing it.
            foreach (var e in world.Query<UISegmentedBarComponent>().Concat(world.Query<UIResourceDisplayComponent>())
                         .Concat(world.Query<UIToolPaletteComponent>()).Concat(world.Query<UIContextPromptComponent>())
                         .Concat(world.Query<UISelectionMenuComponent>()).ToList())
                world.AddComponent(e, new UICustomDrawnComponent());
        }

        internal static void SpawnShopItem(World world, float x, float y, DigShopItemType type, int cost)
        {
            SpawnRectangle(world, x - 2, y + 4, 8, 2, new Color(78, 70, 58));
            SpawnRectangle(world, x - 1, y + 2, 6, 2, new Color(108, 96, 82));

            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, 4, 5), ColliderComponent.ColliderType.Static));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, DigShopSystem.GetItemColor(type, false, false), new Vector2(4, 5)));
            world.AddComponent(entity, new DigShopItemComponent(type, cost));
        }

        private static void SpawnDeposit(World world, float x, float y, bool isSurface, float conversionRate)
        {
            SpawnRectangle(world, x - 2, y + 8, 10, 3, isSurface ? new Color(46, 56, 66) : new Color(38, 44, 52));
            SpawnRectangle(world, x + 2, y - 10, 2, 18, new Color(120, 255, 210, 80));
            SpawnRectangle(world, x + 1, y - 2, 4, 4, new Color(200, 255, 235, 180));

            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, 6, 10), ColliderComponent.ColliderType.Static));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, isSurface ? new Color(90, 220, 170) : new Color(110, 205, 255), new Vector2(6, 10)));
            world.AddComponent(entity, new DigDepositPointComponent(isSurface, conversionRate));
            world.AddComponent(entity, new LightSourceComponent(isSurface ? 60f : 34f, 0.95f, 0.35f));
        }

        private static void BuildSurfaceOutpost(World world, float spawnX, float surfaceY)
        {
            float left = spawnX - 30;
            var outpost = world.CreateEntity();
            world.AddComponent(outpost, new PositionComponent(left, surfaceY));
            world.AddComponent(outpost, new DigOutpostComponent { Width = 64 });
            SpawnRectangle(world, left, surfaceY - 10, 64, 3, new Color(68, 74, 86));
            SpawnRectangle(world, left + 3, surfaceY - 18, 4, 8, new Color(74, 82, 96));
            SpawnRectangle(world, left + 56, surfaceY - 18, 4, 8, new Color(74, 82, 96));
            SpawnRectangle(world, left + 10, surfaceY - 16, 18, 6, new Color(92, 36, 36));
            SpawnRectangle(world, left + 34, surfaceY - 16, 18, 6, new Color(52, 58, 68));
        }

        internal static void SpawnRectangle(World world, float x, float y, int width, int height, Color color)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(width, height)));
            world.AddComponent(entity, new DigDecorComponent());
        }
    }
}
