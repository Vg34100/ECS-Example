using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Dialogue.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// Master 10-Sector Mountain Generator:
    /// Spawns 10 distinct, spacious test sectors with Golden Feathers, guide signs, and continuous safety bedrock ground landing platforms!
    /// </summary>
    public class HikeGeneratorSystem
    {
        public static void GenerateVectorMountain(World world)
        {
            // =========================================================================
            // CONTINUOUS MOUNTAIN BEDROCK GROUND LANDING PLATFORM (X: -1000 to 5500)
            // =========================================================================
            CreateVectorPlatform(world, new Vector2(-1000, 820), 6500, 60, new Color(50, 75, 60));

            // =========================================================================
            // SECTOR 1: SLOPE SURFING & ANGLED HILL RAMP (X: -500 to 500)
            // =========================================================================
            CreateFloatingText(world, new Vector2(-480, 310), "SECTOR 1: SLOPE SURFING & HILL RAMP\nHold [S] / [DOWN] while on slopes to SURF downhill & LAUNCH off ramps!", new Color(255, 230, 140));

            // Flat baseline
            CreateVectorPlatform(world, new Vector2(-500, 400), 240, 30, new Color(75, 110, 85));

            // Rotated 35-degree continuous hill slope ramp
            var slope = world.CreateEntity();
            world.AddComponent(slope, new VectorSlopeComponent(new Vector2(-260, 400), new Vector2(280, 770), new Color(120, 180, 100)));

            CreateVectorPlatform(world, new Vector2(280, 770), 260, 30, new Color(75, 110, 85));
            SpawnGoldenFeather(world, new Vector2(-150, 350));

            // =========================================================================
            // SECTOR 2: WALL CLIMBING & AUTO-LEDGE VAULTING (X: 580 to 950)
            // =========================================================================
            CreateFloatingText(world, new Vector2(580, 280), "SECTOR 2: WALL CLIMBING & AUTO VAULTING\nHold [W] against walls to climb! Ledge vault triggers automatically at tops!", new Color(140, 220, 255));

            CreateVectorPlatform(world, new Vector2(580, 520), 160, 26, new Color(85, 120, 95));
            CreateVectorWall(world, new Vector2(740, 220), 32, 300, new Color(110, 90, 80));
            CreateVectorPlatform(world, new Vector2(772, 220), 200, 26, new Color(85, 120, 95));

            // =========================================================================
            // SECTOR 3: ANGRY BIRDS SLINGSHOT & TETHER NODES (X: 1020 to 1480)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1020, 120), "SECTOR 3: ANGRY BIRDS SLINGSHOT TETHER NODES\nPress [E] near glowing cyan nodes to latch! Pull back to aim & release [E] to launch!", new Color(255, 220, 100));

            CreateVectorPlatform(world, new Vector2(1020, 480), 140, 26, new Color(85, 120, 95));
            CreateTetherNode(world, new Vector2(1140, 360));
            CreateTetherNode(world, new Vector2(1360, 180));

            // Slingshot Target Landing Platforms
            CreateVectorPlatform(world, new Vector2(1100, 220), 180, 26, new Color(85, 120, 95));
            CreateVectorPlatform(world, new Vector2(1340, 60), 200, 26, new Color(85, 120, 95));
            CreateVectorPlatform(world, new Vector2(1480, 260), 160, 26, new Color(85, 120, 95));
            SpawnGoldenFeather(world, new Vector2(1360, 130));

            // =========================================================================
            // SECTOR 4: GROUND-POUND SLAM & DESTRUCTIBLE CRATES (X: 1680 to 2050)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1680, 310), "SECTOR 4: GROUND-POUND SLAM & DESTRUCTIBLE CRATES\nPress [S] in mid-air to execute a meteor slam & shatter crates!", new Color(255, 180, 120));

            CreateVectorPlatform(world, new Vector2(1680, 520), 360, 30, new Color(85, 120, 95));
            CreateDestructibleCrate(world, new Vector2(1820, 472));
            CreateDestructibleCrate(world, new Vector2(1868, 472));

            // =========================================================================
            // SECTOR 5: CRUMBLING PLATFORMS & PHASE GHOST PLATFORMS (X: 2120 to 2550)
            // =========================================================================
            CreateFloatingText(world, new Vector2(2120, 240), "SECTOR 5: CRUMBLING & RHYTHMIC PHASE PLATFORMS\nYellow platforms collapse when stepped on!\nCyan ghost platforms rhythmically toggle solid state!", new Color(240, 220, 120));

            CreateVectorPlatform(world, new Vector2(2120, 520), 140, 26, new Color(85, 120, 95));
            CreateCrumblingPlatform(world, new Vector2(2300, 480), 120, 24);
            CreatePhasePlatform(world, new Vector2(2460, 440), 120, 24);
            CreateVectorPlatform(world, new Vector2(2120, 680), 460, 26, new Color(70, 95, 80));
            SpawnGoldenFeather(world, new Vector2(2460, 390));

            // =========================================================================
            // SECTOR 6: CONVEYOR BELTS & SEESAW PULLEYS (X: 2620 to 3000)
            // =========================================================================
            CreateFloatingText(world, new Vector2(2620, 300), "SECTOR 6: CONVEYOR BELTS & CONNECTED SEESAW PULLEYS\nBelts boost speed! Standing on a seesaw lowers it while raising its partner!", new Color(180, 240, 180));

            CreateConveyorBelt(world, new Vector2(2620, 520), 180, 26, beltSpeed: 240f);

            var seesawA = createSeesawPlatform(world, new Vector2(2840, 480), 100, 24, baseY: 480f);
            var seesawB = createSeesawPlatform(world, new Vector2(2980, 400), 100, 24, baseY: 400f);

            if (world.TryGetComponent<SeesawPulleyComponent>(seesawA, out var sCompA))
            {
                sCompA.ConnectedPartner = seesawB;
                world.AddComponent(seesawA, sCompA);
            }
            if (world.TryGetComponent<SeesawPulleyComponent>(seesawB, out var sCompB))
            {
                sCompB.ConnectedPartner = seesawA;
                world.AddComponent(seesawB, sCompB);
            }

            // =========================================================================
            // SECTOR 7: PUSHABLE BLOCKS & WEIGHT SWITCHES (X: 3080 to 3450)
            // =========================================================================
            CreateFloatingText(world, new Vector2(3080, 320), "SECTOR 7: PUSHABLE VECTOR BLOCKS & WEIGHT SWITCHES\nPush wooden blocks onto floor pressure plates to trigger mechanisms!", new Color(220, 180, 140));

            CreateVectorPlatform(world, new Vector2(3080, 540), 380, 30, new Color(85, 120, 95));
            CreatePushableBlock(world, new Vector2(3160, 492));

            var wSwitch = world.CreateEntity();
            world.AddComponent(wSwitch, new PositionComponent(3320, 524));
            world.AddComponent(wSwitch, new WeightSwitchComponent(64, 16));
            SpawnGoldenFeather(world, new Vector2(3320, 470));

            // =========================================================================
            // SECTOR 8: ZERO-G WATER ORBS & FALLING STALACTITES (X: 3520 to 3950)
            // =========================================================================
            CreateFloatingText(world, new Vector2(3520, 180), "SECTOR 8: ZERO-G WATER ORBS & FALLING STALACTITES\nSwim inside floating water bubbles [WASD] & press [SPACE] to launch out!\nBeware stalactites that shake & drop when walked under!", new Color(120, 220, 255));

            CreateWaterOrb(world, new Vector2(3620, 380), radius: 75f);
            CreateStalactiteHazard(world, new Vector2(3820, 200));
            CreateVectorPlatform(world, new Vector2(3780, 520), 220, 28, new Color(85, 105, 130));

            // =========================================================================
            // SECTOR 9: FROZEN GLACIER, ELECTRIC DYNAMO & CRYSTAL GROTTO (X: 4020 to 4500)
            // =========================================================================
            CreateFloatingText(world, new Vector2(4020, 100), "SECTOR 9: FROZEN GLACIER & CRYSTAL GROTTO BIOMES\nGlacier ice features low friction sliding!\nCrystal cave features inverted gravity ceiling navigation!", new Color(200, 160, 255));

            // Glacier Slippery Ice Platform
            CreateIcePlatform(world, new Vector2(4020, 480), 240, 26);

            // Crystal Grotto Inverted Cave
            CreateVectorPlatform(world, new Vector2(4300, 340), 280, 30, new Color(75, 85, 110));
            CreateVectorPlatform(world, new Vector2(4300, -180), 280, 30, new Color(75, 85, 110)); // Ceiling
            CreateGravityCave(world, new Vector2(4300, -140), 280, 480);
            SpawnGoldenFeather(world, new Vector2(4300, 280));

            // =========================================================================
            // SECTOR 10: HAWK PEAK SUMMIT & BREAKABLE SHORTCUT WALL (Y: -1600 to -800)
            // =========================================================================
            CreateFloatingText(world, new Vector2(400, -1350), "SECTOR 10: HAWK PEAK SUMMIT LOOKOUT\nLand directly on the summit platform to claim victory!\nBreak through secret rock walls with air-dash or slam!", new Color(255, 240, 180));

            CreateVectorPlatform(world, new Vector2(300, -1200), 500, 36, new Color(200, 218, 240));

            // Breakable Secret Shortcut Wall
            CreateBreakableWall(world, new Vector2(250, -1380), 36, 180);

            // Hawk Peak Summit Platform
            CreateVectorPlatform(world, new Vector2(400, -1600), 400, 40, new Color(230, 242, 255));
            SpawnGoldenFeather(world, new Vector2(400, -1650));

            var peakFlag = world.CreateEntity();
            world.AddComponent(peakFlag, new PositionComponent(580, -1645));

            // Rest Stations & NPCs
            CreateCampfire(world, new Vector2(-360, 366));
            CreateCampfire(world, new Vector2(1540, 66));

            var ranger = world.CreateEntity();
            world.AddComponent(ranger, new PositionComponent(-420, 362));
            world.AddComponent(ranger, new DialogueComponent("Ranger Barnaby", new[] { "Welcome to Vector Hike!", "Explore all 10 test sectors across the mountain!" }));
        }

        private static Entity CreatePlatformEntity(World world, Vector2 pos, int width, int height, Color color)
        {
            var platform = world.CreateEntity();
            world.AddComponent(platform, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(platform, new PlatformComponent(width, height, false));
            world.AddComponent(platform, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(platform, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(width, height)));
            return platform;
        }

        private static void CreateFloatingText(World world, Vector2 pos, string text, Color color)
        {
            var sign = world.CreateEntity();
            world.AddComponent(sign, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(sign, new FloatingTextComponent(text, color, 0.65f));
        }

        private static void CreateVectorPlatform(World world, Vector2 pos, int width, int height, Color color)
        {
            CreatePlatformEntity(world, pos, width, height, color);
        }

        private static void CreateIcePlatform(World world, Vector2 pos, int width, int height)
        {
            var plat = world.CreateEntity();
            world.AddComponent(plat, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(plat, new IcePlatformComponent(0.988f));
            world.AddComponent(plat, new PlatformComponent(width, height, false));
            world.AddComponent(plat, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(plat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(200, 240, 255), new Vector2(width, height)));
        }

        private static void CreateVectorWall(World world, Vector2 pos, int width, int height, Color color)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(wall, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(width, height)));
        }

        private static void SpawnGoldenFeather(World world, Vector2 pos)
        {
            var feather = world.CreateEntity();
            world.AddComponent(feather, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(feather, new CollectibleComponent(CollectibleType.Star, amount: 1, scoreValue: 500));
            world.AddComponent(feather, new ColliderComponent(new Rectangle(0, 0, 20, 28), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(feather, new FloatingComponent(pos, amplitude: 4f, speed: 2f));
        }

        private static void CreateTetherNode(World world, Vector2 pos)
        {
            var node = world.CreateEntity();
            world.AddComponent(node, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(node, new TetherNodeComponent(radius: 110f, launchForce: 820f));
        }

        private static void CreateGravityCave(World world, Vector2 pos, int width, int height)
        {
            var cave = world.CreateEntity();
            world.AddComponent(cave, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(cave, GravityZoneComponent.CreateInvertedCave(new Rectangle(0, 0, width, height)));
        }

        private static void CreateCampfire(World world, Vector2 pos)
        {
            var fire = world.CreateEntity();
            world.AddComponent(fire, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(fire, new CampfireComponent(radius: 75f));
        }

        private static void CreateDestructibleCrate(World world, Vector2 pos)
        {
            var crate = world.CreateEntity();
            world.AddComponent(crate, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(crate, new DestructibleComponent(health: 1, new Color(220, 140, 60)));
            world.AddComponent(crate, new PlatformComponent(48, 48, false));
            world.AddComponent(crate, new ColliderComponent(new Rectangle(0, 0, 48, 48), ColliderComponent.ColliderType.Static));
            world.AddComponent(crate, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(220, 140, 60), new Vector2(48, 48)));
        }

        private static void CreateCrumblingPlatform(World world, Vector2 pos, int width, int height)
        {
            var plat = world.CreateEntity();
            world.AddComponent(plat, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(plat, new CrumblingPlatformComponent(0.45f, 3.5f));
            world.AddComponent(plat, new PlatformComponent(width, height, false));
            world.AddComponent(plat, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(plat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(240, 210, 80), new Vector2(width, height)));
        }

        private static void CreatePhasePlatform(World world, Vector2 pos, int width, int height)
        {
            var plat = world.CreateEntity();
            world.AddComponent(plat, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(plat, new PhasePlatformComponent(2.0f, width, height));
            world.AddComponent(plat, new PlatformComponent(width, height, false));
            world.AddComponent(plat, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(plat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(80, 230, 255), new Vector2(width, height)));
        }

        private static void CreateConveyorBelt(World world, Vector2 pos, int width, int height, float beltSpeed)
        {
            var belt = world.CreateEntity();
            world.AddComponent(belt, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(belt, new ConveyorBeltComponent(beltSpeed, width, height));
            world.AddComponent(belt, new PlatformComponent(width, height, false));
            world.AddComponent(belt, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(belt, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(180, 180, 200), new Vector2(width, height)));
        }

        private static Entity createSeesawPlatform(World world, Vector2 pos, int width, int height, float baseY)
        {
            var plat = world.CreateEntity();
            world.AddComponent(plat, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(plat, new SeesawPulleyComponent(baseY, maxOffset: 120f));
            world.AddComponent(plat, new PlatformComponent(width, height, false));
            world.AddComponent(plat, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(plat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(190, 100, 230), new Vector2(width, height)));
            return plat;
        }

        private static void CreatePushableBlock(World world, Vector2 pos)
        {
            var block = world.CreateEntity();
            world.AddComponent(block, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(block, new PushableBlockComponent(48, 48, new Color(180, 130, 90)));
            world.AddComponent(block, new PlatformComponent(48, 48, false));
            world.AddComponent(block, new ColliderComponent(new Rectangle(0, 0, 48, 48), ColliderComponent.ColliderType.Static));
            world.AddComponent(block, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(180, 130, 90), new Vector2(48, 48)));
        }

        private static void CreateWaterOrb(World world, Vector2 pos, float radius)
        {
            var orb = world.CreateEntity();
            world.AddComponent(orb, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(orb, new WaterOrbComponent(radius, 750f));
        }

        private static void CreateStalactiteHazard(World world, Vector2 pos)
        {
            var st = world.CreateEntity();
            world.AddComponent(st, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(st, new StalactiteHazardComponent(0.35f, 720f));
        }

        private static void CreateBreakableWall(World world, Vector2 pos, int width, int height)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(wall, new BreakableWallComponent(width, height, new Color(140, 100, 70)));
            world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(wall, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(140, 100, 70), new Vector2(width, height)));
        }
    }
}
