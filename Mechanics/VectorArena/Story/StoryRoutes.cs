using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Campaign.Data;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>
    /// The Story's route map, for other features (medals, achievements, tools). Reads and writes the live Story save
    /// (<see cref="StoryProgress.Save"/>; tests swap <see cref="StoryProgress.Store"/> for a memory store).
    /// Mission ids: docs/vector-r2-vr2-routes.md.
    /// </summary>
    public static class StoryRoutes
    {
        /// <summary>THE KEY: the true-ending mission after THE CHORUS (hard route, or a reward).</summary>
        public const string TrueEndingId = StoryRouteMap.TrueEnding;

        public static RouteGraph Graph => StoryProgress.Campaign.Graph;

        /// <summary>Every mission id, in campaign order (main line 0-14, then the secret missions).</summary>
        public static IReadOnlyList<string> MissionIds => StoryProgress.Campaign.Missions.Select(m => m.Id).ToList();

        /// <summary>
        /// Opens a mission for good, whatever the route (reward-gated routes: e.g. a medal reward opens THE KEY).
        /// Saved at once. True if it was not open before.
        /// </summary>
        public static bool Unlock(string missionId)
        {
            var campaign = StoryProgress.Campaign;
            int index = campaign.IndexOf(missionId);
            if (index < 0) return false;
            var save = StoryProgress.Save;
            bool was = StoryProgress.IsUnlocked(save, campaign, index);
            save.UnlockedMissions ??= new List<string>();
            if (!save.UnlockedMissions.Contains(missionId)) save.UnlockedMissions.Add(missionId);
            StoryProgress.Persist();
            return !was;
        }

        public static bool IsUnlocked(string missionId)
        {
            int index = StoryProgress.Campaign.IndexOf(missionId);
            return index >= 0 && StoryProgress.IsUnlocked(StoryProgress.Save, StoryProgress.Campaign, index);
        }

        public static bool IsCompleted(string missionId) => StoryProgress.Find(StoryProgress.Save, missionId)?.Completed ?? false;

        /// <summary>Secret trigger ids discovered so far (their paths are open).</summary>
        public static IReadOnlyList<string> Discovered => StoryProgress.Save.Discovered ?? new List<string>();
    }
}

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>Medal rewards open routes through the real routes API (round 2 merge).</summary>
    public sealed class StoryRoutesUnlocker : ECS_Base.Mechanics.VectorArena.Data.IStoryRouteUnlocker
    {
        public void Unlock(string routeId) => StoryRoutes.Unlock(routeId);
    }
}
