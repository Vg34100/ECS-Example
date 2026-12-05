using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story.Missions;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>
    /// Story radio: queues <see cref="StoryLine"/>s onto the shared typewriter dialogue (one speaker per line) and fires
    /// a mission's mid-mission <see cref="StoryTrigger"/>s at most once per attempt.
    /// </summary>
    public static class StoryRadio
    {
        /// <summary>Plays lines after whatever is still on the radio (a new beat never cuts the previous one off).</summary>
        public static void Say(World world, IReadOnlyList<StoryLine> lines)
        {
            if (lines == null || lines.Count == 0) return;
            string[] speakers = lines.Select(l => l.Speaker.Id).ToArray();
            string[] texts = lines.Select(l => l.Text).ToArray();
            float[] durations = lines.Select(l => l.Duration).ToArray();
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>().ToList())
            {
                var sequence = world.GetComponent<CampaignDialogueSequenceComponent>(entity);
                if (!sequence.Active) continue;
                sequence.Append(speakers, texts, durations);
                world.AddComponent(entity, sequence);
                VectorAudioService.PlayRadioChirp();
                return;
            }
            Clear(world);
            var dialogue = world.CreateEntity();
            world.AddComponent(dialogue, new CampaignDialogueSequenceComponent(speakers, texts, durations));
            VectorAudioService.PlayRadioChirp();
        }

        /// <summary>Stops the radio and removes finished sequences.</summary>
        public static void Clear(World world)
        {
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>().ToList()) world.RemoveEntity(entity);
        }

        /// <summary>Fires the current mission's trigger with this id (once per attempt, and only on its route). True if it fired now.</summary>
        public static bool Fire(World world, ref ArenaStoryComponent story, string id)
        {
            var campaign = StoryProgress.Campaign;
            if (!campaign.IsValidIndex(story.Mission)) return false;
            var triggers = campaign[story.Mission].Triggers ?? Array.Empty<StoryTrigger>();
            int route = story.Route;
            int index = Array.FindIndex(triggers, t => t.Id == id && (t.Route < 0 || t.Route == route));
            return index >= 0 && FireAt(world, ref story, triggers, index);
        }

        /// <summary>Time and area triggers (the ones the data can decide on its own).</summary>
        public static void UpdateAutoTriggers(World world, ref ArenaStoryComponent story, StoryMission mission)
        {
            var triggers = mission.Triggers ?? Array.Empty<StoryTrigger>();
            Vector2 player = StoryKit.PlayerCenter(world);
            for (int i = 0; i < triggers.Length && i < 32; i++)
            {
                var trigger = triggers[i];
                if (trigger.Route >= 0 && trigger.Route != story.Route) continue;
                bool timed = trigger.AtSeconds >= 0f && story.Elapsed >= trigger.AtSeconds;
                bool entered = trigger.Area != Rectangle.Empty && trigger.Area.Contains(player);
                if (timed || entered) FireAt(world, ref story, triggers, i);
            }
        }

        public static bool HasFired(ArenaStoryComponent story, int index) => index < 32 && (story.FiredTriggers & (1 << index)) != 0;

        private static bool FireAt(World world, ref ArenaStoryComponent story, StoryTrigger[] triggers, int index)
        {
            if (index >= 32 || HasFired(story, index)) return false;
            story.FiredTriggers |= 1 << index;
            Say(world, triggers[index].Lines);
            return true;
        }

        /// <summary>Label and colour of the line on the radio right now (null when silent).</summary>
        public static bool TryGetCurrent(World world, out string label, out Color color, out string line) => TryGetCurrent(world, out label, out _, out color, out line);

        /// <summary>The line on air now, with the speaker's name and role (e.g. "NOVA", "RELAY CONTROL").</summary>
        public static bool TryGetCurrent(World world, out string label, out string role, out Color color, out string line)
        {
            foreach (var entity in world.Query<CampaignDialogueSequenceComponent>())
            {
                var d = world.GetComponent<CampaignDialogueSequenceComponent>(entity);
                if (!d.Active || d.Lines == null || d.LineIndex >= d.Lines.Length) continue;
                string id = d.CurrentSpeaker;
                var speaker = StorySpeaker.All.FirstOrDefault(s => s.Id == id);
                label = speaker?.Label ?? id;
                role = speaker?.Role ?? string.Empty;
                color = speaker?.Color ?? StorySpeaker.Nova.Color;
                line = d.Lines[d.LineIndex];
                return true;
            }
            label = null; role = string.Empty; color = StorySpeaker.Nova.Color; line = null;
            return false;
        }
    }

    /// <summary>Writes the generic campaign objective of the running Story mission.</summary>
    public static class StoryObjective
    {
        public static void Set(World world, CampaignObjectiveType type, int current, int required, float seconds = 0f)
        {
            foreach (var entity in world.Query<ArenaStoryComponent, CampaignObjectiveComponent>().ToList())
            {
                var objective = world.GetComponent<CampaignObjectiveComponent>(entity);
                objective.Type = type;
                objective.Current = Math.Clamp(current, 0, Math.Max(required, 0));
                objective.Required = required;
                objective.RemainingSeconds = seconds;
                world.AddComponent(entity, objective);
            }
        }
    }
}
