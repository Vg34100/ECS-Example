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
    /// Test Gym Sector Mountain Generator:
    /// 5 Blocked-Out Sectors with Floating Guidance Text Signs for testing each mechanic.
    /// </summary>
    public static class HikeGeneratorSystem
    {
        public static void GenerateVectorMountain(World world)
        {
            // Outer Mountain Boundaries
            CreateVectorWall(world, new Vector2(-500, -1850), 40, 2600, new Color(55, 65, 80));
            CreateVectorWall(world, new Vector2(2450, -1850), 40, 2600, new Color(55, 65, 80));

            // Base Ground Floor
            CreateVectorPlatform(world, new Vector2(-480, 680), 2900, 60, new Color(42, 138, 92));

            // =========================================================================
            // SECTOR 1: SLOPE SURFING & RAMP LAUNCH ZONE (X: -400 to 200, Y: 400 to 680)
            // =========================================================================
            CreateFloatingText(world, new Vector2(-360, 440), "SECTOR 1: SLOPE SURFING & RAMP LAUNCH\nHold [S/DOWN] downhill to build kinetic speed!\nPress [SPACE] at hill lip to LAUNCH across gap!", new Color(255, 230, 140));

            // Steep downhill surf slope
            CreateVectorPlatform(world, new Vector2(-380, 560), 320, 30, new Color(55, 160, 110));
            CreateVectorPlatform(world, new Vector2(-80, 620), 160, 24, new Color(55, 160, 110));

            // Slopes Ramp Lip Landing Ledge
            CreateVectorPlatform(world, new Vector2(180, 520), 200, 26, new Color(55, 160, 110));
            SpawnGoldenFeather(world, new Vector2(260, 470));

            // =========================================================================
            // SECTOR 2: WALL CLIMBING & LEDGE CORNER VAULT ZONE (X: 350 to 800, Y: 150 to 680)
            // =========================================================================
            CreateFloatingText(world, new Vector2(400, 240), "SECTOR 2: WALL CLIMB & LEDGE VAULT\nHold [W/UP] near wall to climb.\nAuto-vaults smoothly over top ledge at top!", new Color(180, 230, 255));

            // Vertical Wall Ledge Structure
            CreateVectorWall(world, new Vector2(480, 320), 36, 320, new Color(75, 95, 120));
            CreateVectorPlatform(world, new Vector2(516, 320), 220, 28, new Color(85, 105, 130)); // Top Ledge to vault onto!
            SpawnGoldenFeather(world, new Vector2(620, 270));

            // =========================================================================
            // SECTOR 3: 360° ANGRY BIRDS SLINGSHOT ZONE (X: 850 to 1400, Y: -100 to 500)
            // =========================================================================
            CreateFloatingText(world, new Vector2(900, 180), "SECTOR 3: 360 ANGRY BIRDS SLINGSHOT\nHold [E] + Movement Keys to aim & stretch band.\nRelease [E] for 1-frame IMPULSE momentum launch!", new Color(255, 180, 80));

            CreateVectorPlatform(world, new Vector2(850, 480), 220, 28, new Color(85, 105, 130));
            CreateTetherNode(world, new Vector2(960, 360));
            CreateTetherNode(world, new Vector2(1200, 180));

            CreateVectorPlatform(world, new Vector2(1300, 120), 240, 28, new Color(85, 105, 130));
            SpawnGoldenFeather(world, new Vector2(1400, 70));

            // =========================================================================
            // SECTOR 4: INVERTED GRAVITY CRYSTAL CAVERN ZONE (X: 1550 to 2100, Y: -300 to 400)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1600, 100), "SECTOR 4: INVERTED GRAVITY CAVERN\nEnter purple box to invert gravity &\nwalk stably upside-down on ceiling!", new Color(210, 130, 255));

            // Cavern Floor & Ceiling
            CreateVectorPlatform(world, new Vector2(1580, 340), 480, 30, new Color(75, 85, 110));
            CreateVectorPlatform(world, new Vector2(1580, -220), 480, 36, new Color(75, 85, 110)); // Ceiling

            CreateGravityCave(world, new Vector2(1580, -180), 480, 480);
            SpawnGoldenFeather(world, new Vector2(1820, -160));

            // =========================================================================
            // SECTOR 5: HAWK PEAK SUMMIT & DYNAMIC CAMERA LOOKOUT (Y: -1600 to -800)
            // =========================================================================
            CreateFloatingText(world, new Vector2(400, -1350), "SECTOR 5: HAWK PEAK SUMMIT LOOKOUT\nObserve dynamic camera zoom-out panoramic view at peak!", new Color(255, 240, 180));

            CreateVectorPlatform(world, new Vector2(300, -1200), 500, 36, new Color(200, 218, 240));
            CreateVectorPlatform(world, new Vector2(400, -1600), 400, 40, new Color(230, 242, 255));

            var peakFlag = world.CreateEntity();
            world.AddComponent(peakFlag, new PositionComponent(580, -1645));

            // Rest Stations & NPCs
            CreateCampfire(world, new Vector2(-220, 506));
            CreateCampfire(world, new Vector2(1360, 66));

            var ranger = world.CreateEntity();
            world.AddComponent(ranger, new PositionComponent(-300, 522));
            world.AddComponent(ranger, new DialogueComponent("Ranger Barnaby", new[] { "Welcome to the Vector Hike Test Gym!", "Explore Sectors 1 through 5 to test all refined movement systems!" }));
        }

        private static void CreateFloatingText(World world, Vector2 pos, string text, Color color)
        {
            var sign = world.CreateEntity();
            world.AddComponent(sign, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(sign, new FloatingTextComponent(text, color, 0.65f));
        }

        private static void CreateVectorPlatform(World world, Vector2 pos, int width, int height, Color color)
        {
            var platform = world.CreateEntity();
            world.AddComponent(platform, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(platform, new PlatformComponent(width, height, false));
            world.AddComponent(platform, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(platform, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(width, height)));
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
            world.AddComponent(feather, new ColliderComponent(new Rectangle(0, 0, 16, 24), ColliderComponent.ColliderType.Dynamic));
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
    }
}
