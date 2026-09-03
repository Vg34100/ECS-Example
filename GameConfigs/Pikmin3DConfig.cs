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

namespace ECS_Base.GameConfigs
{
    public class Pikmin3DConfig : IGameConfig
    {
        public string Name => "3D Pikmin-Style Action Adventure Playground";

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            // Register 3D, Pikmin & Playground Systems
            systemManager.AddSystem(new PlayerInput3DSystem());
            systemManager.AddSystem(new SquadLeaderSystem());
            systemManager.AddSystem(new MinionAISystem());
            systemManager.AddSystem(new WhistleSystem());
            systemManager.AddSystem(new MinionCombatSystem());
            systemManager.AddSystem(new BossCreatureSystem());
            systemManager.AddSystem(new MinionLevelingSystem());
            systemManager.AddSystem(new PuzzleObstacleSystem());
            systemManager.AddSystem(new CarryingSystem());
            systemManager.AddSystem(new NestSystem());
            systemManager.AddSystem(new Collision3DSystem());
            systemManager.AddSystem(new Camera3DSystem(game));
            systemManager.AddSystem(new Pikmin3DHudSystem());
            systemManager.AddSystem(new CozyRenderSystem(game.GraphicsDevice));
            systemManager.AddSystem(new Pikmin3DRenderSystem(game.GraphicsDevice, game.Content));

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
            var cameraComp = new Camera3DComponent(player.Id, distance: 15f)
            {
                Pitch = -0.6f,
                Yaw = 0f
            };
            world.AddComponent(camera, cameraComp);

            // Create Aim Reticle Marker
            var reticle = world.CreateEntity();
            world.AddComponent(reticle, new Transform3DComponent(new Vector3(0f, 0.25f, 6f)));
            world.AddComponent(reticle, new AimReticle3DComponent(new Vector3(0f, 0.25f, 6f)));

            // Build Playground Terrain Map & Boundaries
            SpawnPlaygroundTerrain(world);

            // Create Nest Base / Pod (Central Hub)
            var nest = world.CreateEntity();
            world.AddComponent(nest, new Transform3DComponent(new Vector3(-4f, 1.2f, -4f)));
            world.AddComponent(nest, new Primitive3DComponent(Primitive3DType.Cube, new Color(245, 195, 70), new Vector3(3f, 2.4f, 3f)));
            world.AddComponent(nest, new Collider3DComponent(new Vector3(1.5f, 1.2f, 1.5f), isStatic: true));
            world.AddComponent(nest, new MinionNestComponent(initialStored: 8, maxCapacity: 50));

            // Spawn Initial Squad Minions (16 minions: Red, Blue, Yellow, Winged)
            Random random = new Random(42);
            MinionType[] types = { MinionType.Red, MinionType.Blue, MinionType.Yellow, MinionType.Winged };
            for (int i = 0; i < 16; i++)
            {
                float angle = (i / 16f) * MathHelper.TwoPi;
                float dist = 1.4f + (float)random.NextDouble() * 1.0f;
                Vector3 offset = new Vector3(MathF.Cos(angle) * dist, 0f, MathF.Sin(angle) * dist);
                MinionType mType = types[i % 4];

                var minion = world.CreateEntity();
                float heightY = mType == MinionType.Winged ? 1.55f : 0.35f;
                world.AddComponent(minion, new Transform3DComponent(new Vector3(offset.X, heightY, offset.Z)));
                world.AddComponent(minion, new MinionComponent(player.Id, offset, mType));
                world.AddComponent(minion, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(mType), new Vector3(0.45f, 0.45f, 0.45f)));
            }

            // =========================================================================
            // SECTOR 1: NECTAR & MINION LEVELING ZONE (NORTH: Z = -18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(0f, 0.5f, -14f), "SECTOR 1: NECTAR & LEVELING ZONE", "Throw minions near Nectar Pool to blossom them into Flower Minions (+50% Speed & Flower Crown)!", Color.Gold);
            var nectarPool = world.CreateEntity();
            world.AddComponent(nectarPool, new Transform3DComponent(new Vector3(0f, 0.05f, -18f)));
            world.AddComponent(nectarPool, new NectarPoolComponent(uses: 12, radius: 3.0f));
            world.AddComponent(nectarPool, new Primitive3DComponent(Primitive3DType.Cube, new Color(255, 215, 0, 160), new Vector3(5f, 0.05f, 5f)));

            // =========================================================================
            // SECTOR 2: BOULDER & BRIDGE PUZZLE ZONE (EAST: X = +18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(14f, 0.5f, 0f), "SECTOR 2: BOULDER & BRIDGE PUZZLE", "Throw/Swarm 6 minions at Boulder to push it! Throw minions at Planks to carry them to Bridge!", Color.SandyBrown);

            var boulder = world.CreateEntity();
            world.AddComponent(boulder, new Transform3DComponent(new Vector3(18f, 1.25f, -3f)));
            world.AddComponent(boulder, new PushableBoulderComponent(requiredPushers: 6, direction: Vector3.Right, distance: 8f));
            world.AddComponent(boulder, new Collider3DComponent(new Vector3(1.25f, 1.25f, 1.25f), isStatic: false));
            world.AddComponent(boulder, new Primitive3DComponent(Primitive3DType.Cube, new Color(130, 110, 95), new Vector3(2.5f, 2.5f, 2.5f)));

            var bridge = world.CreateEntity();
            world.AddComponent(bridge, new Transform3DComponent(new Vector3(18f, 0.2f, 4f)));
            world.AddComponent(bridge, new BridgeConstructionComponent(requiredPlanks: 5, new Vector3(18f, 0.2f, 4f), new Vector3(24f, 0.2f, 4f)));
            world.AddComponent(bridge, new Primitive3DComponent(Primitive3DType.Cube, new Color(160, 120, 80), new Vector3(6f, 0.2f, 2f)));

            // Spawn 5 Carryable Bridge Planks
            for (int i = 0; i < 5; i++)
            {
                var plank = world.CreateEntity();
                Vector3 pPos = new Vector3(14f + (i % 3) * 1.5f, 0.3f, 5f + (i / 3) * 1.5f);
                world.AddComponent(plank, new Transform3DComponent(pPos));
                world.AddComponent(plank, new CarryableComponent("Bridge Plank", 1, 3, 0, new Vector3(1.2f, 0.25f, 0.6f), Color.BurlyWood, isBridgePlank: true, targetBridgeEntityId: bridge.Id));
                world.AddComponent(plank, new Primitive3DComponent(Primitive3DType.Cube, Color.BurlyWood, new Vector3(1.2f, 0.25f, 0.6f)));
            }

            // =========================================================================
            // SECTOR 3: MUSHROOM BOUNCE LEDGE ZONE (SOUTH-EAST: X = +14, Z = +14)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(12f, 0.5f, 12f), "SECTOR 3: MUSHROOM BOUNCE LEDGE", "Lock-On to Mushroom Pad! Launch Yellow Acrobat minions up to retrieve Golden Acorn Treasure!", Color.YellowGreen);

            // Elevated Cliff Ledge Box Wall (Base = Y=0, Size Y=5.0 -> Top Surface at Y=5.0)
            var cliff = world.CreateEntity();
            world.AddComponent(cliff, new Transform3DComponent(new Vector3(18f, 2.5f, 18f)));
            world.AddComponent(cliff, new Collider3DComponent(new Vector3(3.0f, 2.5f, 3.0f), isStatic: true));
            world.AddComponent(cliff, new Primitive3DComponent(Primitive3DType.Cube, new Color(100, 90, 80), new Vector3(6f, 5f, 6f)));

            // Mushroom Spring Launch Pad
            var pad = world.CreateEntity();
            world.AddComponent(pad, new Transform3DComponent(new Vector3(14f, 0.35f, 18f)));
            world.AddComponent(pad, new MushroomBouncePadComponent(new Vector3(18f, 5.5f, 18f), force: 12f));
            world.AddComponent(pad, new Primitive3DComponent(Primitive3DType.Cube, new Color(240, 90, 140), new Vector3(2f, 0.4f, 2f)));

            // Golden Acorn Treasure Resting ON TOP of Cliff Ledge Box Surface (Y = 5.5)
            var cliffTreasure = world.CreateEntity();
            world.AddComponent(cliffTreasure, new Transform3DComponent(new Vector3(18f, 5.5f, 18f)));
            world.AddComponent(cliffTreasure, new Collider3DComponent(new Vector3(0.7f, 0.4f, 0.7f), isStatic: false));
            world.AddComponent(cliffTreasure, new CarryableComponent("Golden Acorn Treasure", 6, 12, 10, new Vector3(1.4f, 0.8f, 1.4f), Color.Goldenrod, isTreasure: true, capacityReward: 25));
            world.AddComponent(cliffTreasure, new Primitive3DComponent(Primitive3DType.Cube, Color.Goldenrod, new Vector3(1.4f, 0.8f, 1.4f)));

            // =========================================================================
            // SECTOR 4: DISBAND & LOCK-ON CAMERA ZONE (SOUTH: Z = +18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(0f, 0.5f, 14f), "SECTOR 4: DISBAND & LOCK-ON TEST", "Press [Tab / DPad Down] to Disband squad! Press [Middle Click / L] to Toggle Lock-On Target!", Color.Cyan);
            SpawnHostileCreature(world, new Vector3(-3f, 0.6f, 18f), "Target Beast Alpha", 15f, 2f, 4);
            SpawnHostileCreature(world, new Vector3(3f, 0.6f, 18f), "Target Beast Beta", 15f, 2f, 4);

            // =========================================================================
            // SECTOR 5: BOSS ARENA ZONE (WEST: X = -18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(-14f, 0.5f, 0f), "SECTOR 5: BOSS ARENA", "Beware! Wollywog Stomper leaps high with hover warning! Snagret Serpent burrows underground!", Color.OrangeRed);

            // Wollywog Jump/Stomp Toad Boss
            var wollywog = world.CreateEntity();
            world.AddComponent(wollywog, new Transform3DComponent(new Vector3(-18f, 0.8f, -4f)));
            world.AddComponent(wollywog, new Primitive3DComponent(Primitive3DType.Cube, new Color(90, 210, 110), new Vector3(2.4f, 1.6f, 2.4f)));
            world.AddComponent(wollywog, new Collider3DComponent(new Vector3(1.2f, 0.8f, 1.2f), isStatic: false));
            world.AddComponent(wollywog, new HostileCreatureComponent("Wollywog Stomper", 35f, 3f, 10, isStomper: true));

            // Burrowing Snagret Serpent Boss
            var snagret = world.CreateEntity();
            world.AddComponent(snagret, new Transform3DComponent(new Vector3(-18f, 0.8f, 4f)));
            world.AddComponent(snagret, new Primitive3DComponent(Primitive3DType.Cube, new Color(180, 70, 220), new Vector3(1.8f, 2.2f, 1.8f)));
            world.AddComponent(snagret, new Collider3DComponent(new Vector3(0.9f, 1.1f, 0.9f), isStatic: false));
            world.AddComponent(snagret, new HostileCreatureComponent("Burrowing Snagret", 30f, 2.5f, 8, isBurrower: true));

            // =========================================================================
            // SECTOR 6: TREASURE & SQUAD CAPACITY UPGRADE (NORTH-WEST: X = -14, Z = -14)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(-12f, 0.5f, -12f), "SECTOR 6: TREASURE & BASE UPGRADE", "Carry Golden Key Treasure (10 Minions) to Nest to EXPAND Squad Cap from 50 -> 100!", Color.Yellow);

            var treasure = world.CreateEntity();
            world.AddComponent(treasure, new Transform3DComponent(new Vector3(-18f, 0.5f, -18f)));
            world.AddComponent(treasure, new CarryableComponent("Golden Key Treasure", 10, 20, 15, new Vector3(1.8f, 1.0f, 1.8f), Color.Gold, isTreasure: true, capacityReward: 50));
            world.AddComponent(treasure, new Primitive3DComponent(Primitive3DType.Cube, Color.Gold, new Vector3(1.8f, 1.0f, 1.8f)));

            // Environmental Hazards (Fire Geyser & Water Pool in hazard corners)
            SpawnHazardZone(world, HazardType.Fire, new Vector3(-10f, 0.05f, 10f), 3.5f, new Color(255, 80, 40));
            SpawnHazardZone(world, HazardType.Water, new Vector3(10f, 0.05f, -10f), 4.0f, new Color(40, 160, 255));

            // Wild Sprouts around Hub
            SpawnWildSprout(world, new Vector3(-6f, 0.2f, 2f), MinionType.Red);
            SpawnWildSprout(world, new Vector3(6f, 0.2f, -2f), MinionType.Blue);
            SpawnWildSprout(world, new Vector3(2f, 0.2f, 6f), MinionType.Yellow);
            SpawnWildSprout(world, new Vector3(-2f, 0.2f, -6f), MinionType.Winged);

            // Create 2D HUD Marker
            var hudText = world.CreateEntity();
            world.AddComponent(hudText, new UITextComponent(null, "", new Vector2(20, 20))
            {
                Color = new Color(245, 245, 240),
                Scale = 1.0f
            });
            world.AddComponent(hudText, new Pikmin3DHudMarkerComponent());
        }

        private static void SpawnPlaygroundTerrain(World world)
        {
            // Large 60x60 Ground Floor
            var floor = world.CreateEntity();
            world.AddComponent(floor, new Transform3DComponent(new Vector3(0f, -0.5f, 0f)));
            world.AddComponent(floor, new Collider3DComponent(new Vector3(30f, 0.5f, 30f), isStatic: true));
            world.AddComponent(floor, new Primitive3DComponent(Primitive3DType.Cube, new Color(75, 140, 85), new Vector3(60f, 1f, 60f)));
        }

        private static void SpawnGuideSign(World world, Vector3 pos, string title, string instructions, Color color)
        {
            var sign = world.CreateEntity();
            world.AddComponent(sign, new Transform3DComponent(pos));
            world.AddComponent(sign, new TestGuideSignComponent(title, instructions, color));
            world.AddComponent(sign, new Primitive3DComponent(Primitive3DType.Cube, color, new Vector3(0.6f, 2.0f, 0.6f)));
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

        private static void SpawnWildSprout(World world, Vector3 pos, MinionType type)
        {
            var sprout = world.CreateEntity();
            world.AddComponent(sprout, new Transform3DComponent(pos));
            world.AddComponent(sprout, new WildSproutComponent(type));
            world.AddComponent(sprout, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(type), new Vector3(0.3f, 0.5f, 0.3f)));
        }
    }
}
