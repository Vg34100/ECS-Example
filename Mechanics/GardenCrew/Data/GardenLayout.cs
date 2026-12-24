using System;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Components;
using ECS_Base.Mechanics.DayCycle.Components;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.Movement3D.Components;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Squad.Components;
using ECS_Base.Mechanics.Squad.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Terrain3D.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// Builds the open garden for one day from the save: terrain (<see cref="GardenMap"/>), camp, the lawn, the ditch and
    /// its twig bridge, the hill and the pond, the rockery terraces, the shed on its base, with walls, gates, lanterns,
    /// loot, treasures, creatures, wild helpers and the keeper's squad. Positions are meters (X east, Z south, camp at the
    /// origin); everything is placed on the terrain.
    /// </summary>
    public static partial class GardenLayout
    {
        public static readonly Color GrassColor = new Color(96, 158, 84);
        public static readonly Color HedgeColor = new Color(58, 112, 64);
        public static readonly Color FenceColor = new Color(150, 116, 82);
        public static readonly Color StoneColor = new Color(128, 124, 120);
        public static readonly Color WaterColor = new Color(70, 140, 205);
        public static readonly Color CrackColor = new Color(160, 128, 104);

        public sealed class Built
        {
            public Entity Keeper;
            public Entity Camera;
            public Entity Nest;
            public Entity Bridge;
            public TerrainHeightField Terrain;
        }

        /// <summary>The terrain of the world being built (positions below are placed on it).</summary>
        [ThreadStatic] private static TerrainHeightField _terrain;

        private static float G(float x, float z) => _terrain?.HeightAt(x, z) ?? 0f;
        /// <summary>Ground height for pieces placed at run time too (hatching cocoons, dropped loot).</summary>
        private static float GW(World world, float x, float z) => (_terrain ?? TerrainGround.For(world))?.HeightAt(x, z) ?? 0f;
        private static Vector3 On(float x, float z, float above = 0f) => new Vector3(x, G(x, z) + above, z);

        public static Built Build(World world, GardenProgress progress, float dayLength)
        {
            var b = new Built();
            b.Terrain = GardenMap.BuildTerrain(progress);
            TerrainGround.Attach(world, b.Terrain);
            _terrain = b.Terrain;
            try
            {
                var env = new Render3DEnvironmentComponent
                {
                    SkyColor = new Color(150, 206, 236),
                    SunColor = new Color(255, 244, 222),
                    FillColor = new Color(110, 126, 150),
                    AmbientColor = new Color(118, 124, 136),
                    SunDirection = new Vector3(-.45f, -1f, -.35f),
                    FogColor = new Color(186, 214, 230),
                    FogStart = 45f,
                    FogEnd = 135f,
                };
                world.AddComponent(world.CreateEntity(), env);
                world.AddComponent(world.CreateEntity(), new DayClockComponent(progress.Day, dayLength, Math.Min(GardenRules.DuskSeconds, dayLength * .25f)));

                BuildAreas(world);
                BuildCamp(world, b);
                BuildKeeper(world, b, progress);
                BuildLawn(world, b, progress);
                BuildSouth(world, b, progress);
                BuildRockery(world, progress, b);
                BuildShed(world, progress, b);
                BuildLandmarks(world, progress, b);
                BuildBoundary(world);
            }
            finally { _terrain = null; }
            return b;
        }

        // ------------------------------------------------------------------ camp + keeper

        private static void BuildCamp(World world, Built b)
        {
            var nest = world.CreateEntity();
            world.AddComponent(nest, new Transform3DComponent(On(GardenRules.NestPosition.X, GardenRules.NestPosition.Z)));
            world.AddComponent(nest, new NestComponent());
            world.AddComponent(nest, new SquadDestinationComponent(GardenRules.NestDeliveryRadius));
            world.AddComponent(nest, new GroundBlockerComponent(new Vector2(GardenRules.NestPosition.X, GardenRules.NestPosition.Z), new Vector2(.9f, .9f)));
            b.Nest = nest;

            var dial = world.CreateEntity();
            world.AddComponent(dial, new Transform3DComponent(On(4.5f, 2f)));
            world.AddComponent(dial, new SundialComponent());
            world.AddComponent(dial, new GroundBlockerComponent(new Vector2(4.5f, 2f), new Vector2(.8f, .8f)));
        }

        private static void BuildKeeper(World world, Built b, GardenProgress progress)
        {
            var k = world.CreateEntity();
            var start = On(GardenRules.KeeperStart.X, GardenRules.KeeperStart.Z, .5f);
            world.AddComponent(k, new PlayerComponent(moveSpeed: GardenRules.KeeperSpeed, jumpForce: 0f));
            world.AddComponent(k, new Transform3DComponent(start));
            world.AddComponent(k, new CharacterController3DComponent(moveSpeed: GardenRules.KeeperSpeed, jumpSpeed: 0f, gravity: 18f)
            {
                Acceleration = 40f,
                TurnSpeed = 14f,
                HalfExtents = new Vector3(.35f, .5f, .35f),
            });
            world.AddComponent(k, new KeeperComponent());
            world.AddComponent(k, new StatsComponent(GardenRules.KeeperHealth));
            world.AddComponent(k, new GroundBodyComponent(.38f));
            world.AddComponent(k, new CreaturePreyComponent(swallowable: false, radius: .4f));
            var leader = SquadLeaderComponent.Create(GardenRules.MaxFollowers, GardenRules.ThrowRange);
            leader.WhistleMaxRadius = GardenRules.WhistleRadius;
            leader.Cursor = On(GardenRules.KeeperStart.X, GardenRules.KeeperStart.Z - 4f);
            world.AddComponent(k, leader);
            b.Keeper = k;

            var cam = world.CreateEntity();
            world.AddComponent(cam, new Camera3DComponent(k.Id, GardenRules.CameraZoomMid)
            {
                Yaw = 0f,
                Pitch = GardenRules.CameraPitchMid,
                TargetOffset = new Vector3(0f, .8f, 0f),
                PullInNearWalls = false,
                MinPitch = -1.3f,
                MaxPitch = -.2f,
                FieldOfView = MathHelper.ToRadians(GardenRules.CameraFov),
                NearPlane = .2f,
                FarPlane = 260f,
                FollowSharpness = GardenRules.CameraFollow,
            });
            world.AddComponent(cam, GardenRules.CameraRig());
            b.Camera = cam;

            // The squad the keeper ended the last day with.
            int slot = 0;
            for (int kind = 0; kind < GardenKinds.Count; kind++)
                for (int i = 0; i < progress.Squad[kind]; i++)
                {
                    Vector2 s = SquadRules.Sunflower(slot++, .45f);
                    SpawnHelper(world, k.Id, (HelperKind)kind, start + new Vector3(s.X, 0f, 1.6f + s.Y), SquadState.Following);
                }
        }

        public static Entity SpawnHelper(World world, int keeperId, HelperKind kind, Vector3 position, SquadState state)
        {
            var recipe = GardenKinds.Of(kind);
            var e = SquadRules.SpawnMember(world, keeperId, (int)kind, recipe.Abilities, position, state);
            world.AddComponent(e, new CreaturePreyComponent(swallowable: !recipe.Abilities.Can(SquadAbility.Heavy), radius: recipe.Abilities.Radius));
            if (recipe.Ranged.HasValue) world.AddComponent(e, recipe.Ranged.Value);
            return e;
        }

        // ------------------------------------------------------------------ areas

        private static void BuildAreas(World world)
        {
            foreach (var r in GardenMap.Regions)
            {
                var e = world.CreateEntity();
                world.AddComponent(e, new AreaComponent { Area = r.Area, Min = r.Min, Max = r.Max });
            }
        }

        // ------------------------------------------------------------------ the lawn (north of the ditch)

        private static void BuildLawn(World world, Built b, GardenProgress p)
        {
            // Wild carrier cocoons by camp on the first day.
            if (!p.IsUnlocked(HelperKind.Carrier))
                foreach (var (x, z) in new[] { (-2.2f, 7.5f), (0f, 8.4f), (2.2f, 7.5f), (-1.1f, 9.8f), (1.2f, 10f) })
                    Cocoon(world, HelperKind.Carrier, On(x, z), wild: true);

            BuildBridge(world, b, p);

            // Garden clutter (blockers to walk round).
            Wall(world, new Vector2(11f, 12f), new Vector2(1.6f, 1.6f), 1.6f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(-12f, 6f), new Vector2(1.6f, 1.6f), 2.6f, SceneryLook.Pot, new Color(196, 110, 72));
            Wall(world, new Vector2(-26f, 16f), new Vector2(2f, 5f), 2.2f, SceneryLook.Hedge, HedgeColor);
            Wall(world, new Vector2(12f, 22f), new Vector2(4f, 1.2f), 2f, SceneryLook.Hedge, HedgeColor);
            Wall(world, new Vector2(-40f, -8f), new Vector2(1.4f, 1.4f), 1.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(-58f, 14f), new Vector2(1.8f, 1.8f), 2.8f, SceneryLook.Pot, new Color(186, 104, 70));

            // Food.
            foreach (var (x, z) in new[] { (-6f, 12f), (5f, 14f), (-10f, 20f), (14f, 17f), (-3f, 23f), (8f, 21f), (-32f, 2f), (-44f, 12f), (-52f, -4f), (-20f, -12f), (12f, -12f) })
                Loot(world, b, On(x, z), LootShape.Seed, 2, 1f);
            foreach (var (x, z) in new[] { (-16f, 13f), (16f, 24f), (-38f, 20f), (-58f, -24f) })
                Loot(world, b, On(x, z), LootShape.Berry, 4, 2f);
            Loot(world, b, On(-47f, 6f), LootShape.Acorn, 10, 4f);
            Loot(world, b, On(-56f, -46f), LootShape.Acorn, 10, 4f);

            Creature(world, p, CreatureKind.Mite, new Vector3(9f, 0f, 16f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-13f, 0f, 24f));
            Creature(world, p, CreatureKind.SnapBulb, new Vector3(-20f, 0f, 20f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-40f, 0f, 8f));
            Creature(world, p, CreatureKind.SnapBulb, new Vector3(-52f, 0f, -40f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-30f, 0f, -22f));

            foreach (var t in GardenTreasures.All) if (t.Area == GardenArea.Lawn) Treasure(world, b, p, t);
        }

        private static void BuildBridge(World world, Built b, GardenProgress p)
        {
            var site = world.CreateEntity();
            world.AddComponent(site, new Transform3DComponent(On(GardenMap.BridgeSite.X, GardenMap.BridgeSite.Z)));
            var work = WorkSiteComponent.Create(WorkSiteType.Build, SquadAbility.Carry, 1.8f, 3f);
            bool built = p.Has(GardenFlag.BridgeBuilt);
            if (built) { work.Work = 3f; work.Done = true; }
            world.AddComponent(site, work);
            world.AddComponent(site, new SquadDestinationComponent(1.8f));
            world.AddComponent(site, new BridgeComponent { GapBlockerId = -1, Span = new Vector3(GardenMap.BridgeMax.X - GardenMap.BridgeMin.X, .25f, GardenMap.BridgeMax.Y - GardenMap.BridgeMin.Y) });
            b.Bridge = site;
            if (built) return;
            foreach (var (x, z) in new[] { (-8f, 16f), (7f, 19f), (-15f, 26f) })
            {
                var twig = world.CreateEntity();
                world.AddComponent(twig, new Transform3DComponent(On(x, z, .15f)));
                world.AddComponent(twig, new CarryableComponent(weight: 2f, maxCarriers: 6, destinationId: site.Id, radius: .9f, baseSpeed: 1.7f) { RestHeight = .15f, CarryHeight = .5f });
                world.AddComponent(twig, new LootComponent(0, LootShape.Twig));
            }
        }

        // ------------------------------------------------------------------ south of the ditch: the hill and the pond

        private static void BuildSouth(World world, Built b, GardenProgress p)
        {
            Wall(world, new Vector2(-10f, 66f), new Vector2(1.6f, 1.4f), 1.6f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(6f, 56f), new Vector2(4f, 1.2f), 2f, SceneryLook.Hedge, HedgeColor);
            Wall(world, new Vector2(-50f, 70f), new Vector2(1.8f, 1.8f), 2f, SceneryLook.Rock, StoneColor);

            foreach (var (x, z) in new[] { (-6f, 44f), (6f, 48f), (-20f, 60f), (-28f, 48f), (-44f, 64f), (14f, 70f), (30f, 44f), (54f, 44f), (60f, 68f) })
                Loot(world, b, On(x, z), LootShape.Seed, 2, 1f);
            foreach (var (x, z) in new[] { (-30f, 66f), (24f, 70f), (-2f, 72f), (58f, 52f) })
                Loot(world, b, On(x, z), LootShape.Berry, 4, 2f);
            Loot(world, b, On(-48f, 52f), LootShape.Acorn, 10, 4f);

            Creature(world, p, CreatureKind.Mite, new Vector3(-4f, 0f, 50f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-24f, 0f, 54f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-40f, 0f, 60f));
            Creature(world, p, CreatureKind.SpitGrub, new Vector3(26f, 0f, 48f));
            Creature(world, p, CreatureKind.SnapBulb, new Vector3(54f, 0f, 66f));
            Creature(world, p, CreatureKind.ShellBeetle, new Vector3(10f, 0f, 66f));

            foreach (var t in GardenTreasures.All)
                if (t.Area == GardenArea.Hill || t.Area == GardenArea.Pond || t.Area == GardenArea.Ditch) Treasure(world, b, p, t);
        }

        // ------------------------------------------------------------------ rockery

        private static void BuildRockery(World world, GardenProgress p, Built b)
        {
            float fx = GardenMap.RockeryFenceX;
            // West fence (camp side) with the plate gate and the cracked shortcut, from the north edge to the ditch.
            Wall(world, new Vector2(fx, -39.5f), new Vector2(.75f, 36.5f), 2.4f, SceneryLook.Fence, FenceColor);
            Wall(world, new Vector2(fx, 7.5f), new Vector2(.75f, 4.5f), 2.4f, SceneryLook.Fence, FenceColor);
            Wall(world, new Vector2(fx, 23.5f), new Vector2(.75f, 7.5f), 2.4f, SceneryLook.Fence, FenceColor);
            PlateGate(world, GardenMap.RockeryGate, new Vector2(.9f, 3f), On(GardenMap.RockeryGatePlate.X, GardenMap.RockeryGatePlate.Z), 10f);
            BreakWall(world, p, GardenFlag.RockGateCrackBroken, GardenMap.RockeryCrack, new Vector2(.9f, 2f), 12f);

            // Button nook on the top terrace (cracked wall on its north side).
            Wall(world, new Vector2(67.5f, -31f), new Vector2(.75f, 5f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(78.5f, -31f), new Vector2(.75f, 5f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(73f, -25.5f), new Vector2(6.25f, .75f), 2.4f, SceneryLook.Rock, StoneColor);
            BreakWall(world, p, GardenFlag.NookWallBroken, new Vector2(73f, -36.6f), new Vector2(6f, .8f), 15f);

            // Dial piece pen on the middle terrace, with its own plate gate.
            Wall(world, new Vector2(66f, 3f), new Vector2(.75f, 2f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(66f, 12f), new Vector2(.75f, 2f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(72.5f, 1.2f), new Vector2(7f, .75f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(72.5f, 13.6f), new Vector2(7f, .75f), 2.4f, SceneryLook.Rock, StoneColor);
            PlateGate(world, new Vector2(66f, 7.5f), new Vector2(.9f, 2.6f), On(57f, 9f), 6f);

            // Boulders for cover.
            Wall(world, new Vector2(27f, 10f), new Vector2(1.6f, 1.4f), 1.6f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(38f, -14f), new Vector2(1.8f, 2.4f), 1.8f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(52f, -50f), new Vector2(1.6f, 1.6f), 1.6f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(70f, -60f), new Vector2(2.2f, 1.8f), 2f, SceneryLook.Rock, StoneColor);

            if (!p.IsUnlocked(HelperKind.Golem))
                foreach (var (x, z) in new[] { (26f, -2f), (27.5f, .8f), (25.5f, 2.4f) })
                    Cocoon(world, HelperKind.Golem, On(x, z), wild: true);

            foreach (var (x, z) in new[] { (26f, -24f), (34f, 18f), (50f, -6f), (42f, -58f), (58f, -44f) })
                Loot(world, b, On(x, z), LootShape.Berry, 4, 2f);
            Loot(world, b, On(36f, -62f), LootShape.Acorn, 10, 4f);
            Loot(world, b, On(74f, -66f), LootShape.Acorn, 10, 4f);

            Creature(world, p, CreatureKind.ShellBeetle, new Vector3(36f, 0f, 2f));
            Creature(world, p, CreatureKind.SpitGrub, new Vector3(56f, 0f, -36f));
            Creature(world, p, CreatureKind.Mite, new Vector3(33f, 0f, -50f));
            Creature(world, p, CreatureKind.ShellBeetle, new Vector3(72f, 0f, -52f));
            Creature(world, p, CreatureKind.Mite, new Vector3(26f, 0f, -40f));

            foreach (var t in GardenTreasures.All) if (t.Area == GardenArea.Rockery) Treasure(world, b, p, t);
        }

        // ------------------------------------------------------------------ shed

        private static void BuildShed(World world, GardenProgress p, Built b)
        {
            var wood = new Color(118, 96, 84);
            var min = GardenMap.ShedMin; var max = GardenMap.ShedMax;
            float front = max.Y - .6f, back = min.Y + .6f;
            Wall(world, new Vector2((min.X + -3f) / 2f, front), new Vector2((-3f - min.X) / 2f, .6f), 3.4f, SceneryLook.Shed, wood);
            Wall(world, new Vector2((3f + max.X) / 2f, front), new Vector2((max.X - 3f) / 2f, .6f), 3.4f, SceneryLook.Shed, wood);
            Wall(world, new Vector2((min.X + max.X) / 2f, back), new Vector2((max.X - min.X) / 2f, .6f), 3.4f, SceneryLook.Shed, wood);
            Wall(world, new Vector2(min.X + .6f, (min.Y + max.Y) / 2f), new Vector2(.6f, (max.Y - min.Y) / 2f), 3.4f, SceneryLook.Shed, wood);
            Wall(world, new Vector2(max.X - .6f, (min.Y + max.Y) / 2f), new Vector2(.6f, (max.Y - min.Y) / 2f), 3.4f, SceneryLook.Shed, wood);
            BreakWall(world, p, GardenFlag.ShedWallBroken, new Vector2(0f, front), new Vector2(3f, .7f), 30f);

            var dark = world.CreateEntity();
            world.AddComponent(dark, new DarkZoneComponent { Min = min + new Vector2(1.2f, 1.2f), Max = new Vector2(max.X - 1.2f, front - .7f) });
            var sky = world.CreateEntity();
            world.AddComponent(sky, new Transform3DComponent(On(8f, -64f)));
            world.AddComponent(sky, new LightPoolComponent { Radius = 7.5f });

            if (!p.IsUnlocked(HelperKind.Fairy))
                foreach (var (x, z) in new[] { (-2.2f, -35f), (0f, -36.2f), (2.2f, -35f) })
                    Cocoon(world, HelperKind.Fairy, On(x, z), wild: true);

            Lantern(world, p, GardenFlag.Lantern0, On(0f, -40f));
            Lantern(world, p, GardenFlag.Lantern1, On(-8f, -50f));
            Lantern(world, p, GardenFlag.Lantern2, On(-16f, -60f));
            Lantern(world, p, GardenFlag.Lantern3, On(-30f, -68f));
            Lantern(world, p, GardenFlag.Lantern4, On(9f, -46f));

            // Dial room behind a cracked wall (west end).
            var inner = new Color(96, 82, 76);
            Wall(world, new Vector2(-30.5f, -57.5f), new Vector2(7f, .6f), 3.4f, SceneryLook.Shed, inner);
            Wall(world, new Vector2(-24f, -60f), new Vector2(.6f, 2.5f), 3.4f, SceneryLook.Shed, inner);
            BreakWall(world, p, GardenFlag.DialRoomWallBroken, new Vector2(-24f, -65f), new Vector2(.7f, 2.5f), 20f);
            Wall(world, new Vector2(-24f, -70.5f), new Vector2(.6f, 3f), 3.4f, SceneryLook.Shed, inner);

            // Crates.
            var crate = new Color(140, 112, 80);
            Wall(world, new Vector2(-14f, -40f), new Vector2(2.2f, 2.2f), 2.4f, SceneryLook.Crate, crate);
            Wall(world, new Vector2(12f, -56f), new Vector2(2f, 1.6f), 2f, SceneryLook.Crate, crate);
            Wall(world, new Vector2(-2f, -54f), new Vector2(1.6f, 1.6f), 2f, SceneryLook.Crate, crate);
            Wall(world, new Vector2(-30f, -44f), new Vector2(1.8f, 1.8f), 2.2f, SceneryLook.Crate, crate);

            foreach (var (x, z) in new[] { (-5f, -34f), (5f, -34.5f), (-8f, -44f), (2f, -62f), (-22f, -50f), (12f, -38f) })
                Loot(world, b, On(x, z), LootShape.Seed, 2, 1f);
            Loot(world, b, On(-30f, -38f), LootShape.Berry, 4, 2f);
            // Glow spores (fairy loot): just inside the door by the fairy buds, so the first fairies have something to carry.
            foreach (var (x, z) in GardenMap.ShedSpores)
                AiryLoot(world, b, On(x, z), LootShape.Spore, 2, 1f);

            Creature(world, p, CreatureKind.GloomMoth, new Vector3(-6f, 0f, -45f));
            Creature(world, p, CreatureKind.GloomMoth, new Vector3(4f, 0f, -56f));
            Creature(world, p, CreatureKind.GloomMoth, new Vector3(-15f, 0f, -52f));
            if (!p.Has(GardenFlag.BossDefeated)) Creature(world, p, CreatureKind.Ironhorn, new Vector3(8f, 0f, -64f));

            foreach (var t in GardenTreasures.All) if (t.Area == GardenArea.Shed && !t.FromBoss) Treasure(world, b, p, t);
            // The boss's piece lies where it fell when the boss was beaten on an earlier day but not brought home.
            var bossPiece = GardenTreasures.All[8];
            if (p.Has(GardenFlag.BossDefeated)) Treasure(world, b, p, bossPiece);
        }

        /// <summary>The garden fence round the whole yard (looks only: the navigation bounds keep everyone inside).</summary>
        private static void BuildBoundary(World world)
        {
            var min = GardenRules.BoundsMin;
            var max = GardenRules.BoundsMax;
            float w = max.X - min.X, d = max.Y - min.Y;
            Scenery(world, new Vector3((min.X + max.X) / 2f, 0f, min.Y - .4f), new Vector3(w + 2f, 3.6f, .5f), SceneryLook.Boundary, FenceColor);
            Scenery(world, new Vector3((min.X + max.X) / 2f, 0f, max.Y + .4f), new Vector3(w + 2f, 3.6f, .5f), SceneryLook.Boundary, FenceColor);
            Scenery(world, new Vector3(min.X - .4f, 0f, (min.Y + max.Y) / 2f), new Vector3(.5f, 3.6f, d + 2f), SceneryLook.Boundary, FenceColor);
            Scenery(world, new Vector3(max.X + .4f, 0f, (min.Y + max.Y) / 2f), new Vector3(.5f, 3.6f, d + 2f), SceneryLook.Boundary, FenceColor);
        }

        // ------------------------------------------------------------------ pieces

        public static Entity Cocoon(World world, HelperKind kind, Vector3 position, bool wild)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new Transform3DComponent(new Vector3(position.X, GW(world, position.X, position.Z), position.Z)));
            world.AddComponent(e, new CocoonComponent(kind, wild));
            return e;
        }

        public static Entity Loot(World world, Built b, Vector3 position, LootShape shape, int value, float weight)
        {
            var e = world.CreateEntity();
            float radius = shape switch { LootShape.Seed => .35f, LootShape.Berry => .5f, LootShape.Acorn => .75f, LootShape.Pollen => .3f, LootShape.Spore => .35f, _ => .55f };
            world.AddComponent(e, new Transform3DComponent(new Vector3(position.X, GW(world, position.X, position.Z) + radius * .6f, position.Z)));
            world.AddComponent(e, new CarryableComponent(weight, Math.Max(2, (int)weight * 2), b.Nest.Id, radius, 1.8f));
            world.AddComponent(e, new LootComponent(value, shape));
            return e;
        }

        /// <summary>Light loot only fliers lift (pollen, glow spores): leaf fairies carry it home and it hatches fairies.</summary>
        public static Entity AiryLoot(World world, Built b, Vector3 position, LootShape shape, int value, float weight)
        {
            var e = Loot(world, b, position, shape, value, weight);
            var c = world.GetComponent<CarryableComponent>(e);
            c.Requires = SquadAbility.Fly;
            c.CarryHeight = 1.05f;
            c.MaxCarriers = Math.Max(2, (int)weight * 2);
            world.AddComponent(e, c);
            return e;
        }

        /// <summary>Loot placed while playing (dug up, dropped): finds the nest itself.</summary>
        public static Entity SpawnLoot(World world, Vector3 position, LootShape shape, int value, float weight)
        {
            Entity nest = null;
            foreach (var n in world.Query<NestComponent>()) { nest = n; break; }
            if (nest == null) return null;
            var e = Loot(world, new Built { Nest = nest }, position, shape, value, weight);
            if (shape == LootShape.Pollen || shape == LootShape.Spore)
            {
                var c = world.GetComponent<CarryableComponent>(e);
                c.Requires = SquadAbility.Fly;
                c.CarryHeight = 1.05f;
                world.AddComponent(e, c);
            }
            return e;
        }

        /// <summary>A treasure placed while playing (dug up): finds the nest itself.</summary>
        public static Entity SpawnTreasure(World world, GardenProgress p, TreasureDef t, Vector3 at)
        {
            Entity nest = null;
            foreach (var n in world.Query<NestComponent>()) { nest = n; break; }
            if (nest == null || p.HasTreasure(t.Id)) return null;
            var e = Treasure(world, new Built { Nest = nest }, p, t);
            var tt = world.GetComponent<Transform3DComponent>(e);
            tt.Position = new Vector3(at.X, GW(world, at.X, at.Z) + .4f, at.Z);
            world.AddComponent(e, tt);
            return e;
        }

        public static Entity Treasure(World world, Built b, GardenProgress p, TreasureDef t)
        {
            if (p.HasTreasure(t.Id)) return null;
            var e = world.CreateEntity();
            float radius = t.IsDialPiece ? 1f : .6f;
            world.AddComponent(e, new Transform3DComponent(new Vector3(t.Position.X, GW(world, t.Position.X, t.Position.Z) + radius * .5f, t.Position.Z)));
            world.AddComponent(e, new CarryableComponent(t.Weight, t.MaxCarriers, b.Nest.Id, radius, 1.4f) { RestHeight = radius * .35f });
            world.AddComponent(e, new TreasureComponent(t.Id));
            return e;
        }

        private static void Creature(World world, GardenProgress p, CreatureKind kind, Vector3 position) =>
            GardenCreatures.Spawn(world, kind, position);

        private static Entity Wall(World world, Vector2 center, Vector2 half, float height, SceneryLook look, Color color)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new GroundBlockerComponent(center, half));
            world.AddComponent(e, new Transform3DComponent(new Vector3(center.X, BaseHeight(center, half), center.Y)));
            world.AddComponent(e, new SceneryComponent { Look = look, Size = new Vector3(half.X * 2f, height, half.Y * 2f), Color = color });
            return e;
        }

        /// <summary>Lowest ground under a footprint (walls stand on it and reach down to it).</summary>
        private static float BaseHeight(Vector2 center, Vector2 half)
        {
            if (_terrain == null) return 0f;
            float h = float.MaxValue;
            for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                    h = MathF.Min(h, G(center.X - half.X + half.X * i / 2f, center.Y - half.Y + half.Y * j / 2f));
            return h;
        }

        private static void Scenery(World world, Vector3 center, Vector3 size, SceneryLook look, Color color)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new Transform3DComponent(new Vector3(center.X, center.Y + G(center.X, center.Z), center.Z)));
            world.AddComponent(e, new SceneryComponent { Look = look, Size = size, Color = color });
        }

        private static void BreakWall(World world, GardenProgress p, GardenFlag flag, Vector2 center, Vector2 half, float work)
        {
            var e = world.CreateEntity();
            bool broken = p.Has(flag);
            world.AddComponent(e, new Transform3DComponent(new Vector3(center.X, BaseHeight(center, half), center.Y)));
            world.AddComponent(e, new GroundBlockerComponent(center, half, active: !broken));
            var site = WorkSiteComponent.Create(WorkSiteType.Break, SquadAbility.Break, MathF.Max(half.X, half.Y) + .5f, work, maxWorkers: 10);
            if (broken) { site.Work = work; site.Done = true; }
            world.AddComponent(e, site);
            world.AddComponent(e, new BreakWallComponent(flag, new Vector3(half.X * 2f, 2.2f, half.Y * 2f)));
        }

        /// <summary>A puddle across a way: blocks walking until cotton helpers soak it up.</summary>
        public static Entity Puddle(World world, GardenProgress p, GardenFlag flag, Vector3 at, float radius, float work = 8f)
        {
            var e = world.CreateEntity();
            bool dry = p.Has(flag);
            world.AddComponent(e, new Transform3DComponent(new Vector3(at.X, GW(world, at.X, at.Z), at.Z)));
            world.AddComponent(e, new GroundBlockerComponent(new Vector2(at.X, at.Z), new Vector2(radius * .8f, radius * .8f), active: !dry));
            var site = WorkSiteComponent.Create(WorkSiteType.Break, SquadAbility.Soak, radius + .3f, work, maxWorkers: 8);
            if (dry) { site.Work = work; site.Done = true; }
            world.AddComponent(e, site);
            world.AddComponent(e, new PuddleComponent(radius, flag));
            return e;
        }

        /// <summary>A buried spot: leaf scouts dig it up (a treasure, or food of <paramref name="lootValue"/>).</summary>
        public static Entity Buried(World world, GardenProgress p, GardenFlag flag, Vector3 at, int treasureId, int lootValue, float work = 6f)
        {
            if (p.Has(flag)) return null;
            var e = world.CreateEntity();
            world.AddComponent(e, new Transform3DComponent(new Vector3(at.X, GW(world, at.X, at.Z), at.Z)));
            world.AddComponent(e, WorkSiteComponent.Create(WorkSiteType.Break, SquadAbility.Dig, .9f, work, maxWorkers: 4));
            world.AddComponent(e, new BuriedComponent { TreasureId = treasureId, LootValue = lootValue, Flag = flag });
            return e;
        }

        /// <summary>A cracked wall (lab / landmarks): golems break it.</summary>
        public static Entity CrackedWall(World world, GardenProgress p, GardenFlag flag, Vector2 center, Vector2 half, float work)
        {
            BreakWall(world, p, flag, center, half, work);
            Entity last = null;
            foreach (var e in world.Query<BreakWallComponent>()) last = e;
            return last;
        }

        private static void PlateGate(World world, Vector2 gateCenter, Vector2 half, Vector3 plateAt, float weight)
        {
            var plate = world.CreateEntity();
            world.AddComponent(plate, new Transform3DComponent(plateAt));
            world.AddComponent(plate, WorkSiteComponent.Create(WorkSiteType.Press, SquadAbility.Press, 1.7f, weight, maxWorkers: 20));
            var gate = world.CreateEntity();
            world.AddComponent(gate, new Transform3DComponent(new Vector3(gateCenter.X, BaseHeight(gateCenter, half), gateCenter.Y)));
            world.AddComponent(gate, new GroundBlockerComponent(gateCenter, half));
            world.AddComponent(gate, new PlateGateComponent { PlateId = plate.Id, Size = new Vector3(half.X * 2f, 2.6f, half.Y * 2f) });
        }

        private static void Lantern(World world, GardenProgress p, GardenFlag flag, Vector3 at)
        {
            var e = world.CreateEntity();
            bool lit = p.Has(flag);
            world.AddComponent(e, new Transform3DComponent(at));
            var site = WorkSiteComponent.Create(WorkSiteType.Light, SquadAbility.Light, .7f, GardenRules.LanternWork, maxWorkers: 4);
            if (lit) { site.Work = site.WorkNeeded; site.Done = true; }
            world.AddComponent(e, site);
            world.AddComponent(e, new LanternComponent { Flag = flag, Lit = lit, Glow = lit ? 1f : 0f });
            world.AddComponent(e, new GroundBlockerComponent(new Vector2(at.X, at.Z), new Vector2(.3f, .3f)));
        }
    }
}
