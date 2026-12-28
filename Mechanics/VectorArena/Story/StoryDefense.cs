using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.DefendAlerts.Components;
using ECS_Base.Mechanics.DefendAlerts.Data;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.VectorArena.Story.Components;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>The radio trigger ids (mission data) said when a defended object falls past each of its thresholds.</summary>
    public struct StoryDefenseRadioComponent
    {
        public string[] Ids;
        public StoryDefenseRadioComponent(params string[] ids) { Ids = ids ?? Array.Empty<string>(); }
    }

    /// <summary>
    /// vr3 (the user: "if i dont pay attention to that bar on the top left i basically never know when im in danger"):
    /// Story objectives the player defends (RELAY SIEGE's relay, LAST RELAY's relays, the COURIER) carry the generic
    /// <see cref="DefendedObjectComponent"/>. This is VECTOR's side: what feeds it (relay integrity, courier health), what an
    /// alert does (a short alarm unless you are right there, the mission's radio line at 50% / 25%), and the numbers.
    /// The look (edge marker, flashing ring) is <see cref="Presentation.Systems.StoryDefensePresentationSystem"/>.
    /// </summary>
    public static class StoryDefense
    {
        /// <summary>No alarm sound while the player is this close to the object (they can see it).</summary>
        public const float QuietRadius = 170f;
        public static readonly float[] Thresholds = { .5f, .25f };
        /// <summary>Under-attack colors: falling, and low (red).</summary>
        public static readonly Color AttackColor = new Color(255, 169, 105), LowColor = new Color(255, 84, 92);

        /// <summary>Marks <paramref name="entity"/> as defended, with the mission's radio ids for 50% and 25%.</summary>
        public static void Mark(World world, Entity entity, string name, params string[] radioIds)
        {
            world.AddComponent(entity, new DefendedObjectComponent(name, Thresholds, lowThreshold: .25f));
            world.AddComponent(entity, new StoryDefenseRadioComponent(radioIds));
        }

        /// <summary>Where the object is (relays are drawn from their corner + 12).</summary>
        public static Vector2 Center(World world, Entity entity)
        {
            var position = world.GetComponent<PositionComponent>(entity).Value;
            if (world.HasComponent<ArenaStoryRelayComponent>(entity)) return position + new Vector2(12f);
            return EntityBounds.Center(world, entity, position);
        }

        /// <summary>The defended object's state (default when it has none).</summary>
        public static DefendedObjectComponent State(World world, Entity entity) =>
            entity != null && world.TryGetComponent<DefendedObjectComponent>(entity, out var d) ? d : default;

        /// <summary>Alert hook for the generic DefendedObjectAlertSystem.</summary>
        public static void OnAlert(World world, Entity entity, DefendAlert alert)
        {
            if (!ArenaStorySystem.TryGetStory(world, out var storyEntity, out var story)) return;
            switch (alert.Kind)
            {
                case DefendAlertKind.Alarm:
                    if (Vector2.Distance(StoryKit.PlayerCenter(world), Center(world, entity)) > QuietRadius)
                        VectorAudioService.PlayObjectiveAlarm(alert.Fraction <= .25f);
                    break;
                case DefendAlertKind.Threshold:
                    if (world.TryGetComponent<StoryDefenseRadioComponent>(entity, out var radio) && radio.Ids != null &&
                        alert.ThresholdIndex >= 0 && alert.ThresholdIndex < radio.Ids.Length && !string.IsNullOrEmpty(radio.Ids[alert.ThresholdIndex]))
                    {
                        if (StoryRadio.Fire(world, ref story, radio.Ids[alert.ThresholdIndex]))
                        {
                            world.AddComponent(storyEntity, story);
                            VectorAudioService.PlayWarning();
                        }
                    }
                    break;
            }
        }
    }

    /// <summary>
    /// Feeds each <see cref="DefendedObjectComponent"/> from the mission state, before the generic alert system: relay
    /// integrity (a locked LAST RELAY relay is done: no alerts), or health for anything with stats (the courier).
    /// Inactive outside a running mission (briefing, debrief).
    /// </summary>
    public class StoryDefenseSyncSystem
    {
        public void Update(World world)
        {
            bool running = ArenaStorySystem.TryGetStory(world, out _, out var story) && story.Active && !story.AwaitingBriefing && story.DebriefRemaining <= 0f;
            foreach (var entity in world.Query<DefendedObjectComponent>().ToList())
            {
                var d = world.GetComponent<DefendedObjectComponent>(entity);
                if (world.TryGetComponent<ArenaStoryRelayComponent>(entity, out var relay))
                {
                    d.Fraction = Math.Clamp(relay.Integrity / 100f, 0f, 1f);
                    d.Active = running && !(world.TryGetComponent<StoryRelayLockComponent>(entity, out var lockState) && lockState.Locked);
                }
                else if (world.TryGetComponent<StatsComponent>(entity, out var stats))
                {
                    d.Fraction = stats.MaxHealth > 0f ? Math.Clamp(stats.Health / stats.MaxHealth, 0f, 1f) : 0f;
                    d.Active = running && !stats.IsDead;
                }
                else d.Active = false;
                world.AddComponent(entity, d);
            }
        }
    }
}
