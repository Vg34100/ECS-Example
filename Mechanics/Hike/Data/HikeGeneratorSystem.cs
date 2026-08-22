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
    public static class HikeGeneratorSystem
    {
        public static void GenerateVectorMountain(World world)
        {
            // --- Zone 1: Foothills & Base (Y: 400 to 700) ---
            // Main ground platform
            CreateVectorPlatform(world, new Vector2(0, 680), 1600, 30, new Color(42, 138, 92));

            // Low stepping ledges
            CreateVectorPlatform(world, new Vector2(240, 580), 200, 20, new Color(55, 160, 110));
            CreateVectorPlatform(world, new Vector2(500, 490), 180, 20, new Color(55, 160, 110));

            // NPC 1: Ranger Barnaby at Foothills
            var ranger = world.CreateEntity();
            world.AddComponent(ranger, new PositionComponent(140, 642));
            world.AddComponent(ranger, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(245, 170, 70), new Vector2(24, 38)));
            world.AddComponent(ranger, new DialogueComponent(
                "Ranger Barnaby",
                new[]
                {
                    "Welcome to Hawk Peak Trail! You look ready for a climb.",
                    "Hold [JUMP] while falling to GLIDE smoothly over gaps.",
                    "Jump against steep walls and hold [W / UP] to CLIMB!",
                    "Climbing costs Golden Feather stamina. Collect more feathers to reach the top!"
                },
                triggerRadius: 80f
            ));

            // Feather 1 on low ledge
            SpawnGoldenFeather(world, new Vector2(580, 450));

            // --- Zone 2: The Cliffside & Updrafts (Y: -800 to 400) ---
            // Main vertical rock wall (left)
            CreateVectorWall(world, new Vector2(100, -600), 24, 1000, new Color(68, 76, 92));

            // Main vertical rock wall (right)
            CreateVectorWall(world, new Vector2(850, -800), 28, 1200, new Color(68, 76, 92));

            // Mid-mountain ledges
            CreateVectorPlatform(world, new Vector2(124, 280), 160, 20, new Color(85, 105, 128));
            CreateVectorPlatform(world, new Vector2(680, 120), 170, 20, new Color(85, 105, 128));
            CreateVectorPlatform(world, new Vector2(220, -100), 180, 20, new Color(85, 105, 128));
            CreateVectorPlatform(world, new Vector2(520, -320), 180, 20, new Color(85, 105, 128));

            // Vertical Updraft Wind Shaft 1
            CreateUpdraft(world, new Vector2(400, 0), 100, 480, 620f);

            // Vector Slingshot Tether Nodes in Mid-Air Chasms
            CreateTetherNode(world, new Vector2(420, 220));
            CreateTetherNode(world, new Vector2(640, -480));

            // Gravity Inversion Cave Zone
            CreateGravityCave(world, new Vector2(160, -450), 300, 180);

            // Feather 2 on floating cliff island
            SpawnGoldenFeather(world, new Vector2(280, -140));

            // NPC 2: Hiker Pippin on mid cliff
            var hiker = world.CreateEntity();
            world.AddComponent(hiker, new PositionComponent(730, 82));
            world.AddComponent(hiker, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(220, 100, 240), new Vector2(22, 36)));
            world.AddComponent(hiker, new DialogueComponent(
                "Pippin the Hiker",
                new[]
                {
                    "Phew! The wind currents higher up are super strong!",
                    "Ride the vertical wind shafts (updrafts) while gliding to soar high!",
                    "The peak isn't far now! Keep going!"
                },
                triggerRadius: 75f
            ));

            // --- Zone 3: The Summit (Y: -1800 to -800) ---
            // High floating spires
            CreateVectorPlatform(world, new Vector2(300, -700), 160, 20, new Color(150, 175, 205));
            CreateVectorPlatform(world, new Vector2(580, -950), 180, 20, new Color(175, 195, 225));
            CreateVectorPlatform(world, new Vector2(320, -1250), 200, 20, new Color(200, 218, 240));

            // Vertical Updraft Shaft 2
            CreateUpdraft(world, new Vector2(460, -1200), 110, 500, 700f);

            // Hawk Peak Summit Platform
            CreateVectorPlatform(world, new Vector2(380, -1600), 300, 30, new Color(230, 242, 255));

            // Summit Monument Flag
            var peakFlag = world.CreateEntity();
            world.AddComponent(peakFlag, new PositionComponent(520, -1645));
            world.AddComponent(peakFlag, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(255, 65, 85), new Vector2(20, 45)));

            // Foothills Campfire Station
            CreateCampfire(world, new Vector2(280, 626));

            // Feather 3 near peak
            SpawnGoldenFeather(world, new Vector2(400, -1290));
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

        private static void CreateUpdraft(World world, Vector2 pos, int width, int height, float force)
        {
            var updraft = world.CreateEntity();
            world.AddComponent(updraft, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(updraft, WindZoneComponent.CreateUpdraft(new Rectangle(0, 0, width, height), force));
        }

        private static void SpawnGoldenFeather(World world, Vector2 pos)
        {
            var feather = world.CreateEntity();
            world.AddComponent(feather, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(feather, new CollectibleComponent(CollectibleType.Star, amount: 1, scoreValue: 500));
            world.AddComponent(feather, new ColliderComponent(new Rectangle(0, 0, 16, 24), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(feather, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(255, 215, 0), new Vector2(16, 24)));
            world.AddComponent(feather, new FloatingComponent(pos, amplitude: 4f, speed: 2f));
        }

        private static void CreateTetherNode(World world, Vector2 pos)
        {
            var node = world.CreateEntity();
            world.AddComponent(node, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(node, new TetherNodeComponent(radius: 100f, launchForce: 650f));
            world.AddComponent(node, new ShapeComponent(ShapeComponent.ShapeType.Circle, new Color(100, 240, 255), new Vector2(28, 28)));
        }

        private static void CreateGravityCave(World world, Vector2 pos, int width, int height)
        {
            var cave = world.CreateEntity();
            world.AddComponent(cave, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(cave, GravityZoneComponent.CreateInvertedCave(new Rectangle(0, 0, width, height)));
            world.AddComponent(cave, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(160, 80, 240, 90), new Vector2(width, height)));
        }

        private static void CreateCampfire(World world, Vector2 pos)
        {
            var fire = world.CreateEntity();
            world.AddComponent(fire, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(fire, new CampfireComponent(radius: 75f));
            world.AddComponent(fire, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(255, 140, 40), new Vector2(24, 24)));
        }
    }
}
