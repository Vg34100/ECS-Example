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
            // Register Systems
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
            world.AddComponent(player, new SquadWhistleComponent(maxRadius: 7.5f, expansionSpeed: 12f));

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

            // =========================================================================
            // (14) SECTOR 0: SAFE HUB & (28) INDIVIDUAL ONION PODS
            // =========================================================================
            // Main Ship Pod (Treasures delivered here!)
            var mainShip = world.CreateEntity();
            world.AddComponent(mainShip, new Transform3DComponent(new Vector3(0f, 1.2f, -8f)));
            world.AddComponent(mainShip, new Primitive3DComponent(Primitive3DType.Cube, Color.Gold, new Vector3(3f, 2.4f, 3f)));
            world.AddComponent(mainShip, new Collider3DComponent(new Vector3(1.5f, 1.2f, 1.5f), isStatic: true));
            world.AddComponent(mainShip, new IndividualOnionPodComponent(MinionType.Red, isMainShip: true, initialStored: 0));
            world.AddComponent(mainShip, new MinionNestComponent(initialStored: 8, maxCapacity: 50));

            // Red Onion Pod
            SpawnOnionPod(world, new Vector3(-6f, 1.2f, -6f), MinionType.Red);
            // Blue Onion Pod
            SpawnOnionPod(world, new Vector3(6f, 1.2f, -6f), MinionType.Blue);
            // Yellow Onion Pod
            SpawnOnionPod(world, new Vector3(6f, 1.2f, 6f), MinionType.Yellow);
            // Winged Onion Pod
            SpawnOnionPod(world, new Vector3(-6f, 1.2f, 6f), MinionType.Winged);

            // Initial Squad Minions (16 minions)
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
            // SECTOR 1: NECTAR & CANDYPOP TRANSMUTATION FLOWERS (NORTH: Z = -18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(0f, 0.5f, -14f), "SECTOR 1: NECTAR & CANDYPOP FLOWERS", "Throw minions into Nectar Pool to blossom Flower stage! Throw into Candypop Flowers to transmute type!", Color.Gold);

            var nectarPool = world.CreateEntity();
            world.AddComponent(nectarPool, new Transform3DComponent(new Vector3(0f, 0.05f, -18f)));
            world.AddComponent(nectarPool, new NectarPoolComponent(uses: 12, radius: 3.0f));
            world.AddComponent(nectarPool, new Primitive3DComponent(Primitive3DType.Cube, new Color(255, 215, 0, 160), new Vector3(5f, 0.05f, 5f)));

            // (29) Candypop Transmutation Flowers
            SpawnCandypopFlower(world, new Vector3(-5f, 0.4f, -18f), MinionType.Yellow);
            SpawnCandypopFlower(world, new Vector3(5f, 0.4f, -18f), MinionType.Blue);

            // =========================================================================
            // SECTOR 2: BOULDER, BRIDGE & (23) SEESAW BALANCE PUZZLE (EAST: X = +18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(14f, 0.5f, 0f), "SECTOR 2: BOULDERS & SEESAW SCALES", "Push Boulder with 6 minions! Throw minions onto Seesaw Scale to balance height for player!", Color.SandyBrown);

            var boulder = world.CreateEntity();
            world.AddComponent(boulder, new Transform3DComponent(new Vector3(18f, 1.25f, -3f)));
            world.AddComponent(boulder, new PushableBoulderComponent(requiredPushers: 6, direction: Vector3.Right, distance: 8f));
            world.AddComponent(boulder, new Collider3DComponent(new Vector3(1.25f, 1.25f, 1.25f), isStatic: false));
            world.AddComponent(boulder, new Primitive3DComponent(Primitive3DType.Cube, new Color(130, 110, 95), new Vector3(2.5f, 2.5f, 2.5f)));

            // (23) Counterweight Seesaw Scale Balance Puzzle
            var seesaw = world.CreateEntity();
            world.AddComponent(seesaw, new Transform3DComponent(new Vector3(18f, 0.2f, 3f)));
            world.AddComponent(seesaw, new CounterweightSeesawComponent());
            world.AddComponent(seesaw, new Primitive3DComponent(Primitive3DType.Cube, Color.Khaki, new Vector3(6f, 0.4f, 2f)));

            var bridge = world.CreateEntity();
            world.AddComponent(bridge, new Transform3DComponent(new Vector3(18f, 0.2f, 8f)));
            world.AddComponent(bridge, new BridgeConstructionComponent(requiredPlanks: 5, new Vector3(18f, 0.2f, 8f), new Vector3(24f, 0.2f, 8f)));
            world.AddComponent(bridge, new Primitive3DComponent(Primitive3DType.Cube, new Color(160, 120, 80), new Vector3(6f, 0.2f, 2f)));

            for (int i = 0; i < 5; i++)
            {
                var plank = world.CreateEntity();
                Vector3 pPos = new Vector3(14f + (i % 3) * 1.5f, 0.3f, 9f + (i / 3) * 1.5f);
                world.AddComponent(plank, new Transform3DComponent(pPos));
                world.AddComponent(plank, new CarryableComponent("Bridge Plank", 1, 3, 0, new Vector3(1.2f, 0.25f, 0.6f), Color.BurlyWood, isBridgePlank: true, targetBridgeEntityId: bridge.Id));
                world.AddComponent(plank, new Primitive3DComponent(Primitive3DType.Cube, Color.BurlyWood, new Vector3(1.2f, 0.25f, 0.6f)));
            }

            // =========================================================================
            // SECTOR 3: (24) STEAM GEYSER & MUSHROOM BOUNCE LEDGE (SOUTH-EAST: X = +18, Z = +18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(12f, 0.5f, 12f), "SECTOR 3: STEAM GEYSER & CLIFF LEDGE", "Step on Steam Geyser Vent to launch Leader & Squad up to high cliff top surface!", Color.YellowGreen);

            var cliff = world.CreateEntity();
            world.AddComponent(cliff, new Transform3DComponent(new Vector3(18f, 2.5f, 18f)));
            world.AddComponent(cliff, new Collider3DComponent(new Vector3(3.0f, 2.5f, 3.0f), isStatic: true));
            world.AddComponent(cliff, new Primitive3DComponent(Primitive3DType.Cube, new Color(100, 90, 80), new Vector3(6f, 5f, 6f)));

            // (24) Steam Geyser / Updraft Vent (launches leader & all Pikmin!)
            var vent = world.CreateEntity();
            world.AddComponent(vent, new Transform3DComponent(new Vector3(14f, 0.35f, 18f)));
            world.AddComponent(vent, new AirUpdraftVentComponent(new Vector3(18f, 5.5f, 18f), force: 15f));
            world.AddComponent(vent, new Primitive3DComponent(Primitive3DType.Cube, Color.Cyan, new Vector3(2f, 0.4f, 2f)));

            var cliffTreasure = world.CreateEntity();
            world.AddComponent(cliffTreasure, new Transform3DComponent(new Vector3(18f, 5.5f, 18f)));
            world.AddComponent(cliffTreasure, new Collider3DComponent(new Vector3(0.7f, 0.4f, 0.7f), isStatic: false));
            world.AddComponent(cliffTreasure, new CarryableComponent("Golden Acorn Treasure", 6, 12, 10, new Vector3(1.4f, 0.8f, 1.4f), Color.Goldenrod, isTreasure: true, capacityReward: 25));
            world.AddComponent(cliffTreasure, new Primitive3DComponent(Primitive3DType.Cube, Color.Goldenrod, new Vector3(1.4f, 0.8f, 1.4f)));

            // =========================================================================
            // SECTOR 4: (25) ELECTRIC CIRCUIT WIRE PUZZLE & LOCK-ON (SOUTH: Z = +18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(0f, 0.5f, 14f), "SECTOR 4: ELECTRIC CIRCUIT & LOCK-ON", "Throw 4 Yellow Pikmin at Electric Wire Circuit to conduct power! Press R / Tab to cycle lock-on targets!", Color.Cyan);

            var circuit = world.CreateEntity();
            world.AddComponent(circuit, new Transform3DComponent(new Vector3(0f, 0.3f, 18f)));
            world.AddComponent(circuit, new ElectricCircuitComponent(requiredPikmin: 4));
            world.AddComponent(circuit, new Primitive3DComponent(Primitive3DType.Cube, Color.Yellow, new Vector3(3f, 0.3f, 3f)));

            SpawnHostileCreature(world, new Vector3(-4f, 0.6f, 22f), "Target Beast Alpha", 15f, 2f, 4);
            SpawnHostileCreature(world, new Vector3(4f, 0.6f, 22f), "Target Beast Beta", 15f, 2f, 4);

            // =========================================================================
            // (14) SECTOR 5: BOSS ARENA ZONE (FAR WEST: X = -28, Z = -28)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(-18f, 0.5f, -18f), "SECTOR 5: FAR BOSS ARENA", "Wollywog Stomper & Snagret Serpent pushed far back so Sector 0 spawn remains completely safe!", Color.OrangeRed);

            var wollywog = world.CreateEntity();
            world.AddComponent(wollywog, new Transform3DComponent(new Vector3(-28f, 0.8f, -28f)));
            world.AddComponent(wollywog, new Primitive3DComponent(Primitive3DType.Cube, new Color(90, 210, 110), new Vector3(2.4f, 1.6f, 2.4f)));
            world.AddComponent(wollywog, new Collider3DComponent(new Vector3(1.2f, 0.8f, 1.2f), isStatic: false));
            world.AddComponent(wollywog, new HostileCreatureComponent("Wollywog Stomper", 35f, 3f, 10, isStomper: true));

            var snagret = world.CreateEntity();
            world.AddComponent(snagret, new Transform3DComponent(new Vector3(-28f, 0.8f, -20f)));
            world.AddComponent(snagret, new Primitive3DComponent(Primitive3DType.Cube, new Color(180, 70, 220), new Vector3(1.8f, 2.2f, 1.8f)));
            world.AddComponent(snagret, new Collider3DComponent(new Vector3(0.9f, 1.1f, 0.9f), isStatic: false));
            world.AddComponent(snagret, new HostileCreatureComponent("Burrowing Snagret", 30f, 2.5f, 8, isBurrower: true));

            // =========================================================================
            // SECTOR 6: (26) BURIED DIRT MOUND & (27) PELLET POSIES (NORTH-WEST: X = -18, Z = -18)
            // =========================================================================
            SpawnGuideSign(world, new Vector3(-12f, 0.5f, -12f), "SECTOR 6: BURIED MOUNDS & PELLET POSIES", "Throw Pikmin at Dirt Mound to dig up buried treasure! Hit Pellet Posies to harvest seeds!", Color.Yellow);

            // (26) Buried Dirt Mound
            var mound = world.CreateEntity();
            world.AddComponent(mound, new Transform3DComponent(new Vector3(-18f, 0.3f, -18f)));
            world.AddComponent(mound, new BuriedMoundComponent("Golden Key Treasure", maxProgress: 8f));
            world.AddComponent(mound, new Primitive3DComponent(Primitive3DType.Cube, Color.SaddleBrown, new Vector3(2.5f, 0.5f, 2.5f)));

            // (27) Pellet Posies ($1$, $5$, $10$ Pellets)
            SpawnPelletPosy(world, new Vector3(-14f, 0.4f, -14f), 5, MinionType.Red);
            SpawnPelletPosy(world, new Vector3(-14f, 0.4f, -22f), 10, MinionType.Blue);

            // Environmental Hazards
            SpawnHazardZone(world, HazardType.Fire, new Vector3(-10f, 0.05f, 10f), 3.5f, new Color(255, 80, 40));
            SpawnHazardZone(world, HazardType.Water, new Vector3(10f, 0.05f, -10f), 4.0f, new Color(40, 160, 255));

            // Wild Sprouts around Hub
            SpawnWildSprout(world, new Vector3(-3f, 0.2f, 2f), MinionType.Red);
            SpawnWildSprout(world, new Vector3(3f, 0.2f, -2f), MinionType.Blue);
            SpawnWildSprout(world, new Vector3(2f, 0.2f, 3f), MinionType.Yellow);
            SpawnWildSprout(world, new Vector3(-2f, 0.2f, -3f), MinionType.Winged);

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
            var floor = world.CreateEntity();
            world.AddComponent(floor, new Transform3DComponent(new Vector3(0f, -0.5f, 0f)));
            world.AddComponent(floor, new Collider3DComponent(new Vector3(40f, 0.5f, 40f), isStatic: true));
            world.AddComponent(floor, new Primitive3DComponent(Primitive3DType.Cube, new Color(75, 140, 85), new Vector3(80f, 1f, 80f)));
        }

        private static void SpawnOnionPod(World world, Vector3 pos, MinionType type)
        {
            var pod = world.CreateEntity();
            world.AddComponent(pod, new Transform3DComponent(pos));
            world.AddComponent(pod, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(type), new Vector3(2.2f, 2.0f, 2.2f)));
            world.AddComponent(pod, new Collider3DComponent(new Vector3(1.1f, 1.0f, 1.1f), isStatic: true));
            world.AddComponent(pod, new IndividualOnionPodComponent(type, isMainShip: false, initialStored: 8));
        }

        private static void SpawnCandypopFlower(World world, Vector3 pos, MinionType type)
        {
            var flower = world.CreateEntity();
            world.AddComponent(flower, new Transform3DComponent(pos));
            world.AddComponent(flower, new CandypopFlowerComponent(type));
            world.AddComponent(flower, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(type), new Vector3(1.8f, 0.6f, 1.8f)));
        }

        private static void SpawnPelletPosy(World world, Vector3 pos, int value, MinionType type)
        {
            var posy = world.CreateEntity();
            world.AddComponent(posy, new Transform3DComponent(pos));
            world.AddComponent(posy, new PelletPosyComponent(value, type));
            world.AddComponent(posy, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(type), new Vector3(1.2f, 1.4f, 1.2f)));

            // Also spawn initial pellet payload item nearby
            var pellet = world.CreateEntity();
            world.AddComponent(pellet, new Transform3DComponent(pos + new Vector3(1.2f, 0.3f, 0f)));
            world.AddComponent(pellet, new CarryableComponent($"{value}-Pellet ({type})", 1, value * 2, value, new Vector3(1.0f, 0.3f, 1.0f), MinionComponent.GetColor(type), primaryType: type));
            world.AddComponent(pellet, new Primitive3DComponent(Primitive3DType.Cube, MinionComponent.GetColor(type), new Vector3(1.0f, 0.3f, 1.0f)));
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
