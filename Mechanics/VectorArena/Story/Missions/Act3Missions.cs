using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Missions
{
    /// <summary>Act III helpers: Arcade bosses placed in Story sectors, and spawning inside a rectangle.</summary>
    public static class Act3Kit
    {
        /// <summary>Spawns an Arcade boss whose patterns stay inside <paramref name="area"/>, centred on <paramref name="center"/>.</summary>
        public static Entity SpawnBoss(World world, ArenaBossKind kind, Rectangle area, Vector2 center, bool hard)
        {
            var before = new HashSet<int>(world.Query<ArenaBossComponent>().Select(e => e.Id));
            ArenaBossSystem.SpawnBoss(world, area, kind, hard);
            var boss = world.Query<ArenaBossComponent>().Where(e => !before.Contains(e.Id) && world.GetComponent<ArenaBossComponent>(e).Kind == kind).OrderByDescending(e => e.Id).FirstOrDefault();
            if (boss == null) return null;
            if (world.TryGetComponent<PositionComponent>(boss, out var position) && world.TryGetComponent<ColliderComponent>(boss, out var collider))
            {
                position.Value = center - new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f;
                world.AddComponent(boss, position);
            }
            ArenaBossFactory.SpawnTelegraph(world, center, 90f, .8f);
            return boss;
        }

        /// <summary>The living boss of a kind (null once it is dead or gone).</summary>
        public static Entity LivingBoss(World world, ArenaBossKind kind)
        {
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent>())
            {
                if (world.GetComponent<ArenaBossComponent>(boss).Kind != kind) continue;
                var stats = world.GetComponent<StatsComponent>(boss);
                if (!stats.IsDead && stats.Health > 0f) return boss;
            }
            return null;
        }

        public static float HealthFraction(World world, Entity entity) =>
            entity != null && world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 0f;

        /// <summary>Spawns an enemy at a safe point (away from the player) inside <paramref name="area"/>.</summary>
        public static Entity SpawnInside(World world, Rectangle area, ArenaEnemyRole role) =>
            ArenaRunSystem.SpawnEnemy(world, area, role, StoryKit.PlayerCenter(world));

        public static int LivingEnemies(World world, ArenaEnemyRole role)
        {
            int count = 0;
            foreach (var e in world.Query<ArenaEnemyComponent, StatsComponent>())
                if (world.GetComponent<ArenaEnemyComponent>(e).Role == role && !world.GetComponent<StatsComponent>(e).IsDead && !world.HasComponent<ArenaChorusFragmentComponent>(e)) count++;
            return count;
        }

        public static void AddWaypoint(World world, Vector2 center, bool genuine, Color color)
        {
            var marker = world.CreateEntity();
            world.AddComponent(marker, new ArenaStoryObstacleComponent());
            world.AddComponent(marker, new PositionComponent(center.X, center.Y));
            world.AddComponent(marker, new StoryWaypointComponent(110f, genuine, color));
        }

        /// <summary>Marks waypoints the player is inside as reached.</summary>
        public static void UpdateWaypoints(World world)
        {
            Vector2 player = StoryKit.PlayerCenter(world);
            foreach (var e in world.Query<StoryWaypointComponent, PositionComponent>().ToList())
            {
                var waypoint = world.GetComponent<StoryWaypointComponent>(e);
                if (waypoint.Reached || Vector2.Distance(player, world.GetComponent<PositionComponent>(e).Value) > waypoint.Radius) continue;
                waypoint.Reached = true;
                world.AddComponent(e, waypoint);
            }
        }

        public static void Rename(World world, Entity boss, string name)
        {
            if (boss == null || !world.TryGetComponent<BossPresentationComponent>(boss, out var presentation)) return;
            presentation.Name = name;
            world.AddComponent(boss, presentation);
        }
    }

    /// <summary>
    /// M11 FALSE SIGNAL. Two voices that both sound like NOVA point at two corridors. The left one (the false voice) is an
    /// ambush: the False Mind splits into more clones and Hunters wait at the mouth. Either way the False Mind fight happens
    /// in the north chamber; then the true exit opens. The corridor entered first decides the route (story.Route:
    /// <see cref="TrueRoute"/> / <see cref="FalseRoute"/>), so route-filtered radio follows it.
    /// Radio ids: true-route, false-route, ambush, mind, mind-down.
    /// </summary>
    public sealed class FalseSignalMission : StoryMissionScript
    {
        public const int TrueRoute = 0, FalseRoute = 1;
        public static readonly Rectangle WestCorridor = new(500, 760, 640, 640), EastCorridor = new(1260, 760, 640, 640);
        public static readonly Rectangle Chamber = new(24, 24, 2352, 736);
        public static readonly Vector2 TrueMarker = new(1580, 640), FalseMarker = new(820, 640);
        public static readonly Vector2 MindStart = new(1200, 300), ExitPoint = new(2220, 150);
        public const int StandardClones = 4, AmbushClones = 6;

        /// <summary>Which corridor a point is in: <see cref="TrueRoute"/>, <see cref="FalseRoute"/> or -1.</summary>
        public static int RouteAt(Vector2 point) => WestCorridor.Contains(point) ? FalseRoute : EastCorridor.Contains(point) ? TrueRoute : -1;

        /// <summary>Cells of the False Mind's clone split (body included) for a route.</summary>
        public static int ClonesFor(int route) => route == FalseRoute ? AmbushClones : StandardClones;

        public static bool InChamber(Vector2 point) => point.Y < Chamber.Bottom;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            StoryKit.AddWall(world, new Rectangle(24, 760, 476, 640), wall);
            StoryKit.AddWall(world, new Rectangle(1900, 760, 476, 640), wall);
            StoryKit.AddWall(world, new Rectangle(1140, 760, 120, 640), wall);
            // Chamber cover.
            StoryKit.AddWall(world, new Rectangle(560, 260, 80, 80), wall);
            StoryKit.AddWall(world, new Rectangle(1760, 260, 80, 80), wall);
            // The lure first (the bot follows the nearest marker, ties go to the first: footage of the ambush).
            Act3Kit.AddWaypoint(world, FalseMarker, genuine: false, StorySpeaker.FalseNova.Color);
            Act3Kit.AddWaypoint(world, TrueMarker, genuine: true, StorySpeaker.Nova.Color);
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            Vector2 player = StoryKit.PlayerCenter(world);
            Act3Kit.UpdateWaypoints(world);
            // FirstEventSent: route locked. HalfEventSent: the False Mind is out. FinaleCollapseStarted: it is down.
            if (!story.FirstEventSent)
            {
                int route = RouteAt(player);
                if (route >= 0)
                {
                    story.FirstEventSent = true;
                    story.Route = route;
                    StoryRadio.Fire(world, ref story, route == FalseRoute ? "false-route" : "true-route");
                }
            }
            if (!story.HalfEventSent && InChamber(player))
            {
                story.HalfEventSent = true;
                if (!story.FirstEventSent) { story.FirstEventSent = true; story.Route = TrueRoute; }
                var mind = Act3Kit.SpawnBoss(world, ArenaBossKind.Brain, Chamber, MindStart, hard: false);
                if (mind != null && world.TryGetComponent<ArenaBrainStateComponent>(mind, out var brain))
                {
                    brain.GhostCells = ClonesFor(story.Route);
                    world.AddComponent(mind, brain);
                }
                if (story.Route == FalseRoute)
                {
                    // The ambush: Hunters already waiting at the chamber mouth.
                    for (int i = 0; i < 4; i++)
                        ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Hunter, new Vector2(500 + i * 220, 160));
                    StoryRadio.Fire(world, ref story, "ambush");
                }
                else StoryRadio.Fire(world, ref story, "mind");
                StoryKit.Explosion(1.2f);
            }

            if (story.HalfEventSent && !story.FinaleCollapseStarted && Act3Kit.LivingBoss(world, ArenaBossKind.Brain) == null)
            {
                story.FinaleCollapseStarted = true;
                StoryKit.AddExit(world, ExitPoint);
                StoryRadio.Fire(world, ref story, "mind-down");
                StoryKit.Explosion(1.8f);
            }

            if (!story.HalfEventSent)
            {
                // Corridor pressure: the false route is meaner.
                bool falseRoute = story.FirstEventSent && story.Route == FalseRoute;
                if (StoryKit.LivingEnemies(world) < 6)
                    StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, falseRoute ? 1.6f : 2.1f, 26, n => falseRoute
                        ? (n % 3 == 0 ? ArenaEnemyRole.Sprayer : n % 3 == 1 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Seeker)
                        : (n % 3 == 0 ? ArenaEnemyRole.Shooter : n % 3 == 1 ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Chaser));
            }
            else if (!story.FinaleCollapseStarted && StoryKit.LivingEnemies(world) < 8)
            {
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 4.5f, 60, n => n % 2 == 0 ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Shooter);
            }

            bool exit = StoryKit.HasExit(world);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Boss, story.FinaleCollapseStarted ? 1 : 0, 1);
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE TRUE EXIT").Exit(world);
            if (story.HalfEventSent)
                return story.Route == FalseRoute ? new MissionObjective("DESTROY THE FALSE MIND").Note("AMBUSH", string.Empty, MissionObjective.Warning) : new MissionObjective("DESTROY THE FALSE MIND");
            if (story.FirstEventSent) return new MissionObjective("REACH THE CHAMBER").Note("ROUTE", story.Route == FalseRoute ? "LEFT" : "RIGHT");
            return new MissionObjective("TWO SIGNALS").Note("CHOOSE A ROUTE");
        }
    }

    /// <summary>
    /// M12 HIVE. Three egg clusters (destructible nests, node kind <see cref="ClusterKind"/>) hatch Seekers while Chargers,
    /// Bombers and Orbiters roam. Once all three burn, the Insect drops in. Radio ids: cluster-1, cluster-2, clusters-down, insect.
    /// </summary>
    public sealed class HiveMission : StoryMissionScript
    {
        public const int ClusterKind = 12;
        public const float ClusterHealth = 150f, InsectDelay = 3f;
        public const int SeekerCap = 16;
        public static readonly Vector2[] Clusters = { new(280, 700), new(1920, 700), new(1100, 220) };
        public static readonly Rectangle Lair = new(24, 24, 2152, 1452);

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            StoryKit.AddWall(world, new Rectangle(560, 420, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1550, 420, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(560, 1000, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1550, 1000, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1040, 700, 120, 60), wall);
            for (int i = 0; i < Clusters.Length; i++)
            {
                StoryKit.AddNode(world, Clusters[i], ClusterKind, i, ClusterHealth, new Color(232, 196, 84), size: 64f, glyph: ArenaGlyphType.Hexagon);
                // The node just built is the newest destructible: give it a nest.
                var node = world.Query<ArenaStoryDestructibleNodeComponent>().OrderByDescending(e => e.Id).First();
                world.AddComponent(node, new StoryNestComponent(ArenaEnemyRole.Seeker, 2, 3.2f, 1.5f + i * .9f));
            }
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Eliminate, Clusters.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var (living, total) = StoryKit.Nodes(world, ClusterKind);
            int burned = total - living;
            if (burned >= 1) StoryRadio.Fire(world, ref story, "cluster-1");
            if (burned >= 2) StoryRadio.Fire(world, ref story, "cluster-2");
            UpdateNests(world, deltaTime);

            // FirstEventSent: clusters gone (Insect incoming). HalfEventSent: Insect out. FinaleCollapseStarted: Insect down.
            if (total > 0 && living == 0 && !story.FirstEventSent)
            {
                story.FirstEventSent = true;
                story.Remaining = InsectDelay;
                StoryRadio.Fire(world, ref story, "clusters-down");
                StoryKit.Explosion(1.5f);
            }
            if (story.FirstEventSent && !story.HalfEventSent)
            {
                story.Remaining -= deltaTime;
                if (story.Remaining <= 0f)
                {
                    story.HalfEventSent = true;
                    Act3Kit.SpawnBoss(world, ArenaBossKind.Insect, Lair, new Vector2(1100, 480), hard: false);
                    StoryRadio.Fire(world, ref story, "insect");
                    VectorAudioService.PlayWarning();
                }
            }
            if (story.HalfEventSent && Act3Kit.LivingBoss(world, ArenaBossKind.Insect) == null) story.FinaleCollapseStarted = true;

            if (!story.FirstEventSent)
            {
                if (StoryKit.LivingEnemies(world) < 9)
                    StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 2.8f, 40, n => n % 3 == 0 ? ArenaEnemyRole.Bomber : n % 3 == 1 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Orbiter);
            }
            else if (story.HalfEventSent && Act3Kit.LivingEnemies(world, ArenaEnemyRole.Seeker) < 5)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 4f, 80, _ => ArenaEnemyRole.Seeker);

            StoryObjective.Set(world, story.FirstEventSent ? CampaignObjectiveType.Boss : CampaignObjectiveType.Eliminate,
                story.FirstEventSent ? (story.FinaleCollapseStarted ? 1 : 0) : burned, story.FirstEventSent ? 1 : Math.Max(1, total));
            return story.FinaleCollapseStarted ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        /// <summary>Living nests hatch their brood on a timer (never past the Seeker cap).</summary>
        private static void UpdateNests(World world, float deltaTime)
        {
            foreach (var nestEntity in world.Query<StoryNestComponent, PositionComponent, StatsComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(nestEntity);
                if (stats.IsDead || stats.Health <= 0f) continue;
                var nest = world.GetComponent<StoryNestComponent>(nestEntity);
                nest.Timer -= deltaTime;
                if (nest.Timer <= 0f)
                {
                    nest.Timer = nest.Interval;
                    Vector2 center = ArenaWorld.GetCenter(world, nestEntity, world.GetComponent<PositionComponent>(nestEntity).Value);
                    int room = SeekerCap - Act3Kit.LivingEnemies(world, nest.Role);
                    for (int i = 0; i < Math.Min(nest.Brood, room); i++)
                    {
                        float angle = (float)Random.Shared.NextDouble() * MathF.Tau;
                        Vector2 at = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 58f;
                        ArenaRunSystem.SpawnEnemyAt(world, nest.Role, at);
                        ArenaBossFactory.SpawnTelegraph(world, at, 14f, .3f);
                    }
                }
                world.AddComponent(nestEntity, nest);
            }
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (story.HalfEventSent) return new MissionObjective("KILL THE INSECT");
            if (story.FirstEventSent) return new MissionObjective("CLUSTERS BURNED").Note("SOMETHING IS COMING", string.Empty, MissionObjective.Warning);
            var (living, total) = StoryKit.Nodes(world, ClusterKind);
            return new MissionObjective("BURN THE EGG CLUSTERS").Counter("CLUSTERS", total - living, total);
        }
    }

    /// <summary>
    /// M13 LAST RELAY. Three relays at once: each loses integrity while enemies are near it (and recovers a little while
    /// the player stands in it), and charges while the player stands in its ring; at 100% charge it locks for good (no
    /// more integrity loss). Waves rotate through every enemy category. Fails when an unlocked relay reaches 0%.
    /// Radio ids: relay-1, relay-2, relay-3, relay-low.
    /// </summary>
    public sealed class LastRelayMission : StoryMissionScript
    {
        public static readonly Vector2[] Relays = { new(650, 1200), new(1750, 1200), new(1200, 420) };
        public static readonly string[] RelayNames = { "A", "B", "C" };
        public const float NearRadius = 130f, ChargeRadius = 105f, ChargeRate = 6.5f, ChargeDecay = 1.2f;
        public const float DrainPerEnemy = 2.2f, MaxDrainingEnemies = 5, Repair = 3f;
        public const float WaveInterval = 7.5f;
        public const int LivingCap = 16;

        /// <summary>Wave k's roles (cycled): every enemy category shows up.</summary>
        public static readonly ArenaEnemyRole[][] WaveRoles =
        {
            new[] { ArenaEnemyRole.Chaser, ArenaEnemyRole.Seeker },
            new[] { ArenaEnemyRole.Shooter, ArenaEnemyRole.Sprayer },
            new[] { ArenaEnemyRole.Charger, ArenaEnemyRole.Bomber },
            new[] { ArenaEnemyRole.Tank, ArenaEnemyRole.Shielder },
            new[] { ArenaEnemyRole.Orbiter, ArenaEnemyRole.Hunter },
            new[] { ArenaEnemyRole.Turret, ArenaEnemyRole.Rayer },
            new[] { ArenaEnemyRole.Warder, ArenaEnemyRole.Splitter },
            new[] { ArenaEnemyRole.Charger, ArenaEnemyRole.Sprayer, ArenaEnemyRole.Tank },
        };

        /// <summary>Roles that ignore the relays and hunt the player.</summary>
        public static bool HuntsPlayer(ArenaEnemyRole role) =>
            role is ArenaEnemyRole.Hunter or ArenaEnemyRole.Charger or ArenaEnemyRole.Orbiter or ArenaEnemyRole.Seeker;

        /// <summary>Enemies in wave <paramref name="wave"/> (0-based).</summary>
        public static int WaveSize(int wave) => 3 + Math.Min(4, wave / 2);

        /// <summary>One relay's integrity after <paramref name="deltaTime"/>. Locked relays never change.</summary>
        public static float StepIntegrity(float integrity, int enemiesNear, bool playerNear, bool locked, float deltaTime)
        {
            if (locked) return integrity;
            integrity -= Math.Min(enemiesNear, MaxDrainingEnemies) * DrainPerEnemy * deltaTime;
            if (playerNear) integrity += Repair * deltaTime;
            return Math.Clamp(integrity, 0f, 100f);
        }

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Cover around each relay (open toward the middle) and two pillars in the field.
            foreach (var r in Relays)
            {
                StoryKit.AddWall(world, new Rectangle((int)r.X - 190, (int)r.Y - 150, 30, 120), wall);
                StoryKit.AddWall(world, new Rectangle((int)r.X + 160, (int)r.Y - 150, 30, 120), wall);
                StoryKit.AddWall(world, new Rectangle((int)r.X - 70, (int)r.Y + 170, 140, 30), wall);
            }
            StoryKit.AddWall(world, new Rectangle(760, 640, 70, 70), wall);
            StoryKit.AddWall(world, new Rectangle(1570, 640, 70, 70), wall);
            float radiusScale = c.ZoneRadiusScale > 0f ? c.ZoneRadiusScale : 1f;
            float chargeScale = c.ZoneChargeScale > 0f ? c.ZoneChargeScale : 1f;
            for (int i = 0; i < Relays.Length; i++)
            {
                var relay = world.CreateEntity();
                world.AddComponent(relay, new ArenaStoryObstacleComponent());
                world.AddComponent(relay, new PositionComponent(Relays[i].X - 12f, Relays[i].Y - 12f));
                world.AddComponent(relay, new ArenaStoryRelayComponent(100f));
                world.AddComponent(relay, new StoryRelayLockComponent(i));
                world.AddComponent(relay, new UplinkZoneComponent("RELAY " + RelayNames[i], radius: ChargeRadius * radiusScale, chargeRate: ChargeRate * chargeScale, decayRate: ChargeDecay));
                world.AddComponent(relay, new ArenaVisualComponent(new Vector2(24), new Color(117, 225, 244), Color.Black, 2f, ArenaGlyphType.Diamond));
                world.AddComponent(relay, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 1.7f));
            }
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) => story.SpawnTimer = 3f;

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Capture, Relays.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            Vector2 player = StoryKit.PlayerCenter(world);
            var relays = world.Query<StoryRelayLockComponent, ArenaStoryRelayComponent, UplinkZoneComponent, PositionComponent>().ToList();
            var enemyCenters = new List<Vector2>();
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
                if (!world.GetComponent<StatsComponent>(enemy).IsDead) enemyCenters.Add(ArenaWorld.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value));

            bool failed = false;
            int locked = 0;
            foreach (var relayEntity in relays)
            {
                var lockState = world.GetComponent<StoryRelayLockComponent>(relayEntity);
                var relay = world.GetComponent<ArenaStoryRelayComponent>(relayEntity);
                var uplink = world.GetComponent<UplinkZoneComponent>(relayEntity);
                Vector2 center = Relays[lockState.Index];
                if (uplink.IsCaptured && !lockState.Locked)
                {
                    lockState.Locked = true;
                    relay.Integrity = 100f;
                    world.AddComponent(relayEntity, lockState);
                    int lockedNow = relays.Count(r => world.GetComponent<UplinkZoneComponent>(r).IsCaptured);
                    StoryRadio.Fire(world, ref story, "relay-" + lockedNow);
                    StoryKit.Explosion(1.2f);
                    var ring = world.CreateEntity();
                    world.AddComponent(ring, new PositionComponent(center.X, center.Y));
                    world.AddComponent(ring, new ArenaDeathRingComponent(20f, 220f, new Color(255, 235, 120), 1.1f));
                }
                int near = enemyCenters.Count(e => Vector2.DistanceSquared(e, center) <= NearRadius * NearRadius);
                bool playerNear = Vector2.DistanceSquared(player, center) <= uplink.Radius * uplink.Radius;
                relay.Integrity = StepIntegrity(relay.Integrity, near, playerNear, lockState.Locked, deltaTime);
                world.AddComponent(relayEntity, relay);
                if (lockState.Locked) locked++;
                else
                {
                    if (relay.Integrity <= 35f && StoryRadio.Fire(world, ref story, "relay-low")) VectorAudioService.PlayWarning();
                    if (relay.Integrity <= 0f) failed = true;
                }
            }
            if (failed) return StoryUpdate.Fail;

            Retarget(world, relays);
            if (locked < Relays.Length)
            {
                story.SpawnTimer -= deltaTime;
                if (story.SpawnTimer <= 0f)
                {
                    story.SpawnTimer = WaveInterval;
                    SpawnWave(world, ref story, mission, relays);
                }
            }

            StoryObjective.Set(world, CampaignObjectiveType.Capture, locked, Relays.Length);
            return locked >= Relays.Length ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        private static void SpawnWave(World world, ref ArenaStoryComponent story, StoryMission mission, List<Entity> relays)
        {
            int wave = story.Spawned++;
            var open = relays.Where(r => !world.GetComponent<StoryRelayLockComponent>(r).Locked).Select(r => world.GetComponent<StoryRelayLockComponent>(r).Index).ToList();
            if (open.Count == 0) return;
            var roles = WaveRoles[wave % WaveRoles.Length];
            int size = Math.Min(WaveSize(wave), LivingCap - StoryKit.LivingEnemies(world));
            Vector2 player = StoryKit.PlayerCenter(world);
            Rectangle inner = new(mission.Sector.X + 90, mission.Sector.Y + 90, mission.Sector.Width - 180, mission.Sector.Height - 180);
            for (int i = 0; i < size; i++)
            {
                var role = roles[i % roles.Length];
                int relayIndex = open[(wave + i) % open.Count];
                Vector2 relay = Relays[relayIndex];
                // Come in from the far side of the relay (away from the player), turrets set up close to it.
                Vector2 away = relay - player;
                float baseAngle = away.LengthSquared() > 1f ? MathF.Atan2(away.Y, away.X) : (float)Random.Shared.NextDouble() * MathF.Tau;
                float angle = baseAngle + ((float)Random.Shared.NextDouble() - .5f) * 1.6f;
                float distance = role == ArenaEnemyRole.Turret ? 230f : 520f;
                Vector2 at = relay + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                at.X = MathHelper.Clamp(at.X, inner.Left, inner.Right);
                at.Y = MathHelper.Clamp(at.Y, inner.Top, inner.Bottom);
                var enemy = ArenaRunSystem.SpawnEnemyAt(world, role, at);
                ArenaBossFactory.SpawnTelegraph(world, at, 18f, .45f);
                if (enemy == null || HuntsPlayer(role)) continue;
                world.AddComponent(enemy, new StoryRelayAssaultComponent(relayIndex));
                world.AddComponent(enemy, new MoveTargetOverrideComponent(relay));
            }
        }

        /// <summary>Attackers whose relay locked move on to an open one (or turn on the player when none is left).</summary>
        private static void Retarget(World world, List<Entity> relays)
        {
            var open = relays.Where(r => !world.GetComponent<StoryRelayLockComponent>(r).Locked).Select(r => world.GetComponent<StoryRelayLockComponent>(r).Index).ToList();
            foreach (var attacker in world.Query<StoryRelayAssaultComponent>().ToList())
            {
                var assault = world.GetComponent<StoryRelayAssaultComponent>(attacker);
                if (open.Contains(assault.Relay)) continue;
                if (open.Count == 0)
                {
                    world.RemoveComponent<StoryRelayAssaultComponent>(attacker);
                    if (world.HasComponent<MoveTargetOverrideComponent>(attacker)) world.RemoveComponent<MoveTargetOverrideComponent>(attacker);
                    continue;
                }
                assault.Relay = open[attacker.Id % open.Count];
                world.AddComponent(attacker, assault);
                world.AddComponent(attacker, new MoveTargetOverrideComponent(Relays[assault.Relay]));
            }
        }

        /// <summary>One line per relay: its integrity as the bar, its sync (or LOCKED) as the value.</summary>
        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var objective = new MissionObjective("LOCK THE RELAYS");
            foreach (var r in world.Query<StoryRelayLockComponent, ArenaStoryRelayComponent, UplinkZoneComponent>().OrderBy(e => world.GetComponent<StoryRelayLockComponent>(e).Index))
            {
                var lockState = world.GetComponent<StoryRelayLockComponent>(r);
                var uplink = world.GetComponent<UplinkZoneComponent>(r);
                float integrity = world.GetComponent<ArenaStoryRelayComponent>(r).Integrity;
                string name = RelayNames[lockState.Index];
                if (uplink.IsCaptured) objective.Add(new MissionObjectiveItem { Label = name, Value = "LOCKED", Fraction = -1f, Done = true });
                else objective.Bar(name, integrity / 100f, $"SYNC {uplink.Progress:0}%", integrity > 50f ? MissionObjective.Calm : MissionObjective.Warning);
            }
            return objective;
        }
    }

    /// <summary>
    /// M14 THE THRONE. The King (with its Hard volley and Shooter summons) in an arena that closes in: every
    /// <see cref="CloseInterval"/> s the next edge is telegraphed for <see cref="CloseWarning"/> s, then the walls slide in
    /// over <see cref="CloseSeconds"/> s, down to <see cref="Minimum"/>. The player, the King and its court are confined to
    /// the current area (ConfineToBoundsSystem reads the ShrinkingBoundsComponent in Story), so nobody is crushed or
    /// shut out: the walls push. Radio ids: walls, boss-50.
    /// </summary>
    public sealed class ThroneMission : StoryMissionScript
    {
        public static readonly Rectangle Opening = new(24, 24, 1952, 1352), Minimum = new(590, 420, 820, 560);
        public const int StepX = 140, StepY = 100;
        public const float CloseInterval = 8f, CloseWarning = 2.4f, CloseSeconds = 2.2f, FirstClose = 7f;

        public static ShrinkingBoundsComponent CreateBounds() => new(Opening, Minimum, StepX, StepY, CloseInterval, CloseWarning, CloseSeconds, FirstClose);

        public override void Build(World world, StoryBuildContext c)
        {
            StoryKit.AddOuterWalls(world, c.Mission.Sector, c.Accent);
            var area = world.CreateEntity();
            world.AddComponent(area, new ArenaStoryObstacleComponent());
            world.AddComponent(area, CreateBounds());
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            var king = Act3Kit.SpawnBoss(world, ArenaBossKind.King, Opening, new Vector2(1000, 520), hard: true);
            if (king != null) world.AddComponent(king, new ConfineToBoundsComponent());
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            Rectangle area = ShrinkingBoundsSystem.Current(world) ?? Opening;
            foreach (var e in world.Query<ShrinkingBoundsComponent>())
            {
                if (world.GetComponent<ShrinkingBoundsComponent>(e).State == ShrinkingBoundsState.Warning) StoryRadio.Fire(world, ref story, "walls");
                break;
            }
            // Everything fights inside the throne room as it closes.
            foreach (var enemy in world.Query<ArenaEnemyComponent>().ToList())
                if (!world.HasComponent<ConfineToBoundsComponent>(enemy)) world.AddComponent(enemy, new ConfineToBoundsComponent());
            var king = Act3Kit.LivingBoss(world, ArenaBossKind.King);
            if (king != null && world.TryGetComponent<BossPatternRunnerComponent>(king, out var runner) && runner.Bounds != area)
            {
                runner.Bounds = area;
                world.AddComponent(king, runner);
            }
            if (king != null && !story.HalfEventSent && Act3Kit.HealthFraction(world, king) <= .5f)
            {
                story.HalfEventSent = true;
                StoryRadio.Fire(world, ref story, "boss-50");
            }
            if (king == null)
            {
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1);
                return StoryUpdate.Complete;
            }

            story.SpawnTimer -= deltaTime;
            if (story.SpawnTimer <= 0f)
            {
                story.SpawnTimer = 5.5f;
                if (StoryKit.LivingEnemies(world) < 5)
                {
                    int n = story.Spawned++;
                    Act3Kit.SpawnInside(world, area, n % 3 == 0 ? ArenaEnemyRole.Sprayer : n % 3 == 1 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Seeker);
                }
            }
            StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
            return StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var objective = new MissionObjective("DETHRONE THE KING");
            foreach (var e in world.Query<ShrinkingBoundsComponent>())
            {
                var bounds = world.GetComponent<ShrinkingBoundsComponent>(e);
                return bounds.State switch
                {
                    ShrinkingBoundsState.Warning => objective.Note("WALLS", "MOVING", MissionObjective.Warning),
                    ShrinkingBoundsState.Closing => objective.Note("WALLS", "CLOSING", MissionObjective.Warning),
                    ShrinkingBoundsState.Done => objective.Note("WALLS", "NO ROOM LEFT"),
                    _ => objective.Note("NEXT SHIFT", $"{MathF.Ceiling(Math.Max(0f, bounds.Timer)):0} s")
                };
            }
            return objective;
        }
    }

    /// <summary>
    /// M15 THE CHORUS (final boss). The fight is the boss recipe (ArenaBossRecipes.Chorus): RING, SPLIT, CHOIR.
    /// Radio ids: phase-2 (SPLIT begins), phase-3 (CHOIR begins).
    /// </summary>
    public sealed class ChorusMission : StoryMissionScript
    {
        public static readonly Rectangle Hall = new(24, 24, 1752, 1152);

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Cut corners: an octagonal hall.
            for (int i = 0; i < 4; i++)
            {
                int step = 60 * i;
                StoryKit.AddWall(world, new Rectangle(24, 24 + step, 240 - step, 60), wall);
                StoryKit.AddWall(world, new Rectangle(1536 + step, 24 + step, 240 - step, 60), wall);
                StoryKit.AddWall(world, new Rectangle(24, 1116 - step, 240 - step, 60), wall);
                StoryKit.AddWall(world, new Rectangle(1536 + step, 1116 - step, 240 - step, 60), wall);
            }
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) =>
            Act3Kit.SpawnBoss(world, ArenaBossKind.Chorus, Hall, new Vector2(900, 520), hard: false);

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var core = Act3Kit.LivingBoss(world, ArenaBossKind.Chorus);
            if (core == null)
            {
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1);
                return StoryUpdate.Complete;
            }
            string phase = world.TryGetComponent<BossPatternRunnerComponent>(core, out var runner) ? runner.CurrentPhase?.Name : null;
            if (phase == ArenaBossRecipes.ChorusSplitPhase || phase == ArenaBossRecipes.ChorusChoirPhase)
                if (!story.FirstEventSent) { story.FirstEventSent = true; StoryRadio.Fire(world, ref story, "phase-2"); }
            if (phase == ArenaBossRecipes.ChorusChoirPhase && !story.HalfEventSent) { story.HalfEventSent = true; StoryRadio.Fire(world, ref story, "phase-3"); }
            StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
            return StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var core = Act3Kit.LivingBoss(world, ArenaBossKind.Chorus);
            if (core == null) return new MissionObjective("THE CHORUS IS SILENT");
            if (world.TryGetComponent<LinkedShieldComponent>(core, out var shield) && shield.Shielded)
                return new MissionObjective("SILENCE THE CHORUS").Note("SHIELDING FRAGMENTS", $"{shield.LinksAlive}", MissionObjective.Warning);
            return new MissionObjective("SILENCE THE CHORUS").Note("CORE", "EXPOSED");
        }
    }
}
