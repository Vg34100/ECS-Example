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
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Navigation.Components;
using ECS_Base.Mechanics.Noise.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Missions
{
    /// <summary>Helpers shared by the round 2 secret-route missions.</summary>
    public static class RouteKit
    {
        /// <summary>A ring drawn like a pylon but driven by the mission (UplinkSystem leaves inactive rings alone).</summary>
        public static Entity AddRing(World world, Vector2 center, string name, float radius, Color fill, bool active = false)
        {
            var ring = world.CreateEntity();
            world.AddComponent(ring, new ArenaStoryObstacleComponent());
            world.AddComponent(ring, new PositionComponent(center.X - 12f, center.Y - 12f));
            var zone = new UplinkZoneComponent(name, radius: radius, chargeRate: 0f, decayRate: 0f) { IsActive = active };
            world.AddComponent(ring, zone);
            world.AddComponent(ring, new ArenaVisualComponent(new Vector2(24f), fill, Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(ring, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 1.8f));
            return ring;
        }

        public static Vector2 RingCenter(World world, Entity ring) => world.GetComponent<PositionComponent>(ring).Value + new Vector2(12f);

        public static void SetRing(World world, Entity ring, float progress, bool captured)
        {
            var zone = world.GetComponent<UplinkZoneComponent>(ring);
            zone.Progress = MathHelper.Clamp(progress, 0f, 100f);
            if (captured && !zone.IsCaptured && world.TryGetComponent<ArenaVisualComponent>(ring, out var visual))
            {
                visual.FillColor = new Color(255, 235, 120);
                visual.OutlineColor = Color.White;
                world.AddComponent(ring, visual);
            }
            zone.IsCaptured = captured;
            world.AddComponent(ring, zone);
        }

        public static Vector2 Center(World world, Entity e) => ArenaWorld.GetCenter(world, e, world.GetComponent<PositionComponent>(e).Value);

        /// <summary>Living rewritten allies.</summary>
        public static List<Entity> Allies(World world) => world.Query<ArenaRewrittenComponent, PositionComponent, StatsComponent>()
            .Where(a => !world.GetComponent<StatsComponent>(a).IsDead).ToList();

        /// <summary>One point of damage to the player unless it is invulnerable (then short i-frames).</summary>
        public static void HurtPlayer(World world, Entity player, float damage, float iframes = 1f)
        {
            var stats = world.GetComponent<StatsComponent>(player);
            if (stats.IsInvulnerable || stats.IsDead) return;
            stats.Health = Math.Max(0f, stats.Health - damage);
            if (stats.Health <= 0f) stats.IsDead = true;
            world.AddComponent(player, stats);
            InvulnerabilitySystem.Grant(world, player, iframes);
            VectorAudioService.PlayHit();
        }

        public static Entity Player(World world) => world.Query<PlayerComponent, StatsComponent>().FirstOrDefault();

        /// <summary>Damage a hostile body (kills go through ArenaDeathSystem like any other).</summary>
        public static void Burn(World world, Entity enemy, float damage)
        {
            var stats = world.GetComponent<StatsComponent>(enemy);
            if (stats.IsDead || stats.IsInvulnerable) return;
            stats.Health = Math.Max(0f, stats.Health - damage);
            if (stats.Health <= 0f) stats.IsDead = true;
            world.AddComponent(enemy, stats);
        }
    }

    /// <summary>
    /// S1 SCRAP FIELD (Act I secret path, replaces RELAY SIEGE; opened by DEBRIS RUN's debris cores). A field of scrap
    /// hides a buried relay, jammed by three scrap magnets. A hostile magnet drags the ship in (generic PullField) and
    /// its core hurts. New REWRITE idea: rewrite a magnet and its pull flips: it drags the shapes in and crushes them.
    /// All three yours: the relay wakes; sync it, then leave by the north-east gate.
    /// Radio ids: pull, magnet-1, magnet-2, magnets-done, synced.
    /// </summary>
    public sealed class ScrapFieldMission : StoryMissionScript
    {
        public const string MagnetEffect = "scrap-magnet";
        public static readonly Vector2[] Magnets = { new(700, 330), new(1250, 1080), new(1820, 380) };
        public static readonly Vector2 RelayPoint = new(2120, 760), ExitPoint = new(2300, 220);
        public const float PullRadius = 330f, PullStrength = 100f, CoreRadius = 36f, MagnetSeconds = 2.4f;
        public const float CrushPerSecond = 40f, PlayerCrushDamage = 1f;
        public static readonly Color MagnetColor = new(214, 120, 86);

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // Scrap: broken slabs, never a straight corridor.
            var slabs = new[]
            {
                new Rectangle(420, 120, 60, 260), new Rectangle(380, 860, 220, 60), new Rectangle(900, 560, 80, 200), new Rectangle(1000, 180, 200, 60),
                new Rectangle(1460, 700, 60, 300), new Rectangle(1520, 160, 180, 60), new Rectangle(1700, 980, 260, 60), new Rectangle(1960, 480, 60, 200),
                new Rectangle(260, 1180, 160, 60), new Rectangle(2150, 1100, 60, 220),
            };
            foreach (var slab in slabs) StoryKit.AddWall(world, slab, wall);
            for (int i = 0; i < Magnets.Length; i++) AddMagnet(world, Magnets[i], i);
            var relay = RouteKit.AddRing(world, RelayPoint, "RELAY", 100f, new Color(60, 90, 110));
            world.AddComponent(relay, new StoryBuriedRelayComponent());
        }

        public static Entity AddMagnet(World world, Vector2 at, int index)
        {
            var node = StoryKit.AddNode(world, at, 9, index, 100f, MagnetColor, size: 46f, glyph: ArenaGlyphType.Octagon);
            var stats = world.GetComponent<StatsComponent>(node);
            stats.InvulnerableOverride = true; // shots do nothing: take it
            world.AddComponent(node, stats);
            world.AddComponent(node, new StoryMagnetComponent(index));
            world.AddComponent(node, new PullFieldComponent(PullRadius, PullStrength, Faction.Player, CoreRadius));
            world.AddComponent(node, new RewritableComponent(MagnetEffect, MagnetSeconds));
            return node;
        }

        public static int Taken(World world) => world.Query<StoryMagnetComponent, RewrittenObjectComponent>().Count();

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Eliminate, Magnets.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var player = RouteKit.Player(world);
            Vector2 playerAt = StoryKit.PlayerCenter(world);
            foreach (var magnet in world.Query<StoryMagnetComponent, PullFieldComponent>().ToList())
            {
                var field = world.GetComponent<PullFieldComponent>(magnet);
                bool ours = world.HasComponent<RewrittenObjectComponent>(magnet);
                if (ours && field.Pulls != Faction.Enemy) { field.Pulls = Faction.Enemy; field.Strength = PullStrength * 1.4f; field.Active = true; world.AddComponent(magnet, field); }
                // A magnet you are rewriting lets go of you (you have to stand close to take it).
                bool beingTaken = !ours && player != null && world.TryGetComponent<ChannelComponent>(player, out var channel) && channel.TargetId == magnet.Id;
                if (!ours && field.Active == beingTaken) { field.Active = !beingTaken; world.AddComponent(magnet, field); }
                Vector2 at = RouteKit.Center(world, magnet);
                if (!ours && Vector2.Distance(at, playerAt) < PullRadius) StoryRadio.Fire(world, ref story, "pull");
                var data = world.GetComponent<StoryMagnetComponent>(magnet);
                data.CrushTimer -= deltaTime;
                foreach (var body in PullFieldSystem.InCore(world, magnet))
                {
                    if (!ours && !beingTaken && body == player && data.CrushTimer <= 0f) { RouteKit.HurtPlayer(world, player, PlayerCrushDamage, 1.2f); data.CrushTimer = 1.2f; }
                    else if (ours && world.HasComponent<ArenaEnemyComponent>(body)) RouteKit.Burn(world, body, CrushPerSecond * deltaTime);
                }
                world.AddComponent(magnet, data);
            }
            int taken = Taken(world);
            if (taken >= 1) StoryRadio.Fire(world, ref story, "magnet-1");
            if (taken >= 2) StoryRadio.Fire(world, ref story, "magnet-2");
            var relay = world.Query<StoryBuriedRelayComponent, UplinkZoneComponent>().FirstOrDefault();
            if (relay != null && taken >= Magnets.Length)
            {
                var zone = world.GetComponent<UplinkZoneComponent>(relay);
                if (!zone.IsActive && !zone.IsCaptured)
                {
                    zone.IsActive = true; zone.ChargeRate = 16f; zone.DecayRate = 4f;
                    world.AddComponent(relay, zone);
                    StoryRadio.Fire(world, ref story, "magnets-done");
                    StoryKit.Explosion(1.1f);
                }
                if (zone.IsCaptured && !StoryKit.HasExit(world))
                {
                    StoryKit.AddExit(world, ExitPoint);
                    StoryRadio.Fire(world, ref story, "synced");
                }
            }
            bool exit = StoryKit.HasExit(world);
            int cap = taken >= Magnets.Length ? 7 : 5;
            if (!exit && StoryKit.LivingEnemies(world) < cap)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 2.4f, 48, n => n % 4 == 3 ? ArenaEnemyRole.Bomber : n % 3 == 1 ? ArenaEnemyRole.Shooter : n % 2 == 0 ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Chaser);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Eliminate, taken, Magnets.Length);
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE EXIT GATE").Exit(world);
            int taken = Taken(world);
            if (taken < Magnets.Length) return new MissionObjective("REWRITE THE MAGNETS").Counter("MAGNETS", taken, Magnets.Length).Note("RELAY", "JAMMED", MissionObjective.Warning);
            var relay = world.Query<StoryBuriedRelayComponent, UplinkZoneComponent>().FirstOrDefault();
            float progress = relay != null ? world.GetComponent<UplinkZoneComponent>(relay).Progress : 0f;
            return new MissionObjective("SYNC THE RELAY").Bar("SYNC", progress / 100f);
        }
    }

    /// <summary>
    /// S2 LANTERN LINE (Act II secret path, replaces COURIER; opened by DARK SECTOR without losing an ally). The old
    /// lantern line runs through the dark to the dock. New REWRITE idea: rewritten shapes become lanterns. Lead an
    /// ally into a post's ring and it gives itself to the post: the post lights its stretch for good. Five posts, then the dock.
    /// Radio ids: posts, post-1..post-4, line-lit.
    /// </summary>
    public sealed class LanternLineMission : StoryMissionScript
    {
        public static readonly Vector2[] Posts = { new(520, 620), new(1100, 300), new(1700, 900), new(2300, 340), new(2780, 760) };
        public static readonly Vector2 DockPoint = new(3080, 600);
        public const float PostRadius = 75f, LeadRadius = 190f, LitRadius = 400f, UnlitRadius = 70f;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            var slabs = new[]
            {
                new Rectangle(800, 24, 48, 420), new Rectangle(800, 760, 48, 416), new Rectangle(1380, 480, 48, 696), new Rectangle(2000, 24, 48, 560),
                new Rectangle(2000, 840, 48, 336), new Rectangle(2560, 420, 48, 520), new Rectangle(300, 300, 200, 50), new Rectangle(1500, 260, 220, 50),
                new Rectangle(2200, 980, 220, 50),
            };
            foreach (var slab in slabs) StoryKit.AddWall(world, slab, wall);
            for (int i = 0; i < Posts.Length; i++)
            {
                var post = RouteKit.AddRing(world, Posts[i], "POST " + (i + 1), PostRadius, new Color(60, 80, 100));
                world.AddComponent(post, new StoryLanternPostComponent(i));
                world.AddComponent(post, new LightSourceComponent(UnlitRadius, .55f, .3f));
            }
            var dark = world.CreateEntity();
            world.AddComponent(dark, new ArenaStoryObstacleComponent());
            world.AddComponent(dark, new DarknessComponent(DarkSectorMission.Darkness, DarkSectorMission.ViewerRadius, DarkSectorMission.NearDarkness, new Color(5, 3, 12)));
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            foreach (var player in world.Query<PlayerComponent>().ToList())
                world.AddComponent(player, new LightSourceComponent(DarkSectorMission.PlayerLightRadius, 1f, .42f, isViewer: true));
        }

        public static int Lit(World world) => world.Query<StoryLanternPostComponent>().Count(p => world.GetComponent<StoryLanternPostComponent>(p).Lit);

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Capture, Posts.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var allies = RouteKit.Allies(world);
            foreach (var post in world.Query<StoryLanternPostComponent, UplinkZoneComponent, LightSourceComponent>().ToList())
            {
                var data = world.GetComponent<StoryLanternPostComponent>(post);
                var light = world.GetComponent<LightSourceComponent>(post);
                if (data.Lit)
                {
                    if (light.Radius < LitRadius) { light.Radius = Math.Min(LitRadius, Math.Max(light.Radius, 120f) + 360f * deltaTime); light.Intensity = 1f; light.InnerFraction = .55f; world.AddComponent(post, light); }
                    continue;
                }
                Vector2 center = RouteKit.RingCenter(world, post);
                // An ally inside the ring, or close by while you stand in it (you lead it in).
                bool youAreIn = Vector2.Distance(StoryKit.PlayerCenter(world), center) <= PostRadius;
                var giver = allies.FirstOrDefault(a => Vector2.Distance(RouteKit.Center(world, a), center) <= (youAreIn ? LeadRadius : PostRadius));
                if (giver == null) continue;
                ArenaRewrite.Release(world, giver, "became a lantern", quiet: true);
                allies.Remove(giver);
                data.Lit = true;
                world.AddComponent(post, data);
                RouteKit.SetRing(world, post, 100f, true);
                VectorAudioService.PlayUplinkComplete();
                int lit = Lit(world);
                if (lit < Posts.Length) StoryRadio.Fire(world, ref story, "post-" + lit);
                Console.WriteLine($"[story] lantern post {data.Index + 1} lit ({lit}/{Posts.Length})");
            }
            int litNow = Lit(world);
            if (litNow >= Posts.Length && !StoryKit.HasExit(world))
            {
                StoryKit.AddExit(world, DockPoint);
                foreach (var gate in world.Query<ArenaStoryExitBeaconComponent>().ToList()) world.AddComponent(gate, new LightSourceComponent(240f, 1f, .4f));
                StoryRadio.Fire(world, ref story, "line-lit");
            }
            else if (!StoryKit.HasExit(world) && StoryKit.LivingEnemies(world) < 6)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 2.2f, 60, DarkSectorMission.Hostile);
            DarkSectorMission.LightTheThreats(world);
            DarkSectorMission.LightTheAllies(world);
            bool exit = StoryKit.HasExit(world);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Capture, litNow, Posts.Length);
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE DOCK").Exit(world);
            var objective = new MissionObjective("LIGHT THE LANTERN LINE").Counter("POSTS", Lit(world), Posts.Length);
            return RouteKit.Allies(world).Count == 0 ? objective.Note("NEXT", "REWRITE A SHAPE", MissionObjective.Calm) : objective.Note("ALLY", "LEAD IT TO A POST", MissionObjective.Calm);
        }
    }

    /// <summary>
    /// S3 SPLIT SIGNAL (Act II secret path, replaces COLLAPSE; opened by freeing ECHO untouched). Three relays, each split
    /// in two rings on either side of a broken wall. A pair charges only while both halves are held at once. New REWRITE
    /// idea: allies hold ground. A rewritten ally that reaches an empty half stays there and holds it until the pair locks.
    /// Radio ids: pairs, held, pair-1, pair-2, pairs-done.
    /// </summary>
    public sealed class SplitSignalMission : StoryMissionScript
    {
        public static readonly Vector2[][] Pairs =
        {
            new[] { new Vector2(520, 380), new Vector2(520, 1120) },
            new[] { new Vector2(1200, 300), new Vector2(1200, 1200) },
            new[] { new Vector2(1880, 380), new Vector2(1880, 1120) },
        };
        public static readonly Vector2 ExitPoint = new(2280, 750);
        public const float RingRadius = 80f, HandOverRadius = 200f, ChargePerSecond = 100f / 6f, Decay = 10f;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // The split: a broken wall across the middle, open at both ends and in two short gaps.
            StoryKit.AddWall(world, new Rectangle(260, 720, 600, 60), wall);
            StoryKit.AddWall(world, new Rectangle(980, 720, 440, 60), wall);
            StoryKit.AddWall(world, new Rectangle(1540, 720, 600, 60), wall);
            StoryKit.AddWall(world, new Rectangle(820, 220, 60, 200), wall);
            StoryKit.AddWall(world, new Rectangle(1520, 1080, 60, 200), wall);
            for (int p = 0; p < Pairs.Length; p++)
                for (int h = 0; h < 2; h++)
                {
                    var ring = RouteKit.AddRing(world, Pairs[p][h], $"{(char)('A' + p)}{h + 1}", RingRadius, new Color(60, 90, 120));
                    world.AddComponent(ring, new StorySplitRingComponent(p, h));
                }
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) => story.SpawnTimer = 3f;

        public static int Locked(World world) => world.Query<StorySplitRingComponent>().Count(r => { var s = world.GetComponent<StorySplitRingComponent>(r); return s.Half == 0 && s.Locked; });

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Capture, Pairs.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            Vector2 player = StoryKit.PlayerCenter(world);
            var rings = world.Query<StorySplitRingComponent, PositionComponent>().ToList();
            var allies = RouteKit.Allies(world);
            var holding = new HashSet<int>();
            foreach (var ring in rings)
            {
                var data = world.GetComponent<StorySplitRingComponent>(ring);
                if (data.HolderId >= 0) holding.Add(data.HolderId);
            }
            // Holders: a held half keeps its ally pinned in the ring; an empty one takes the first ally that reaches it.
            foreach (var ring in rings)
            {
                var data = world.GetComponent<StorySplitRingComponent>(ring);
                if (data.Locked) continue;
                Vector2 center = RouteKit.RingCenter(world, ring);
                var holder = data.HolderId >= 0 ? allies.FirstOrDefault(a => a.Id == data.HolderId) : null;
                if (holder == null)
                {
                    data.HolderId = -1;
                    // An ally that reaches the ring, or one close by while you stand in it (it takes the ring over from you).
                    bool youAreIn = Vector2.Distance(player, center) <= RingRadius;
                    holder = allies.FirstOrDefault(a => !holding.Contains(a.Id) && Vector2.Distance(RouteKit.Center(world, a), center) <= (youAreIn ? HandOverRadius : RingRadius));
                    if (holder != null) { data.HolderId = holder.Id; holding.Add(holder.Id); StoryRadio.Fire(world, ref story, "held"); }
                }
                if (holder != null) Pin(world, holder, center);
                world.AddComponent(ring, data);
            }
            // Charge each pair while both halves are held (the player counts as a holder).
            for (int p = 0; p < Pairs.Length; p++)
            {
                var halves = rings.Where(r => world.GetComponent<StorySplitRingComponent>(r).Pair == p).OrderBy(r => world.GetComponent<StorySplitRingComponent>(r).Half).ToList();
                if (halves.Count != 2) continue;
                var a = world.GetComponent<StorySplitRingComponent>(halves[0]);
                var b = world.GetComponent<StorySplitRingComponent>(halves[1]);
                if (a.Locked) continue;
                bool heldA = a.HolderId >= 0 || Vector2.Distance(player, RouteKit.RingCenter(world, halves[0])) <= RingRadius;
                bool heldB = b.HolderId >= 0 || Vector2.Distance(player, RouteKit.RingCenter(world, halves[1])) <= RingRadius;
                a.Charge = heldA && heldB ? a.Charge + ChargePerSecond * deltaTime : Math.Max(0f, a.Charge - Decay * deltaTime);
                if (a.Charge >= 100f)
                {
                    a.Charge = 100f; a.Locked = true; b.Locked = true;
                    Unpin(world, a.HolderId); Unpin(world, b.HolderId);
                    a.HolderId = -1; b.HolderId = -1;
                    StoryKit.Explosion(1.1f);
                    VectorAudioService.PlayUplinkComplete();
                    int locked = Locked(world) + 1;
                    if (locked < Pairs.Length) StoryRadio.Fire(world, ref story, "pair-" + locked);
                }
                world.AddComponent(halves[0], a);
                world.AddComponent(halves[1], b);
                RouteKit.SetRing(world, halves[0], a.Charge, a.Locked);
                RouteKit.SetRing(world, halves[1], a.Charge, a.Locked);
            }
            int lockedNow = Locked(world);
            if (lockedNow >= Pairs.Length && !StoryKit.HasExit(world)) { StoryKit.AddExit(world, ExitPoint); StoryRadio.Fire(world, ref story, "pairs-done"); }
            else if (!StoryKit.HasExit(world) && StoryKit.LivingEnemies(world) < 7)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 2.3f, 60, n => n % 5 == 4 ? ArenaEnemyRole.Splitter : n % 3 == 0 ? ArenaEnemyRole.Shooter : n % 3 == 1 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Sprayer);
            bool exit = StoryKit.HasExit(world);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Capture, lockedNow, Pairs.Length);
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        private static void Pin(World world, Entity ally, Vector2 center)
        {
            Vector2 half = world.TryGetComponent<ColliderComponent>(ally, out var collider) ? new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f : new Vector2(12f);
            var position = world.GetComponent<PositionComponent>(ally);
            position.Value = Vector2.Lerp(position.Value, center - half, .25f);
            world.AddComponent(ally, position);
            if (world.TryGetComponent<VelocityComponent>(ally, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(ally, velocity); }
        }

        private static void Unpin(World world, int id) { /* nothing held: the ally simply goes back to hunting */ }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("REACH THE EXIT").Exit(world);
            var objective = new MissionObjective("JOIN THE SPLIT RELAYS").Counter("RELAYS", Locked(world), Pairs.Length);
            float best = world.Query<StorySplitRingComponent>().Select(r => world.GetComponent<StorySplitRingComponent>(r)).Where(r => r.Half == 0 && !r.Locked).Select(r => r.Charge).DefaultIfEmpty(0f).Max();
            if (best > 0f) objective.Bar("SIGNAL", best / 100f);
            return objective.Note("RINGS", "YOU AND AN ALLY", MissionObjective.Calm);
        }
    }

    /// <summary>
    /// S5 THE QUIET (Act III secret path, replaces THE THRONE; opened by five allies alive in HIVE). The King's court,
    /// asleep. Shots and deaths make noise (generic Noise): a sleeper that hears one wakes, and wakes its group. Bumping
    /// one wakes it too. New REWRITE idea: REWRITE is silent. Rewrite the three door wardens (only REWRITE opens their
    /// seals) and slip out of the north door. Radio ids: first-wake, warden-1, warden-2, wardens-done.
    /// </summary>
    public sealed class QuietMission : StoryMissionScript
    {
        public static readonly Vector2[] Wardens = { new(700, 300), new(1200, 250), new(1700, 300) };
        public static readonly Vector2 DoorPoint = new(1200, 110);
        public const float ShotNoise = 240f, DeathNoise = 320f, NoiseLife = .35f, BumpRadius = 54f, AlarmRadius = 190f, AlarmDelay = .6f;

        /// <summary>Sleeping groups: center and roles.</summary>
        public static readonly (Vector2 at, ArenaEnemyRole[] roles)[] Groups =
        {
            (new Vector2(560, 1150), new[] { ArenaEnemyRole.Tank, ArenaEnemyRole.Shooter, ArenaEnemyRole.Chaser }),
            (new Vector2(1850, 1150), new[] { ArenaEnemyRole.Charger, ArenaEnemyRole.Shooter, ArenaEnemyRole.Chaser }),
            (new Vector2(1200, 860), new[] { ArenaEnemyRole.Turret, ArenaEnemyRole.Hunter, ArenaEnemyRole.Seeker, ArenaEnemyRole.Seeker }),
            (new Vector2(420, 620), new[] { ArenaEnemyRole.Sprayer, ArenaEnemyRole.Chaser }),
            (new Vector2(1980, 620), new[] { ArenaEnemyRole.Rayer, ArenaEnemyRole.Chaser }),
            (new Vector2(860, 480), new[] { ArenaEnemyRole.Shielder, ArenaEnemyRole.Hunter }),
            (new Vector2(1540, 480), new[] { ArenaEnemyRole.Tank, ArenaEnemyRole.Seeker }),
        };

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            // The court: pillars in two rows and the empty throne dais in the middle.
            for (int i = 0; i < 4; i++)
            {
                StoryKit.AddWall(world, new Rectangle(500 + i * 420, 1000, 60, 60), wall);
                StoryKit.AddWall(world, new Rectangle(500 + i * 420, 700, 60, 60), wall);
            }
            StoryKit.AddWall(world, new Rectangle(1080, 560, 240, 120), wall);
            StoryKit.AddWall(world, new Rectangle(24, 24, 1080, 60), wall);
            StoryKit.AddWall(world, new Rectangle(1296, 24, 1080, 60), wall);
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            for (int g = 0; g < Groups.Length; g++)
            {
                var (at, roles) = Groups[g];
                for (int i = 0; i < roles.Length; i++)
                {
                    float angle = i * MathF.Tau / roles.Length + g;
                    SpawnSleeper(world, roles[i], at + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 58f, g, warden: false);
                }
            }
            for (int i = 0; i < Wardens.Length; i++)
            {
                var warden = SpawnSleeper(world, ArenaEnemyRole.Warder, Wardens[i], 100 + i, warden: true);
                if (warden == null) continue;
                world.AddComponent(warden, new StoryWardenComponent(i));
                var stats = world.GetComponent<StatsComponent>(warden);
                stats.InvulnerableOverride = true; // only REWRITE opens its seal
                world.AddComponent(warden, stats);
            }
        }

        public static Entity SpawnSleeper(World world, ArenaEnemyRole role, Vector2 at, int group, bool warden)
        {
            var e = ArenaRunSystem.SpawnEnemyAt(world, role, at);
            if (e == null) return null;
            Color fill = world.TryGetComponent<ArenaVisualComponent>(e, out var visual) ? visual.FillColor : Color.White;
            world.AddComponent(e, new StorySleeperComponent(group, warden, fill));
            world.AddComponent(e, new ActionLockComponent(1000f));
            world.AddComponent(e, new ArenaNoExperienceDropComponent());
            if (world.HasComponent<ArenaVisualComponent>(e)) { visual.FillColor = Color.Lerp(fill, Color.Black, .6f); world.AddComponent(e, visual); }
            world.AddComponent(e, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .06f, pulseFrequency: .5f));
            return e;
        }

        public static void Wake(World world, Entity sleeper)
        {
            if (!world.TryGetComponent<StorySleeperComponent>(sleeper, out var data)) return;
            world.RemoveComponent<StorySleeperComponent>(sleeper);
            world.RemoveComponent<ActionLockComponent>(sleeper);
            world.RemoveComponent<ArenaVisualMotionComponent>(sleeper);
            if (world.TryGetComponent<ArenaVisualComponent>(sleeper, out var visual)) { visual.FillColor = data.Fill; world.AddComponent(sleeper, visual); }
            Vector2 at = RouteKit.Center(world, sleeper);
            ArenaBossFactory.SpawnTelegraph(world, at, 22f, .35f);
            // Its group wakes a moment later.
            foreach (var other in world.Query<StorySleeperComponent, PositionComponent>().ToList())
            {
                var o = world.GetComponent<StorySleeperComponent>(other);
                if (o.WakeIn > 0f) continue;
                if (o.Group == data.Group || Vector2.Distance(RouteKit.Center(world, other), at) <= AlarmRadius) { o.WakeIn = AlarmDelay; world.AddComponent(other, o); }
            }
        }

        public static int Sleeping(World world) => world.Query<StorySleeperComponent>().Count();
        public static int WardensTaken(World world) => world.Query<ArenaRewrittenComponent>().Count(a => world.GetComponent<ArenaRewrittenComponent>(a).Role == ArenaEnemyRole.Warder && world.HasComponent<StoryWardenTakenComponent>(a));

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Eliminate, Wardens.Length);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            NoiseEvents.Age(world, deltaTime);
            Vector2 player = StoryKit.PlayerCenter(world);
            // Noise: every new player shot (at the ship), every death (where it fell).
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>().ToList())
            {
                if (world.HasComponent<StoryHeardComponent>(shot) || !world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) continue;
                world.AddComponent(shot, new StoryHeardComponent());
                NoiseEvents.Emit(world, player, ShotNoise, NoiseLife);
            }
            foreach (var body in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>().ToList())
            {
                if (!world.GetComponent<StatsComponent>(body).IsDead || world.HasComponent<StoryHeardComponent>(body)) continue;
                world.AddComponent(body, new StoryHeardComponent());
                NoiseEvents.Emit(world, RouteKit.Center(world, body), DeathNoise, NoiseLife);
            }
            // Wardens rewritten count once (they are allies now; mark them so a lost one still counts).
            foreach (var ally in world.Query<ArenaRewrittenComponent>().ToList())
                if (world.GetComponent<ArenaRewrittenComponent>(ally).Role == ArenaEnemyRole.Warder && world.HasComponent<StoryWardenComponent>(ally) && !world.HasComponent<StoryWardenTakenComponent>(ally))
                {
                    world.AddComponent(ally, new StoryWardenTakenComponent());
                    story.Stage++;
                    StoryKit.Explosion(.8f);
                    if (story.Stage < Wardens.Length) StoryRadio.Fire(world, ref story, "warden-" + story.Stage);
                }
            // Sleepers: hear, get bumped, or get woken by a neighbor.
            bool woke = false;
            foreach (var sleeper in world.Query<StorySleeperComponent, PositionComponent>().ToList())
            {
                if (!world.HasComponent<StorySleeperComponent>(sleeper)) continue;
                if (world.HasComponent<ArenaRewrittenComponent>(sleeper)) { world.RemoveComponent<StorySleeperComponent>(sleeper); continue; }
                var data = world.GetComponent<StorySleeperComponent>(sleeper);
                Vector2 at = RouteKit.Center(world, sleeper);
                bool wake = Vector2.Distance(at, player) <= BumpRadius || NoiseEvents.TryHear(world, at, out _, out _);
                if (!wake && data.WakeIn > 0f) { data.WakeIn -= deltaTime; wake = data.WakeIn <= 0f; if (!wake) world.AddComponent(sleeper, data); }
                if (wake) { Wake(world, sleeper); woke = true; }
            }
            if (woke && StoryRadio.Fire(world, ref story, "first-wake")) VectorAudioService.PlayWarning();
            if (story.Stage >= Wardens.Length && !StoryKit.HasExit(world)) { StoryKit.AddExit(world, DoorPoint); StoryRadio.Fire(world, ref story, "wardens-done"); }
            bool exit = StoryKit.HasExit(world);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Eliminate, story.Stage, Wardens.Length);
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            if (StoryKit.HasExit(world)) return new MissionObjective("SLIP OUT OF THE NORTH DOOR").Exit(world);
            int awake = world.Query<ArenaEnemyComponent, StatsComponent>().Count(e => !world.HasComponent<StorySleeperComponent>(e) && !world.GetComponent<StatsComponent>(e).IsDead);
            return new MissionObjective("REWRITE THE WARDENS").Counter("SEALS", Math.Min(story.Stage, Wardens.Length), Wardens.Length)
                .Note("AWAKE", awake == 0 ? "NONE" : awake.ToString(), awake == 0 ? MissionObjective.Calm : MissionObjective.Warning);
        }
    }

    /// <summary>THE QUIET: a warden already counted as rewritten.</summary>
    public struct StoryWardenTakenComponent { }

    /// <summary>
    /// S4 GHOST RELAY (Act III secret path after LAST RELAY's ghost ring). A relay the Chorus built to listen, haunted by
    /// ghost shapes that phase out of reach of your shots on a cycle. New REWRITE idea: REWRITE reaches them while they
    /// are phased, and every rewritten voice standing in the relay ring with you charges it. Ghosts near it drain it.
    /// Radio ids: phase, voices, half, done.
    /// </summary>
    public sealed class GhostRelayMission : StoryMissionScript
    {
        public static readonly Vector2 RelayPoint = new(1000, 700);
        public const float RingRadius = 150f, ChargePerVoice = 1.3f, DrainPerGhost = 1f, NearRadius = 220f;
        public const float VisibleSeconds = 2.4f, PhasedSeconds = 2f;
        public const int GhostCap = 8;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            foreach (var (x, y) in new[] { (500, 380), (1440, 380), (500, 960), (1440, 960) }) StoryKit.AddWall(world, new Rectangle(x, y, 70, 70), wall);
            StoryKit.AddWall(world, new Rectangle(940, 260, 120, 40), wall);
            StoryKit.AddWall(world, new Rectangle(940, 1100, 120, 40), wall);
            RouteKit.AddRing(world, RelayPoint, "GHOST RELAY", RingRadius, new Color(90, 130, 160));
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            for (int i = 0; i < 4; i++) SpawnGhost(world, mission.Sector, i);
            story.SpawnTimer = 3f;
        }

        public static Entity SpawnGhost(World world, Rectangle sector, int n)
        {
            var role = n % 3 == 0 ? ArenaEnemyRole.Orbiter : n % 3 == 1 ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Chaser;
            var ghost = Act3Kit.SpawnInside(world, new Rectangle(sector.X + 80, sector.Y + 80, sector.Width - 160, sector.Height - 160), role);
            if (ghost == null) return null;
            Color fill = world.TryGetComponent<ArenaVisualComponent>(ghost, out var visual) ? visual.FillColor : Color.White;
            world.AddComponent(ghost, new StoryGhostComponent(n * .7f % (VisibleSeconds + PhasedSeconds), fill));
            world.AddComponent(ghost, new ArenaNoExperienceDropComponent());
            return ghost;
        }

        public static Entity Relay(World world) => world.Query<UplinkZoneComponent>().FirstOrDefault();

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Capture, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            // Ghost phases: visible (hurtable) then phased (dim, unhurtable). REWRITE reaches either.
            foreach (var ghost in world.Query<StoryGhostComponent, StatsComponent>().ToList())
            {
                var data = world.GetComponent<StoryGhostComponent>(ghost);
                if (world.HasComponent<ArenaRewrittenComponent>(ghost)) { world.RemoveComponent<StoryGhostComponent>(ghost); continue; }
                data.Timer = (data.Timer + deltaTime) % (VisibleSeconds + PhasedSeconds);
                bool phased = data.Timer >= VisibleSeconds;
                if (phased != data.Phased)
                {
                    data.Phased = phased;
                    var stats = world.GetComponent<StatsComponent>(ghost);
                    stats.InvulnerableOverride = phased;
                    world.AddComponent(ghost, stats);
                    if (world.TryGetComponent<ArenaVisualComponent>(ghost, out var visual))
                    {
                        visual.FillColor = phased ? Color.Lerp(data.Fill, Color.Black, .75f) : data.Fill;
                        visual.OutlineColor = phased ? new Color(90, 100, 120) : Color.Black;
                        world.AddComponent(ghost, visual);
                    }
                }
                world.AddComponent(ghost, data);
            }
            if (story.Elapsed > 5f) StoryRadio.Fire(world, ref story, "phase");
            var relay = Relay(world);
            if (relay == null) return StoryUpdate.Continue;
            var zone = world.GetComponent<UplinkZoneComponent>(relay);
            Vector2 center = RouteKit.RingCenter(world, relay);
            bool playerIn = Vector2.Distance(StoryKit.PlayerCenter(world), center) <= RingRadius;
            int voices = (playerIn ? 1 : 0) + RouteKit.Allies(world).Count(a => Vector2.Distance(RouteKit.Center(world, a), center) <= RingRadius + 60f);
            int ghostsNear = world.Query<StoryGhostComponent, PositionComponent>().Count(g => Vector2.Distance(RouteKit.Center(world, g), center) <= NearRadius);
            if (voices >= 2) StoryRadio.Fire(world, ref story, "voices");
            float progress = zone.Progress + (voices * ChargePerVoice - ghostsNear * DrainPerGhost) * deltaTime;
            bool done = progress >= 100f;
            RouteKit.SetRing(world, relay, progress, done);
            if (progress >= 50f) StoryRadio.Fire(world, ref story, "half");
            if (!done && world.Query<StoryGhostComponent>().Count() < GhostCap)
            {
                story.SpawnTimer -= deltaTime;
                if (story.SpawnTimer <= 0f) { story.SpawnTimer = 3.4f; SpawnGhost(world, mission.Sector, story.Spawned++); }
            }
            StoryObjective.Set(world, CampaignObjectiveType.Capture, done ? 1 : 0, 1);
            if (done) { StoryRadio.Fire(world, ref story, "done"); StoryKit.Explosion(1.4f); }
            return done ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var relay = Relay(world);
            float progress = relay != null ? world.GetComponent<UplinkZoneComponent>(relay).Progress : 0f;
            int allies = RouteKit.Allies(world).Count;
            return new MissionObjective("CHARGE THE GHOST RELAY").Bar("RELAY", progress / 100f)
                .Note("VOICES", $"{allies} WITH YOU", MissionObjective.Calm).Note("GHOSTS", "REWRITE REACHES", MissionObjective.Calm);
        }
    }

    /// <summary>
    /// S6 THE KEY (true ending, after THE CHORUS on the hard route or as a reward). The seal NOVA wrote under the Source.
    /// Three locks write your allies back (enemy casters); shots cannot break them. New REWRITE idea: rewrite the thing
    /// that rewrites: take a lock and it stops. With the locks gone the seal core is open; break it, then hold REWRITE on
    /// it. The Chorus, home now, sends a voice to fly for you every so often. Radio ids: locks, voices, lock-1, lock-2,
    /// locks-done, pinned.
    /// </summary>
    public sealed class KeyMission : StoryMissionScript
    {
        public const string LockEffect = "seal-lock";
        public static readonly Vector2 CorePoint = new(900, 560);
        public const float LockDistance = 340f, LockSeconds = 3f, CoreHealth = 520f, FinishSeconds = 6f, VoiceInterval = 13f;
        public static readonly Rectangle Hall = new(24, 24, 1752, 1252);
        public static readonly Color KeyColor = new(240, 226, 170), LockColor = new(236, 92, 214);

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            foreach (var (x, y) in new[] { (300, 260), (1440, 260), (300, 960), (1440, 960) }) StoryKit.AddWall(world, new Rectangle(x, y, 60, 60), wall);
            for (int i = 0; i < 3; i++)
            {
                float angle = -MathF.PI / 2f + i * MathF.Tau / 3f;
                var at = CorePoint + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * LockDistance;
                var node = StoryKit.AddNode(world, at, 11, i, 100f, LockColor, size: 40f, glyph: ArenaGlyphType.Diamond);
                var stats = world.GetComponent<StatsComponent>(node);
                stats.InvulnerableOverride = true;
                world.AddComponent(node, stats);
                world.AddComponent(node, new StoryKeyLockComponent(i));
                world.AddComponent(node, new RewritableComponent(LockEffect, LockSeconds));
                ArenaRewriteCasters.MakeCaster(world, node, ArenaRewriteCasters.EnemyCaster());
            }
        }

        public static BossPatternRecipe Recipe()
        {
            var echo = ArenaBossRecipes.Echo();
            return new BossPatternRecipe { Name = "THE KEY", Phases = echo.Phases, LoopFrom = echo.LoopFrom, RewriteFinishSeconds = FinishSeconds, FinishPhase = echo.FinishPhase };
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            SpawnCore(world);
            story.SpawnTimer = 4f;
            story.Remaining = 5f; // first voice
        }

        public static Entity SpawnCore(World world)
        {
            const int size = 44;
            var core = world.CreateEntity();
            world.AddComponent(core, new PositionComponent(CorePoint.X - size / 2f, CorePoint.Y - size / 2f));
            world.AddComponent(core, new VelocityComponent());
            world.AddComponent(core, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            var stats = new StatsComponent(CoreHealth, 1f, 0f, 1f) { InvulnerableOverride = true };
            world.AddComponent(core, stats);
            world.AddComponent(core, new EnemyComponent());
            world.AddComponent(core, new FactionComponent(Faction.Enemy));
            world.AddComponent(core, new SeekTargetComponent(Faction.Player));
            world.AddComponent(core, new DeathDespawnComponent(1f));
            world.AddComponent(core, new ArenaBossComponent(ArenaBossKind.Brain));
            world.AddComponent(core, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 160f));
            world.AddComponent(core, new NavigationAssistComponent());
            world.AddComponent(core, new BossPresentationComponent("THE KEY"));
            world.AddComponent(core, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(core, new AttackWindupComponent(.5f));
            world.AddComponent(core, new ArenaVisualComponent(new Vector2(size), KeyColor, Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(core, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .15f));
            world.AddComponent(core, new StoryKeyCoreComponent());
            var recipe = Recipe();
            world.AddComponent(core, new BossPatternRunnerComponent(recipe, new Rectangle(Hall.X + 60, Hall.Y + 60, Hall.Width - 120, Hall.Height - 120), 2f));
            if (RewriteFinish.FromRecipe(recipe) is { } finish) world.AddComponent(core, finish);
            return core;
        }

        public static Entity Core(World world) => world.Query<StoryKeyCoreComponent, RewriteFinishComponent>().FirstOrDefault();
        public static int LocksTaken(World world) => world.Query<StoryKeyLockComponent, RewrittenObjectComponent>().Count();

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            RewriteFinish.Update(world, 0f);
            var core = Core(world);
            if (core != null && RewriteFinish.IsFinished(world, core))
            {
                ChorusMission.TakeBack(world, core);
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1);
                return StoryUpdate.Complete;
            }
            if (core == null) { StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1); return StoryUpdate.Complete; }
            // Taken locks stop writing back.
            foreach (var lockEntity in world.Query<StoryKeyLockComponent, RewrittenObjectComponent>().ToList())
                if (world.HasComponent<RewriteCasterComponent>(lockEntity)) world.RemoveComponent<RewriteCasterComponent>(lockEntity);
            int taken = LocksTaken(world);
            if (story.Elapsed > 4f) StoryRadio.Fire(world, ref story, "locks");
            if (taken >= 1) StoryRadio.Fire(world, ref story, "lock-1");
            if (taken >= 2) StoryRadio.Fire(world, ref story, "lock-2");
            var stats = world.GetComponent<StatsComponent>(core);
            bool open = taken >= 3;
            if (open && stats.InvulnerableOverride && !RewriteFinish.IsPinned(world, core))
            {
                stats.InvulnerableOverride = false;
                world.AddComponent(core, stats);
                StoryRadio.Fire(world, ref story, "locks-done");
                StoryKit.Explosion(1.3f);
            }
            if (RewriteFinish.IsPinned(world, core) && StoryRadio.Fire(world, ref story, "pinned")) VectorAudioService.PlayWarning();
            // The Chorus, home now: a voice comes to fly for you.
            story.Remaining -= deltaTime;
            var player = RouteKit.Player(world);
            if (story.Remaining <= 0f && player != null && RouteKit.Allies(world).Count < ArenaRewrite.MaxAllies(world))
            {
                story.Remaining = VoiceInterval;
                var voice = Act3Kit.SpawnInside(world, Hall, ArenaEnemyRole.Seeker);
                if (voice != null)
                {
                    world.AddComponent(voice, new ArenaNoExperienceDropComponent());
                    ArenaRewrite.Complete(world, player, voice);
                    StoryRadio.Fire(world, ref story, "voices");
                }
            }
            if (!RewriteFinish.IsPinned(world, core) && StoryKit.LivingEnemies(world) < 6)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 3f, 80, n => n % 3 == 0 ? ArenaEnemyRole.Hunter : n % 3 == 1 ? ArenaEnemyRole.Chaser : ArenaEnemyRole.Rayer);
            StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
            return StoryUpdate.Continue;
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var core = Core(world);
            if (core == null) return new MissionObjective("THE SEAL IS OPEN");
            if (RewriteFinish.IsPinned(world, core)) return new MissionObjective("WRITE THE KEY HOME").Note("CORE", "HOLD REWRITE", MissionObjective.Calm);
            int taken = LocksTaken(world);
            if (taken < 3) return new MissionObjective("REWRITE THE LOCKS").Counter("LOCKS", taken, 3).Note("CORE", "SEALED", MissionObjective.Warning);
            return new MissionObjective("BREAK THE SEAL CORE").Bar("CORE", Act3Kit.HealthFraction(world, core), null, MissionObjective.Warning);
        }
    }
}
