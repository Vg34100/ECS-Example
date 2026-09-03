using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Dialogue.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Interactive.Components;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// Master 10-Sector Test Layout Mountain Generator:
    /// Fully blocked out testing sectors for all 25 platformer features & mechanics.
    /// </summary>
    public static class HikeGeneratorSystem
    {
        public static void GenerateVectorMountain(World world)
        {
            // Outer World Boundaries
            CreateVectorWall(world, new Vector2(-600, -2200), 40, 3100, new Color(55, 65, 80));
            CreateVectorWall(world, new Vector2(4600, -2200), 40, 3100, new Color(55, 65, 80));

            // Solid Ground Floor Across Whole World (NO VOID PITS!)
            CreateVectorPlatform(world, new Vector2(-580, 720), 5150, 60, new Color(42, 138, 92));

            // =========================================================================
            // SECTOR 1: CONTINUOUS ROTATED ANGLED SLOPE HILL RAMP & LAUNCH (X: -450 to 200)
            // =========================================================================
            CreateFloatingText(world, new Vector2(-420, 320), "SECTOR 1: CONTINUOUS ANGLED SLOPE HILL RAMP\nHold [S/DOWN] downhill to surf & build explosive speed!\nPress [SPACE] at ramp lip to LAUNCH across valley!", new Color(255, 230, 140));

            var hillSlope = world.CreateEntity();
            world.AddComponent(hillSlope, new PositionComponent(-450, 400));
            world.AddComponent(hillSlope, new VectorSlopeComponent(new Vector2(-450, 400), new Vector2(180, 610), new Color(55, 160, 110)));

            CreateVectorPlatform(world, new Vector2(180, 590), 50, 30, new Color(65, 190, 130)); // Ramp lip
            CreateVectorPlatform(world, new Vector2(380, 510), 200, 26, new Color(55, 160, 110)); // Landing platform
            SpawnGoldenFeather(world, new Vector2(460, 460));

            // =========================================================================
            // SECTOR 2: WALL CLIMBING & STAMINA WALL JUMPS (X: 620 to 950)
            // =========================================================================
            CreateFloatingText(world, new Vector2(620, 240), "SECTOR 2: WALL CLIMB & STAMINA WALL JUMPS\nHold [W/UP] near wall to climb. Wall jumps cost stamina!\nAuto-vaults over top ledge at peak!", new Color(180, 230, 255));

            CreateVectorWall(world, new Vector2(680, 320), 36, 380, new Color(75, 95, 120));
            CreateVectorPlatform(world, new Vector2(716, 320), 200, 28, new Color(85, 105, 130));
            SpawnGoldenFeather(world, new Vector2(810, 270));

            // =========================================================================
            // SECTOR 3: 360° SLINGSHOT ZONE & TETHER NODES (X: 1020 to 1450)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1040, 180), "SECTOR 3: 360 ANGRY BIRDS SLINGSHOT\nHold [E] + Movement Keys to aim & stretch band.\nRelease [E] for 1-frame IMPULSE launch!", new Color(255, 180, 80));

            CreateVectorPlatform(world, new Vector2(1020, 480), 220, 28, new Color(85, 105, 130));
            CreateTetherNode(world, new Vector2(1140, 360));
            CreateTetherNode(world, new Vector2(1360, 180));
            CreateVectorPlatform(world, new Vector2(1450, 120), 220, 28, new Color(85, 105, 130));
            SpawnGoldenFeather(world, new Vector2(1540, 70));

            // =========================================================================
            // SECTOR 4: GROUND POUND SLAM & DESTRUCTIBLE CRATES (X: 1650 to 1950)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1650, 240), "SECTOR 4: GROUND POUND SLAM & DESTRUCTIBLE CRATES\nPress [S/DOWN] in mid-air for METEOR SLAM!\nShatters crates into vector debris fragments!", new Color(255, 140, 100));

            CreateVectorPlatform(world, new Vector2(1650, 520), 320, 30, new Color(90, 100, 125));
            CreateDestructibleCrate(world, new Vector2(1740, 472));
            CreateDestructibleCrate(world, new Vector2(1810, 472));

            // =========================================================================
            // SECTOR 5: CRUMBLING PLATFORMS & PHASE GHOST PLATFORMS (X: 2020 to 2400)
            // =========================================================================
            CreateFloatingText(world, new Vector2(2020, 240), "SECTOR 5: CRUMBLING & PHASE GHOST PLATFORMS\nYellow platforms crumble 0.4s after touched!\nCyan ghost platforms toggle solid/non-solid rhythmically!", new Color(255, 230, 100));

            CreateCrumblingPlatform(world, new Vector2(2020, 480), 160, 24);
            CreatePhasePlatform(world, new Vector2(2240, 420), 180, 24);

            // =========================================================================
            // SECTOR 6: CONVEYOR BELTS & CONNECTED SEESAW PULLEYS (X: 2480 to 2880)
            // =========================================================================
            CreateFloatingText(world, new Vector2(2480, 240), "SECTOR 6: CONVEYOR BELTS & SEESAW PULLEYS\nConveyor belts accelerate horizontal movement!\nStanding on one seesaw platform lowers it & raises partner!", new Color(140, 230, 255));

            CreateConveyorBelt(world, new Vector2(2480, 520), 240, 24, beltSpeed: 240f);

            var seesawLeft = CreatePlatformEntity(world, new Vector2(2760, 460), 120, 24, new Color(180, 140, 220));
            var seesawRight = CreatePlatformEntity(world, new Vector2(2920, 460), 120, 24, new Color(180, 140, 220));

            world.AddComponent(seesawLeft, new SeesawPulleyComponent(seesawRight, 460f));
            world.AddComponent(seesawRight, new SeesawPulleyComponent(seesawLeft, 460f));

            // =========================================================================
            // SECTOR 7: PUSHABLE BLOCKS & WEIGHT SWITCHES (X: 3080 to 3450)
            // =========================================================================
            CreateFloatingText(world, new Vector2(3080, 240), "SECTOR 7: PUSHABLE BLOCKS & WEIGHT SWITCHES\nPush vector crates onto floor pressure plates\nto activate weight sensors!", new Color(255, 190, 110));

            CreateVectorPlatform(world, new Vector2(3080, 540), 380, 30, new Color(85, 95, 115));
            CreatePushableBlock(world, new Vector2(3140, 492));

            var wSwitch = world.CreateEntity();
            world.AddComponent(wSwitch, new PositionComponent(3320, 524));
            world.AddComponent(wSwitch, new WeightSwitchComponent(64, 16));

            // =========================================================================
            // SECTOR 8: ZERO-G WATER ORBS & FALLING STALACTITES (X: 3520 to 3950)
            // =========================================================================
            CreateFloatingText(world, new Vector2(3520, 180), "SECTOR 8: ZERO-G WATER ORBS & FALLING STALACTITES\nSwim inside floating water bubbles & jump launch out!\nBeware stalactites that shake & drop when walked under!", new Color(120, 220, 255));

            CreateWaterOrb(world, new Vector2(3620, 380), radius: 75f);
            CreateStalactiteHazard(world, new Vector2(3820, 200));
            CreateVectorPlatform(world, new Vector2(3780, 520), 220, 28, new Color(85, 105, 130));

            // =========================================================================
            // SECTOR 9: FROZEN GLACIER, ELECTRIC DYNAMO & CRYSTAL GROTTO (X: 4020 to 4500)
            // =========================================================================
            CreateFloatingText(world, new Vector2(4020, 100), "SECTOR 9: FROZEN GLACIER & CRYSTAL GROTTO BIOMES\nGlacier ice features low friction sliding!\nCrystal cave features inverted gravity ceiling navigation!", new Color(200, 160, 255));

            // Glacier Slippery Ice Platform
            CreateVectorPlatform(world, new Vector2(4020, 480), 240, 26, new Color(220, 240, 255));

            // Crystal Grotto Inverted Cave
            CreateVectorPlatform(world, new Vector2(4300, 340), 280, 30, new Color(75, 85, 110));
            CreateVectorPlatform(world, new Vector2(4300, -180), 280, 30, new Color(75, 85, 110)); // Ceiling
            CreateGravityCave(world, new Vector2(4300, -140), 280, 480);

            // =========================================================================
            // SECTOR 10: HAWK PEAK SUMMIT & BREAKABLE SHORTCUT WALL (Y: -1600 to -800)
            // =========================================================================
            CreateFloatingText(world, new Vector2(400, -1350), "SECTOR 10: HAWK PEAK SUMMIT LOOKOUT\nLand directly on the summit platform to claim victory!\nBreak through secret rock walls with air-dash or slam!", new Color(255, 240, 180));

            CreateVectorPlatform(world, new Vector2(300, -1200), 500, 36, new Color(200, 218, 240));

            // Breakable Secret Shortcut Wall
            CreateBreakableWall(world, new Vector2(250, -1380), 36, 180);

            // Hawk Peak Summit Platform
            CreateVectorPlatform(world, new Vector2(400, -1600), 400, 40, new Color(230, 242, 255));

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

        private static void CreatePushableBlock(World world, Vector2 pos)
        {
            var block = world.CreateEntity();
            world.AddComponent(block, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(block, new PushableBlockComponent(48, 48, new Color(180, 130, 90)));
            world.AddComponent(block, new ColliderComponent(new Rectangle(0, 0, 48, 48), ColliderComponent.ColliderType.Dynamic));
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
