using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Checkpoints.Components;
using ECS_Base.Mechanics.CollapsingFloor.Components;
using ECS_Base.Mechanics.CollapsingFloor.Systems;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Escort.Components;
using ECS_Base.Mechanics.Lighting.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Navigation.Components;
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
    /// <summary>
    /// M06 DARK SECTOR: the sector is dark (Lighting mechanic). Light the four beacons by standing in their rings (each lit
    /// beacon keeps a wide area lit), then reach the exit. Seekers, Chargers and Bombers come out of the dark; enemy shots
    /// and a Bomber's lit fuse carry their own light. REWRITE (Act II): rewritten units carry light (moving lamps), and a
    /// captured NEEDLE scout waits by beacon 3: rewriting it unlocks the NEEDLE ship (optional; the objective is the
    /// beacons). Radio ids: beacon-1..beacon-3, beacons-done, rewrite-light, needle.
    /// </summary>
    public sealed partial class DarkSectorMission : StoryMissionScript
    {
        public static readonly Vector2 ExitPoint = new(2470, 800);
        public static readonly Vector2[] Beacons = { new(520, 300), new(1250, 1250), new(1950, 330), new(2250, 1250) };
        /// <summary>Overlay opacity far from any light: things out there are faint outlines, never gone.</summary>
        public const float Darkness = .9f;
        /// <summary>Within this distance of the player the cover never goes above <see cref="NearDarkness"/>.</summary>
        public const float ViewerRadius = 220f, NearDarkness = .5f;
        public const float PlayerLightRadius = 270f, LitBeaconRadius = 420f, UnlitBeaconRadius = 90f;
        /// <summary>The captured NEEDLE: in beacon C's light once it is lit, off the straight line to it.</summary>
        public static readonly Vector2 NeedlePoint = new(2170, 470);
        /// <summary>A faint glow on the captured unit, so it can be found before beacon C is lit.</summary>
        public const float NeedleGlowRadius = 60f;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            StoryKit.AddWall(world, new Rectangle(820, 24, 48, 620), wall);
            StoryKit.AddWall(world, new Rectangle(820, 900, 48, 676), wall);
            StoryKit.AddWall(world, new Rectangle(1600, 24, 48, 480), wall);
            StoryKit.AddWall(world, new Rectangle(1600, 760, 48, 816), wall);
            StoryKit.AddWall(world, new Rectangle(380, 1050, 220, 60), wall);
            StoryKit.AddWall(world, new Rectangle(1150, 560, 60, 260), wall);
            StoryKit.AddWall(world, new Rectangle(1250, 220, 200, 50), wall);
            StoryKit.AddWall(world, new Rectangle(2050, 700, 260, 60), wall);
            for (int i = 0; i < Beacons.Length; i++) AddBeacon(world, c, Beacons[i], i);

            var dark = world.CreateEntity();
            world.AddComponent(dark, new ArenaStoryObstacleComponent());
            world.AddComponent(dark, new DarknessComponent(Darkness, ViewerRadius, NearDarkness, new Color(5, 3, 12)));
        }

        private static readonly string[] BeaconNames = { "BEACON A", "BEACON B", "BEACON C", "BEACON D" };

        private static void AddBeacon(World world, StoryBuildContext context, Vector2 position, int beat)
        {
            float radiusScale = context.ZoneRadiusScale > 0f ? context.ZoneRadiusScale : 1f;
            float chargeScale = context.ZoneChargeScale > 0f ? context.ZoneChargeScale : 1f;
            var beacon = world.CreateEntity();
            world.AddComponent(beacon, new ArenaStoryObstacleComponent());
            world.AddComponent(beacon, new ArenaStoryPylonComponent(beat));
            world.AddComponent(beacon, new ArenaStoryBeaconComponent());
            world.AddComponent(beacon, new PositionComponent(position.X, position.Y));
            world.AddComponent(beacon, new UplinkZoneComponent(BeaconNames[beat % BeaconNames.Length], radius: 90f * radiusScale, chargeRate: 22f * chargeScale, decayRate: 4.5f));
            world.AddComponent(beacon, new LightSourceComponent(UnlitBeaconRadius, .6f, .3f));
            world.AddComponent(beacon, new ArenaVisualComponent(new Vector2(30f), new Color(38, 66, 86), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(beacon, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 2.0f));
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            foreach (var player in world.Query<PlayerComponent>().ToList())
                world.AddComponent(player, new LightSourceComponent(PlayerLightRadius, 1f, .42f, isViewer: true));
            SpawnNeedle(world);
        }

        /// <summary>The captured NEEDLE scout (a held Seeker): rewriting it unlocks the NEEDLE ship.</summary>
        public static Entity SpawnNeedle(World world)
        {
            var needle = StoryRewrite.SpawnHeldShape(world, ArenaEnemyRole.Seeker, NeedlePoint, ArenaRewriteTuning.WaitingShapeHealth, caged: false, Color.White);
            if (needle == null) return null;
            world.AddComponent(needle, new ArenaShipUnitComponent(ArenaShip.Needle));
            world.AddComponent(needle, new LightSourceComponent(NeedleGlowRadius, .55f, .3f));
            return needle;
        }

        /// <summary>The captured NEEDLE while it is still held (null once rewritten).</summary>
        public static Entity Needle(World world) => world.Query<ArenaShipUnitComponent, ArenaHeldShapeComponent>().FirstOrDefault();

        /// <summary>Anything you take back shines: rewritten units carry a light (moving lamps in the dark).</summary>
        public static void LightTheAllies(World world)
        {
            foreach (var ally in world.Query<ArenaRewrittenComponent>().ToList())
                if (!world.TryGetComponent<LightSourceComponent>(ally, out var light) || light.Radius < ArenaRewriteTuning.AllyLightRadius)
                    world.AddComponent(ally, new LightSourceComponent(ArenaRewriteTuning.AllyLightRadius, ArenaRewriteTuning.AllyLightIntensity, .35f));
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Capture, 4);

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            var s = story;
            var (captured, total) = StoryKit.UpdatePylons(world, new Color(255, 236, 150), beat =>
            {
                if (beat >= 1 && beat < Beacons.Length) StoryRadio.Fire(world, ref s, "beacon-" + beat);
                VectorAudioService.PlayUplinkComplete();
            });
            story = s;
            foreach (var beacon in world.Query<ArenaStoryBeaconComponent, ArenaStoryPylonComponent, LightSourceComponent>().ToList())
            {
                if (!world.GetComponent<ArenaStoryPylonComponent>(beacon).Lit) continue;
                var light = world.GetComponent<LightSourceComponent>(beacon);
                if (light.Radius >= LitBeaconRadius) continue;
                // The light blooms out over about a second.
                light.Radius = Math.Min(LitBeaconRadius, Math.Max(light.Radius, 120f) + 360f * deltaTime);
                light.Intensity = 1f; light.InnerFraction = .55f;
                world.AddComponent(beacon, light);
            }

            if (total > 0 && captured >= total && !StoryKit.HasExit(world))
            {
                StoryKit.AddExit(world, ExitPoint);
                foreach (var gate in world.Query<ArenaStoryExitBeaconComponent>().ToList())
                    world.AddComponent(gate, new LightSourceComponent(240f, 1f, .4f));
                StoryRadio.Fire(world, ref story, "beacons-done");
            }
            else if (!StoryKit.HasExit(world) && StoryKit.LivingEnemies(world) < 6)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 2.1f, 40, Hostile);

            LightTheThreats(world);
            LightTheAllies(world);
            if (story.Rewrites >= 1) StoryRadio.Fire(world, ref story, "rewrite-light");
            if ((story.ShipUnlocked & (1 << (int)ArenaShip.Needle)) != 0) StoryRadio.Fire(world, ref story, "needle");
            bool exit = StoryKit.HasExit(world);
            StoryObjective.Set(world, exit ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Capture, captured, Math.Max(1, total));
            return exit && StoryKit.PlayerReachedExit(world) ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        /// <summary>Spawn mix: Seekers, Chargers, Bombers (every third), with a Charger pair now and then.</summary>
        public static ArenaEnemyRole Hostile(int n) => n % 3 == 2 ? ArenaEnemyRole.Bomber : n % 4 == 1 ? ArenaEnemyRole.Charger : ArenaEnemyRole.Seeker;

        /// <summary>Fairness in the dark: hostile shots carry a small light, and a Bomber's lit fuse glows brighter as it burns.</summary>
        public static void LightTheThreats(World world)
        {
            foreach (var shot in world.Query<ArenaProjectileComponent>().ToList())
                if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned && !world.HasComponent<LightSourceComponent>(shot))
                    world.AddComponent(shot, new LightSourceComponent(44f, .85f, .25f));
            foreach (var bomber in world.Query<ProximityFuseComponent>().ToList())
            {
                var fuse = world.GetComponent<ProximityFuseComponent>(bomber);
                if (fuse.Armed) world.AddComponent(bomber, new LightSourceComponent(80f + 90f * fuse.Progress, .95f, .3f));
                else if (world.HasComponent<LightSourceComponent>(bomber)) world.RemoveComponent<LightSourceComponent>(bomber);
            }
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var objective = StoryKit.HasExit(world)
                ? new MissionObjective("REACH THE EXIT").Exit(world)
                : new MissionObjective("LIGHT THE BEACONS").Zones(world, "BEACONS");
            // The optional NEEDLE: pointed at once beacon C is lit (one quiet note, gone once it is yours).
            bool beaconC = world.Query<ArenaStoryBeaconComponent, ArenaStoryPylonComponent>().Any(b => world.GetComponent<ArenaStoryPylonComponent>(b).Beat == 2 && world.GetComponent<ArenaStoryPylonComponent>(b).Lit);
            return beaconC && Needle(world) != null ? objective.Add(new MissionObjectiveItem { Label = "BONUS: REWRITE THE SCOUT", Value = "BEACON C", Fraction = -1f, Color = MissionObjective.Bonus, Tint = true }) : objective;
        }
    }

    /// <summary>
    /// M07 COURIER: escort a slow data courier (a Tank you rewrote: it trusts you) along a winding path. It only moves while the player is within 200 px and
    /// stops while an enemy touches it; touching enemies and stray enemy shots damage it. Chasers and Seekers hunt the
    /// courier, Shooters and Sprayers open up from the flanks, Shielders cover them. Fails when the courier is destroyed.
    /// Radio ids: courier-half, courier-damaged / courier-critical (StoryDefense, 50% / 25%).
    /// </summary>
    public sealed class CourierMission : StoryMissionScript
    {
        public static readonly Vector2[] Path =
        {
            new(200, 700), new(800, 700), new(1100, 350), new(1700, 350), new(2000, 1050), new(2700, 1050), new(3000, 700), new(3250, 700)
        };
        public const float CourierHealth = 100f, CourierSpeed = 60f, LeashRadius = 200f, TouchRadius = 46f;
        /// <summary>Courier damage per second for each enemy touching it, and per enemy shot that reaches it.</summary>
        public const float TouchDamagePerSecond = 8f, ShotDamage = 5f;
        public const float CourierSize = 40f;

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            StoryKit.AddWall(world, new Rectangle(450, 420, 220, 50), wall);
            StoryKit.AddWall(world, new Rectangle(450, 950, 220, 50), wall);
            StoryKit.AddWall(world, new Rectangle(1300, 600, 60, 300), wall);
            StoryKit.AddWall(world, new Rectangle(1350, 120, 200, 50), wall);
            StoryKit.AddWall(world, new Rectangle(2300, 650, 60, 260), wall);
            StoryKit.AddWall(world, new Rectangle(2250, 1200, 240, 50), wall);
            StoryKit.AddWall(world, new Rectangle(2900, 320, 220, 50), wall);
            StoryKit.AddWall(world, new Rectangle(2900, 1000, 220, 50), wall);
            // Route markers: a dotted line of small diamonds shows where the courier will go.
            for (int i = 1; i < Path.Length; i++)
            {
                float length = Vector2.Distance(Path[i - 1], Path[i]);
                for (float d = 60f; d < length; d += 120f)
                {
                    Vector2 p = Vector2.Lerp(Path[i - 1], Path[i], d / length);
                    var dot = world.CreateEntity();
                    world.AddComponent(dot, new ArenaStoryObstacleComponent());
                    world.AddComponent(dot, new PositionComponent(p.X - 4f, p.Y - 4f));
                    world.AddComponent(dot, new ArenaVisualComponent(new Vector2(8f), new Color(60, 110, 120), Color.Black, 1f, ArenaGlyphType.Diamond));
                }
            }
            var end = Path[^1];
            var dock = world.CreateEntity();
            world.AddComponent(dock, new ArenaStoryObstacleComponent());
            world.AddComponent(dock, new PositionComponent(end.X - 30f, end.Y - 30f));
            world.AddComponent(dock, new ArenaVisualComponent(new Vector2(60f), new Color(255, 215, 112), Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(dock, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .12f, pulseFrequency: 1.6f));
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) => SpawnCourier(world);

        public static Entity SpawnCourier(World world)
        {
            var courier = world.CreateEntity();
            Vector2 start = Path[0];
            world.AddComponent(courier, new ArenaStoryObstacleComponent());
            world.AddComponent(courier, new ArenaStoryCourierComponent());
            world.AddComponent(courier, new PositionComponent(start.X - CourierSize / 2f, start.Y - CourierSize / 2f));
            // A collider gives it a size; without a VelocityComponent physics never moves it (the escort system does).
            world.AddComponent(courier, new ColliderComponent(new Rectangle(0, 0, (int)CourierSize, (int)CourierSize), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(courier, new StatsComponent(CourierHealth, 1f, 0f, 1f));
            world.AddComponent(courier, new EscortPayloadComponent(Path, CourierSpeed, LeashRadius, TouchRadius));
            world.AddComponent(courier, new ArenaHealthBarComponent("COURIER"));
            world.AddComponent(courier, new DamageFlashOnHitComponent(Color.White, .12f));
            // A rewritten Tank (approved revision): the Tank's octagon in your cyan.
            world.AddComponent(courier, new ArenaVisualComponent(new Vector2(CourierSize), ArenaRewriteTuning.AllyColor, Color.Black, 3f, ArenaArchetypes.Enemy(ArenaEnemyRole.Tank).Glyph));
            world.AddComponent(courier, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .08f, pulseFrequency: 2.6f));
            StoryDefense.Mark(world, courier, "COURIER", "courier-damaged", "courier-critical"); // vr3: alarm, edge marker, radio at 50% / 25%
            return courier;
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Defend, 100);

        public static bool TryGetCourier(World world, out Entity courier, out Vector2 center)
        {
            foreach (var e in world.Query<ArenaStoryCourierComponent, PositionComponent>())
            {
                courier = e;
                center = EntityBounds.Center(world, e, world.GetComponent<PositionComponent>(e).Value);
                return true;
            }
            courier = null; center = Vector2.Zero;
            return false;
        }

        /// <summary>Courier damage this frame: touching enemies (per second) plus shots that reach it (removed). Pure-ish: tests call it.</summary>
        public static float ApplyHits(World world, Entity courier, Vector2 center, float deltaTime)
        {
            float damage = 0f;
            foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent, StatsComponent>())
            {
                if (world.GetComponent<StatsComponent>(enemy).IsDead) continue;
                Vector2 c = EntityBounds.Center(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                float reach = TouchRadius + EntityBounds.Radius(world, enemy) * .5f;
                if (Vector2.DistanceSquared(c, center) <= reach * reach) damage += TouchDamagePerSecond * deltaTime;
            }
            foreach (var shot in world.Query<ArenaProjectileComponent, PositionComponent>().ToList())
            {
                if (world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) continue;
                Vector2 c = EntityBounds.Center(world, shot, world.GetComponent<PositionComponent>(shot).Value);
                if (Vector2.DistanceSquared(c, center) > (CourierSize * .5f + 6f) * (CourierSize * .5f + 6f)) continue;
                damage += ShotDamage;
                world.RemoveEntity(shot);
            }
            if (damage <= 0f) return 0f;
            var stats = world.GetComponent<StatsComponent>(courier);
            stats.Health = Math.Max(0f, stats.Health - damage);
            if (stats.Health <= 0f) stats.IsDead = true;
            world.AddComponent(courier, stats);
            if (world.TryGetComponent<DamageFlashOnHitComponent>(courier, out var flash))
                if (!world.HasComponent<DamageFlashComponent>(courier)) world.AddComponent(courier, new DamageFlashComponent(Color.White, flash.FlashColor, flash.Duration));
            return damage;
        }

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            if (!TryGetCourier(world, out var courier, out var center)) return StoryUpdate.Fail;
            ApplyHits(world, courier, center, deltaTime);
            var stats = world.GetComponent<StatsComponent>(courier);
            if (stats.IsDead || stats.Health <= 0f) { StoryKit.Explosion(1.4f); return StoryUpdate.Fail; }

            var payload = world.GetComponent<EscortPayloadComponent>(courier);
            if (payload.Progress >= .5f) StoryRadio.Fire(world, ref story, "courier-half");

            // Hunters go for the courier.
            foreach (var hunter in world.Query<ArenaStoryCourierHunterComponent>().ToList())
                world.AddComponent(hunter, new MoveTargetOverrideComponent(center));

            story.SpawnTimer -= deltaTime;
            if (story.SpawnTimer <= 0f)
            {
                story.SpawnTimer = 1.9f;
                if (StoryKit.LivingEnemies(world) < 8 && story.Spawned < 70) SpawnWave(world, ref story, mission, payload, center);
            }

            StoryObjective.Set(world, CampaignObjectiveType.Defend, (int)(payload.Progress * 100f), 100);
            return payload.Arrived ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        /// <summary>
        /// Spawn mix by count: Chaser / Seeker hunters on the courier, Shooter / Sprayer on the flanks of the road ahead,
        /// a Shielder every fifth.
        /// </summary>
        public static ArenaEnemyRole Hostile(int n) => (n % 5) switch
        {
            0 => ArenaEnemyRole.Chaser,
            1 => ArenaEnemyRole.Sprayer,
            2 => ArenaEnemyRole.Seeker,
            3 => ArenaEnemyRole.Shooter,
            _ => ArenaEnemyRole.Shielder,
        };

        public static bool IsHunter(ArenaEnemyRole role) => role == ArenaEnemyRole.Chaser || role == ArenaEnemyRole.Seeker;

        private static void SpawnWave(World world, ref ArenaStoryComponent story, StoryMission mission, EscortPayloadComponent payload, Vector2 courier)
        {
            var role = Hostile(story.Spawned++);
            Entity spawned;
            if (role == ArenaEnemyRole.Shooter || role == ArenaEnemyRole.Sprayer)
            {
                // Flank: 300 px to one side of the road, a little ahead of the courier.
                Vector2 next = payload.NextWaypoint < payload.Path.Length ? payload.Path[payload.NextWaypoint] : courier;
                Vector2 along = next - courier;
                along = along.LengthSquared() > 1f ? Vector2.Normalize(along) : Vector2.UnitX;
                Vector2 side = new Vector2(-along.Y, along.X) * (story.Spawned % 2 == 0 ? 1f : -1f);
                Vector2 at = courier + along * 220f + side * 300f;
                var sector = mission.Sector;
                at.X = MathHelper.Clamp(at.X, sector.Left + 70, sector.Right - 70);
                at.Y = MathHelper.Clamp(at.Y, sector.Top + 70, sector.Bottom - 70);
                spawned = ArenaRunSystem.SpawnEnemyAt(world, role, at);
                if (spawned != null) ArenaBossFactory.SpawnTelegraph(world, at, 22f, .5f);
            }
            else spawned = StoryKit.SpawnNearPlayer(world, mission.Sector, role);
            if (spawned != null && IsHunter(role)) world.AddComponent(spawned, new ArenaStoryCourierHunterComponent());
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var objective = new MissionObjective("ESCORT THE COURIER");
            if (!TryGetCourier(world, out var courier, out _)) return objective;
            var payload = world.GetComponent<EscortPayloadComponent>(courier);
            var stats = world.GetComponent<StatsComponent>(courier);
            float hull = Math.Clamp(stats.Health / CourierHealth, 0f, 1f);
            string state = payload.Blocked ? "BLOCKED" : !payload.LeaderNear ? "WAITING FOR YOU" : "MOVING";
            return objective.Bar("ROUTE", payload.Progress)
                .Bar(StoryDefense.State(world, courier).IsUnderAttack ? "COURIER UNDER ATTACK" : "COURIER HULL", hull,
                    color: hull > .5f ? (StoryDefense.State(world, courier).IsUnderAttack ? MissionObjective.Warning : MissionObjective.Calm) : hull > .25f ? MissionObjective.Warning : MissionObjective.Danger)
                .Note("STATUS", state, payload.Blocked || !payload.LeaderNear ? MissionObjective.Warning : (Color?)null);
        }
    }

    /// <summary>
    /// M08 ECHO: a duel with a rival VECTOR unit in a small pillared arena. ECHO runs <see cref="ArenaBossRecipes.Echo"/>
    /// (strafe, Spread Shot, telegraphed dash, Piercer, Ray Gun; faster below 50%). At 50% it calls four Seekers.
    /// Approved revision: damage alone cannot win. At 0 ECHO is pinned (the generic boss rewrite finish,
    /// Conversion/RewriteFinish, driven by the recipe): unhurtable, still, a final volley going, until you hold REWRITE on
    /// it for <see cref="ArenaRewriteTuning.EchoFinishSeconds"/>. Letting go or drifting out of reach resets the channel.
    /// The finish frees ECHO (it leaves in a cyan burst, no kill) and unlocks the ECHO ship. Radio ids: boss-50, pinned.
    /// </summary>
    public sealed partial class EchoMission : StoryMissionScript
    {
        public const float EchoHealth = 320f;
        public const string EchoName = "ECHO // UNIT 01";
        public const int HalfSeekers = 4;
        public static readonly Color EchoColor = new(236, 92, 214);

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            StoryKit.AddWall(world, new Rectangle(420, 320, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1290, 320, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(420, 790, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(1290, 790, 90, 90), wall);
            StoryKit.AddWall(world, new Rectangle(870, 570, 60, 60), wall);
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission) => SpawnEcho(world, mission.Sector);

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        public static Entity SpawnEcho(World world, Rectangle sector)
        {
            const int size = 32;
            var echo = world.CreateEntity();
            world.AddComponent(echo, new PositionComponent(sector.Center.X - size / 2f, sector.Top + 200));
            world.AddComponent(echo, new VelocityComponent());
            world.AddComponent(echo, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(echo, new StatsComponent(EchoHealth, 1f, 0f, 1f));
            world.AddComponent(echo, new EnemyComponent());
            world.AddComponent(echo, new FactionComponent(Faction.Enemy));
            world.AddComponent(echo, new SeekTargetComponent(Faction.Player));
            world.AddComponent(echo, new DeathDespawnComponent(1f));
            // Brain = the purple boss family: its telegraph colour suits ECHO's magenta.
            world.AddComponent(echo, new ArenaBossComponent(ArenaBossKind.Brain));
            world.AddComponent(echo, new ArenaEnemyComponent(ArenaEnemyRole.Tank, 175f));
            world.AddComponent(echo, new NavigationAssistComponent());
            world.AddComponent(echo, new BossPresentationComponent(EchoName));
            world.AddComponent(echo, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(echo, new AttackWindupComponent(.5f));
            world.AddComponent(echo, new ArenaVisualComponent(new Vector2(size), EchoColor, Color.Black, 2.5f));
            world.AddComponent(echo, new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .2f));
            var arena = new Rectangle(sector.X + 24, sector.Y + 24, sector.Width - 48, sector.Height - 48);
            var recipe = ArenaBossRecipes.Echo();
            world.AddComponent(echo, new BossPatternRunnerComponent(recipe, arena, 1.6f));
            if (ECS_Base.Mechanics.Conversion.Data.RewriteFinish.FromRecipe(recipe) is { } finish) world.AddComponent(echo, finish);
            world.AddComponent(echo, new ECS_Base.Mechanics.Codex.Components.CodexSubjectComponent(
                Codex.VectorCodexIds.Boss(Codex.VectorCodexBoss.Echo), countsKill: true, tracksTime: true, discoverOnSpawn: true));
            return echo;
        }

        /// <summary>ECHO (living, pinned or not; null once freed).</summary>
        public static Entity Echo(World world) =>
            world.Query<ArenaBossComponent, ECS_Base.Mechanics.Conversion.Components.RewriteFinishComponent>().FirstOrDefault();

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            // Pin first: damage dealt after this frame's pin check must never read as a kill here.
            ECS_Base.Mechanics.Conversion.Data.RewriteFinish.Update(world, 0f);
            var echo = Echo(world);
            if (echo != null && ECS_Base.Mechanics.Conversion.Data.RewriteFinish.IsFinished(world, echo))
            {
                Free(world, echo);
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 1, 1);
                return StoryUpdate.Complete;
            }
            // The boss bar already reads PINNED (the finish phase's name): one NOVA line and a cue.
            if (echo != null && ECS_Base.Mechanics.Conversion.Data.RewriteFinish.IsPinned(world, echo) && StoryRadio.Fire(world, ref story, "pinned"))
                VectorAudioService.PlayWarning();
            bool alive = false;
            foreach (var boss in world.Query<ArenaBossComponent, StatsComponent, PositionComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (stats.IsDead || stats.Health <= 0f) continue;
                alive = true;
                if (!story.HalfEventSent && stats.HealthPercentage <= .5f)
                {
                    story.HalfEventSent = true;
                    StoryRadio.Fire(world, ref story, "boss-50");
                    Vector2 center = EntityBounds.Center(world, boss, world.GetComponent<PositionComponent>(boss).Value);
                    SpawnSeekers(world, mission.Sector, center);
                }
            }
            StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
            // ECHO cannot die (it is pinned instead); a missing ECHO without a finish is not a win either.
            return StoryUpdate.Continue;
        }

        /// <summary>
        /// The finish landed: ECHO's signal comes back clean. It leaves in the rewrite flash (ArenaRewrite drew it as the
        /// channel landed; no kill, no explosion), its last shots vanish, and the ECHO ship unlocks.
        /// </summary>
        public static void Free(World world, Entity echo)
        {
            world.RemoveEntity(echo);
            foreach (var shot in world.Query<ArenaProjectileComponent>().ToList())
                if (!world.GetComponent<ArenaProjectileComponent>(shot).IsPlayerOwned) world.RemoveEntity(shot);
            ArenaObjectRewrites.UnlockShip(world, ArenaShip.Echo);
            StoryKit.Explosion(1.2f);
        }

        /// <summary>ECHO calls in the Seekers at 50% (a ring around it, kept inside the arena).</summary>
        public static void SpawnSeekers(World world, Rectangle sector, Vector2 center)
        {
            for (int i = 0; i < HalfSeekers; i++)
            {
                float angle = i * MathF.Tau / HalfSeekers + .4f;
                Vector2 at = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 90f;
                at.X = MathHelper.Clamp(at.X, sector.Left + 60, sector.Right - 60);
                at.Y = MathHelper.Clamp(at.Y, sector.Top + 60, sector.Bottom - 60);
                var seeker = ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Seeker, at);
                if (seeker != null) world.AddComponent(seeker, new ArenaNoExperienceDropComponent());
                ArenaBossFactory.SpawnTelegraph(world, at, 18f, .45f);
            }
            VectorAudioService.PlayWarning();
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            var echo = Echo(world);
            if (echo != null && ECS_Base.Mechanics.Conversion.Data.RewriteFinish.IsPinned(world, echo))
                return new MissionObjective("FREE ECHO").Note("HOLD REWRITE ON ECHO", string.Empty, MissionObjective.Calm);
            return new MissionObjective("BREAK ECHO'S HULL").Note(story.HalfEventSent ? "CLEAR THE SEEKERS OR IGNORE THEM" : "READ THE WIND-UP, THEN MOVE");
        }
    }

    /// <summary>
    /// M09 COLLAPSE: a 12x8 grid of floor sections falls away in waves from the edges (each wave flashes 3.5 s first).
    /// Falling costs 1 HP and puts you back on the nearest solid section. Approved revision: the three anchor nodes are
    /// rewritten, not destroyed (they cannot be broken), in order (only the lowest one is exposed and rewritable), working
    /// inward, while Tanks press and Turrets hold the core. Each anchor taken holds the floor round it (a 5x5 block of
    /// sections never falls). The last anchor is the ANCHOR unit: rewriting it unlocks the ANCHOR ship and ends the
    /// mission. Radio ids: collapse-warning, edges, anchor-1, anchor-2, fell.
    /// </summary>
    public sealed class CollapseMission : StoryMissionScript
    {
        public const int Columns = 12, Rows = 8, TileSize = 180, StableRing = 3;
        public const float FirstWarning = 10f, WaveInterval = 22f, WarningSeconds = 3.5f;
        public const int AnchorKind = 4;
        public const float AnchorHealth = 140f, FallDamage = 1f, FallInvulnerability = 1.2f;
        /// <summary>Anchor order: outer ring first, then inward.</summary>
        public static readonly Vector2[] Anchors = { new(450, 1080), new(1710, 450), new(1080, 720) };
        public static readonly Vector2[] Turrets = { new(810, 630), new(1350, 810), new(1500, 450) };
        public static readonly Color ExposedColor = new(255, 176, 80), LockedColor = new(90, 110, 140);

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            StoryKit.AddOuterWalls(world, c.Mission.Sector, wall);
            var clock = world.CreateEntity();
            world.AddComponent(clock, new ArenaStoryObstacleComponent());
            world.AddComponent(clock, new CollapsingFloorClockComponent(true));
            foreach (var tile in BuildTiles(c.Mission.Sector))
            {
                var e = world.CreateEntity();
                world.AddComponent(e, new ArenaStoryObstacleComponent());
                world.AddComponent(e, tile);
            }
            // Cover in the core.
            StoryKit.AddWall(world, new Rectangle(960, 560, 50, 40), wall);
            StoryKit.AddWall(world, new Rectangle(1150, 840, 50, 40), wall);
            for (int i = 0; i < Anchors.Length; i++) AddAnchor(world, i);
        }

        /// <summary>An anchor node: unbreakable (it is rewritten, not destroyed); the last one is bigger (the ANCHOR unit).</summary>
        public static Entity AddAnchor(World world, int order)
        {
            bool unit = order == Anchors.Length - 1;
            var node = StoryKit.AddNode(world, Anchors[order], AnchorKind, order, AnchorHealth, order == 0 ? ExposedColor : LockedColor, size: unit ? 58f : 50f, glyph: ArenaGlyphType.Hexagon);
            world.AddComponent(node, new ArenaStoryAnchorComponent(order));
            var stats = world.GetComponent<StatsComponent>(node);
            stats.InvulnerableOverride = true; // your shots do nothing: take it back instead
            world.AddComponent(node, stats);
            return node;
        }

        /// <summary>The rewrite each anchor takes (the last is the ANCHOR unit: it unlocks the ship).</summary>
        public static RewritableComponent RewriteFor(int order) => order == Anchors.Length - 1
            ? new RewritableComponent(ArenaObjectRewrites.AnchorUnit, ArenaRewriteTuning.AnchorUnitSeconds)
            : new RewritableComponent(ArenaObjectRewrites.Anchor, ArenaRewriteTuning.AnchorSeconds);

        /// <summary>Anchors rewritten so far.</summary>
        public static int Taken(World world) =>
            world.Query<ArenaStoryAnchorComponent, RewrittenObjectComponent>().Count();

        /// <summary>The floor: ring r (tiles from the nearest edge) warns at 10 + 22r s and falls 3.5 s later; rings &gt;= 3 are the stable core.</summary>
        public static IEnumerable<CollapsingFloorTileComponent> BuildTiles(Rectangle sector)
        {
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                {
                    var (warn, fall, wave) = CollapsingFloorSystem.RingSchedule(column, row, Columns, Rows, StableRing, FirstWarning, WaveInterval, WarningSeconds);
                    yield return new CollapsingFloorTileComponent(new Rectangle(sector.X + column * TileSize, sector.Y + row * TileSize, TileSize, TileSize), warn, fall, wave);
                }
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            foreach (var player in world.Query<PlayerComponent>().ToList()) world.AddComponent(player, new FloorWalkerComponent());
            foreach (var at in Turrets) ArenaRunSystem.SpawnEnemyAt(world, ArenaEnemyRole.Turret, at);
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Eliminate, 3);

        /// <summary>CollapsingFloorSystem callback: 1 HP, short i-frames, back on the nearest solid section.</summary>
        public static void OnFell(World world, Entity walker, Vector2 safePoint, StatsSystem statsSystem)
        {
            if (!world.HasComponent<PlayerComponent>(walker)) return;
            Vector2 half = world.TryGetComponent<ColliderComponent>(walker, out var collider) ? new Vector2(collider.Bounds.Width, collider.Bounds.Height) * .5f : new Vector2(14f);
            if (world.TryGetComponent<PositionComponent>(walker, out var position)) { position.Value = safePoint - half; world.AddComponent(walker, position); }
            if (world.TryGetComponent<VelocityComponent>(walker, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(walker, velocity); }
            if (world.TryGetComponent<StatsComponent>(walker, out var stats) && !stats.IsInvulnerable)
            {
                if (statsSystem != null) statsSystem.ApplyDamage(world, walker, FallDamage);
                else { stats.Health = Math.Max(0f, stats.Health - FallDamage); if (stats.Health <= 0f) stats.IsDead = true; world.AddComponent(walker, stats); }
            }
            InvulnerabilitySystem.Grant(world, walker, FallInvulnerability);
            VectorAudioService.PlayHit();
            // Said once per attempt (not called from inside the Story loop, so writing the story back here is safe).
            if (ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story) && StoryRadio.Fire(world, ref story, "fell"))
                world.AddComponent(storyEntity, story);
        }

        private static List<CollapsingFloorTileComponent> Tiles(World world) =>
            world.Query<CollapsingFloorTileComponent>().Select(e => world.GetComponent<CollapsingFloorTileComponent>(e)).ToList();

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            float clock = 0f;
            foreach (var e in world.Query<CollapsingFloorClockComponent>()) { clock = world.GetComponent<CollapsingFloorClockComponent>(e).Elapsed; break; }
            if (clock >= FirstWarning) StoryRadio.Fire(world, ref story, "collapse-warning");
            if (clock >= FirstWarning + WarningSeconds) StoryRadio.Fire(world, ref story, "edges");

            // Anchors: only the lowest one not yet rewritten is exposed (and rewritable).
            var anchors = world.Query<ArenaStoryAnchorComponent>().ToList();
            int destroyed = 0, exposed = int.MaxValue;
            foreach (var a in anchors)
            {
                if (world.HasComponent<RewrittenObjectComponent>(a)) { destroyed++; continue; }
                exposed = Math.Min(exposed, world.GetComponent<ArenaStoryAnchorComponent>(a).Order);
            }
            foreach (var a in anchors)
            {
                if (world.HasComponent<RewrittenObjectComponent>(a)) continue;
                int order = world.GetComponent<ArenaStoryAnchorComponent>(a).Order;
                bool open = order == exposed;
                if (open == world.HasComponent<RewritableComponent>(a)) continue;
                if (open) world.AddComponent(a, RewriteFor(order)); else world.RemoveComponent<RewritableComponent>(a);
                if (world.TryGetComponent<ArenaVisualComponent>(a, out var visual)) { visual.FillColor = open ? ExposedColor : LockedColor; world.AddComponent(a, visual); }
            }
            if (destroyed >= 1) StoryRadio.Fire(world, ref story, "anchor-1");
            if (destroyed >= 2) StoryRadio.Fire(world, ref story, "anchor-2");

            var tiles = Tiles(world);
            // Respawns (after a lost ship) land on solid floor near where the player was.
            foreach (var player in world.Query<PlayerComponent, RespawnPointComponent, FloorWalkerComponent>().ToList())
            {
                var walker = world.GetComponent<FloorWalkerComponent>(player);
                var respawn = world.GetComponent<RespawnPointComponent>(player);
                Vector2 safe = CollapsingFloorSystem.SafePoint(tiles, walker.HasSafe ? walker.LastSafe : StoryKit.PlayerCenter(world));
                respawn.Position = safe - new Vector2(14f);
                world.AddComponent(player, respawn);
            }

            if (StoryKit.LivingEnemies(world) < 7)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 2.6f, 30, Hostile, spawned => KeepOnSolidFloor(world, spawned, tiles));

            int total = anchors.Count;
            StoryObjective.Set(world, CampaignObjectiveType.Eliminate, destroyed, Math.Max(1, total));
            if (total > 0 && destroyed >= total)
            {
                foreach (var e in world.Query<CollapsingFloorClockComponent>().ToList())
                {
                    var c = world.GetComponent<CollapsingFloorClockComponent>(e); c.Running = false; world.AddComponent(e, c);
                }
                StoryKit.Explosion(1.8f);
                return StoryUpdate.Complete;
            }
            return StoryUpdate.Continue;
        }

        /// <summary>Tanks mostly, a Seeker every fourth.</summary>
        public static ArenaEnemyRole Hostile(int n) => n % 4 == 3 ? ArenaEnemyRole.Seeker : ArenaEnemyRole.Tank;

        private static void KeepOnSolidFloor(World world, Entity enemy, List<CollapsingFloorTileComponent> tiles)
        {
            if (!world.TryGetComponent<PositionComponent>(enemy, out var position)) return;
            Vector2 center = EntityBounds.Center(world, enemy, position.Value);
            if (CollapsingFloorSystem.StateUnder(tiles, center) == FloorTileState.Solid) return;
            Vector2 safe = CollapsingFloorSystem.SafePoint(tiles, center);
            position.Value += safe - center;
            world.AddComponent(enemy, position);
        }

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            int total = world.Query<ArenaStoryAnchorComponent>().Count();
            float clock = 0f;
            foreach (var e in world.Query<CollapsingFloorClockComponent>()) { clock = world.GetComponent<CollapsingFloorClockComponent>(e).Elapsed; break; }
            var objective = new MissionObjective("REWRITE THE ANCHORS").Counter("ANCHORS", Taken(world), total);
            for (int ring = 0; ring < StableRing; ring++)
            {
                float warn = FirstWarning + ring * WaveInterval;
                if (clock < warn) return objective.Note("NEXT COLLAPSE", $"{MathF.Ceiling(warn - clock):0} s");
                if (clock < warn + WarningSeconds) return objective.Note("SECTIONS FALLING", string.Empty, MissionObjective.Warning);
            }
            return objective;
        }
    }

    /// <summary>
    /// M10 THE DIVIDER: a 4400 px trench with side alcoves and two blast gates (shoot or rewrite their generators). The
    /// Divider (the Arcade boss, 30 segments that split into independent heads) emerges behind the player and hunts them
    /// east. Approved revision: its short split pieces are rewritable (ArenaRewriteDivider: a piece turns on the rest; the
    /// boss bar is the sum of the hostile pieces, so rewriting the last ones also brings it down), and two blinking trench
    /// lasers can be rewritten to burn the Divider instead of you. Destroy it, then reach the way down at the far end.
    /// Radio ids: gate-1-open, gate-2-open, boss-50, divider-down, pieces, lasers.
    /// </summary>
    public sealed class DividerMission : StoryMissionScript
    {
        public const int CorridorTop = 110, CorridorBottom = 610;
        public const float SpawnDelay = 2.5f;
        public static readonly Vector2 ExitPoint = new(4290, 360);
        /// <summary>Alcove x positions in the top and bottom walls (180 px wide pockets).</summary>
        public static readonly int[] TopAlcoves = { 700, 1900, 3200 }, BottomAlcoves = { 1250, 2500, 3700 };
        public const int AlcoveWidth = 180;
        public static readonly Rectangle SpawnArea = new(140, 160, 400, 400);
        /// <summary>The two trench lasers (x), emitters on the top wall.</summary>
        public static readonly int[] LaserColumns = { 2420, 3820 };

        public override void Build(World world, StoryBuildContext c)
        {
            var wall = c.Accent;
            var sector = c.Mission.Sector;
            StoryKit.AddOuterWalls(world, sector, wall);
            // Darker, cooler bands than the Divider's green so its silhouette always reads against the walls.
            var band = new Color(46, 54, 80);
            AddBand(world, sector, 24, CorridorTop, TopAlcoves, band);
            AddBand(world, sector, CorridorBottom, sector.Bottom - 24, BottomAlcoves, band);
            // Gate 1 and its generator.
            StoryKit.AddBlastGate(world, new Rectangle(1600, CorridorTop, 40, CorridorBottom - CorridorTop), 1, new Color(255, 130, 90));
            AddGenerator(world, new Vector2(1530, 200), 1, 50f);
            // Gate 2 and its generator.
            StoryKit.AddBlastGate(world, new Rectangle(3000, CorridorTop, 40, CorridorBottom - CorridorTop), 2, new Color(255, 130, 90));
            AddGenerator(world, new Vector2(2930, 520), 2, 60f);
            // Trench lasers across the corridor, out of phase; their emitters on the top wall can be rewritten.
            for (int i = 0; i < LaserColumns.Length; i++)
                StoryKit.AddRewritableLaser(world, new Vector2(LaserColumns[i], CorridorTop + 4), new Vector2(LaserColumns[i], CorridorBottom - 4), 3.0f, 1.3f, damage: 1f, phaseOffset: i * 1.5f);
            // A few pillars to break line of sight.
            StoryKit.AddWall(world, new Rectangle(2200, 330, 60, 60), wall);
            StoryKit.AddWall(world, new Rectangle(3550, 300, 60, 120), wall);
        }

        /// <summary>A gate generator: shoot it, or rewrite it (ArenaObjectRewrites.Gate) and its gate opens.</summary>
        private static Entity AddGenerator(World world, Vector2 at, int gate, float health)
        {
            var node = StoryKit.AddNode(world, at, nodeKind: 0, index: gate, maxHealth: health, new Color(255, 110, 90));
            world.AddComponent(node, new RewritableComponent(ArenaObjectRewrites.Gate, ArenaRewriteTuning.GateSeconds));
            return node;
        }

        /// <summary>A wall band between y0 and y1 along the trench, with gaps (alcoves) at the given x positions.</summary>
        private static void AddBand(World world, Rectangle sector, int y0, int y1, int[] alcoves, Color color)
        {
            int x = sector.Left + 24;
            foreach (int alcove in alcoves.OrderBy(a => a))
            {
                if (alcove > x) StoryKit.AddWall(world, new Rectangle(x, y0, alcove - x, y1 - y0), color);
                x = alcove + AlcoveWidth;
            }
            if (sector.Right - 24 > x) StoryKit.AddWall(world, new Rectangle(x, y0, sector.Right - 24 - x, y1 - y0), color);
        }

        public override void Start(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            story.FinaleCollapseRemaining = SpawnDelay;
            ArenaBossFactory.SpawnTelegraph(world, SpawnArea.Center.ToVector2(), 150f, SpawnDelay);
        }

        public override CampaignObjectiveComponent CreateObjective(int route) => new(CampaignObjectiveType.Boss, 1);

        /// <summary>Spawns the Divider in <see cref="SpawnArea"/>; its invisible controller is tagged so the Story clears it.</summary>
        public static Entity SpawnDivider(World world)
        {
            ArenaBossSystem.SpawnBoss(world, SpawnArea, ArenaBossKind.Worm, false);
            Entity controller = null;
            foreach (var e in world.Query<ArenaBossComponent, HealthPoolComponent>().ToList())
            {
                if (!world.HasComponent<ArenaStoryObstacleComponent>(e)) world.AddComponent(e, new ArenaStoryObstacleComponent());
                world.AddComponent(e, new BossPresentationComponent("THE DIVIDER"));
                controller = e;
            }
            HealthPoolSystem.Aggregate(world);
            return controller;
        }

        public override StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            // Gates open when their generator dies (as in DEBRIS RUN).
            foreach (var nodeEntity in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>().ToList())
            {
                var node = world.GetComponent<ArenaStoryDestructibleNodeComponent>(nodeEntity);
                var stats = world.GetComponent<StatsComponent>(nodeEntity);
                if (node.NodeKind != 0 || (!stats.IsDead && stats.Health > 0f)) continue;
                foreach (var gateEntity in world.Query<ArenaStoryBlastGateComponent>().ToList())
                {
                    if (world.GetComponent<ArenaStoryBlastGateComponent>(gateEntity).GateId != node.Index) continue;
                    world.RemoveEntity(gateEntity);
                    StoryKit.Explosion(1.2f);
                }
            }
            // However a gate went (shot or rewritten generator), say so once.
            var shut = world.Query<ArenaStoryBlastGateComponent>().Select(g => world.GetComponent<ArenaStoryBlastGateComponent>(g).GateId).ToHashSet();
            for (int gate = 1; gate <= 2; gate++) if (!shut.Contains(gate)) StoryRadio.Fire(world, ref story, $"gate-{gate}-open");
            if (StoryKit.PlayerCenter(world).X > LaserColumns[0] - 260f) StoryRadio.Fire(world, ref story, "lasers");
            // The first rewritable piece: one NOVA line (checked until it is said).
            if (story.Stage == 0 && world.Query<ArenaWormSegmentComponent>().ToList().Any(e => ArenaRewriteDivider.CanRewrite(world, e)))
            {
                story.Stage = 1;
                StoryRadio.Fire(world, ref story, "pieces");
            }

            if (!story.FirstEventSent)
            {
                story.FinaleCollapseRemaining -= deltaTime;
                if (story.FinaleCollapseRemaining <= 0f)
                {
                    story.FirstEventSent = true;
                    SpawnDivider(world);
                    CameraShake(world);
                    StoryKit.Explosion(1.5f);
                }
                StoryObjective.Set(world, CampaignObjectiveType.Boss, 0, 1);
                return StoryUpdate.Continue;
            }

            float health = 0f;
            bool alive = false;
            foreach (var boss in world.Query<ArenaBossComponent, HealthPoolComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(boss);
                if (story.Remaining <= 0f) story.Remaining = Math.Max(1f, stats.MaxHealth);
                health = stats.Health;
                alive = !stats.IsDead && stats.Health > 0f;
            }
            // The pool's max drops as segments are removed, so measure against the health it started with.
            if (alive && story.Remaining > 0f && health <= story.Remaining * .5f) StoryRadio.Fire(world, ref story, "boss-50");

            if (!alive && !story.FinaleCollapseStarted)
            {
                story.FinaleCollapseStarted = true;
                foreach (var e in world.Query<ArenaBossComponent, HealthPoolComponent>().ToList()) world.RemoveEntity(e);
                StoryKit.AddExit(world, ExitPoint);
                StoryRadio.Fire(world, ref story, "divider-down");
                StoryKit.Explosion(2f);
            }

            // Past the first gate, a trickle of Seekers joins the hunt.
            bool pastGate = StoryKit.PlayerCenter(world).X > 1640f;
            if (pastGate && LivingEscorts(world) < 4)
                StoryKit.SpawnOnTimer(world, ref story, mission, deltaTime, 3.4f, 14, n => n % 3 == 2 ? ArenaEnemyRole.Hunter : ArenaEnemyRole.Seeker);

            bool done = story.FinaleCollapseStarted && StoryKit.PlayerReachedExit(world);
            StoryObjective.Set(world, story.FinaleCollapseStarted ? CampaignObjectiveType.ReachExit : CampaignObjectiveType.Boss, done || story.FinaleCollapseStarted ? 1 : 0, 1);
            return done ? StoryUpdate.Complete : StoryUpdate.Continue;
        }

        /// <summary>Living hostiles that are not part of the Divider's body.</summary>
        public static int LivingEscorts(World world)
        {
            int n = 0;
            foreach (var e in world.Query<ArenaEnemyComponent, StatsComponent>())
                if (!world.HasComponent<ArenaWormSegmentComponent>(e) && !world.GetComponent<StatsComponent>(e).IsDead) n++;
            return n;
        }

        private static void CameraShake(World world) => ECS_Base.Mechanics.Camera.Systems.CameraShakeSystem.TriggerShake(world, .3f);

        public override MissionObjective Objective(World world, ArenaStoryComponent story)
        {
            int gates = world.Query<ArenaStoryBlastGateComponent>().Count();
            MissionObjective objective;
            if (story.FinaleCollapseStarted) objective = new MissionObjective("TAKE THE WAY DOWN").Exit(world);
            else if (!story.FirstEventSent) return new MissionObjective("SOMETHING IS COMING UP THE TRENCH");
            else objective = new MissionObjective("DESTROY THE DIVIDER");
            return gates > 0 ? objective.Note("BLAST GATES", $"{gates} SHUT", MissionObjective.Warning) : objective;
        }
    }
}
