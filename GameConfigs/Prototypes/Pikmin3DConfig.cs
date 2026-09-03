using System;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Camera3D.Systems;
using ECS_Base.Mechanics.Collision3D.Components;
using ECS_Base.Mechanics.Collision3D.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Movement3D.Systems;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.Pikmin3D.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Rendering3D.Systems;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.GameConfigs.Prototypes
{
    public class Pikmin3DConfig : IGameConfig
    {
        public string Name => "3D Pikmin-Style Action Adventure";

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            var defaultFont = game.Content.Load<SpriteFont>("Default");

            // Register 3D and Pikmin Systems
            systemManager.AddSystem(new PlayerInput3DSystem());
            systemManager.AddSystem(new SquadLeaderSystem());
            systemManager.AddSystem(new MinionAISystem());
            systemManager.AddSystem(new WhistleSystem());
            systemManager.AddSystem(new MinionCombatSystem());
            systemManager.AddSystem(new CarryingSystem());
            systemManager.AddSystem(new NestSystem());
            systemManager.AddSystem(new Collision3DSystem());
            systemManager.AddSystem(new Camera3DSystem(game));
            systemManager.AddSystem(new Pikmin3DHudSystem());
            systemManager.AddSystem(new CozyRenderSystem(game.GraphicsDevice));
            systemManager.AddSystem(new Pikmin3DRenderSystem(game.GraphicsDevice, defaultFont));
            systemManager.AddSystem(new ECS_Base.Mechanics.UI.Systems.UISystem(game.GraphicsDevice, new Microsoft.Xna.Framework.Graphics.SpriteBatch(game.GraphicsDevice), defaultFont));

            // Create Squad Leader (Player)
            var player = world.CreateEntity();
            world.AddComponent(player, new PlayerComponent(moveSpeed: 5.5f, jumpForce: 7.5f));
            world.AddComponent(player, new Transform3DComponent(new Vector3(0f, 0.5f, 0f)));
            world.AddComponent(player, new CharacterController3DComponent(moveSpeed: 5.5f, jumpSpeed: 7.5f, gravity: 18f));
            world.AddComponent(player, new Collider3DComponent(new Vector3(0.5f, 0.5f, 0.5f), isStatic: false));
            world.AddComponent(player, new Primitive3DComponent(Primitive3DType.Cube, new Color(80, 160, 240), new Vector3(1f, 1.1f, 1f)));
            world.AddComponent(player, new SquadLeaderComponent(maxSquadSize: 50));
            world.AddComponent(player, new PlayerHealthComponent(maxHp: 5f));
            world.AddComponent(player, new SquadWhistleComponent(maxRadius: 6f, expansionSpeed: 15f));

            // Create 3D Camera tracking Leader
            var camera = world.CreateEntity();
            var cameraComp = new Camera3DComponent(player.Id, distance: 14f)
            {
                Pitch = -0.6f,
                Yaw = 0f
            };
            world.AddComponent(camera, cameraComp);

            // Create Aim Reticle Marker
            var reticle = world.CreateEntity();
            world.AddComponent(reticle, new Transform3DComponent(new Vector3(0f, 0.25f, 6f)));
            world.AddComponent(reticle, new AimReticle3DComponent(new Vector3(0f, 0.25f, 6f)));

            // Create Terrain Floor & Boundaries
            SpawnTerrain(world);

            // Create Minion Nest (Base / Pod)
            var nest = world.CreateEntity();
            world.AddComponent(nest, new Transform3DComponent(new Vector3(-8f, 1.2f, -8f)));
            world.AddComponent(nest, new Primitive3DComponent(Primitive3DType.Cube, new Color(245, 195, 70), new Vector3(3f, 2.4f, 3f)));
            world.AddComponent(nest, new Collider3DComponent(new Vector3(1.5f, 1.2f, 1.5f), isStatic: true));
            world.AddComponent(nest, new MinionNestComponent(initialStored: 5));

            // Spawn Initial Squad Minions (12 minions across Red, Blue, Yellow, Winged Pink)
            Random random = new Random(42);
            MinionType[] types = { MinionType.Red, MinionType.Blue, MinionType.Yellow, MinionType.Winged };
            for (int i = 0; i < 12; i++)
            {
                float angle = (i / 12f) * MathHelper.TwoPi;
                float dist = 1.2f + (float)random.NextDouble() * 0.8f;
                Vector3 offset = new Vector3(MathF.Cos(angle) * dist, 0f, MathF.Sin(angle) * dist);
                MinionType mType = types[i % 4];

                var minion = world.CreateEntity();
                float heightY = mType == MinionType.Winged ? 1.55f : 0.35f;
                world.AddComponent(minion, new Transform3DComponent(new Vector3(offset.X, heightY, offset.Z)));
                world.AddComponent(minion, new MinionComponent(player.Id, offset, mType));
                world.AddComponent(minion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(mType), new Vector3(0.45f, 0.45f, 0.45f)));
            }

            // Spawn Hostile Creatures (2 "Bulborb" equivalents)
            SpawnHostileCreature(world, new Vector3(10f, 0.6f, 5f), "Bulborb Beast", 12f, 2f, 4);
            SpawnHostileCreature(world, new Vector3(-6f, 0.6f, 12f), "Bulborb Prowler", 16f, 2f, 6);

            // Spawn Environmental Hazard Zones (Fire Geyser & Water Pool)
            SpawnHazardZone(world, HazardType.Fire, new Vector3(-10f, 0.05f, 4f), 3.5f, new Color(255, 80, 40));
            SpawnHazardZone(world, HazardType.Water, new Vector3(8f, 0.05f, -6f), 4.0f, new Color(40, 160, 255));

            // Spawn Breakable Dirt Wall Obstacle
            SpawnBreakableWall(world, new Vector3(0f, 1f, 10f), "Dirt Wall", 25f, new Vector3(4f, 2f, 1f));

            // Spawn Wild Pluckable Sprouts
            SpawnWildSprout(world, new Vector3(-4f, 0.2f, -3f), MinionType.Red);
            SpawnWildSprout(world, new Vector3(3f, 0.2f, 8f), MinionType.Blue);
            SpawnWildSprout(world, new Vector3(12f, 0.2f, -2f), MinionType.Winged);

            // Spawn Loose Carryable Pellets
            SpawnPellet(world, new Vector3(4f, 0.35f, -6f), "Small Pellet", 2, 4, 2, new Color(90, 230, 130));
            SpawnPellet(world, new Vector3(7f, 0.35f, -8f), "Medium Pellet", 3, 6, 3, new Color(110, 210, 250));
            SpawnPellet(world, new Vector3(-4f, 0.35f, 6f), "Large Pellet", 5, 10, 5, new Color(250, 230, 90));

            // Create 2D HUD Text Overlay Marker
            var hudText = world.CreateEntity();
            world.AddComponent(hudText, new UITextComponent(null, "", new Vector2(20, 20))
            {
                Color = new Color(245, 245, 240),
                Scale = 1.0f
            });
            world.AddComponent(hudText, new Pikmin3DHudMarkerComponent());
        }

        private static void SpawnTerrain(World world)
        {
            var floor = world.CreateEntity();
            world.AddComponent(floor, new Transform3DComponent(new Vector3(0f, -0.5f, 0f)));
            world.AddComponent(floor, new Collider3DComponent(new Vector3(30f, 0.5f, 30f), isStatic: true));
            world.AddComponent(floor, new Primitive3DComponent(Primitive3DType.Cube, new Color(75, 140, 85), new Vector3(60f, 1f, 60f)));

            SpawnObstacleBlock(world, new Vector3(6f, 1f, 2f), new Vector3(2.5f, 2f, 2.5f), new Color(130, 115, 100));
            SpawnObstacleBlock(world, new Vector3(-10f, 1.25f, -2f), new Vector3(3f, 2.5f, 3f), new Color(135, 120, 105));
            SpawnObstacleBlock(world, new Vector3(2f, 0.75f, -12f), new Vector3(2f, 1.5f, 2f), new Color(120, 105, 95));
        }

        private static void SpawnObstacleBlock(World world, Vector3 pos, Vector3 size, Color color)
        {
            var block = world.CreateEntity();
            world.AddComponent(block, new Transform3DComponent(pos));
            world.AddComponent(block, new Collider3DComponent(size * 0.5f, isStatic: true));
            world.AddComponent(block, new Primitive3DComponent(Primitive3DType.Cube, color, size));
        }

        private static void SpawnHostileCreature(World world, Vector3 pos, string name, float hp, float dmg, int yieldVal)
        {
            var creature = world.CreateEntity();
            world.AddComponent(creature, new Transform3DComponent(pos));
            world.AddComponent(creature, new Primitive3DComponent(Primitive3DType.Cube, new Color(210, 50, 60), new Vector3(1.6f, 1.2f, 1.6f)));
            world.AddComponent(creature, new Collider3DComponent(new Vector3(0.8f, 0.6f, 0.8f), isStatic: false));
            var comp = new HostileCreatureComponent(name, hp, dmg, yieldVal)
            {
                WanderCenter = pos
            };
            world.AddComponent(creature, comp);
        }

        private static void SpawnHazardZone(World world, HazardType type, Vector3 center, float radius, Color color)
        {
            var zone = world.CreateEntity();
            world.AddComponent(zone, new Transform3DComponent(center));
            world.AddComponent(zone, new HazardZoneComponent(type, radius, center));
            world.AddComponent(zone, new Primitive3DComponent(Primitive3DType.Cube, new Color(color.R, color.G, color.B, (byte)100), new Vector3(radius * 2f, 0.05f, radius * 2f)));
        }

        private static void SpawnBreakableWall(World world, Vector3 pos, string name, float hp, Vector3 size)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new Transform3DComponent(pos));
            world.AddComponent(wall, new BreakableWallComponent(name, hp));
            world.AddComponent(wall, new Collider3DComponent(size * 0.5f, isStatic: true));
            world.AddComponent(wall, new Primitive3DComponent(Primitive3DType.Cube, new Color(175, 135, 95), size));
        }

        private static void SpawnWildSprout(World world, Vector3 pos, MinionType type)
        {
            var sprout = world.CreateEntity();
            world.AddComponent(sprout, new Transform3DComponent(pos));
            world.AddComponent(sprout, new WildSproutComponent(type));
            world.AddComponent(sprout, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(type), new Vector3(0.3f, 0.5f, 0.3f)));
        }

        private static void SpawnPellet(World world, Vector3 pos, string name, int reqMinions, int maxMinions, int yieldVal, Color color)
        {
            var pellet = world.CreateEntity();
            world.AddComponent(pellet, new Transform3DComponent(pos));
            world.AddComponent(pellet, new CarryableComponent(name, reqMinions, maxMinions, yieldVal, new Vector3(1f, 0.7f, 1f), color));
            world.AddComponent(pellet, new Primitive3DComponent(Primitive3DType.Cube, color, new Vector3(1f, 0.7f, 1f)));
        }
    }
}
