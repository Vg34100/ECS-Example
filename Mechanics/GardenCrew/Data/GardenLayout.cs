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
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// Builds the garden for one day from the save: camp, the three gardens with their walls, gates, bridge and
    /// lanterns, loot, treasures, creatures, wild helpers and the keeper's squad. All positions are meters on the ground
    /// (X right, Z toward the camera at the start; the camp is at the origin, the lawn south, the rockery east, the shed north).
    /// </summary>
    public static class GardenLayout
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
        }

        public static Built Build(World world, GardenProgress progress, float dayLength)
        {
            var b = new Built();
            var env = new Render3DEnvironmentComponent
            {
                SkyColor = new Color(150, 206, 236),
                SunColor = new Color(255, 244, 222),
                FillColor = new Color(110, 126, 150),
                AmbientColor = new Color(118, 124, 136),
                SunDirection = new Vector3(-.45f, -1f, -.35f),
                FogColor = new Color(170, 212, 232),
                FogStart = 34f,
                FogEnd = 95f,
            };
            world.AddComponent(world.CreateEntity(), env);
            world.AddComponent(world.CreateEntity(), new DayClockComponent(progress.Day, dayLength, Math.Min(GardenRules.DuskSeconds, dayLength * .25f)));

            BuildAreas(world);
            BuildCamp(world, b);
            BuildKeeper(world, b, progress);
            BuildLawn(world, b, progress);
            BuildRockery(world, progress, b);
            BuildShed(world, progress, b);
            BuildBoundary(world);
            return b;
        }

        // ------------------------------------------------------------------ camp + keeper

        private static void BuildCamp(World world, Built b)
        {
            var nest = world.CreateEntity();
            world.AddComponent(nest, new Transform3DComponent(GardenRules.NestPosition));
            world.AddComponent(nest, new NestComponent());
            world.AddComponent(nest, new SquadDestinationComponent(GardenRules.NestDeliveryRadius));
            world.AddComponent(nest, new GroundBlockerComponent(new Vector2(GardenRules.NestPosition.X, GardenRules.NestPosition.Z), new Vector2(.9f, .9f)));
            b.Nest = nest;

            var dial = world.CreateEntity();
            world.AddComponent(dial, new Transform3DComponent(new Vector3(4.5f, 0f, 2f)));
            world.AddComponent(dial, new SundialComponent());
            world.AddComponent(dial, new GroundBlockerComponent(new Vector2(4.5f, 2f), new Vector2(.8f, .8f)));

            Scenery(world, new Vector3(0f, 0f, 0f), new Vector3(GardenRules.CampRadius * 2f, .02f, GardenRules.CampRadius * 2f), SceneryLook.Patch, new Color(176, 154, 112));
        }

        private static void BuildKeeper(World world, Built b, GardenProgress progress)
        {
            var k = world.CreateEntity();
            world.AddComponent(k, new PlayerComponent(moveSpeed: GardenRules.KeeperSpeed, jumpForce: 0f));
            world.AddComponent(k, new Transform3DComponent(GardenRules.KeeperStart + new Vector3(0f, .5f, 0f)));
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
            leader.Cursor = GardenRules.KeeperStart + new Vector3(0f, 0f, -4f);
            world.AddComponent(k, leader);
            b.Keeper = k;

            var cam = world.CreateEntity();
            world.AddComponent(cam, new Camera3DComponent(k.Id, GardenRules.CameraDistance)
            {
                Yaw = 0f,
                Pitch = GardenRules.CameraPitch,
                TargetOffset = new Vector3(0f, .6f, 0f),
                PullInNearWalls = false,
                MinPitch = -1.15f,
                MaxPitch = -.45f,
                FieldOfView = MathHelper.ToRadians(42f),
                FarPlane = 160f,
                FollowSharpness = 5f,
            });
            b.Camera = cam;

            // The squad the keeper ended the last day with.
            int slot = 0;
            for (int kind = 0; kind < GardenKinds.Count; kind++)
                for (int i = 0; i < progress.Squad[kind]; i++)
                {
                    Vector2 s = SquadRules.Sunflower(slot++, .45f);
                    SpawnHelper(world, k.Id, (HelperKind)kind, GardenRules.KeeperStart + new Vector3(s.X, 0f, 1.6f + s.Y), SquadState.Following);
                }
        }

        public static Entity SpawnHelper(World world, int keeperId, HelperKind kind, Vector3 position, SquadState state)
        {
            var recipe = GardenKinds.Of(kind);
            var e = SquadRules.SpawnMember(world, keeperId, (int)kind, recipe.Abilities, position, state);
            world.AddComponent(e, new CreaturePreyComponent(swallowable: !recipe.Abilities.Can(SquadAbility.Heavy), radius: recipe.Abilities.Radius));
            return e;
        }

        // ------------------------------------------------------------------ areas

        private static void BuildAreas(World world)
        {
            Area(world, GardenArea.Camp, new Vector2(-12f, -11f), new Vector2(19f, 9f));
            Area(world, GardenArea.Lawn, new Vector2(-34f, 9f), new Vector2(58f, 52f));
            Area(world, GardenArea.Rockery, new Vector2(19f, -30f), new Vector2(58f, 30f));
            Area(world, GardenArea.Shed, new Vector2(-34f, -56f), new Vector2(19f, -11f));
            Scenery(world, new Vector3(38.5f, 0f, 0f), new Vector3(39f, .02f, 60f), SceneryLook.Patch, new Color(150, 146, 120));
            Scenery(world, new Vector3(-7.5f, 0f, -33.5f), new Vector3(53f, .02f, 45f), SceneryLook.Patch, new Color(92, 104, 82));
            Scenery(world, new Vector3(0f, 0f, 18f), new Vector3(3.2f, .02f, 24f), SceneryLook.Path, new Color(190, 170, 128));
            Scenery(world, new Vector3(9f, 0f, 0f), new Vector3(16f, .02f, 3f), SceneryLook.Path, new Color(190, 170, 128));
            Scenery(world, new Vector3(0f, 0f, -16f), new Vector3(3f, .02f, 10f), SceneryLook.Path, new Color(150, 140, 110));
        }

        private static void Area(World world, GardenArea area, Vector2 min, Vector2 max)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new AreaComponent { Area = area, Min = min, Max = max });
        }

        // ------------------------------------------------------------------ lawn

        private static void BuildLawn(World world, Built b, GardenProgress p)
        {
            // Wild carrier cocoons by camp on the first day.
            if (!p.IsUnlocked(HelperKind.Carrier))
                foreach (var pos in new[] { new Vector3(-2.2f, 0f, 7f), new Vector3(0f, 0f, 7.8f), new Vector3(2.2f, 0f, 7f), new Vector3(-1.1f, 0f, 9.2f), new Vector3(1.2f, 0f, 9.4f) })
                    Cocoon(world, HelperKind.Carrier, pos, wild: true);

            // Stream with the bridge gap.
            Wall(world, new Vector2(-18.25f, 31f), new Vector2(15.75f, 1.1f), .1f, SceneryLook.Water, WaterColor);
            Wall(world, new Vector2(30.25f, 31f), new Vector2(27.75f, 1.1f), .1f, SceneryLook.Water, WaterColor);
            BuildBridge(world, b, p);

            // Garden clutter (blockers to walk round).
            Wall(world, new Vector2(10f, 9f), new Vector2(1.6f, 1.6f), 1.6f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(-10f, 4f), new Vector2(1.5f, 1.5f), 2.2f, SceneryLook.Pot, new Color(196, 110, 72));
            Wall(world, new Vector2(-24f, 12f), new Vector2(2f, 5f), 2.2f, SceneryLook.Hedge, HedgeColor);
            Wall(world, new Vector2(12f, 26f), new Vector2(4f, 1.2f), 2f, SceneryLook.Hedge, HedgeColor);
            Wall(world, new Vector2(-14f, 39f), new Vector2(1.4f, 1.4f), 1.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(4f, 47f), new Vector2(5f, 1.2f), 2f, SceneryLook.Hedge, HedgeColor);

            // Food.
            foreach (var (x, z) in new[] { (-6f, 11f), (5f, 13f), (-10f, 19f), (13f, 17f), (-3f, 23f), (8f, 21f), (4f, 37f), (-11f, 42f), (16f, 46f), (25f, 40f) })
                Loot(world, b, new Vector3(x, 0f, z), LootShape.Seed, 2, 1f);
            foreach (var (x, z) in new[] { (-15f, 13f), (15f, 22f), (22f, 36f), (-20f, 46f) })
                Loot(world, b, new Vector3(x, 0f, z), LootShape.Berry, 4, 2f);
            Loot(world, b, new Vector3(-21f, 0f, 27f), LootShape.Acorn, 10, 4f);

            Creature(world, p, CreatureKind.Mite, new Vector3(9f, 0f, 15f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-12f, 0f, 24f));
            Creature(world, p, CreatureKind.SnapBulb, new Vector3(-18f, 0f, 19f));
            Creature(world, p, CreatureKind.Mite, new Vector3(6f, 0f, 41f));
            Creature(world, p, CreatureKind.Mite, new Vector3(-3f, 0f, 45f));
            Creature(world, p, CreatureKind.SpitGrub, new Vector3(30f, 0f, 44f));

            foreach (var t in GardenTreasures.All) if (t.Area == GardenArea.Lawn) Treasure(world, b, p, t);
        }

        private static void BuildBridge(World world, Built b, GardenProgress p)
        {
            var site = world.CreateEntity();
            world.AddComponent(site, new Transform3DComponent(new Vector3(0f, 0f, 28.4f)));
            var work = WorkSiteComponent.Create(WorkSiteType.Build, SquadAbility.Carry, 1.8f, 3f);
            bool built = p.Has(GardenFlag.BridgeBuilt);
            if (built) { work.Work = 3f; work.Done = true; }
            world.AddComponent(site, work);
            world.AddComponent(site, new SquadDestinationComponent(1.8f));
            var gap = world.CreateEntity();
            world.AddComponent(gap, new GroundBlockerComponent(new Vector2(0f, 31f), new Vector2(2.5f, 1.1f), active: !built));
            world.AddComponent(gap, new Transform3DComponent(new Vector3(0f, 0f, 31f)));
            world.AddComponent(gap, new SceneryComponent { Look = SceneryLook.Water, Size = new Vector3(5f, .1f, 2.2f), Color = WaterColor });
            world.AddComponent(site, new BridgeComponent { GapBlockerId = gap.Id, Span = new Vector3(4.6f, .25f, 3.4f) });
            b.Bridge = site;
            if (built) return;
            foreach (var (x, z) in new[] { (-8f, 16f), (7f, 19f), (-14f, 25f) })
            {
                var twig = world.CreateEntity();
                world.AddComponent(twig, new Transform3DComponent(new Vector3(x, .15f, z)));
                world.AddComponent(twig, new CarryableComponent(weight: 2f, maxCarriers: 6, destinationId: site.Id, radius: .9f, baseSpeed: 1.7f) { RestHeight = .15f, CarryHeight = .5f });
                world.AddComponent(twig, new LootComponent(0, LootShape.Twig));
            }
        }

        // ------------------------------------------------------------------ rockery

        private static void BuildRockery(World world, GardenProgress p, Built b)
        {
            // West fence with the plate gate and a cracked shortcut.
            Wall(world, new Vector2(19f, -29.5f), new Vector2(.75f, 26.5f), 2.4f, SceneryLook.Fence, FenceColor);
            Wall(world, new Vector2(19f, 7.5f), new Vector2(.75f, 4.5f), 2.4f, SceneryLook.Fence, FenceColor);
            Wall(world, new Vector2(19f, 23.5f), new Vector2(.75f, 7.5f), 2.4f, SceneryLook.Fence, FenceColor);
            PlateGate(world, new Vector2(19f, 0f), new Vector2(.9f, 3f), new Vector3(13f, 0f, 4.5f), 10f);
            BreakWall(world, p, GardenFlag.RockGateCrackBroken, new Vector2(19f, 14f), new Vector2(.9f, 2f), 12f);
            Wall(world, new Vector2(38.5f, -30f), new Vector2(19.5f, .75f), 2.4f, SceneryLook.Hedge, HedgeColor);

            // Button nook (cracked wall).
            Wall(world, new Vector2(46f, -24f), new Vector2(.75f, 6f), 2.4f, SceneryLook.Rock, StoneColor);
            BreakWall(world, p, GardenFlag.NookWallBroken, new Vector2(52f, -18f), new Vector2(6f, .8f), 15f);

            // Dial piece pen with its own plate gate.
            Wall(world, new Vector2(44f, 13.5f), new Vector2(.75f, 3.5f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(44f, 26.5f), new Vector2(.75f, 3.5f), 2.4f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(51f, 10f), new Vector2(7f, .75f), 2.4f, SceneryLook.Rock, StoneColor);
            PlateGate(world, new Vector2(44f, 20f), new Vector2(.9f, 3f), new Vector3(38f, 0f, 14f), 6f);

            // Boulders for cover.
            Wall(world, new Vector2(30f, 8f), new Vector2(2f, 1.6f), 1.8f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(38f, -12f), new Vector2(1.8f, 2.4f), 1.8f, SceneryLook.Rock, StoneColor);
            Wall(world, new Vector2(28f, -22f), new Vector2(1.4f, 1.4f), 1.4f, SceneryLook.Rock, StoneColor);

            if (!p.IsUnlocked(HelperKind.Golem))
                foreach (var pos in new[] { new Vector3(24f, 0f, -2f), new Vector3(25.5f, 0f, .8f), new Vector3(23.5f, 0f, 2.4f) })
                    Cocoon(world, HelperKind.Golem, pos, wild: true);

            foreach (var (x, z) in new[] { (27f, -8f), (34f, 22f), (50f, -6f), (26f, 16f) })
                Loot(world, b, new Vector3(x, 0f, z), LootShape.Berry, 4, 2f);
            Loot(world, b, new Vector3(40f, 0f, 24f), LootShape.Acorn, 10, 4f);

            Creature(world, p, CreatureKind.ShellBeetle, new Vector3(36f, 0f, 2f));
            Creature(world, p, CreatureKind.SpitGrub, new Vector3(50f, 0f, -2f));
            Creature(world, p, CreatureKind.Mite, new Vector3(31f, 0f, -18f));
            Creature(world, p, CreatureKind.ShellBeetle, new Vector3(48f, 0f, 24f));

            foreach (var t in GardenTreasures.All) if (t.Area == GardenArea.Rockery) Treasure(world, b, p, t);
        }

        // ------------------------------------------------------------------ shed

        private static void BuildShed(World world, GardenProgress p, Built b)
        {
            Wall(world, new Vector2(-18.5f, -11f), new Vector2(15.5f, .75f), 3f, SceneryLook.Shed, new Color(118, 96, 84));
            Wall(world, new Vector2(11f, -11f), new Vector2(8f, .75f), 3f, SceneryLook.Shed, new Color(118, 96, 84));
            BreakWall(world, p, GardenFlag.ShedWallBroken, new Vector2(0f, -11f), new Vector2(3f, .9f), 30f);

            var dark = world.CreateEntity();
            world.AddComponent(dark, new DarkZoneComponent { Min = new Vector2(-34f, -56f), Max = new Vector2(19f, -17f) });
            var sky = world.CreateEntity();
            world.AddComponent(sky, new Transform3DComponent(new Vector3(9f, 0f, -49f)));
            world.AddComponent(sky, new LightPoolComponent { Radius = 7.5f });

            if (!p.IsUnlocked(HelperKind.Fairy))
                foreach (var pos in new[] { new Vector3(-2.2f, 0f, -14.5f), new Vector3(0f, 0f, -15.6f), new Vector3(2.2f, 0f, -14.5f) })
                    Cocoon(world, HelperKind.Fairy, pos, wild: true);

            Lantern(world, p, GardenFlag.Lantern0, new Vector3(0f, 0f, -22f));
            Lantern(world, p, GardenFlag.Lantern1, new Vector3(-6f, 0f, -33f));
            Lantern(world, p, GardenFlag.Lantern2, new Vector3(-13f, 0f, -43f));
            Lantern(world, p, GardenFlag.Lantern3, new Vector3(-27f, 0f, -50f));
            Lantern(world, p, GardenFlag.Lantern4, new Vector3(8f, 0f, -29f));

            // Dial room behind a cracked wall.
            Wall(world, new Vector2(-27f, -38f), new Vector2(7f, .75f), 3f, SceneryLook.Shed, new Color(96, 82, 76));
            Wall(world, new Vector2(-20f, -40.5f), new Vector2(.75f, 2.5f), 3f, SceneryLook.Shed, new Color(96, 82, 76));
            BreakWall(world, p, GardenFlag.DialRoomWallBroken, new Vector2(-20f, -45.5f), new Vector2(.9f, 2.5f), 20f);
            Wall(world, new Vector2(-20f, -52f), new Vector2(.75f, 4f), 3f, SceneryLook.Shed, new Color(96, 82, 76));

            // Crates.
            Wall(world, new Vector2(-14f, -24f), new Vector2(2.2f, 2.2f), 2.4f, SceneryLook.Shed, new Color(140, 112, 80));
            Wall(world, new Vector2(12f, -40f), new Vector2(2f, 1.6f), 2f, SceneryLook.Shed, new Color(140, 112, 80));
            Wall(world, new Vector2(-2f, -38f), new Vector2(1.6f, 1.6f), 2f, SceneryLook.Shed, new Color(140, 112, 80));

            foreach (var (x, z) in new[] { (-5f, -14f), (5f, -14.5f), (-8f, -28f), (2f, -45f) })
                Loot(world, b, new Vector3(x, 0f, z), LootShape.Seed, 2, 1f);
            Loot(world, b, new Vector3(-26f, 0f, -26f), LootShape.Berry, 4, 2f);

            Creature(world, p, CreatureKind.GloomMoth, new Vector3(-6f, 0f, -27f));
            Creature(world, p, CreatureKind.GloomMoth, new Vector3(4f, 0f, -39f));
            Creature(world, p, CreatureKind.GloomMoth, new Vector3(-15f, 0f, -34f));
            if (!p.Has(GardenFlag.BossDefeated)) Creature(world, p, CreatureKind.Ironhorn, new Vector3(9f, 0f, -49f));

            foreach (var t in GardenTreasures.All) if (t.Area == GardenArea.Shed && !t.FromBoss) Treasure(world, b, p, t);
            // The boss's piece lies where it fell when the boss was beaten on an earlier day but not brought home.
            var bossPiece = GardenTreasures.All[8];
            if (p.Has(GardenFlag.BossDefeated)) Treasure(world, b, p, bossPiece);
        }

        private static void BuildBoundary(World world)
        {
            var min = GardenRules.BoundsMin;
            var max = GardenRules.BoundsMax;
            float w = max.X - min.X, d = max.Y - min.Y;
            Scenery(world, new Vector3((min.X + max.X) / 2f, 1.2f, min.Y - .8f), new Vector3(w + 3f, 2.4f, 1.6f), SceneryLook.Hedge, HedgeColor);
            Scenery(world, new Vector3((min.X + max.X) / 2f, 1.2f, max.Y + .8f), new Vector3(w + 3f, 2.4f, 1.6f), SceneryLook.Hedge, HedgeColor);
            Scenery(world, new Vector3(min.X - .8f, 1.2f, (min.Y + max.Y) / 2f), new Vector3(1.6f, 2.4f, d), SceneryLook.Hedge, HedgeColor);
            Scenery(world, new Vector3(max.X + .8f, 1.2f, (min.Y + max.Y) / 2f), new Vector3(1.6f, 2.4f, d), SceneryLook.Hedge, HedgeColor);
        }

        // ------------------------------------------------------------------ pieces

        public static Entity Cocoon(World world, HelperKind kind, Vector3 position, bool wild)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new Transform3DComponent(new Vector3(position.X, 0f, position.Z)));
            world.AddComponent(e, new CocoonComponent(kind, wild));
            return e;
        }

        public static Entity Loot(World world, Built b, Vector3 position, LootShape shape, int value, float weight)
        {
            var e = world.CreateEntity();
            float radius = shape switch { LootShape.Seed => .35f, LootShape.Berry => .5f, LootShape.Acorn => .75f, _ => .55f };
            world.AddComponent(e, new Transform3DComponent(new Vector3(position.X, radius * .6f, position.Z)));
            world.AddComponent(e, new CarryableComponent(weight, Math.Max(2, (int)weight * 2), b.Nest.Id, radius, 1.8f));
            world.AddComponent(e, new LootComponent(value, shape));
            return e;
        }

        public static Entity Treasure(World world, Built b, GardenProgress p, TreasureDef t)
        {
            if (p.HasTreasure(t.Id)) return null;
            var e = world.CreateEntity();
            float radius = t.IsDialPiece ? 1f : .6f;
            world.AddComponent(e, new Transform3DComponent(new Vector3(t.Position.X, radius * .5f, t.Position.Z)));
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
            world.AddComponent(e, new Transform3DComponent(new Vector3(center.X, 0f, center.Y)));
            world.AddComponent(e, new SceneryComponent { Look = look, Size = new Vector3(half.X * 2f, height, half.Y * 2f), Color = color });
            return e;
        }

        private static void Scenery(World world, Vector3 center, Vector3 size, SceneryLook look, Color color)
        {
            var e = world.CreateEntity();
            world.AddComponent(e, new Transform3DComponent(center));
            world.AddComponent(e, new SceneryComponent { Look = look, Size = size, Color = color });
        }

        private static void BreakWall(World world, GardenProgress p, GardenFlag flag, Vector2 center, Vector2 half, float work)
        {
            var e = world.CreateEntity();
            bool broken = p.Has(flag);
            world.AddComponent(e, new Transform3DComponent(new Vector3(center.X, 0f, center.Y)));
            world.AddComponent(e, new GroundBlockerComponent(center, half, active: !broken));
            var site = WorkSiteComponent.Create(WorkSiteType.Break, SquadAbility.Break, MathF.Max(half.X, half.Y) + .5f, work, maxWorkers: 10);
            if (broken) { site.Work = work; site.Done = true; }
            world.AddComponent(e, site);
            world.AddComponent(e, new BreakWallComponent(flag, new Vector3(half.X * 2f, 2.2f, half.Y * 2f)));
        }

        private static void PlateGate(World world, Vector2 gateCenter, Vector2 half, Vector3 plateAt, float weight)
        {
            var plate = world.CreateEntity();
            world.AddComponent(plate, new Transform3DComponent(plateAt));
            world.AddComponent(plate, WorkSiteComponent.Create(WorkSiteType.Press, SquadAbility.Press, 1.7f, weight, maxWorkers: 20));
            var gate = world.CreateEntity();
            world.AddComponent(gate, new Transform3DComponent(new Vector3(gateCenter.X, 0f, gateCenter.Y)));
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
