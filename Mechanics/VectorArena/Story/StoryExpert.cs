using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>EXPERT MODE state of the running attempt (on the Story entity; set at every mission start).</summary>
    public struct StoryExpertRunComponent
    {
        public bool Active;
        /// <summary>Plain hostiles seen, elites made, reinforcements sent this attempt.</summary>
        public int Seen, Elites, Reinforcements;
    }

    /// <summary>The medal tracking of the running attempt (on the Story entity).</summary>
    public struct StoryMedalRunComponent
    {
        public bool Tracking, Settled, Expert;
        public int Mission;
        public int Hits, AlliesLost;
        public float LastHealth;
        /// <summary>The last settled clear (debrief).</summary>
        public StoryMedalResult Result;
        public string MissionId;
        /// <summary>Seconds the debrief has been open (medal reveal), and whether its jingle played.</summary>
        public float RevealClock;
        public bool RevealJingle;
    }

    /// <summary>
    /// EXPERT MODE (round 2, after the ending): unlocked by the medal track with the campaign finished, toggled on mission
    /// select, applied as a remix over every mission build (<see cref="Systems.StoryExpertSystem"/>, numbers in
    /// <see cref="StoryExpertTuning"/>). <see cref="OnMissionBegin"/> is the one hook in the mission launcher.
    /// </summary>
    public static class StoryExpert
    {
        public static bool IsUnlocked => StoryMedalRewards.IsEarned(StoryMedalRewards.ExpertId);

        /// <summary>EXPERT is picked and unlocked (the next mission launches remixed).</summary>
        public static bool Selected => IsUnlocked && StoryMedalProgress.Data.Expert;

        /// <summary>Flips the EXPERT toggle (saved). False when it is still locked.</summary>
        public static bool Toggle()
        {
            if (!IsUnlocked) return false;
            StoryMedalProgress.Data.Expert = !StoryMedalProgress.Data.Expert;
            StoryMedalProgress.Persist();
            return true;
        }

        /// <summary>The running Story attempt is an EXPERT one.</summary>
        public static bool IsActive(World world)
        {
            foreach (var e in world.Query<StoryExpertRunComponent>())
                return world.GetComponent<StoryExpertRunComponent>(e).Active && ArenaStorySystem.IsInStoryRun(world);
            return false;
        }

        /// <summary>Hook in ArenaBossSystem.SpawnBoss: bosses use their HARD MODE version in an EXPERT attempt.</summary>
        public static bool BossesHard(World world) => IsActive(world);

        /// <summary>
        /// The mission launcher's hook (ArenaStorySystem.BeginCurrentMission, after the build): starts medal tracking and
        /// marks the attempt EXPERT or not.
        /// </summary>
        public static void OnMissionBegin(World world, StoryMission mission, int missionIndex)
        {
            if (!ArenaStorySystem.TryGetStory(world, out var entity, out _)) return;
            bool expert = Selected;
            world.AddComponent(entity, new StoryExpertRunComponent { Active = expert });
            float health = 0f;
            foreach (var player in world.Query<PlayerComponent, StatsComponent>()) { health = world.GetComponent<StatsComponent>(player).Health; break; }
            world.AddComponent(entity, new StoryMedalRunComponent
            {
                Tracking = true, Expert = expert, Mission = missionIndex, MissionId = mission?.Id, LastHealth = health,
            });
            if (expert) Console.WriteLine($"[expert] {mission?.Name} launched in EXPERT MODE");
        }

        /// <summary>Mission title card line: "EXPERT" when on.</summary>
        public static string Tag(World world) => IsActive(world) ? "EXPERT" : string.Empty;
    }

    /// <summary>Counts what the medals need while a mission runs (hits are polled by StoryMedalSystem).</summary>
    public static class StoryMedalTracker
    {
        /// <summary>A rewritten ally was destroyed or taken back (KEEP).</summary>
        public static void NoteAllyLost(World world)
        {
            if (!ArenaStorySystem.TryGetStory(world, out var entity, out _)) return;
            if (!world.TryGetComponent<StoryMedalRunComponent>(entity, out var run) || !run.Tracking) return;
            run.AlliesLost++;
            world.AddComponent(entity, run);
        }

        public static bool TryGet(World world, out StoryMedalRunComponent run)
        {
            foreach (var e in world.Query<StoryMedalRunComponent>()) { run = world.GetComponent<StoryMedalRunComponent>(e); return true; }
            run = default;
            return false;
        }
    }
}
