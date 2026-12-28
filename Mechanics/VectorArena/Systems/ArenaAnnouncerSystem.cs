using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// vr2: the Arcade banner for sectors, run events and NEW CONTACT cards (a title card without icons where the HARD MODE
    /// banner sits). One at a time, queued; hidden behind menus, paused while home is open, never in Story.
    /// </summary>
    public class ArenaAnnouncerSystem
    {
        public const float Fade = .3f;

        public static void Show(World world, string kicker, string title, string subtitle, Color accent, float seconds = 2.6f)
        {
            Queue(world).Pending.Enqueue(new ArenaAnnouncement { Kicker = kicker, Title = title, Subtitle = subtitle, Accent = accent, Seconds = seconds });
            Console.WriteLine($"[announce] {kicker}: {title}");
        }

        /// <summary>What is showing now (null when nothing).</summary>
        public static ArenaAnnouncement Current(World world)
        {
            foreach (var e in world.Query<ArenaAnnouncerComponent>()) return world.GetComponent<ArenaAnnouncerComponent>(e).Queue.Current;
            return null;
        }

        /// <summary>Everything shown or waiting (tests).</summary>
        public static int Count(World world)
        {
            foreach (var e in world.Query<ArenaAnnouncerComponent>())
            {
                var q = world.GetComponent<ArenaAnnouncerComponent>(e).Queue;
                return q.Pending.Count + (q.Current != null ? 1 : 0);
            }
            return 0;
        }

        private static ArenaAnnouncementQueue Queue(World world)
        {
            foreach (var e in world.Query<ArenaAnnouncerComponent>()) return world.GetComponent<ArenaAnnouncerComponent>(e).Queue;
            var holder = world.CreateEntity();
            var queue = new ArenaAnnouncementQueue();
            world.AddComponent(holder, new ArenaAnnouncerComponent(queue));
            world.AddComponent(holder, new UITitleCardComponent(VectorHudLayout.Announcement));
            return queue;
        }

        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaAnnouncerComponent, UITitleCardComponent>().ToList())
            {
                var queue = world.GetComponent<ArenaAnnouncerComponent>(entity).Queue;
                var card = world.GetComponent<UITitleCardComponent>(entity);
                bool showing = !ArenaMetaSystem.IsHomeOpen(world) && !ArenaStorySystem.IsInStoryRun(world) && !ArenaRunSystem.IsGameOver(world);
                if (queue.Current == null && queue.Pending.Count > 0) { queue.Current = queue.Pending.Dequeue(); queue.Time = 0f; }
                if (queue.Current != null && showing && !ArenaPauseSystem.IsPaused(world))
                {
                    queue.Time += deltaTime;
                    if (queue.Time >= queue.Current.Seconds) { queue.Current = null; queue.Time = 0f; }
                }
                var current = queue.Current;
                card.Visible = showing && current != null;
                if (current != null)
                {
                    card.Kicker = current.Kicker; card.Title = current.Title; card.Subtitle = current.Subtitle; card.Accent = current.Accent;
                    card.Alpha = MathHelper.Clamp(Math.Min(queue.Time / Fade, (current.Seconds - queue.Time) / Fade), 0f, 1f);
                    card.Icons = Array.Empty<UIPreviewShape>();
                }
                world.AddComponent(entity, card);
            }
        }
    }
}
