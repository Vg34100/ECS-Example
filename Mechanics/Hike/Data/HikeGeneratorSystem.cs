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

            // Base Ground Floor with Pit in Sector 1
            CreateVectorPlatform(world, new Vector2(-480, 680), 550, 60, new Color(42, 138, 92)); // Left Floor
            CreateVectorPlatform(world, new Vector2(350, 680), 2070, 60, new Color(42, 138, 92)); // Right Floor (Pit between X: 70 and 350)

            // =========================================================================
            // SECTOR 1: SLOPE SURFING DOWNHILL HILL CONTOUR & RAMP LAUNCH (X: -400 to 450)
            // =========================================================================
            CreateFloatingText(world, new Vector2(-360, 360), "SECTOR 1: SLOPE SURFING HILL CONTOUR\nHold [S/DOWN] downhill to build kinetic surfing speed!\nPress [SPACE] at the hill lip ramp to LAUNCH over the pit!", new Color(255, 230, 140));

            // Downhill Sloped Ridge Tier (Stepped Hill Slope Profile)
            CreateVectorPlatform(world, new Vector2(-400, 440), 160, 24, new Color(55, 160, 110)); // Top Hill
            CreateVectorPlatform(world, new Vector2(-260, 485), 160, 24, new Color(55, 160, 110)); // Mid Slope 1
            CreateVectorPlatform(world, new Vector2(-120, 530), 160, 24, new Color(55, 160, 110)); // Mid Slope 2
            CreateVectorPlatform(world, new Vector2(20, 575), 140, 24, new Color(55, 160, 110));   // Lip Ramp Start
            CreateVectorPlatform(world, new Vector2(140, 560), 60, 30, new Color(65, 190, 130));   // Upward Ramp Lip Launch Point!

            // Sector 1 Ramp Landing Platform across Pit
            CreateVectorPlatform(world, new Vector2(380, 520), 200, 26, new Color(55, 160, 110));
            SpawnGoldenFeather(world, new Vector2(460, 470));

            // =========================================================================
            // SECTOR 2: WALL CLIMBING & LEDGE CORNER VAULT ZONE (X: 600 to 1000, Y: 150 to 680)
            // =========================================================================
            CreateFloatingText(world, new Vector2(620, 240), "SECTOR 2: WALL CLIMB & STAMINA WALL JUMPS\nHold [W/UP] near wall to climb. Wall jumps cost stamina!\nAuto-vaults smoothly over top ledge at top!", new Color(180, 230, 255));

            // Vertical Wall Ledge Structure
            CreateVectorWall(world, new Vector2(680, 320), 36, 340, new Color(75, 95, 120));
            CreateVectorPlatform(world, new Vector2(716, 320), 220, 28, new Color(85, 105, 130)); // Top Ledge to vault onto!
            SpawnGoldenFeather(world, new Vector2(820, 270));

            // =========================================================================
            // SECTOR 3: 360° ANGRY BIRDS SLINGSHOT ZONE (X: 1050 to 1500, Y: -100 to 500)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1080, 180), "SECTOR 3: 360 ANGRY BIRDS SLINGSHOT\nHold [E] + Movement Keys to aim & stretch band.\nRelease [E] for 1-frame IMPULSE momentum launch!", new Color(255, 180, 80));

            CreateVectorPlatform(world, new Vector2(1050, 480), 220, 28, new Color(85, 105, 130));
            CreateTetherNode(world, new Vector2(1160, 360));
            CreateTetherNode(world, new Vector2(1380, 180));

            CreateVectorPlatform(world, new Vector2(1480, 120), 240, 28, new Color(85, 105, 130));
            SpawnGoldenFeather(world, new Vector2(1580, 70));

            // =========================================================================
            // SECTOR 4: INVERTED GRAVITY CRYSTAL CAVERN ZONE (X: 1750 to 2300, Y: -300 to 400)
            // =========================================================================
            CreateFloatingText(world, new Vector2(1780, 100), "SECTOR 4: INVERTED GRAVITY CAVERN\nEnter purple box to invert gravity &\nwalk stably upside-down on ceiling!", new Color(210, 130, 255));

            // Cavern Floor & Ceiling
            CreateVectorPlatform(world, new Vector2(1750, 340), 520, 30, new Color(75, 85, 110));
            CreateVectorPlatform(world, new Vector2(1750, -220), 520, 36, new Color(75, 85, 110)); // Ceiling

            CreateGravityCave(world, new Vector2(1750, -180), 520, 480);
            SpawnGoldenFeather(world, new Vector2(2000, -160));

            // =========================================================================
            // SECTOR 5: HAWK PEAK SUMMIT & DYNAMIC CAMERA LOOKOUT (Y: -1600 to -800)
            // =========================================================================
            CreateFloatingText(world, new Vector2(400, -1350), "SECTOR 5: HAWK PEAK SUMMIT LOOKOUT\nLand directly on the summit platform to claim victory!\nObserve smooth camera zoom-out panoramic view at peak!", new Color(255, 240, 180));

            CreateVectorPlatform(world, new Vector2(300, -1200), 500, 36, new Color(200, 218, 240));

            // Hawk Peak Summit Platform
            CreateVectorPlatform(world, new Vector2(400, -1600), 400, 40, new Color(230, 242, 255));

            var peakFlag = world.CreateEntity();
            world.AddComponent(peakFlag, new PositionComponent(580, -1645));

            // Rest Stations & NPCs
            CreateCampfire(world, new Vector2(-220, 404));
            CreateCampfire(world, new Vector2(1540, 66));

            var ranger = world.CreateEntity();
            world.AddComponent(ranger, new PositionComponent(-300, 402));
            world.AddComponent(ranger, new DialogueComponent("Ranger Barnaby", new[] { "Welcome to Vector Hike!", "Surf down the hill ridge in Sector 1, wall-climb in Sector 2, and slingshot up to Hawk Peak!" }));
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
