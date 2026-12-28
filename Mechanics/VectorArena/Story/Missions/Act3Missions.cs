using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Conversion.Data;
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
    /// Radio ids: true-route, false-route, ambush, mind, mind-down, clones, rejected, clone.
    /// Approved revision (Act III): the clones take REWRITE (each dives into the real Mind for a share of its health, never
    /// the kill), the real Mind refuses it (the channel breaks partway with a magenta cross): that is how you find it.
    /// At the first split FALSE NOVA says "rewrite the left one" and the real Mind is put on the leftmost cell: a trap
    /// (you stand slowed beside the real body, are refused and shoved), but it is also the lesson: the one that refuses is real.
    /// </summary>
    public sealed class FalseSignalMission : StoryMissionScript
    {
        public const int TrueRoute = 0, FalseRoute = 1;
        public static readonly Rectangle WestCorridor = new(500, 760, 640, 640), EastCorridor = new(1260, 760, 640, 640);
        public static readonly Rectangle Chamber = new(24, 24, 2352, 736);
        public static readonly Vector2 TrueMarker = new(1580, 640), FalseMarker = new(820, 640);
        public static readonly Vector2 MindStart = new(1200, 300), ExitPoint = new(2220, 150);
        /// <summary>
        /// Cells of a clone split (body included). Odd counts lay the cells on a ring (ArenaBossFactory.BrainCloneCells), so
        /// exactly one is furthest left: FALSE NOVA's "rewrite the left one" always names one cell.
        /// </summary>
        public const int StandardClones = 5, AmbushClones = 7;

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
                if (mind != null) world.AddComponent(mind, new RewriteRejectComponent(ArenaRewriteTuning.RejectAfter));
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

            if (story.HalfEventSent && !story.FinaleCollapseStarted) PrepareClones(world, ref story);
            if (story.Rejections >= 1) StoryRadio.Fire(world, ref story, "rejected");
            else if (ObjectRewrite.Rewritten(world, ArenaObjectRewrites.MindClone).Count > 0 || world.Query<ArenaRewriteStrikeComponent>().Any()) StoryRadio.Fire(world, ref story, "clone");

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

        /// <summary>
        /// Fresh clones of the living Mind become rewritable (and stay a little longer, so a channel can land). The first
        /// split with FALSE NOVA's line puts the real body on the leftmost cell.
        /// </summary>
        public static int PrepareClones(World world, ref ArenaStoryComponent story)
        {
            var mind = Act3Kit.LivingBoss(world, ArenaBossKind.Brain);
            if (mind == null) return 0;
            if (!world.HasComponent<RewriteRejectComponent>(mind)) world.AddComponent(mind, new RewriteRejectComponent(ArenaRewriteTuning.RejectAfter));
            var fresh = world.Query<ArenaBrainGhostComponent, PositionComponent>().Where(g =>
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(g);
                return ghost.BrainId == mind.Id && !ghost.Lunged && !world.HasComponent<RewritableComponent>(g) && !world.HasComponent<RewrittenObjectComponent>(g);
            }).ToList();
            if (fresh.Count == 0) return 0;
            if (StoryRadio.Fire(world, ref story, "clones")) MakeRealLeftmost(world, mind, fresh);
            foreach (var g in fresh)
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(g);
                ghost.Remaining = Math.Max(ghost.Remaining, CloneLife);
                world.AddComponent(g, ghost);
                world.AddComponent(g, new RewritableComponent(ArenaObjectRewrites.MindClone, ArenaRewriteTuning.CloneSeconds));
            }
            return fresh.Count;
        }

        /// <summary>Clones of the Story Mind last this long (Arcade: 2.5 s), so there is time to rewrite one.</summary>
        public const float CloneLife = 3.2f;

        /// <summary>The real body swaps cells with the leftmost clone (offsets follow), so "the left one" is the real Mind.</summary>
        public static void MakeRealLeftmost(World world, Entity mind, List<Entity> clones)
        {
            var half = new Vector2(ArenaBossFactory.BrainHalf);
            Vector2 body = world.GetComponent<PositionComponent>(mind).Value + half;
            Entity leftmost = null; float left = body.X;
            foreach (var g in clones)
            {
                Vector2 cell = body + world.GetComponent<ArenaBrainGhostComponent>(g).Offset;
                if (cell.X < left - .5f) { left = cell.X; leftmost = g; }
            }
            if (leftmost == null) return;
            Vector2 newBody = body + world.GetComponent<ArenaBrainGhostComponent>(leftmost).Offset;
            foreach (var g in clones)
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(g);
                Vector2 cell = g == leftmost ? body : body + ghost.Offset;
                ghost.Offset = cell - newBody;
                world.AddComponent(g, ghost);
                world.AddComponent(g, new PositionComponent(cell.X - half.X, cell.Y - half.Y));
            }
            world.AddComponent(mind, new PositionComponent(newBody.X - half.X, newBody.Y - half.Y));
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE TRUE EXIT").Exit(world);
            if (story.HalfEventSent)
            {
                var objective = story.Route == FalseRoute ? new MissionObjective("DESTROY THE FALSE MIND").Note("AMBUSH", string.Empty, MissionObjective.Warning) : new MissionObjective("DESTROY THE FALSE MIND");
                return story.Rejections > 0 ? objective.Note("THE ONE THAT REFUSES IS REAL", string.Empty, MissionObjective.Calm) : objective;
            }
            if (story.FirstEventSent) return new MissionObjective("REACH THE CHAMBER").Note("ROUTE", story.Route == FalseRoute ? "LEFT" : "RIGHT");
            return new MissionObjective("TWO SIGNALS").Note("CHOOSE A ROUTE");
        }
    }

    /// <summary>
    /// M12 HIVE. Three egg clusters (destructible nests, node kind <see cref="ClusterKind"/>) hatch Seekers while Chargers,
    /// Bombers and Orbiters roam. Approved revision: each cluster is burned (shot) or taught (rewritten: it stops hatching
    /// for them and hatches a few short-lived Seekers for you, at most <see cref="ArenaRewriteTuning.ClusterAllyCap"/> at once,
    /// free of the ally cap). Both count. The clusters' keeper, held in the middle of the lair with a thread to each living
    /// cluster, is the TETHER unit: rewriting it unlocks the TETHER ship (optional, it cannot be shot down). Once every
    /// cluster is handled the Insect drops in. Radio ids: cluster-1, cluster-2, clusters-down, insect, taught, tether.
    /// </summary>
    public sealed partial class HiveMission : StoryMissionScript
    {
        public const int ClusterKind = 12;
        public const float ClusterHealth = 150f, InsectDelay = 3f;
        public const int SeekerCap = 16;
        public static readonly Vector2[] Clusters = { new(280, 700), new(1920, 700), new(1100, 220) };
        public static readonly Rectangle Lair = new(24, 24, 2152, 1452);
        /// <summary>The keeper (TETHER) waits here, in the middle of the three clusters (below the centre wall).</summary>
        public static readonly Vector2 KeeperPoint = new(1100, 880);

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

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            foreach (var node in world.Query<ArenaStoryDestructibleNodeComponent>().ToList())
                if (world.GetComponent<ArenaStoryDestructibleNodeComponent>(node).NodeKind == ClusterKind)
                    world.AddComponent(node, new RewritableComponent(ArenaObjectRewrites.EggCluster, ArenaRewriteTuning.ClusterSeconds));
            SpawnKeeper(world);
        }

        /// <summary>The keeper: a held Warder (still, harmless, unhurtable) that is the TETHER unit.</summary>
        public static Entity SpawnKeeper(World world)
        {
            var keeper = StoryRewrite.SpawnHeldShape(world, ArenaEnemyRole.Warder, KeeperPoint, 1f, caged: false, Color.White);
            if (keeper == null) return null;
            world.AddComponent(keeper, new ArenaShipUnitComponent(ArenaShip.Tether));
            world.AddComponent(keeper, new ArenaClusterKeeperComponent());
            return keeper;
        }

        /// <summary>The keeper while it is still held (null once rewritten).</summary>
        public static Entity Keeper(World world) => world.Query<ArenaClusterKeeperComponent, ArenaHeldShapeComponent>().FirstOrDefault();

        /// <summary>Clusters handled: burned (dead) or taught (rewritten). Total clusters.</summary>
        public static (int handled, int burned, int taught, int total) ClusterCount(World world)
        {
            int burned = 0, taught = 0, total = 0;
            foreach (var n in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>())
            {
                if (world.GetComponent<ArenaStoryDestructibleNodeComponent>(n).NodeKind != ClusterKind) continue;
                total++;
                var stats = world.GetComponent<StatsComponent>(n);
                if (stats.IsDead || stats.Health <= 0f) burned++;
                else if (world.HasComponent<RewrittenObjectComponent>(n)) taught++;
            }
            return (burned + taught, burned, taught, total);
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Eliminate, Clusters.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var (handled, _, taught, total) = ClusterCount(world);
            int living = total - handled;
            int burned = handled;
            if (taught >= 1) StoryRadio.Fire(world, ref story, "taught");
            if ((story.ShipUnlocked & (1 << (int)ArenaShip.Tether)) != 0) StoryRadio.Fire(world, ref story, "tether");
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
                        float angle = WorldRandom.NextFloat(world) * MathF.Tau;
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
            if (story.FirstEventSent) return new MissionObjective("CLUSTERS HANDLED").Note("SOMETHING IS COMING", string.Empty, MissionObjective.Warning);
            var (handled, _, _, total) = ClusterCount(world);
            var objective = new MissionObjective("BURN OR REWRITE THE CLUSTERS").Counter("CLUSTERS", handled, total);
            return Keeper(world) != null ? objective.Note("KEEPER", "HOLD REWRITE ON IT", MissionObjective.Calm) : objective;
        }
    }

    /// <summary>
    /// M13 LAST RELAY. Three relays at once: each loses integrity while enemies are near it (and recovers a little while
    /// the player stands in it), and charges while the player stands in its ring; at 100% charge it locks for good (no
    /// more integrity loss). Waves rotate through every enemy category. Fails when an unlocked relay reaches 0%.
    /// Approved revision: the Chorus starts writing your allies back. Every wave brings one caster (a Shooter with the
    /// generic RewriteCasterComponent, at most <see cref="MaxCasters"/> alive): it channels on your nearest ally (magenta
    /// ring, dashed tether), one hit breaks it. The ally cap is 5 here only (StoryMission.RewriteAllyCap).
    /// Radio ids: relay-1, relay-2, relay-3, relay-a|b|c-50 / -25 (StoryDefense), caster, taken-back, broken.
    /// </summary>
    public sealed partial class LastRelayMission : StoryMissionScript
    {
        public static readonly Vector2[] Relays = { new(650, 1200), new(1750, 1200), new(1200, 420) };
        public static readonly string[] RelayNames = { "A", "B", "C" };
        public const float NearRadius = 130f, ChargeRadius = 105f, ChargeRate = 6.5f, ChargeDecay = 1.2f;
        public const float DrainPerEnemy = 2.2f, MaxDrainingEnemies = 5, Repair = 3f;
        public const float WaveInterval = 7.5f;
        public const int LivingCap = 16;
        /// <summary>Casters alive at once (one more comes with each wave while fewer are out).</summary>
        public const int MaxCasters = 2;

        /// <summary>Living hostile casters.</summary>
        public static int LivingCasters(World world) =>
            world.Query<RewriteCasterComponent, ArenaEnemyComponent, StatsComponent>().Count(e => !world.GetComponent<StatsComponent>(e).IsDead);

        /// <summary>A caster of the Chorus: the caster role with the enemy channel, coming from <paramref name="at"/>.</summary>
        public static Entity SpawnCaster(World world, Vector2 at)
        {
            var caster = ArenaRunSystem.SpawnEnemyAt(world, ArenaRewriteTuning.CasterRole, at);
            if (caster == null) return null;
            ArenaBossFactory.SpawnTelegraph(world, at, 20f, .45f);
            return ArenaRewriteCasters.MakeCaster(world, caster, ArenaRewriteCasters.EnemyCaster());
        }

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
                // vr3: alarm, edge marker and radio at 50% / 25% for each open relay (the corner bar alone was missed).
                string key = "relay-" + RelayNames[i].ToLowerInvariant();
                StoryDefense.Mark(world, relay, "RELAY " + RelayNames[i], key + "-50", key + "-25");
            }
            BuildGhostRing(world, c); // route map: the relay that is not on NOVA's map (SecretRules.cs)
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
                else if (relay.Integrity <= 0f) failed = true;
            }
            if (failed) return StoryUpdate.Fail;

            Retarget(world, relays);
            if (world.Query<RewriteCasterComponent>().Any(e => world.GetComponent<RewriteCasterComponent>(e).IsChanneling)) StoryRadio.Fire(world, ref story, "caster");
            if (story.TakenBack >= 1) StoryRadio.Fire(world, ref story, "taken-back");
            if (story.ChannelsBroken >= 1) StoryRadio.Fire(world, ref story, "broken");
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
                float baseAngle = away.LengthSquared() > 1f ? MathF.Atan2(away.Y, away.X) : WorldRandom.NextFloat(world) * MathF.Tau;
                float angle = baseAngle + (WorldRandom.NextFloat(world) - .5f) * 1.6f;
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
            // The Chorus's caster: it comes for your allies (it hunts you, so it stays where they fight), from your far side.
            if (LivingCasters(world) < MaxCasters)
            {
                float angle = WorldRandom.NextFloat(world) * MathF.Tau;
                Vector2 at = player + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 420f;
                at.X = MathHelper.Clamp(at.X, inner.Left, inner.Right);
                at.Y = MathHelper.Clamp(at.Y, inner.Top, inner.Bottom);
                SpawnCaster(world, at);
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
                string name = "RELAY " + RelayNames[lockState.Index];
                var defended = StoryDefense.State(world, r);
                if (uplink.IsCaptured) objective.Add(new MissionObjectiveItem { Label = name, Value = "LOCKED", Fraction = -1f, Done = true });
                else objective.Bar(defended.IsUnderAttack ? name + " UNDER ATTACK" : name, integrity / 100f, $"SYNC {uplink.Progress:0}%",
                    integrity > 50f ? (defended.IsUnderAttack ? MissionObjective.Warning : MissionObjective.Calm) : integrity > 25f ? MissionObjective.Warning : MissionObjective.Danger);
            }
            return objective;
        }
    }

    /// <summary>
    /// M14 THE THRONE. The King (with its Hard volley and Shooter summons) in an arena that closes in: every
    /// <see cref="CloseInterval"/> s the next edge is telegraphed for <see cref="CloseWarning"/> s, then the walls slide in
    /// over <see cref="CloseSeconds"/> s, down to <see cref="Minimum"/>. The player, the King and its court are confined to
    /// the current area (ConfineToBoundsSystem reads the ShrinkingBoundsComponent in Story), so nobody is crushed or
    /// shut out: the walls push. Approved revision: the King keeps <see cref="Guards"/> Shielder guards beside it (one comes
    /// back every <see cref="GuardRespawn"/> s while fewer are out). They can be rewritten; a rewritten guard shoves every
    /// closing wall back out half a step, once (ShrinkingBoundsSystem.PushBack: a step being telegraphed or closing is
    /// called off), and escorts you like any rewritten Shielder. Radio ids: walls, boss-50, guard.
    /// </summary>
    public sealed class ThroneMission : StoryMissionScript
    {
        public static readonly Rectangle Opening = new(24, 24, 1952, 1352), Minimum = new(590, 420, 820, 560);
        public const int StepX = 140, StepY = 100;
        public const float CloseInterval = 8f, CloseWarning = 2.4f, CloseSeconds = 2.2f, FirstClose = 7f;

        public const int Guards = 2;
        public const float GuardRespawn = 9f;

        /// <summary>A King's guard: a Shielder that escorts the King, marked so rewriting it pushes the walls.</summary>
        public static Entity SpawnGuard(World world, Vector2 at)
        {
            var guard = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Shielder, at);
            if (guard == null) return null;
            world.AddComponent(guard, new ArenaThroneGuardComponent());
            world.AddComponent(guard, new ArenaNoExperienceDropComponent());
            world.AddComponent(guard, new ConfineToBoundsComponent());
            ArenaBossFactory.SpawnTelegraph(world, at, 20f, .45f);
            return guard;
        }

        /// <summary>Hostile guards still standing.</summary>
        public static int LivingGuards(World world) =>
            world.Query<ArenaThroneGuardComponent, ArenaEnemyComponent, StatsComponent>().Count(e => !world.GetComponent<StatsComponent>(e).IsDead);

        /// <summary>
        /// Rewritten guards that have not pushed yet shove the walls back (half a step each, never past the opening).
        /// Walls still fully open: the guard calls off the coming step if one is telegraphed, or keeps its push for the
        /// first step that lands. One push per guard. Returns how many pushed now.
        /// </summary>
        public static int PushWithGuards(World world)
        {
            int pushed = 0;
            foreach (var guard in world.Query<ArenaThroneGuardComponent, ArenaRewrittenComponent>().ToList())
            {
                var mark = world.GetComponent<ArenaThroneGuardComponent>(guard);
                if (mark.Pushed) continue;
                foreach (var e in world.Query<ShrinkingBoundsComponent>().ToList())
                {
                    var bounds = world.GetComponent<ShrinkingBoundsComponent>(e);
                    bool used = ShrinkingBoundsSystem.PushBack(ref bounds, ArenaRewriteTuning.GuardPushX, ArenaRewriteTuning.GuardPushY, Opening);
                    if (!used && bounds.State != ShrinkingBoundsState.Waiting)
                    {
                        bounds.From = bounds.Current; bounds.Next = bounds.Current;
                        bounds.State = ShrinkingBoundsState.Waiting;
                        bounds.Timer = bounds.Interval;
                        used = true;
                    }
                    if (!used) continue;
                    world.AddComponent(e, bounds);
                    mark.Pushed = true;
                    pushed++;
                    System.Console.WriteLine($"[rewrite] a rewritten guard pushes the walls back to {bounds.Current}");
                }
                if (mark.Pushed) world.AddComponent(guard, mark);
            }
            return pushed;
        }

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
            for (int i = 0; i < Guards; i++) SpawnGuard(world, new Vector2(1000 + (i == 0 ? -150 : 150), 640));
            story.Remaining = GuardRespawn;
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
            if (PushWithGuards(world) > 0) { StoryRadio.Fire(world, ref story, "guard"); StoryKit.Explosion(.9f); area = ShrinkingBoundsSystem.Current(world) ?? area; }
            if (king != null && LivingGuards(world) < Guards)
            {
                story.Remaining -= deltaTime;
                if (story.Remaining <= 0f)
                {
                    story.Remaining = GuardRespawn;
                    Vector2 kingCenter = ArenaWorld.GetCenter(world, king, world.GetComponent<PositionComponent>(king).Value);
                    Vector2 at = new(MathHelper.Clamp(kingCenter.X + 140f, area.Left + 60, area.Right - 60), MathHelper.Clamp(kingCenter.Y + 100f, area.Top + 60, area.Bottom - 60));
                    SpawnGuard(world, at);
                }
            }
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
    /// M15 THE CHORUS (final boss). The fight is the boss recipe (ArenaBossRecipes.Chorus): RING, SPLIT, CHOIR. Approved
    /// revision, the final is a rewrite: RING fragments are rewritable (a rewritten one leaves the shield and dives into
    /// the next fragment); in SPLIT the core writes your allies back (generic RewriteCasterComponent on the core; any hit
    /// on the core, even on its shield, breaks it) and calls a few plain shapes into the hall to give you allies to keep;
    /// in CHOIR the shield is down and at 0 the core is pinned (Conversion RewriteFinish, the recipe's 5 s finish, added
    /// here only, so the Arcade warp still dies to damage): hold REWRITE on it under its last song. Letting go or leaving
    /// its reach resets the channel (like ECHO). Only the finished channel completes the mission: the Chorus is taken back.
    /// Radio ids: fragments, phase-2, phase-3, pinned.
    /// </summary>
    public sealed partial class ChorusMission : StoryMissionScript
    {
        public static readonly Rectangle Hall = new(24, 24, 1752, 1152);
        /// <summary>SPLIT: plain shapes the Chorus calls in (hostile, rewritable) while fewer than this are out.</summary>
        public const int Voices = 3;
        public const float VoiceInterval = 4.5f;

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

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) => SpawnCore(world);

        /// <summary>The Chorus core, with its rewrite finish (Story only).</summary>
        public static Entity SpawnCore(World world)
        {
            var core = Act3Kit.SpawnBoss(world, ArenaBossKind.Chorus, Hall, new Vector2(900, 520), hard: false);
            if (core != null && world.TryGetComponent<BossPatternRunnerComponent>(core, out var runner) && RewriteFinish.FromRecipe(runner.Recipe) is { } finish)
                world.AddComponent(core, finish);
            return core;
        }

        /// <summary>The core, living or pinned (null once taken back).</summary>
        public static Entity Core(World world) =>
            world.Query<ArenaBossComponent, ArenaChorusStateComponent>().FirstOrDefault(e => world.GetComponent<ArenaBossComponent>(e).Kind == ArenaBossKind.Chorus);

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            // Pin first: damage dealt after this frame's pin check must never read as a kill here.
            RewriteFinish.Update(world, 0f);
            var core = Core(world);
            if (core != null && RewriteFinish.IsFinished(world, core))
            {
                TakeBack(world, core);
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1);
                return StoryUpdate.Complete;
            }
            bool hasFinish = core != null && world.HasComponent<RewriteFinishComponent>(core);
            if (core == null || (!hasFinish && Act3Kit.LivingBoss(world, ArenaBossKind.Chorus) == null))
            {
                // No finish on it (a dev warp, an old world): a kill still ends the fight.
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1);
                return StoryUpdate.Complete;
            }
            bool pinned = RewriteFinish.IsPinned(world, core);
            string phase = world.TryGetComponent<BossPatternRunnerComponent>(core, out var runner) ? runner.CurrentPhase?.Name : null;
            if (phase == ArenaBossRecipes.ChorusRingPhase) StoryRadio.Fire(world, ref story, "fragments");
            if (phase == ArenaBossRecipes.ChorusSplitPhase || phase == ArenaBossRecipes.ChorusChoirPhase || pinned)
                if (!story.FirstEventSent) { story.FirstEventSent = true; StoryRadio.Fire(world, ref story, "phase-2"); }
            if ((phase == ArenaBossRecipes.ChorusChoirPhase || pinned) && !story.HalfEventSent) { story.HalfEventSent = true; StoryRadio.Fire(world, ref story, "phase-3"); }
            if (pinned && StoryRadio.Fire(world, ref story, "pinned"))
            {
                VectorAudioService.PlayWarning();
                // Rings and ghost cores still out from CHOIR would shove the ship off the core mid-channel (and the
                // ghosts look like the core): both go on the pin, with a shatter, so only the real core is left.
                foreach (var ring in world.Query<ShockwaveRingComponent>().ToList()) world.RemoveEntity(ring);
                foreach (var ghost in world.Query<ArenaBrainGhostComponent, PositionComponent>().ToList())
                {
                    ArenaRewriteCasters.Shatter(world, ghost, ArenaWorld.GetCenter(world, ghost, world.GetComponent<PositionComponent>(ghost).Value));
                    world.RemoveEntity(ghost);
                }
            }

            MarkRingFragments(world, core, phase == ArenaBossRecipes.ChorusRingPhase && !pinned);
            bool split = phase == ArenaBossRecipes.ChorusSplitPhase && !pinned;
            SetCaster(world, core, split);
            if (split && Voices > LivingVoices(world))
            {
                story.SpawnTimer -= deltaTime;
                if (story.SpawnTimer <= 0f)
                {
                    story.SpawnTimer = VoiceInterval;
                    var voice = Act3Kit.SpawnInside(world, Hall, story.Spawned++ % 2 == 0 ? ArenaEnemyRole.Chaser : ArenaEnemyRole.Seeker);
                    if (voice != null) world.AddComponent(voice, new ArenaNoExperienceDropComponent());
                }
            }
            StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
            return StoryUpdate.Continue;
        }

        /// <summary>Plain hostile shapes in the hall (not fragments).</summary>
        public static int LivingVoices(World world) =>
            world.Query<ArenaEnemyComponent, StatsComponent>().Count(e => !world.HasComponent<ArenaChorusFragmentComponent>(e) &&
                !world.HasComponent<ArenaBossComponent>(e) && !world.GetComponent<StatsComponent>(e).IsDead);

        /// <summary>RING: ringed fragments are rewritable; outside RING they are not (SPLIT's heavy ones never are).</summary>
        public static void MarkRingFragments(World world, Entity core, bool ring)
        {
            foreach (var fragment in world.Query<ArenaChorusFragmentComponent>().ToList())
            {
                var data = world.GetComponent<ArenaChorusFragmentComponent>(fragment);
                if (data.CoreId != core.Id) continue;
                bool wanted = ring && !data.Splits && data.Slot >= 0;
                bool has = world.HasComponent<RewritableComponent>(fragment);
                if (wanted && !has) world.AddComponent(fragment, new RewritableComponent(ArenaObjectRewrites.ChorusFragment, ArenaRewriteTuning.FragmentSeconds));
                else if (!wanted && has) world.RemoveComponent<RewritableComponent>(fragment);
            }
        }

        /// <summary>The core writes allies back only in SPLIT.</summary>
        public static void SetCaster(World world, Entity core, bool on)
        {
            bool has = world.HasComponent<RewriteCasterComponent>(core);
            if (on && !has) ArenaRewriteCasters.MakeCaster(world, core, ArenaRewriteCasters.ChorusCaster());
            else if (!on && has) world.RemoveComponent<RewriteCasterComponent>(core);
        }

        /// <summary>
        /// The finish landed: the Chorus is taken back, not destroyed. The core leaves in the rewrite flash (no kill, no
        /// explosion of debris), its fragments and shots go quiet, and the shapes in the hall come home to you.
        /// </summary>
        public static void TakeBack(World world, Entity core)
        {
            foreach (var fragment in world.Query<ArenaChorusFragmentComponent>().ToList()) world.RemoveEntity(fragment);
            foreach (var ghost in world.Query<ArenaBrainGhostComponent>().ToList()) world.RemoveEntity(ghost);
            foreach (var ring in world.Query<ShockwaveRingComponent>().ToList()) world.RemoveEntity(ring);
            foreach (var shot in world.Query<ArenaProjectileComponent>().ToList())
                if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) world.RemoveEntity(shot);
            if (world.TryGetComponent<PositionComponent>(core, out var position))
            {
                Vector2 center = ArenaWorld.GetCenter(world, core, position.Value);
                var home = world.CreateEntity();
                world.AddComponent(home, new PositionComponent(center.X, center.Y));
                world.AddComponent(home, new ArenaDeathRingComponent(30f, 700f, ECS_Base.Mechanics.VectorArena.Data.ArenaRewriteTuning.AllyColor, 1.6f));
            }
            world.RemoveEntity(core);
            System.Console.WriteLine("[story] the Chorus is taken back");
            StoryKit.Explosion(1.6f);
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var core = Core(world);
            if (core == null) return new MissionObjective("THE CHORUS IS HOME");
            if (RewriteFinish.IsPinned(world, core))
                return new MissionObjective("TAKE THE CHORUS BACK").Note("HOLD REWRITE ON THE CORE", string.Empty, MissionObjective.Calm);
            if (world.TryGetComponent<LinkedShieldComponent>(core, out var shield) && shield.Shielded)
                return new MissionObjective("TAKE THE CHORUS BACK").Note("SHIELDING FRAGMENTS", $"{shield.LinksAlive}", MissionObjective.Warning);
            return new MissionObjective("TAKE THE CHORUS BACK").Note("CORE", "EXPOSED");
        }
    }
}
