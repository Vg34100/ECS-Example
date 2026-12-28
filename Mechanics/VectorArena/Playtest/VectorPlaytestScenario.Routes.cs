using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Round 2 route keys (footage; the autoplay save is a sandboxed copy):
    /// routes:all|key+key (secret triggers discovered: their paths open), near:all|key+key (seen only: faint dotted
    /// path on the map), cleared:N|all (the first N main-line missions cleared, plus every open secret one with all),
    /// secret:win[@seconds] (the current mission's hidden objective is earned, default 6 s in, to film ROUTE OPEN).
    /// Keys: debris-cores, dark-no-loss, echo-clean, hive-five, relay-ghost, true-route.
    /// </summary>
    public sealed partial class VectorPlaytestScenario
    {
        private string _routesOpen, _routesNear, _cleared;
        private float _secretWinAt = -1f;
        private bool _routesApplied, _secretForced;

        private bool ParseRouteKey(string key, string value)
        {
            switch (key)
            {
                case "routes": _routesOpen = value; return true;
                case "near": _routesNear = value; return true;
                case "cleared": _cleared = value; return true;
                case "secret":
                    int at = value.IndexOf('@');
                    _secretWinAt = at >= 0 ? float.Parse(value[(at + 1)..], CultureInfo.InvariantCulture) : 6f;
                    return true;
                default: return false;
            }
        }

        private static IEnumerable<string> Keys(string value) =>
            string.Equals(value, "all", StringComparison.OrdinalIgnoreCase)
                ? StoryProgress.Campaign.Graph.Edges.Where(e => e.IsSecret).Select(e => e.Key).Distinct()
                : value.Split('+', StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Story save setup (first frame) and the secret force (once a world exists). Returns log lines.</summary>
        public IEnumerable<string> ApplyRoutes(World world)
        {
            if (_secretWinAt >= 0f && !_secretForced)
            {
                _secretForced = true;
                world.AddComponent(world.CreateEntity(), new StorySecretForceComponent(_secretWinAt));
                yield return $"scenario secret: earned at {_secretWinAt:0.#} s";
            }
            if (_routesApplied) yield break;
            _routesApplied = true;
            if (_routesOpen == null && _routesNear == null && _cleared == null) yield break;
            if (StoryProgress.Store is not VectorStorySaveStore) yield break; // the running game only (sandboxed saves)
            var save = StoryProgress.Save;
            var campaign = StoryProgress.Campaign;
            if (_routesNear != null) foreach (var k in Keys(_routesNear)) StoryProgress.NoteNear(save, k);
            if (_routesOpen != null) foreach (var k in Keys(_routesOpen)) StoryProgress.Discover(save, k);
            if (_cleared != null)
            {
                bool all = string.Equals(_cleared, "all", StringComparison.OrdinalIgnoreCase);
                int n = all ? campaign.Count : int.Parse(_cleared, CultureInfo.InvariantCulture);
                var main = campaign.Graph.MainLine().Select(campaign.IndexOf).Where(i => i >= 0).ToList();
                foreach (int i in main.Take(n)) StoryProgress.Complete(save, campaign, i, campaign[i].ParSeconds * .9f, StoryProgress.BonusClear);
                if (all)
                    for (int i = 0; i < campaign.Count; i++)
                        if (campaign.IsSecretPath(i) && StoryProgress.IsUnlocked(save, campaign, i)) StoryProgress.Complete(save, campaign, i, campaign[i].ParSeconds * .9f, StoryProgress.BonusClear);
            }
            yield return $"scenario routes: open [{_routesOpen}] near [{_routesNear}] cleared [{_cleared}]";
        }
    }
}
