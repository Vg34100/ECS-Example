using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Achievements.Data;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>The toast queue (a class: the component holds a reference, no write-back needed).</summary>
    public sealed class ArenaAchievementToastQueue
    {
        public readonly Queue<string> Pending = new();
        public string Current;
        public float Time;
    }

    public struct ArenaAchievementToastComponent
    {
        public ArenaAchievementToastQueue Queue;
        public ArenaAchievementToastComponent(ArenaAchievementToastQueue queue) { Queue = queue; }
    }

    /// <summary>What this system remembers about the current run (on the run entity).</summary>
    public sealed class ArenaAchievementWatch
    {
        public bool BossUp;
        public bool Ended;
    }

    public struct ArenaAchievementWatchComponent
    {
        public ArenaAchievementWatch Watch;
        public ArenaAchievementWatchComponent(ArenaAchievementWatch watch) { Watch = watch; }
    }

    /// <summary>
    /// Achievements in play: feeds the counters only this save keeps (BOSS RUSH cleared, BLITZ wave, ranked DAILY runs,
    /// a boss beaten on 1 health), checks the table a few times a second against the saves (Story, Arcade, challenges,
    /// ships, Codex), and shows a toast for each new one over live play (Arcade and Story; it waits while a menu is up).
    /// Never counts or unlocks while the sandbox is in use. Runs after ArenaModeSystem.
    /// </summary>
    public class ArenaAchievementSystem
    {
        public const float ToastSeconds = 3.6f, ToastFade = .3f;
        /// <summary>Seconds between full checks (the saves change rarely; a toast within half a second is fine).</summary>
        public const float CheckInterval = .5f;

        /// <summary>Plays when an achievement unlocks. vr1-audio may supply a jingle; until then the upgrade chime.</summary>
        public static Action UnlockSound = () => { if (!VectorAudioService.PlayJingle(JingleKind.Unlock)) VectorAudioService.PlayUpgrade(); };

        private float _sinceCheck = CheckInterval;

        public void Update(World world, float deltaTime)
        {
            UpdateToast(world, deltaTime);
            if (ArenaSandboxTools.IsActive(world)) return;
            ObserveRun(world);
            _sinceCheck += deltaTime;
            // Menus run with dt 0 under hit-stop: count real frames too so the check still happens.
            if (_sinceCheck < CheckInterval && deltaTime > 0f) return;
            _sinceCheck = 0f;
            Check(world);
        }

        /// <summary>Unlocks whatever the saves now prove (not in the sandbox); queues a toast per new one.</summary>
        internal static List<AchievementDefinition> Check(World world)
        {
            if (ArenaSandboxTools.IsActive(world) || ArenaVoltageRun.IsUnranked(world) && !ArenaStorySystem.IsInStoryRun(world))
                return new List<AchievementDefinition>();
            var data = ArenaAchievementProgress.Data;
            var earned = ArenaAchievementProgress.Evaluate(data, ArenaAchievementProgress.GatherFacts(), DateSeed.Today());
            if (earned.Count == 0) return earned;
            foreach (var achievement in earned)
            {
                Console.WriteLine($"[achievement] unlocked {achievement.Id}: {achievement.Title}");
                Toast(world).Pending.Enqueue(achievement.Id);
            }
            UnlockSound?.Invoke();
            ArenaAchievementProgress.Persist();
            return earned;
        }

        /// <summary>Ranked Arcade-family run (the same rule as best scores and challenges).</summary>
        private static bool IsRanked(World world) =>
            !ArenaStorySystem.IsInStoryRun(world) && !ArenaVoltageRun.IsUnranked(world) && !ArenaModeRun.IsPractice(world);

        private static void ObserveRun(World world)
        {
            if (!ArenaVoltageRun.TryGetRun(world, out var runEntity, out var run)) return;
            if (ArenaMetaSystem.IsHomeOpen(world) && !run.IsGameOver) return;
            if (!world.TryGetComponent<ArenaAchievementWatchComponent>(runEntity, out var watchComponent) || watchComponent.Watch == null)
            {
                if (run.IsGameOver) return;
                watchComponent = new ArenaAchievementWatchComponent(new ArenaAchievementWatch { BossUp = ArenaBossSystem.HasBoss(world) });
                world.AddComponent(runEntity, watchComponent);
                return;
            }
            var watch = watchComponent.Watch;
            if (watch.Ended) return;
            var data = ArenaAchievementProgress.Data;
            bool ranked = IsRanked(world);
            bool story = ArenaStorySystem.IsInStoryRun(world);
            var mode = ArenaModeRun.Mode(world);

            if (ranked && mode == ArenaMode.Blitz) AchievementTracker.Max(data, ArenaAchievements.Counters.BlitzWave, run.Wave);

            // A boss that was up and is gone while the player lives was defeated; on 1 health or less it was close.
            bool bossUp = ArenaBossSystem.HasBoss(world);
            if (watch.BossUp && !bossUp && !run.IsGameOver && (ranked || story) && TryGetPlayerHealth(world, out float health) && health > 0f && health <= 1.001f)
            {
                AchievementTracker.Add(data, ArenaAchievements.Counters.CloseCalls);
                Console.WriteLine("[achievement] close call: boss down on 1 health");
            }
            watch.BossUp = bossUp;

            if (run.IsGameOver)
            {
                watch.Ended = true;
                if (!ranked) return;
                AchievementTracker.Add(data, ArenaAchievements.Counters.Runs);
                if (mode == ArenaMode.Daily) AchievementTracker.Add(data, ArenaAchievements.Counters.Dailies);
                if (mode == ArenaMode.BossRush && ArenaModeRun.IsFinished(world, out string reason) && reason == ArenaModeSystem.RushCleared)
                    AchievementTracker.Add(data, ArenaAchievements.Counters.RushClears);
                ArenaAchievementProgress.Persist();
            }
        }

        private static bool TryGetPlayerHealth(World world, out float health)
        {
            foreach (var player in world.Query<PlayerComponent, StatsComponent>())
            {
                var stats = world.GetComponent<StatsComponent>(player);
                health = stats.IsDead ? 0f : stats.Health;
                return true;
            }
            health = 0f;
            return false;
        }

        private static ArenaAchievementToastQueue Toast(World world)
        {
            foreach (var entity in world.Query<ArenaAchievementToastComponent>())
                return world.GetComponent<ArenaAchievementToastComponent>(entity).Queue;
            var toast = world.CreateEntity();
            var queue = new ArenaAchievementToastQueue();
            world.AddComponent(toast, new ArenaAchievementToastComponent(queue));
            world.AddComponent(toast, new UITitleCardComponent(VectorHudLayout.AchievementToast));
            return queue;
        }

        /// <summary>Footage only (screen key "toast"): unlocks the first achievement not yet earned and shows its toast.</summary>
        internal static void ShowToastForFootage(World world)
        {
            var data = ArenaAchievementProgress.Data;
            var next = ArenaAchievements.ScreenOrder().FirstOrDefault(a => !data.IsUnlocked(a.Id) && !a.Secret) ?? ArenaAchievements.Book.All[0];
            if (!data.IsUnlocked(next.Id)) data.Unlocked.Add(new AchievementUnlock { Id = next.Id, Date = DateSeed.Today() });
            Toast(world).Pending.Enqueue(next.Id);
            UnlockSound?.Invoke();
            Console.WriteLine($"[achievement] footage toast {next.Id}");
        }

        /// <summary>The achievement toasts waiting or showing in this world (tests, footage).</summary>
        public static string[] PendingToasts(World world)
        {
            foreach (var entity in world.Query<ArenaAchievementToastComponent>())
            {
                var queue = world.GetComponent<ArenaAchievementToastComponent>(entity).Queue;
                return (queue.Current != null ? new[] { queue.Current } : Array.Empty<string>()).Concat(queue.Pending).ToArray();
            }
            return Array.Empty<string>();
        }

        /// <summary>Shows queued toasts one after another over live play (Arcade or Story); waits while a menu is up.</summary>
        private static void UpdateToast(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaAchievementToastComponent, UITitleCardComponent>().ToList())
            {
                var queue = world.GetComponent<ArenaAchievementToastComponent>(entity).Queue;
                var card = world.GetComponent<UITitleCardComponent>(entity);
                bool showing = !ArenaMetaSystem.IsHomeOpen(world) && !ArenaPauseSystem.IsPaused(world) && !ArenaRunSystem.IsGameOver(world);
                if (queue.Current == null && queue.Pending.Count > 0) { queue.Current = queue.Pending.Dequeue(); queue.Time = 0f; }
                if (queue.Current != null && showing)
                {
                    queue.Time += deltaTime;
                    if (queue.Time >= ToastSeconds) { queue.Current = null; queue.Time = 0f; }
                }
                var achievement = queue.Current != null ? ArenaAchievements.Book.Get(queue.Current) : null;
                card.Visible = showing && achievement != null;
                if (achievement != null)
                {
                    card.Kicker = "ACHIEVEMENT";
                    card.Title = achievement.Title;
                    card.Subtitle = achievement.Text;
                    card.Accent = ArenaMetaSystem.AchievementColor(achievement);
                    card.Alpha = MathHelper.Clamp(Math.Min(queue.Time / ToastFade, (ToastSeconds - queue.Time) / ToastFade), 0f, 1f);
                    card.Icons = Array.Empty<UIPreviewShape>();
                }
                world.AddComponent(entity, card);
            }
        }
    }
}
