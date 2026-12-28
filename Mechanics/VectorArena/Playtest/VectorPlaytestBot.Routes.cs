using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Playtest;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Round 2 routes: "story-&lt;mission id&gt;" (e.g. story-scrap-field, story-the-key) launches any mission by id,
    /// secret ones included (opened in the sandboxed save); "routemap" opens the ROUTE MAP and walks it like a player.
    /// </summary>
    public sealed partial class VectorPlaytestBot
    {
        private bool _routeMapTour;
        private int _routeStep;
        private float _routeNext;

        private void ParseStoryId(string id)
        {
            int index = StoryProgress.Campaign.IndexOf(id);
            if (index >= 0) _storyMission = index;
        }

        /// <summary>Secret missions are not on the main line: open them in the (sandboxed) save before launching.</summary>
        private static void OpenForBot(int index)
        {
            var campaign = StoryProgress.Campaign;
            if (!campaign.IsValidIndex(index) || !campaign.IsSecretPath(index)) return;
            var save = StoryProgress.Save;
            save.UnlockedMissions ??= new System.Collections.Generic.List<string>();
            if (!save.UnlockedMissions.Contains(campaign[index].Id)) save.UnlockedMissions.Add(campaign[index].Id);
        }

        /// <summary>routemap: open Story on the map, step along the nodes, flip acts, open the list and come back.</summary>
        private void RouteMapTour(World world, float time, BotInput input)
        {
            if (time < _routeNext) return;
            if (_routeStep == 0)
            {
                if (time < .8f) return;
                ArenaStorySystem.OpenStory(world);
                foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                    meta.HomeOpen = true;
                    ArenaMetaSystem.ShowRouteMap(world, ref meta, StoryProgress.Campaign.IndexOf("signal-wake"));
                    world.AddComponent(entity, meta);
                }
                Log(world, time, "routemap: open");
                _routeStep++; _routeNext = time + 1.5f;
                return;
            }
            // Right along Act I, down onto a secret node if there is one, on into Act II and III, then the list and back.
            Keys[] script = { Keys.Right, Keys.Right, Keys.Down, Keys.Up, Keys.Right, Keys.Right, Keys.Right, Keys.Right, Keys.Down, Keys.Up, Keys.Right, Keys.Right, Keys.Down, Keys.Right, Keys.Right, Keys.Right, Keys.Right, Keys.Down, Keys.Right, Keys.M, Keys.Escape };
            int i = _routeStep - 1;
            if (i < script.Length)
            {
                input.Tap(script[i]);
                Log(world, time, $"routemap: {script[i]} -> {ArenaMetaSystem.RouteMapNode} (act {ArenaMetaSystem.RouteMapAct})");
                _routeStep++; _routeNext = time + (script[i] == Keys.M ? 2.2f : .9f);
            }
        }
    }
}
