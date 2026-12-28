using System;
using System.Linq;
using ECS_Base.Mechanics.Campaign.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>A capture ring drawn faint and flickering (the ghost relay in LAST RELAY), not with the normal ring.</summary>
    public struct StoryFaintZoneComponent { }
}

namespace ECS_Base.Mechanics.VectorArena.Story.Missions
{
    // Route map (round 2): the hidden objectives of the existing missions. Words in the mission data (StoryMission.Secret),
    // rules here. Numbers are first guesses, not playtested.

    /// <summary>Plain hidden-objective panel lines (vr3: the player must be able to tell what is asked and how it is going).</summary>
    internal static class SecretLine
    {
        public static MissionObjectiveItem RouteOpen(string label) =>
            new() { Label = label, Value = "ROUTE OPEN", Fraction = -1f, Color = MissionObjective.Bonus, Done = true, Tint = true };
        public static MissionObjectiveItem Counter(string label, int done, int total) =>
            new() { Label = label, Value = $"{Math.Min(done, total)} / {total}", Fraction = -1f, Color = MissionObjective.Bonus, Done = total > 0 && done >= total, Tint = true };
        public static MissionObjectiveItem Note(string label, string value, Color color) =>
            new() { Label = label, Value = value, Fraction = -1f, Color = color, Tint = true };
        public static MissionObjectiveItem Bar(string label, float fraction) =>
            new() { Label = label, Value = $"{Math.Clamp(fraction, 0f, 1f) * 100f:0}%", Fraction = Math.Clamp(fraction, 0f, 1f), Color = MissionObjective.Bonus, Tint = true };
    }

    /// <summary>DEBRIS RUN: four dim debris cores sit in the trench's dead corners. Destroy all four.</summary>
    public sealed partial class DebrisRunMission
    {
        public const int CoreKind = 7;
        public const float CoreHealth = 24f, CoreNearRadius = 300f;
        public static readonly Vector2[] Cores = { new(1240, 660), new(1900, 64), new(2620, 660), new(3320, 64) };
        public static readonly Color CoreColor = new(150, 118, 72);

        private static void BuildDebrisCores(World world)
        {
            for (int i = 0; i < Cores.Length; i++)
            {
                var core = StoryKit.AddNode(world, Cores[i], CoreKind, i, CoreHealth, CoreColor, size: 22f, glyph: ArenaGlyphType.Hexagon);
                world.AddComponent(core, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .1f, pulseFrequency: .8f));
            }
        }

        public override void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref HiddenObjective secret, bool completing)
        {
            var (living, total) = StoryKit.Nodes(world, CoreKind);
            if (total == 0) return;
            Vector2 player = StoryKit.PlayerCenter(world);
            if (Cores.Any(c => Vector2.DistanceSquared(c, player) <= CoreNearRadius * CoreNearRadius) || living < total) secret.NoteNear();
            secret.Count(total - living, total);
        }

        public override MissionObjectiveItem[] SecretLines(World world, ArenaStoryComponent story, StorySecretRunComponent run, StorySecret secret)
        {
            if (run.Objective.Earned) return new[] { SecretLine.RouteOpen("DEBRIS CORES") };
            var (living, total) = StoryKit.Nodes(world, CoreKind);
            return new[] { SecretLine.Counter("BREAK THE DEBRIS CORES", total - living, total > 0 ? total : Cores.Length) };
        }
    }

    /// <summary>DARK SECTOR: rewrite at least two shapes and lose none of them (worn out or replaced does not count).</summary>
    public sealed partial class DarkSectorMission
    {
        public const int SecretRewrites = 2;

        public override void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref HiddenObjective secret, bool completing)
        {
            if (story.Rewrites >= 1) secret.NoteNear();
            secret.Progress = Math.Min(story.Rewrites, SecretRewrites);
            secret.Target = SecretRewrites;
            if (run.AlliesKilled > 0) secret.Fail();
            else if (completing && story.Rewrites >= SecretRewrites) secret.Earn();
        }

        /// <summary>
        /// vr3: "LOSE NONE 1 / 2" did not say what to do (the user could not tell). Now two lines: the rewrites asked for,
        /// and the allies lost (red the moment one is killed; the route is then gone for this attempt).
        /// </summary>
        public override MissionObjectiveItem[] SecretLines(World world, ArenaStoryComponent story, StorySecretRunComponent run, StorySecret secret)
        {
            if (run.Objective.Earned) return new[] { SecretLine.RouteOpen("REWRITE TWO, LOSE NONE") };
            if (run.AlliesKilled > 0)
                return new[] { SecretLine.Note("REWRITE TWO, LOSE NONE", "ROUTE LOST", MissionObjective.Lost),
                               SecretLine.Note("ALLIES LOST", $"{run.AlliesKilled}", MissionObjective.Danger) };
            return new[] { SecretLine.Counter("REWRITE TWO, LOSE NONE", story.Rewrites, SecretRewrites),
                           SecretLine.Note("ALLIES LOST", "0", MissionObjective.Bonus) };
        }
    }

    /// <summary>ECHO: free ECHO without taking a single hit.</summary>
    public sealed partial class EchoMission
    {
        public override void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref HiddenObjective secret, bool completing)
        {
            if (story.Elapsed >= 2f) secret.NoteNear();
            if (run.Hits > 0) secret.Fail();
            else if (completing) secret.Earn();
        }

        public override MissionObjectiveItem[] SecretLines(World world, ArenaStoryComponent story, StorySecretRunComponent run, StorySecret secret)
        {
            if (run.Objective.Earned) return new[] { SecretLine.RouteOpen("TAKE NO HITS") };
            return new[] { run.Hits > 0
                ? SecretLine.Note("TAKE NO HITS", "ROUTE LOST", MissionObjective.Danger)
                : SecretLine.Note("TAKE NO HITS", "CLEAN SO FAR", MissionObjective.Bonus) };
        }
    }

    /// <summary>HIVE: five allies alive at once once the Insect is out.</summary>
    public sealed partial class HiveMission
    {
        public const int SecretAllies = 5, SecretNearAllies = 3;

        public override void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref HiddenObjective secret, bool completing)
        {
            int allies = world.Query<ArenaRewrittenComponent>().Count();
            if (allies >= SecretNearAllies) secret.NoteNear();
            if (!secret.Open) return;
            secret.Progress = allies; secret.Target = SecretAllies;
            if (story.HalfEventSent && allies >= SecretAllies) secret.Earn();
        }

        public override MissionObjectiveItem[] SecretLines(World world, ArenaStoryComponent story, StorySecretRunComponent run, StorySecret secret)
        {
            if (run.Objective.Earned) return new[] { SecretLine.RouteOpen("FIVE ALLIES AT ONCE") };
            int allies = world.Query<ArenaRewrittenComponent>().Count();
            var count = SecretLine.Counter("ALLIES ALIVE AT ONCE", allies, SecretAllies);
            return story.HalfEventSent
                ? new[] { count }
                : new[] { count, SecretLine.Note("COUNTS", "WHILE THE INSECT IS OUT", MissionObjective.Bonus) };
        }
    }

    /// <summary>LAST RELAY: a fourth relay ring, faint, in the north-east corner and not on NOVA's map. Charge it to 100%.</summary>
    public sealed partial class LastRelayMission
    {
        public static readonly Vector2 GhostRing = new(2200, 150);
        public const float GhostRadius = 80f, GhostCharge = 9f, GhostDecay = 2.5f, GhostNearRadius = 420f;

        private static void BuildGhostRing(World world, StoryBuildContext c)
        {
            var ring = world.CreateEntity();
            world.AddComponent(ring, new ArenaStoryObstacleComponent());
            world.AddComponent(ring, new StoryFaintZoneComponent());
            world.AddComponent(ring, new PositionComponent(GhostRing.X - 12f, GhostRing.Y - 12f));
            world.AddComponent(ring, new UplinkZoneComponent("GHOST", radius: GhostRadius, chargeRate: GhostCharge, decayRate: GhostDecay));
            world.AddComponent(ring, new ArenaVisualComponent(new Vector2(18), new Color(70, 110, 130), Color.Black, 1.5f, ArenaGlyphType.Diamond));
            world.AddComponent(ring, new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .3f, pulseFrequency: .6f));
        }

        public static Entity Ghost(World world) => world.Query<StoryFaintZoneComponent, UplinkZoneComponent>().FirstOrDefault();

        public override void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref HiddenObjective secret, bool completing)
        {
            var ghost = Ghost(world);
            if (ghost == null) return;
            var zone = world.GetComponent<UplinkZoneComponent>(ghost);
            if (Vector2.DistanceSquared(StoryKit.PlayerCenter(world), GhostRing) <= GhostNearRadius * GhostNearRadius || zone.Progress > 0f) secret.NoteNear();
            secret.Count((int)MathF.Floor(zone.Progress), 100);
            if (zone.IsCaptured) secret.Earn();
        }

        public override MissionObjectiveItem[] SecretLines(World world, ArenaStoryComponent story, StorySecretRunComponent run, StorySecret secret)
        {
            if (run.Objective.Earned) return new[] { SecretLine.RouteOpen("GHOST RELAY") };
            var ghost = Ghost(world);
            float progress = ghost == null ? 0f : world.GetComponent<UplinkZoneComponent>(ghost).Progress / 100f;
            return new[] { SecretLine.Bar("CHARGE THE FAINT RING", progress) };
        }
    }

    /// <summary>THE CHORUS: the true route opens when it is cleared after both Act III secret missions (THE QUIET, GHOST RELAY).</summary>
    public sealed partial class ChorusMission
    {
        public static readonly string[] TrueRouteNeeds = { "the-quiet", "ghost-relay" };

        public override void TrackSecret(World world, ArenaStoryComponent story, StorySecretRunComponent run, ref HiddenObjective secret, bool completing)
        {
            var save = StoryProgress.Save;
            int done = TrueRouteNeeds.Count(id => StoryProgress.Find(save, id)?.Completed ?? false);
            if (done > 0) secret.NoteNear();
            if (completing && done == TrueRouteNeeds.Length) secret.Earn();
        }
    }
}
