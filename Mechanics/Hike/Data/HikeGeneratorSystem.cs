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
    /// Metroidvania Mountain Realm Generator (Hollow Knight / Silksong inspired):
    /// Non-linear interconnected mountain layout with branching cavern passages, West Crystal Caves,
    /// East Sky Spires, sloped surfing ridges, slingshot tether chasms, and Hawk Peak Summit.
    /// </summary>
    public static class HikeGeneratorSystem
    {
        public static void GenerateVectorMountain(World world)
        {
            // =========================================================================
            // REGION 1: FOOTHILLS VALLEY & VILLAGE MEADOW (Y: 450 to 700)
            // =========================================================================
            // Main valley floor
            CreateVectorPlatform(world, new Vector2(-400, 680), 1800, 40, new Color(42, 138, 92));

            // Sloped Surfing Ridge 1 (West Valley Hill slope)
            CreateVectorPlatform(world, new Vector2(-280, 580), 280, 24, new Color(55, 160, 110));

            // Low stepping platforms leading to East & West branches
            CreateVectorPlatform(world, new Vector2(160, 560), 220, 22, new Color(55, 160, 110));
            CreateVectorPlatform(world, new Vector2(460, 480), 240, 22, new Color(55, 160, 110));

            // Foothills Campfire Station
            CreateCampfire(world, new Vector2(240, 626));

            // NPC 1: Ranger Barnaby at Foothills Base
            var ranger = world.CreateEntity();
            world.AddComponent(ranger, new PositionComponent(80, 642));
            world.AddComponent(ranger, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(245, 170, 70), new Vector2(24, 38)));
            world.AddComponent(ranger, new DialogueComponent(
                "Ranger Barnaby",
                new[]
                {
                    "Welcome to Hawk Peak Realm! The mountain branches into two paths.",
                    "West leads into the Gravity Crystal Caves; East leads up the Sky Spires.",
                    "Hold [E] at cyan star nodes to pull back like an ANGRY BIRDS SLINGSHOT and launch!",
                    "Collect Golden Feathers to unlock mid-air double-jump wing flaps!"
                },
                triggerRadius: 85f
            ));

            // Feather 1 on Foothills Ledge
            SpawnGoldenFeather(world, new Vector2(520, 440));

            // =========================================================================
            // REGION 2: WEST CRYSTAL CAVERNS & GRAVITY CHAMBER (X: -600 to -100, Y: -400 to 300)
            // =========================================================================
            // Cavern Floor & Entrance
            CreateVectorPlatform(world, new Vector2(-600, 360), 380, 24, new Color(75, 85, 110));
            CreateVectorPlatform(world, new Vector2(-600, 100), 260, 24, new Color(75, 85, 110));

            // Cavern Roof / Ceiling for Gravity Inversion Ceiling Walk
            CreateVectorPlatform(world, new Vector2(-550, -250), 340, 24, new Color(75, 85, 110));

            // Gravity Inversion Cave Zone
            CreateGravityCave(world, new Vector2(-520, -220), 280, 280);

            // Resonance Gate inside Cavern (Unlocked by Sonar Echo Pulse 'Q')
            CreateResonanceGate(world, new Vector2(-380, 20f));

            // Feather 2 inside Crystal Cavern
            SpawnGoldenFeather(world, new Vector2(-460, -200));

            // Slingshot Tether Node inside Cavern chasm
            CreateTetherNode(world, new Vector2(-220, 180));

            // =========================================================================
            // REGION 3: EAST SKY SPIRES & WIND SHAFTS (X: 650 to 1200, Y: -600 to 350)
            // =========================================================================
            // East Cliff Overhangs
            CreateVectorPlatform(world, new Vector2(720, 360), 320, 24, new Color(85, 105, 128));
            CreateVectorPlatform(world, new Vector2(850, 120), 280, 24, new Color(85, 105, 128));
            CreateVectorPlatform(world, new Vector2(680, -180), 300, 24, new Color(85, 105, 128));

            // Mid-Cliffs Campfire Station
            CreateCampfire(world, new Vector2(880, 66));

            // Vertical Updraft Wind Shaft 1 (East Chasm - Animated Cyan Wind Currents!)
            CreateUpdraft(world, new Vector2(1040, -150), 130, 520, 680f);

            // Angry Birds Slingshot Tether Nodes across East Chasm
            CreateTetherNode(world, new Vector2(640, 260));
            CreateTetherNode(world, new Vector2(820, -320));

            // NPC 2: Hiker Pippin on East Sky Cliff
            var hiker = world.CreateEntity();
            world.AddComponent(hiker, new PositionComponent(920, 82));
            world.AddComponent(hiker, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(220, 100, 240), new Vector2(22, 36)));
            world.AddComponent(hiker, new DialogueComponent(
                "Pippin the Hiker",
                new[]
                {
                    "Phew! The animated updraft wind shaft to the right is soaring!",
                    "Hold [GLIDE / SPACE] inside the wind shaft to ride the currents up!",
                    "Hawk Peak Summit is straight above through the upper spires!"
                },
                triggerRadius: 80f
            ));

            // Feather 3 on East Sky Ledge
            SpawnGoldenFeather(world, new Vector2(720, -220));

            // =========================================================================
            // REGION 4: HAWK PEAK SUMMIT RIDGE (X: 0 to 900, Y: -1600 to -700)
            // =========================================================================
            // Upper Mountain Ridge Spires
            CreateVectorPlatform(world, new Vector2(140, -650), 280, 24, new Color(150, 175, 205));
            CreateVectorPlatform(world, new Vector2(520, -880), 300, 24, new Color(175, 195, 225));
            CreateVectorPlatform(world, new Vector2(240, -1180), 320, 24, new Color(200, 218, 240));

            // Slingshot Tether Node to Summit Spire
            CreateTetherNode(world, new Vector2(480, -1020));

            // Vertical Updraft Wind Shaft 2 (Summit Ascent)
            CreateUpdraft(world, new Vector2(160, -1350), 120, 540, 720f);

            // Hawk Peak Summit Platform
            CreateVectorPlatform(world, new Vector2(360, -1600), 360, 36, new Color(230, 242, 255));

            // Summit Monument Victory Flag
            var peakFlag = world.CreateEntity();
            world.AddComponent(peakFlag, new PositionComponent(520, -1645));
            world.AddComponent(peakFlag, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(255, 65, 85), new Vector2(24, 48)));

            // Feather 4 near Summit Ridge
            SpawnGoldenFeather(world, new Vector2(300, -1220));
        }

        private static void CreateVectorPlatform(World world, Vector2 pos, int width, int height, Color color)
        {
            var platform = world.CreateEntity();
            world.AddComponent(platform, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(platform, new PlatformComponent(width, height, false));
            world.AddComponent(platform, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(platform, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(width, height)));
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
            world.AddComponent(node, new TetherNodeComponent(radius: 110f, launchForce: 850f));
            world.AddComponent(node, new ShapeComponent(ShapeComponent.ShapeType.Circle, new Color(100, 240, 255), new Vector2(30, 30)));
        }

        private static void CreateGravityCave(World world, Vector2 pos, int width, int height)
        {
            var cave = world.CreateEntity();
            world.AddComponent(cave, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(cave, GravityZoneComponent.CreateInvertedCave(new Rectangle(0, 0, width, height)));
            world.AddComponent(cave, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(160, 80, 240, 90), new Vector2(width, height)));
        }

        private static void CreateResonanceGate(World world, Vector2 pos)
        {
            var gate = world.CreateEntity();
            world.AddComponent(gate, new PositionComponent(pos.X, pos.Y));
            world.AddComponent(gate, new ResonanceGateComponent(triggerRadius: 280f));
            world.AddComponent(gate, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(80, 230, 255, 180), new Vector2(24, 90)));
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
