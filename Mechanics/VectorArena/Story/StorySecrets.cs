using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Missions;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>
    /// This attempt's secret-route state (one entity while a Story mission runs): the hidden objective, the hits the
    /// player took and the allies that were killed (medals may read these too), and the ROUTE OPEN banner.
    /// </summary>
    public struct StorySecretRunComponent
    {
        public string MissionId;
        public HiddenObjective Objective;
        /// <summary>Times the player lost health this attempt.</summary>
        public int Hits;
        /// <summary>Rewritten allies killed this attempt (not worn out, not replaced by a newer rewrite).</summary>
        public int AlliesKilled;
        /// <summary>Most allies alive at once this attempt.</summary>
        public int MostAllies;
        public float LastHealth;
        public bool HasHealth;
        /// <summary>Banner (ROUTE OPEN / SIGNAL TRACE) drawn over play.</summary>
        public string BannerKicker, BannerTitle;
        public float BannerRemaining;
        public const float BannerSeconds = 3.6f;
    }

    /// <summary>Footage only (scenario key secret:win@N): the current mission's secret is earned N seconds in.</summary>
    public struct StorySecretForceComponent { public float At; public StorySecretForceComponent(float at) { At = at; } }

    /// <summary>
    /// Runs the hidden objectives that open secret routes: begins with the mission, tracks hits and ally losses, asks the
    /// mission script for its rule (StoryMissionScript.TrackSecret), plays the first-time hint and the ROUTE OPEN moment,
    /// and records the discovery when the mission is cleared (vector_story.json).
    /// </summary>
    public static class StorySecrets
    {
        public static void Begin(World world, StoryMission mission)
        {
            Clear(world);
            var e = world.CreateEntity();
            var run = new StorySecretRunComponent { MissionId = mission?.Id ?? string.Empty };
            if (TryPlayerHealth(world, out float health)) { run.LastHealth = health; run.HasHealth = true; }
            world.AddComponent(e, run);
        }

        public static void Clear(World world)
        {
            foreach (var e in world.Query<StorySecretRunComponent>().ToList()) world.RemoveEntity(e);
        }

        /// <summary>This attempt's state (default when no Story mission runs).</summary>
        public static StorySecretRunComponent Run(World world)
        {
            foreach (var e in world.Query<StorySecretRunComponent>()) return world.GetComponent<StorySecretRunComponent>(e);
            return default;
        }

        private static bool TryEntity(World world, out Entity entity, out StorySecretRunComponent run)
        {
            foreach (var e in world.Query<StorySecretRunComponent>()) { entity = e; run = world.GetComponent<StorySecretRunComponent>(e); return true; }
            entity = null; run = default;
            return false;
        }

        /// <summary>ArenaRewrite: a rewritten ally was killed (Story only).</summary>
        public static void NoteAllyKilled(World world)
        {
            if (!TryEntity(world, out var e, out var run)) return;
            run.AlliesKilled++;
            world.AddComponent(e, run);
        }

        /// <summary>One frame of a running mission (after its script).</summary>
        public static void Update(World world, ref ArenaStoryComponent story, StoryMission mission, float deltaTime)
        {
            if (!TryEntity(world, out var e, out var run)) return;
            if (TryPlayerHealth(world, out float health))
            {
                if (run.HasHealth && health < run.LastHealth - .001f) run.Hits++;
                run.LastHealth = health; run.HasHealth = true;
            }
            run.MostAllies = Math.Max(run.MostAllies, ArenaRewriteAllies(world));
            if (run.BannerRemaining > 0f) run.BannerRemaining = Math.Max(0f, run.BannerRemaining - deltaTime);
            if (mission?.Secret != null && mission.Script != null)
            {
                var objective = run.Objective;
                mission.Script.TrackSecret(world, story, run, ref objective, completing: false);
                foreach (var f in world.Query<StorySecretForceComponent>())
                    if (story.Elapsed >= world.GetComponent<StorySecretForceComponent>(f).At && !objective.Earned) { objective.Failed = false; objective.Earn(); }
                React(world, ref run, mission, run.Objective, objective);
                run.Objective = objective;
            }
            world.AddComponent(e, run);
        }

        /// <summary>
        /// The mission was cleared: last chance for the rule, then a discovery is saved (the caller persists). Returns
        /// the radio to play before the debrief (the ROUTE OPEN lines when the route opened just now) and the opened
        /// mission's index (or -1).
        /// </summary>
        public static (StoryLine[] lines, int opened) Complete(World world, ArenaStoryComponent story, StoryMission mission, VectorStorySaveData save, StoryCampaign campaign)
        {
            if (mission?.Secret == null || !TryEntity(world, out var e, out var run)) return (Array.Empty<StoryLine>(), -1);
            var objective = run.Objective;
            mission.Script?.TrackSecret(world, story, run, ref objective, completing: true);
            if (world.Query<StorySecretForceComponent>().Any() && !objective.Earned) { objective.Failed = false; objective.Earn(); }
            bool earnedNow = objective.Earned && !run.Objective.Earned;
            if (earnedNow) Banner(ref run, mission);
            if (objective.Near) StoryProgress.NoteNear(save, mission.Secret.Id);
            run.Objective = objective;
            world.AddComponent(e, run);
            if (!objective.Earned) return (Array.Empty<StoryLine>(), -1);
            bool isNew = StoryProgress.Discover(save, mission.Secret.Id);
            int opened = campaign.IndexOf(mission.Secret.Opens);
            Console.WriteLine($"[route] {mission.Id}: secret {mission.Secret.Id} earned, path to {mission.Secret.Opens} open{(isNew ? " (new)" : "")}");
            return (earnedNow ? mission.Secret.Open ?? Array.Empty<StoryLine>() : Array.Empty<StoryLine>(), isNew ? opened : -1);
        }

        private static void React(World world, ref StorySecretRunComponent run, StoryMission mission, HiddenObjective before, HiddenObjective after)
        {
            var secret = mission.Secret;
            if (after.Near && !before.Near)
            {
                var save = StoryProgress.Save;
                if (StoryProgress.NoteNear(save, secret.Id))
                {
                    StoryProgress.Persist();
                    Console.WriteLine($"[route] {mission.Id}: near secret {secret.Id} for the first time");
                    StoryRadio.Say(world, secret.Hint);
                    run.BannerKicker = "SIGNAL TRACE"; run.BannerTitle = "SOMETHING IS OFF THE MAP"; run.BannerRemaining = StorySecretRunComponent.BannerSeconds;
                }
            }
            if (after.Earned && !before.Earned)
            {
                Console.WriteLine($"[route] {mission.Id}: secret {secret.Id} met (opens on clear)");
                Banner(ref run, mission);
                StoryRadio.Say(world, secret.Open);
                VectorAudioService.PlayUplinkComplete();
            }
        }

        private static void Banner(ref StorySecretRunComponent run, StoryMission mission)
        {
            var opened = StoryProgress.Campaign.ById(mission.Secret.Opens);
            run.BannerKicker = "ROUTE OPEN";
            run.BannerTitle = opened?.Name ?? mission.Secret.Opens.ToUpperInvariant();
            run.BannerRemaining = StorySecretRunComponent.BannerSeconds;
        }

        /// <summary>
        /// Adds the hidden objective's lines to the objective panel once the player has been near it: the mission's own
        /// words (StoryMissionScript.SecretLines) when it has them, else the label with a counter / HOLDING / LOST.
        /// They never push the mission's lines out (MissionObjective.AddSecret).
        /// </summary>
        public static void Decorate(World world, StoryMission mission, MissionObjective objective)
        {
            if (objective == null || mission?.Secret == null || string.IsNullOrEmpty(mission.Secret.Label)) return;
            var run = Run(world);
            if (!run.Objective.Near) return;
            ArenaStorySystem.TryGetStory(world, out _, out var story);
            var custom = mission.Script?.SecretLines(world, story, run, mission.Secret);
            if (custom != null)
            {
                foreach (var line in custom) objective.AddSecret(line);
                return;
            }
            foreach (var line in DefaultLines(mission.Secret.Label, run.Objective)) objective.AddSecret(line);
        }

        /// <summary>The generic hidden-objective line: ROUTE OPEN, LOST, a counter, or HOLDING.</summary>
        public static MissionObjectiveItem[] DefaultLines(string label, HiddenObjective objective)
        {
            var color = MissionObjective.Bonus;
            if (objective.Earned) return new[] { new MissionObjectiveItem { Label = label, Value = "ROUTE OPEN", Fraction = -1f, Color = color, Done = true, Tint = true } };
            if (objective.Failed) return new[] { new MissionObjectiveItem { Label = label, Value = "LOST", Fraction = -1f, Color = MissionObjective.Lost, Tint = true } };
            if (objective.Target > 0) return new[] { new MissionObjectiveItem { Label = label, Value = $"{objective.Progress} / {objective.Target}", Fraction = -1f, Color = color, Tint = true } };
            return new[] { new MissionObjectiveItem { Label = label, Value = "HOLDING", Fraction = -1f, Color = color, Tint = true } };
        }

        private static int ArenaRewriteAllies(World world) => world.Query<ECS_Base.Mechanics.VectorArena.Components.ArenaRewrittenComponent>().Count();

        private static bool TryPlayerHealth(World world, out float health)
        {
            foreach (var p in world.Query<PlayerComponent, StatsComponent>()) { health = world.GetComponent<StatsComponent>(p).Health; return true; }
            health = 0f;
            return false;
        }
    }
}
