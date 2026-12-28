using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Playtest
{
    /// <summary>
    /// Scenario keys for medal footage (sandboxed saves only): <c>medals:N</c> seeds N Story medals over the missions in
    /// order, <c>expert:on</c> finishes the campaign, seeds enough medals and turns EXPERT MODE on, <c>color:&lt;id&gt;</c>
    /// puts a hull color on the selected (or <c>ship:</c>) ship.
    /// </summary>
    public static class StoryMedalFootage
    {
        /// <summary>The screen tour's debrief: a settled clear with one new medal, one from before and one missed.</summary>
        public static StoryMedalRunComponent SampleDebrief(int missionIndex)
        {
            var campaign = StoryProgress.Campaign;
            string id = campaign.IsValidIndex(missionIndex) ? campaign[missionIndex].Id : "";
            int par = StoryMedals.RowFor(id).ParScore;
            return new StoryMedalRunComponent
            {
                Settled = true, Mission = missionIndex, MissionId = id,
                Result = new StoryMedalResult { Earned = StoryMedal.Score | StoryMedal.Clean, Before = StoryMedal.Clean, Score = par + 420, BestBefore = par - 300, Rewards = Array.Empty<string>() },
            };
        }

        public static IEnumerable<string> Apply(int medals, bool expert, string color, ArenaShip? ship)
        {
            var campaign = StoryProgress.Campaign;
            var data = StoryMedalProgress.Data;
            if (expert)
            {
                var save = StoryProgress.Save;
                for (int i = 0; i < campaign.Count; i++) StoryProgress.Record(save, campaign, i).Completed = true;
                save.FurthestMission = campaign.Count;
                save.CampaignComplete = true;
                StoryProgress.Persist();
                var reward = StoryMedalRewards.Get(StoryMedalRewards.ExpertId);
                medals = Math.Max(medals, reward.Medals);
            }
            // color:<id> (the flown ship) or color:Vector@mint+Needle@dawn (per ship)
            var picks = new List<(ArenaShip ship, string color)>();
            if (color != null)
                foreach (string entry in color.Split('+', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] bits = entry.Split('@');
                    if (bits.Length == 2 && Enum.TryParse(bits[0], true, out ArenaShip named)) picks.Add((named, bits[1]));
                    else picks.Add((ship ?? ArenaShipProgress.Selected, bits[0]));
                }
            foreach (var pick in picks)
            {
                var reward = StoryMedalRewards.Track.FirstOrDefault(r => r.ColorId == ArenaShipColors.Get(pick.color).Id);
                if (reward != null) medals = Math.Max(medals, reward.Medals);
            }
            if (medals >= 0)
            {
                int left = medals;
                foreach (var mission in campaign.Missions)
                {
                    var record = data.Record(mission.Id);
                    int give = Math.Clamp(left, 0, StoryMedals.PerMission);
                    record.Medals = give >= 3 ? 7 : give == 2 ? 3 : give == 1 ? 1 : 0;
                    if (give > 0) record.BestScore = Math.Max(record.BestScore, StoryMedals.RowFor(mission).ParScore + 150 * give);
                    if (give > 0) // a mission with medals was played: open it on the medal list too
                    {
                        int index = campaign.IndexOf(mission.Id);
                        StoryProgress.Record(StoryProgress.Save, campaign, index).Completed = true;
                        StoryProgress.Save.FurthestMission = Math.Max(StoryProgress.Save.FurthestMission, index + 1);
                    }
                    left -= give;
                }
                StoryProgress.Persist();
                yield return $"scenario medals {StoryMedals.Total()}";
            }
            if (expert) { data.Expert = true; yield return "scenario EXPERT MODE on"; }
            foreach (var pick in picks)
            {
                data.Colors[pick.ship.ToString()] = ArenaShipColors.Get(pick.color).Id;
                yield return $"scenario hull color {ArenaShipColors.Get(pick.color).Name} on {pick.ship}";
            }
            StoryMedalProgress.Persist();
            StoryMedalRewards.ApplyEarned();
            // Footage only: what the seeded progress proves unlocks silently (no achievement toasts over the clip).
            ArenaAchievementProgress.Data.CaughtUp = false;
            ArenaAchievementProgress.Prepare();
        }
    }
}
