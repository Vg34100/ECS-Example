using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Story medals (round 2): counts hits while a mission runs (every health drop on the ship), settles the medals the
    /// frame the mission is completed (ArenaStorySystem has just set up the debrief radio), saves them
    /// (vector_medals.json), and runs the debrief reveal (medals pop in turn; one Unlock jingle when a new one lands).
    /// Runs right after ArenaStorySystem.
    /// </summary>
    public class StoryMedalSystem
    {
        /// <summary>Debrief reveal: first medal at this many seconds, then one every <see cref="RevealStep"/>.</summary>
        public const float RevealStart = .45f, RevealStep = .38f;

        public void Update(World world, float deltaTime)
        {
            if (!ArenaStorySystem.TryGetStory(world, out var entity, out var story)) return;
            if (!world.TryGetComponent<StoryMedalRunComponent>(entity, out var run)) return;
            bool changed = false;
            if (run.Tracking && story.Active && !story.Failed && story.DebriefRemaining <= 0f && !ArenaPauseSystem.IsPaused(world))
            {
                foreach (var player in world.Query<PlayerComponent, StatsComponent>())
                {
                    float health = world.GetComponent<StatsComponent>(player).Health;
                    if (health < run.LastHealth - .001f) run.Hits++;
                    run.LastHealth = health;
                    changed = true;
                    break;
                }
            }
            if (run.Tracking && !run.Settled && story.DebriefRemaining > 0f && story.LastCompletedMission == run.Mission)
            {
                Settle(ref run, story);
                changed = true;
            }
            if (run.Settled && IsDebriefOpen(world))
            {
                float before = run.RevealClock;
                run.RevealClock += deltaTime;
                if (!run.RevealJingle && run.Result.New != StoryMedal.None && run.RevealClock >= FirstNewRevealTime(run.Result))
                {
                    run.RevealJingle = true;
                    VectorAudioService.PlayJingle(JingleKind.Unlock);
                }
                changed |= before != run.RevealClock;
            }
            if (changed) world.AddComponent(entity, run);
        }

        /// <summary>Works out the clear's score and medals and saves them.</summary>
        internal static void Settle(ref StoryMedalRunComponent run, in ArenaStoryComponent story)
        {
            var campaign = StoryProgress.Campaign;
            var mission = campaign.IsValidIndex(run.Mission) ? campaign[run.Mission] : null;
            var row = StoryMedals.RowFor(mission);
            int score = StoryScore.Compute(story.LastMissionKills, story.Rewrites, story.LastMissionTime, StoryMedals.ParSeconds(mission, run.Expert), story.LastMissionShipsLeft);
            var attempt = new StoryMedalAttempt
            {
                Score = score, Hits = run.Hits, AlliesLost = run.AlliesLost, Rewrites = story.Rewrites,
                ShipsLeft = story.LastMissionShipsLeft, StartShips = story.LastMissionStartShips,
            };
            var medals = StoryMedals.Evaluate(row, attempt, run.Expert);
            run.Result = StoryMedalProgress.Record(mission?.Id ?? run.MissionId ?? "", medals, score, run.Expert);
            run.Settled = true; run.Tracking = false; run.RevealClock = 0f; run.RevealJingle = false;
            Console.WriteLine($"[medals] {mission?.Name}{(run.Expert ? " EXPERT" : "")}: score {score} (par {StoryMedals.ParScore(row, run.Expert)}), hits {run.Hits}, allies lost {run.AlliesLost}, rewrites {story.Rewrites} -> {medals} (new: {run.Result.New})");
        }

        private static bool IsDebriefOpen(World world)
        {
            foreach (var e in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(e);
                return meta.HomeOpen && meta.FrontEndScreen == ArenaStorySystem.DebriefScreen;
            }
            return false;
        }

        /// <summary>When the reveal shows medal <paramref name="slot"/> (0 SCORE, 1 CLEAN, 2 KEEP).</summary>
        public static float RevealTime(int slot) => RevealStart + RevealStep * slot;

        private static float FirstNewRevealTime(StoryMedalResult result)
        {
            for (int i = 0; i < StoryMedals.All.Length; i++)
                if ((result.New & StoryMedals.All[i]) != 0) return RevealTime(i);
            return float.MaxValue;
        }
    }
}
