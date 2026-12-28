using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story.Missions
{
    public enum StoryUpdate { Continue, Complete, Fail }

    /// <summary>What a script needs while building its arena.</summary>
    public readonly struct StoryBuildContext
    {
        public StoryMission Mission { get; init; }
        public int Route { get; init; }
        public Color Accent { get; init; }
        /// <summary>Capture-zone radius / charge multipliers (Magnet Lens attachment).</summary>
        public float ZoneRadiusScale { get; init; }
        public float ZoneChargeScale { get; init; }
    }

    /// <summary>
    /// Arena builder and rules for one kind of Story mission. Text, spawn points, checkpoints and radio live in
    /// <see cref="StoryMission"/>; a script only places geometry, runs the objective, and reports progress.
    /// Scripts are stateless: per-attempt state lives on <see cref="ArenaStoryComponent"/> (Spawned, SpawnTimer, Remaining,
    /// Phase flags) and on the entities they build. Mid-mission radio: <see cref="StoryRadio.Fire"/> with a trigger id from the mission data.
    /// </summary>
    public abstract class StoryMissionScript
    {
        /// <summary>Walls, objectives, hazards (cleared automatically between attempts: tag them with ArenaStoryObstacleComponent via <see cref="StoryKit"/>).</summary>
        public abstract void Build(World world, StoryBuildContext context);

        /// <summary>After the player is placed: spawn relays, bosses, first enemies.</summary>
        public virtual void Start(World world, ref ArenaStoryComponent story, StoryMission mission) { }

        public abstract CampaignObjectiveComponent CreateObjective(int route);

        /// <summary>One frame of the mission. Must not write <paramref name="story"/> back itself: the caller does.</summary>
        public abstract StoryUpdate Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime);

        /// <summary>HUD objective panel: the objective plus up to three progress lines (bars or counters).</summary>
        public abstract MissionObjective Objective(World world, ArenaStoryComponent story);

        /// <summary>
        /// Route map: the rule of this mission's hidden objective (StoryMission.Secret), once a frame and once more with
        /// <paramref name="completing"/> = true as the mission is cleared. Mark the player near (NoteNear), earn it
        /// (Earn / Count) or break it (Fail); <paramref name="run"/> carries this attempt's hits and allies killed.
        /// </summary>
        public virtual void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref ECS_Base.Mechanics.Campaign.Data.HiddenObjective secret, bool completing) { }

        /// <summary>
        /// The objective panel's lines for the hidden objective once the player has been near it (at most
        /// <see cref="MissionObjective.SecretItems"/>): what to do in plain words, and its progress or failure. Null = the
        /// generic line from StorySecrets.Decorate (label + counter / HOLDING / LOST / ROUTE OPEN).
        /// </summary>
        public virtual MissionObjectiveItem[] SecretLines(World world, ArenaStoryComponent story, StorySecretRunComponent run, StorySecret secret) => null;
    }

    /// <summary>One progress line of a <see cref="MissionObjective"/>.</summary>
    public readonly struct MissionObjectiveItem
    {
        public string Label { get; init; }
        public string Value { get; init; }
        /// <summary>0..1 draws a bar; negative: a plain counter / note.</summary>
        public float Fraction { get; init; }
        public Color? Color { get; init; }
        public bool Done { get; init; }
        /// <summary>Draw the label and value in <see cref="Color"/> (bonus lines; losses in red), not only the bar.</summary>
        public bool Tint { get; init; }
        public override string ToString() => string.IsNullOrEmpty(Value) ? Label : string.IsNullOrEmpty(Label) ? Value : $"{Label} {Value}";
    }

    /// <summary>
    /// What a mission shows in the HUD objective panel. Scripts build it every frame:
    /// <c>new MissionObjective("ESCORT THE COURIER").Bar("ROUTE", .4f).Counter("PYLONS", 1, 3)</c>.
    /// </summary>
    public sealed class MissionObjective
    {
        /// <summary>Lines a mission script may show (its own objective).</summary>
        public const int MaxItems = 3;
        /// <summary>Extra lines kept for the hidden objective (StorySecrets.Decorate), so it is never squeezed out.</summary>
        public const int SecretItems = 2;
        public static readonly Color Warning = new Color(255, 169, 105);
        /// <summary>Lost / failing: red (an ally killed, a relay almost gone).</summary>
        public static readonly Color Danger = new Color(255, 84, 92);
        /// <summary>Bonus lines (hidden objectives, optional captures): gold, so they read apart from the mission's own lines.</summary>
        public static readonly Color Bonus = new Color(240, 208, 120);
        /// <summary>A broken optional objective: grey.</summary>
        public static readonly Color Lost = new Color(140, 150, 170);
        public static readonly Color Calm = new Color(126, 225, 246);

        public string Title { get; }
        public System.Collections.Generic.List<MissionObjectiveItem> Items { get; } = new System.Collections.Generic.List<MissionObjectiveItem>();

        public MissionObjective(string title) { Title = title ?? string.Empty; }

        public MissionObjective Add(MissionObjectiveItem item) { if (Items.Count < MaxItems) Items.Add(item); return this; }

        /// <summary>A hidden-objective line: goes after the script's lines, up to <see cref="SecretItems"/> of them.</summary>
        public MissionObjective AddSecret(MissionObjectiveItem item)
        {
            if (Items.Count < MaxItems + SecretItems && _secretLines < SecretItems) { Items.Add(item); _secretLines++; }
            return this;
        }

        private int _secretLines;

        /// <summary>A bar with the percentage as its value (or <paramref name="value"/>).</summary>
        public MissionObjective Bar(string label, float fraction, string value = null, Color? color = null) =>
            Add(new MissionObjectiveItem { Label = label, Fraction = Math.Clamp(fraction, 0f, 1f), Value = value ?? $"{Math.Clamp(fraction, 0f, 1f) * 100f:0}%", Color = color });

        /// <summary>"done / total", ticked once complete.</summary>
        public MissionObjective Counter(string label, int done, int total, Color? color = null) =>
            Add(new MissionObjectiveItem { Label = label, Value = $"{done} / {total}", Fraction = -1f, Color = color, Done = total > 0 && done >= total });

        public MissionObjective Note(string label, string value = "", Color? color = null) =>
            Add(new MissionObjectiveItem { Label = label, Value = value, Fraction = -1f, Color = color });

        /// <summary>Distance to the exit beacon (a note), if there is one.</summary>
        public MissionObjective Exit(World world)
        {
            float? distance = StoryKit.ExitDistance(world);
            return distance.HasValue ? Note("EXIT", $"{distance.Value:0} m") : Note("ESCAPE THE SECTOR");
        }

        /// <summary>Capture rings: a counter, plus a SYNC bar while the player charges one.</summary>
        public MissionObjective Zones(World world, string label)
        {
            var (captured, total, charging) = StoryKit.ZoneProgress(world);
            Counter(label, captured, total);
            return charging >= 0f ? Bar("SYNC", charging / 100f) : this;
        }

        /// <summary>Plain text (logs, tests): "TITLE: ITEM, ITEM".</summary>
        public override string ToString() => Items.Count == 0 ? Title : $"{Title}: {string.Join(", ", Items)}";
    }

    /// <summary>Building blocks shared by mission scripts.</summary>
    public static class StoryKit
    {
        public static void AddWall(World world, Rectangle bounds, Color color)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new ArenaStoryObstacleComponent());
            world.AddComponent(wall, new PositionComponent(bounds.X, bounds.Y));
            world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, bounds.Width, bounds.Height), ColliderComponent.ColliderType.Static));
            world.AddComponent(wall, new ArenaVisualComponent(new Vector2(bounds.Width, bounds.Height), color, Color.Black, 2.5f, ArenaGlyphType.Square));
        }

        /// <summary>Four walls around a sector.</summary>
        public static void AddOuterWalls(World world, Rectangle sector, Color color, int thickness = 24)
        {
            AddWall(world, new Rectangle(sector.X, sector.Y, sector.Width, thickness), color);
            AddWall(world, new Rectangle(sector.X, sector.Bottom - thickness, sector.Width, thickness), color);
            AddWall(world, new Rectangle(sector.X, sector.Y, thickness, sector.Height), color);
            AddWall(world, new Rectangle(sector.Right - thickness, sector.Y, thickness, sector.Height), color);
            // vr3-bossfeel: the inside of the walls is the play area (ConfineToBoundsSystem keeps the ship in it, so no push
            // can carry it through a wall). Cleared with the mission like the walls.
            var area = world.CreateEntity();
            world.AddComponent(area, new ArenaStoryObstacleComponent());
            world.AddComponent(area, new ECS_Base.Mechanics.Movement.Components.PlayAreaComponent(
                new Rectangle(sector.X + thickness, sector.Y + thickness, sector.Width - thickness * 2, sector.Height - thickness * 2)));
        }

        public static void AddBlastGate(World world, Rectangle bounds, int gateId, Color color)
        {
            var gate = world.CreateEntity();
            world.AddComponent(gate, new ArenaStoryObstacleComponent());
            world.AddComponent(gate, new ArenaStoryBlastGateComponent(gateId));
            world.AddComponent(gate, new PositionComponent(bounds.X, bounds.Y));
            world.AddComponent(gate, new ColliderComponent(new Rectangle(0, 0, bounds.Width, bounds.Height), ColliderComponent.ColliderType.Static));
            world.AddComponent(gate, new ArenaVisualComponent(new Vector2(bounds.Width, bounds.Height), color, Color.Black, 3f, ArenaGlyphType.Square));
            world.AddComponent(gate, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .15f, pulseFrequency: 2f));
        }

        public static Entity AddNode(World world, Vector2 position, int nodeKind, int index, float maxHealth, Color color, float size = 36f, ArenaGlyphType glyph = ArenaGlyphType.Octagon)
        {
            var node = world.CreateEntity();
            world.AddComponent(node, new ArenaStoryObstacleComponent());
            world.AddComponent(node, new ArenaStoryDestructibleNodeComponent(nodeKind, index));
            world.AddComponent(node, new PositionComponent(position.X - size / 2, position.Y - size / 2));
            world.AddComponent(node, new ColliderComponent(new Rectangle(0, 0, (int)size, (int)size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(node, new StatsComponent(maxHealth, 1f, 0f, 1f));
            world.AddComponent(node, new EnemyComponent());
            world.AddComponent(node, new FactionComponent(Faction.Enemy));
            world.AddComponent(node, new DamageFlashOnHitComponent(Color.White, 0.12f));
            world.AddComponent(node, new DeathDespawnComponent(0.8f));
            world.AddComponent(node, new ArenaVisualComponent(new Vector2(size), color, Color.Black, 2.5f, glyph));
            world.AddComponent(node, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .18f, pulseFrequency: 2.2f));
            return node;
        }

        /// <summary>Living destructible nodes of a kind (entities).</summary>
        public static System.Collections.Generic.List<Entity> NodeEntities(World world, int nodeKind) =>
            world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>()
                .Where(n => world.GetComponent<ArenaStoryDestructibleNodeComponent>(n).NodeKind == nodeKind)
                .Where(n => { var st = world.GetComponent<StatsComponent>(n); return !st.IsDead && st.Health > 0f; }).ToList();

        public static void AddCarrierPod(World world, Vector2 position, int index)
        {
            var pod = world.CreateEntity();
            world.AddComponent(pod, new ArenaStoryObstacleComponent());
            world.AddComponent(pod, new ArenaStoryCarrierComponent(index, 3.5f));
            world.AddComponent(pod, new PositionComponent(position.X - 28, position.Y - 28));
            world.AddComponent(pod, new ColliderComponent(new Rectangle(0, 0, 56, 56), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(pod, new StatsComponent(120f, 1f, 0f, 1f));
            world.AddComponent(pod, new EnemyComponent());
            world.AddComponent(pod, new FactionComponent(Faction.Enemy));
            world.AddComponent(pod, new DamageFlashOnHitComponent(Color.White, 0.12f));
            world.AddComponent(pod, new DeathDespawnComponent(1f));
            world.AddComponent(pod, new ArenaVisualComponent(new Vector2(56f), new Color(255, 90, 90), Color.Black, 3f, ArenaGlyphType.Octagon));
            world.AddComponent(pod, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .18f, pulseFrequency: 2.2f));
        }

        /// <summary>A capture ring (pylon, survivor pod). Beat = order, used for radio ids.</summary>
        public static void AddPylon(World world, StoryBuildContext context, Vector2 position, int beat)
        {
            float radiusScale = context.ZoneRadiusScale > 0f ? context.ZoneRadiusScale : 1f;
            float chargeScale = context.ZoneChargeScale > 0f ? context.ZoneChargeScale : 1f;
            var pylon = world.CreateEntity();
            world.AddComponent(pylon, new ArenaStoryObstacleComponent());
            world.AddComponent(pylon, new ArenaStoryPylonComponent(beat));
            world.AddComponent(pylon, new PositionComponent(position.X, position.Y));
            world.AddComponent(pylon, new UplinkZoneComponent(beat == 0 ? "ALPHA" : beat == 1 ? "BETA" : "GAMMA", radius: 90f * radiusScale, chargeRate: 20f * chargeScale, decayRate: 4.5f));
            world.AddComponent(pylon, new ArenaVisualComponent(new Vector2(30f), new Color(38, 66, 86), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(pylon, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .14f, pulseFrequency: 2.0f));
        }

        public static void AddExit(World world, Vector2 center)
        {
            var exit = world.CreateEntity();
            world.AddComponent(exit, new ArenaStoryObstacleComponent());
            world.AddComponent(exit, new ArenaStoryExitBeaconComponent(65f));
            world.AddComponent(exit, new PositionComponent(center.X - 24f, center.Y - 24f));
            world.AddComponent(exit, new ArenaVisualComponent(new Vector2(48f), new Color(255, 215, 112), Color.Black, 3f, ArenaGlyphType.Diamond));
            world.AddComponent(exit, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .25f, pulseFrequency: 3.0f));
        }

        /// <summary>Blinking laser: <paramref name="cycle"/> seconds per loop, ON for <paramref name="onSeconds"/>, flickering warning for 0.6 s before.</summary>
        public static void AddLaser(World world, Vector2 start, Vector2 end, float cycle, float onSeconds, float damage = 1f, float phaseOffset = 0f)
        {
            var laser = world.CreateEntity();
            world.AddComponent(laser, new ArenaStoryObstacleComponent());
            world.AddComponent(laser, new HazardLaserComponent(start, end, damage: damage, thickness: 4f, cycleDuration: cycle, onDuration: onSeconds, warningDuration: .6f, phaseOffset: phaseOffset));
        }

        /// <summary>
        /// A blinking laser whose emitter (a small diamond at <paramref name="start"/>) can be rewritten (Act II): the beam
        /// then burns enemies instead of you (ArenaObjectRewrites.Laser).
        /// </summary>
        public static Entity AddRewritableLaser(World world, Vector2 start, Vector2 end, float cycle, float onSeconds, float damage = 1f, float phaseOffset = 0f)
        {
            var laser = world.CreateEntity();
            world.AddComponent(laser, new ArenaStoryObstacleComponent());
            world.AddComponent(laser, new HazardLaserComponent(start, end, damage: damage, thickness: 4f, cycleDuration: cycle, onDuration: onSeconds, warningDuration: .6f, phaseOffset: phaseOffset));
            const float size = 18f;
            world.AddComponent(laser, new PositionComponent(start.X - size / 2f, start.Y - size / 2f));
            world.AddComponent(laser, new ArenaVisualComponent(new Vector2(size), new Color(255, 90, 105), Color.Black, 2f, ArenaGlyphType.Diamond));
            world.AddComponent(laser, new ECS_Base.Mechanics.Conversion.Components.RewritableComponent(ArenaObjectRewrites.Laser, ArenaRewriteTuning.LaserSeconds));
            return laser;
        }

        public static bool HasExit(World world) => world.Query<ArenaStoryExitBeaconComponent>().Any();

        public static Vector2 PlayerCenter(World world)
        {
            foreach (var e in world.Query<PlayerComponent, PositionComponent>()) return world.GetComponent<PositionComponent>(e).Value + new Vector2(14);
            return new Vector2(480, 270);
        }

        public static bool PlayerReachedExit(World world)
        {
            Vector2 playerCenter = PlayerCenter(world);
            foreach (var exit in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            {
                var beacon = world.GetComponent<ArenaStoryExitBeaconComponent>(exit);
                float radius = beacon.Radius > 0f ? beacon.Radius : 65f;
                Vector2 exitCenter = world.GetComponent<PositionComponent>(exit).Value + new Vector2(24f, 24f);
                if (Vector2.Distance(playerCenter, exitCenter) <= radius) return true;
            }
            return false;
        }

        /// <summary>Distance from the player to the exit beacon's ring, or null when there is no exit yet.</summary>
        public static float? ExitDistance(World world)
        {
            Vector2 playerPos = PlayerCenter(world);
            foreach (var e in world.Query<ArenaStoryExitBeaconComponent, PositionComponent>())
            {
                var beacon = world.GetComponent<ArenaStoryExitBeaconComponent>(e);
                float radius = beacon.Radius > 0f ? beacon.Radius : 65f;
                var pos = world.GetComponent<PositionComponent>(e).Value + new Vector2(24f, 24f);
                return MathF.Max(0f, Vector2.Distance(playerPos, pos) - radius);
            }
            return null;
        }

        /// <summary>Living destructible nodes of a kind (and how many exist in total).</summary>
        public static (int living, int total) Nodes(World world, int nodeKind)
        {
            int living = 0, total = 0;
            foreach (var n in world.Query<ArenaStoryDestructibleNodeComponent, StatsComponent>())
            {
                if (world.GetComponent<ArenaStoryDestructibleNodeComponent>(n).NodeKind != nodeKind) continue;
                total++;
                var stats = world.GetComponent<StatsComponent>(n);
                if (!stats.IsDead && stats.Health > 0f) living++;
            }
            return (living, total);
        }

        public static int LivingCarriers(World world)
        {
            int living = 0;
            foreach (var c in world.Query<ArenaStoryCarrierComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(c);
                if (!stats.IsDead && stats.Health > 0f) living++;
            }
            return living;
        }

        /// <summary>Lights newly captured pylons; returns (captured, total) and calls <paramref name="onLit"/> with each new beat.</summary>
        public static (int captured, int total) UpdatePylons(World world, Color litColor, Action<int> onLit)
        {
            var pylons = world.Query<UplinkZoneComponent, ArenaStoryPylonComponent, ArenaVisualComponent>().ToList();
            int total = pylons.Count;
            int captured = pylons.Count(p => world.GetComponent<UplinkZoneComponent>(p).IsCaptured);
            foreach (var pylon in pylons)
            {
                if (!world.GetComponent<UplinkZoneComponent>(pylon).IsCaptured) continue;
                var marker = world.GetComponent<ArenaStoryPylonComponent>(pylon);
                if (marker.Lit) continue;
                marker.Lit = true;
                world.AddComponent(pylon, marker);
                var visual = world.GetComponent<ArenaVisualComponent>(pylon);
                visual.FillColor = litColor;
                world.AddComponent(pylon, visual);
                onLit?.Invoke(captured);
            }
            return (captured, total);
        }

        /// <summary>Capture rings: captured / total, and the sync % of the ring the player stands in (-1 when none).</summary>
        public static (int captured, int total, float charging) ZoneProgress(World world)
        {
            int total = 0, captured = 0;
            float charging = -1f;
            Vector2 player = PlayerCenter(world);
            foreach (var e in world.Query<UplinkZoneComponent, PositionComponent>())
            {
                var uplink = world.GetComponent<UplinkZoneComponent>(e);
                total++;
                if (uplink.IsCaptured) captured++;
                else if (Vector2.DistanceSquared(player, world.GetComponent<PositionComponent>(e).Value + new Vector2(12f)) <= uplink.Radius * uplink.Radius)
                    charging = uplink.Progress;
            }
            return (captured, total, charging);
        }

        public static int LivingEnemies(World world)
        {
            int active = 0;
            foreach (var enemy in world.Query<ArenaEnemyComponent, StatsComponent>())
                if (world.GetComponent<ArenaEnemyComponent>(enemy).Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(enemy).IsDead) active++;
            return active;
        }

        /// <summary>Spawns an enemy at the edge of a 900x600 box around the player, kept inside the sector.</summary>
        public static Entity SpawnNearPlayer(World world, Rectangle sector, ArenaEnemyRole role)
        {
            Vector2 playerCenter = PlayerCenter(world);
            const int boxW = 900, boxH = 600;
            int x = Math.Clamp((int)playerCenter.X - boxW / 2, sector.Left + 50, Math.Max(sector.Left + 60, sector.Right - boxW - 50));
            int y = Math.Clamp((int)playerCenter.Y - boxH / 2, sector.Top + 50, Math.Max(sector.Top + 60, sector.Bottom - boxH - 50));
            return ArenaRunSystem.SpawnEnemy(world, new Rectangle(x, y, boxW, boxH), role, playerCenter);
        }

        /// <summary>Counts the spawn timer down and spawns one enemy when it runs out (unless <paramref name="cap"/> is reached).</summary>
        public static void SpawnOnTimer(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime, float interval, int cap, Func<int, ArenaEnemyRole> role, Action<Entity> configure = null)
        {
            story.SpawnTimer -= deltaTime;
            if (story.SpawnTimer > 0f) return;
            story.SpawnTimer = interval;
            if (cap >= 0 && story.Spawned >= cap) return;
            var spawned = SpawnNearPlayer(world, mission.Sector, role(story.Spawned++));
            if (spawned != null) configure?.Invoke(spawned);
        }

        public static void Explosion(float strength = 1f) => VectorAudioService.PlayExplosion(strength);
    }
}
