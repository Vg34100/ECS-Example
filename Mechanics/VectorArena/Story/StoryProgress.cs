using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Story
{
    /// <summary>Where Story progress is read from and written to (vector_story.json in the game, memory in tests).</summary>
    public interface IStorySaveStore
    {
        VectorStorySaveData Data { get; }
        void Persist();
    }

    public sealed class VectorStorySaveStore : IStorySaveStore
    {
        public VectorStorySaveData Data => VectorSaveService.Story;
        public void Persist() => VectorSaveService.SaveStory();
    }

    /// <summary>In-memory store for tests and tools: never touches disk.</summary>
    public sealed class MemoryStorySaveStore : IStorySaveStore
    {
        public VectorStorySaveData Data { get; set; } = new VectorStorySaveData();
        public int PersistCount { get; private set; }
        public void Persist() => PersistCount++;
    }

    public enum StoryCardKind { ActIntro, ActComplete, ToBeContinued, Ending, Credits }

    /// <summary>A full-screen story card (act intro, act complete, to be continued, ending, credits).</summary>
    public sealed class StoryCard
    {
        public StoryCardKind Kind { get; init; }
        /// <summary>Small label above the title ("ACT II"); may be empty.</summary>
        public string Kicker { get; init; } = string.Empty;
        public string Title { get; init; }
        public string Body { get; init; }
    }

    /// <summary>Where the Story front end goes after a run of cards.</summary>
    public enum StoryNext { Briefing, MissionSelect, Home }

    public sealed class StoryFlow
    {
        public List<StoryCard> Cards { get; } = new();
        public StoryNext Next { get; set; }
        /// <summary>Mission to brief when <see cref="Next"/> is Briefing.</summary>
        public int Mission { get; set; }
    }

    /// <summary>
    /// Story rules that do not need a world: unlocks, mission records, SP bonuses without farming, routes,
    /// save migration and the act / ending flow. All data comes from <see cref="Campaign"/>.
    /// </summary>
    public static class StoryProgress
    {
        /// <summary>SP bonus bits: one SP each, paid once per mission (replays only pay the ones not earned yet).</summary>
        public const int BonusClear = 1, BonusFleetIntact = 2, BonusPar = 4;
        public static readonly int[] AllBonuses = { BonusClear, BonusFleetIntact, BonusPar };

        /// <summary>The campaign being played (tests may swap in their own).</summary>
        public static StoryCampaign Campaign { get; set; } = VectorStory.Campaign;
        public static IStorySaveStore Store { get; set; } = new VectorStorySaveStore();

        /// <summary>The live save, migrated to the current version.</summary>
        public static VectorStorySaveData Save
        {
            get
            {
                var data = Store.Data;
                Migrate(data, Campaign);
                return data;
            }
        }

        public static void Persist() => Store.Persist();

        // ---------------- migration ----------------

        /// <summary>
        /// Brings an old (version 0/1) save up to version 2. Old saves only knew "next mission" (CheckpointMission /
        /// HighestMission, also mirrored in vector-arena-meta.json) and "pilot complete": every mission before that point
        /// becomes completed with its clear bonus marked as paid (best time unknown). Returns true if anything changed.
        /// </summary>
        public static bool Migrate(VectorStorySaveData save, StoryCampaign campaign, int legacyCheckpoint = 0, int legacyHighest = 0, bool legacyComplete = false)
        {
            if (save == null) return false;
            save.Missions ??= new List<StoryMissionRecord>();
            if (save.Version >= VectorStorySaveData.CurrentVersion) return false;
            int furthest = Math.Max(Math.Max(save.CheckpointMission, save.HighestMission), Math.Max(legacyCheckpoint, legacyHighest));
            if (save.StoryPilotComplete || legacyComplete) furthest = Math.Max(furthest, campaign.LastIndexOfAct(1) + 1);
            furthest = Math.Clamp(furthest, 0, campaign.Count);
            for (int i = 0; i < furthest; i++)
            {
                var record = Record(save, campaign, i);
                record.Completed = true;
                record.BonusMask |= BonusClear;
            }
            save.FurthestMission = Math.Max(save.FurthestMission, furthest);
            save.Version = VectorStorySaveData.CurrentVersion;
            return true;
        }

        // ---------------- records ----------------

        public static StoryMissionRecord Record(VectorStorySaveData save, StoryCampaign campaign, int index)
        {
            string id = campaign[index].Id;
            var record = save.Missions.FirstOrDefault(r => r.Id == id);
            if (record == null) { record = new StoryMissionRecord { Id = id }; save.Missions.Add(record); }
            return record;
        }

        public static StoryMissionRecord Find(VectorStorySaveData save, string id) => save?.Missions?.FirstOrDefault(r => r.Id == id);

        public static bool IsUnlocked(VectorStorySaveData save, StoryCampaign campaign, int index) =>
            campaign.IsValidIndex(index) && index <= save.FurthestMission && VectorDemo.AllowsAct(campaign[index].Act); // the demo plays Act I only

        public static bool IsCompleted(VectorStorySaveData save, StoryCampaign campaign, int index) =>
            campaign.IsValidIndex(index) && (Find(save, campaign[index].Id)?.Completed ?? false);

        /// <summary>The mission to put the cursor on: the furthest unlocked one (the last one if everything is clear).</summary>
        public static int ResumeIndex(VectorStorySaveData save, StoryCampaign campaign) =>
            campaign.Count == 0 ? 0 : Math.Clamp(save.FurthestMission, 0, campaign.Count - 1);

        public static int CompletedCount(VectorStorySaveData save, StoryCampaign campaign, int act = -1) =>
            Enumerable.Range(0, campaign.Count).Count(i => (act < 0 || campaign[i].Act == act) && IsCompleted(save, campaign, i));

        // ---------------- routes ----------------

        /// <summary>Route for a mission: its own saved choice, or the one of the mission named by RouteFrom. 0 when none was made.</summary>
        public static int GetRoute(VectorStorySaveData save, StoryCampaign campaign, int index)
        {
            if (!campaign.IsValidIndex(index)) return 0;
            var mission = campaign[index];
            string source = !string.IsNullOrEmpty(mission.RouteFrom) ? mission.RouteFrom : mission.Id;
            int route = Find(save, source)?.Route ?? -1;
            return Math.Max(0, route);
        }

        public static void SetRoute(VectorStorySaveData save, StoryCampaign campaign, int index, int route)
        {
            if (!campaign.IsValidIndex(index) || !campaign[index].HasRoutes) return;
            Record(save, campaign, index).Route = Math.Clamp(route, 0, campaign[index].Routes.Length - 1);
        }

        // ---------------- rewards ----------------

        /// <summary>Bonuses earned by a clear: always the clear itself, no ship lost, under par time.</summary>
        public static int BonusesFor(int shipsLeft, int startingShips, float seconds, float parSeconds)
        {
            int mask = BonusClear;
            if (shipsLeft >= startingShips) mask |= BonusFleetIntact;
            if (seconds < parSeconds) mask |= BonusPar;
            return mask;
        }

        public static int CountBits(int mask) { int n = 0; while (mask != 0) { n += mask & 1; mask >>= 1; } return n; }

        /// <summary>
        /// Records a clear and returns the SP it pays: one per bonus not already paid for this mission (no farming).
        /// Unlocks the next mission and marks the campaign complete after the last mission of the final act.
        /// </summary>
        public static int Complete(VectorStorySaveData save, StoryCampaign campaign, int index, float seconds, int bonusMask)
        {
            if (!campaign.IsValidIndex(index)) return 0;
            var record = Record(save, campaign, index);
            int newBonuses = bonusMask & ~record.BonusMask;
            record.BonusMask |= bonusMask;
            record.Completed = true;
            if (seconds > 0f && (record.BestTime <= 0f || seconds < record.BestTime)) record.BestTime = seconds;
            save.FurthestMission = Math.Max(save.FurthestMission, index + 1);
            // Mirror the old fields so an older build still resumes sensibly.
            save.HighestMission = Math.Max(save.HighestMission, Math.Min(index + 1, 5));
            save.CheckpointMission = Math.Min(save.FurthestMission, 4);
            var act = campaign.Act(campaign[index].Act);
            if (act != null && act.IsFinal && campaign.IsLastOfAct(index)) save.CampaignComplete = true;
            if (campaign.IsLastOfAct(index) && campaign[index].Act == 1) save.StoryPilotComplete = true;
            return CountBits(newBonuses);
        }

        /// <summary>Printer items locked behind a mission reward become available once that mission is cleared.</summary>
        public static bool IsPrinterAvailable(VectorStorySaveData save, StoryCampaign campaign, ArenaLoadoutWeapon weapon)
        {
            var source = campaign.RewardSource(weapon);
            return source == null || (Find(save, source.Id)?.Completed ?? false);
        }

        public static bool IsPrinterAvailable(VectorStorySaveData save, StoryCampaign campaign, ArenaLoadoutAbility ability)
        {
            var source = campaign.RewardSource(ability);
            return source == null || (Find(save, source.Id)?.Completed ?? false);
        }

        /// <summary>Fresh Story kit: 2 SP, Single + Spread printed, Bomb.</summary>
        public static void ApplyFreshUpgrades(ref ArenaStoryComponent story)
        {
            story.SkillPoints = 2;
            story.ShipHullLevel = 0;
            story.PrimaryFirmwareLevel = 0;
            story.AbilityFirmwareLevel = 0;
            story.UnlockedWeaponsMask = (1 << 0) | (1 << 1);
            story.UnlockedAbilitiesMask = 1 << 0;
            story.UnlockedAttachmentsMask = 0;
            story.EquippedAttachment = 0;
        }

        public static void WriteUpgrades(VectorStorySaveData save, ArenaStoryComponent story)
        {
            save.HasStoryUpgrades = true;
            save.SkillPoints = story.SkillPoints;
            save.ShipHullLevel = story.ShipHullLevel;
            save.PrimaryFirmwareLevel = story.PrimaryFirmwareLevel;
            save.AbilityFirmwareLevel = story.AbilityFirmwareLevel;
            save.UnlockedWeaponsMask = story.UnlockedWeaponsMask;
            save.UnlockedAbilitiesMask = story.UnlockedAbilitiesMask;
            save.UnlockedAttachmentsMask = story.UnlockedAttachmentsMask;
            save.EquippedAttachment = story.EquippedAttachment;
        }

        /// <summary>Loads saved upgrades onto the component; a save without any gets the fresh kit. Never wipes saved upgrades.</summary>
        public static void ReadUpgrades(VectorStorySaveData save, ref ArenaStoryComponent story)
        {
            if (save == null || !save.HasStoryUpgrades) { ApplyFreshUpgrades(ref story); return; }
            story.SkillPoints = Math.Max(0, save.SkillPoints);
            story.ShipHullLevel = Math.Clamp(save.ShipHullLevel, 0, 3);
            story.PrimaryFirmwareLevel = Math.Clamp(save.PrimaryFirmwareLevel, 0, 3);
            story.AbilityFirmwareLevel = Math.Clamp(save.AbilityFirmwareLevel, 0, 3);
            story.UnlockedWeaponsMask = save.UnlockedWeaponsMask;
            story.UnlockedAbilitiesMask = save.UnlockedAbilitiesMask;
            story.UnlockedAttachmentsMask = save.UnlockedAttachmentsMask;
            story.EquippedAttachment = save.EquippedAttachment;
        }

        // ---------------- flow ----------------

        /// <summary>Cards before launching a mission from the mission select: the act intro for the first mission of an act.</summary>
        public static StoryFlow BeforeBriefing(StoryCampaign campaign, int index)
        {
            var flow = new StoryFlow { Next = StoryNext.Briefing, Mission = index };
            if (campaign.IsFirstOfAct(index)) AddActIntro(flow, campaign, campaign[index].Act);
            return flow;
        }

        /// <summary>
        /// What follows a debrief. Inside an act: the next briefing. End of an act on a first clear: ACT COMPLETE, then the
        /// next act's intro and briefing; if the next act does not exist yet, TO BE CONTINUED and the mission select; after
        /// the final act, the ending and credits, then home. Replays (not a first clear) go back to the mission select.
        /// </summary>
        public static StoryFlow AfterDebrief(StoryCampaign campaign, int completedIndex, bool firstClear)
        {
            var flow = new StoryFlow { Next = StoryNext.MissionSelect, Mission = Math.Max(0, completedIndex) };
            if (!campaign.IsValidIndex(completedIndex)) return flow;
            if (!firstClear) return flow;
            var mission = campaign[completedIndex];
            int next = completedIndex + 1;
            if (!campaign.IsLastOfAct(completedIndex))
            {
                flow.Next = StoryNext.Briefing; flow.Mission = next;
                return flow;
            }
            var act = campaign.Act(mission.Act);
            flow.Cards.Add(new StoryCard
            {
                Kind = StoryCardKind.ActComplete,
                Kicker = act?.CompleteKicker ?? $"ACT {StoryCampaign.Roman(mission.Act)} COMPLETE",
                Title = act?.CompleteTitle ?? $"ACT {StoryCampaign.Roman(mission.Act)} COMPLETE",
                Body = act?.CompleteLine ?? string.Empty
            });
            if (!VectorDemo.AllowsAct(mission.Act + 1))
            {
                // Demo: the last act it has ends on its own card, then home.
                flow.Cards.Add(new StoryCard { Kind = StoryCardKind.ToBeContinued, Title = VectorDemo.EndTitle, Body = VectorDemo.StoryEndLine });
                flow.Next = StoryNext.Home;
                return flow;
            }
            if (act != null && act.IsFinal)
            {
                flow.Cards.Add(new StoryCard { Kind = StoryCardKind.Ending, Title = campaign.EndingTitle, Body = campaign.EndingLine });
                flow.Cards.Add(new StoryCard { Kind = StoryCardKind.Credits, Title = campaign.CreditsTitle, Body = string.Join("\n", campaign.Credits ?? Array.Empty<string>()) });
                flow.Next = StoryNext.Home;
                return flow;
            }
            if (campaign.IsValidIndex(next))
            {
                AddActIntro(flow, campaign, campaign[next].Act);
                flow.Next = StoryNext.Briefing; flow.Mission = next;
                return flow;
            }
            flow.Cards.Add(new StoryCard
            {
                Kind = StoryCardKind.ToBeContinued,
                Title = campaign.ToBeContinuedTitle,
                Body = string.Format(campaign.InDevelopmentLine, StoryCampaign.Roman(mission.Act + 1))
            });
            flow.Next = StoryNext.MissionSelect;
            return flow;
        }

        private static void AddActIntro(StoryFlow flow, StoryCampaign campaign, int actNumber)
        {
            var act = campaign.Act(actNumber);
            flow.Cards.Add(new StoryCard
            {
                Kind = StoryCardKind.ActIntro,
                Kicker = act?.Kicker ?? $"ACT {StoryCampaign.Roman(actNumber)}",
                Title = act?.Title ?? $"ACT {StoryCampaign.Roman(actNumber)}",
                Body = act?.IntroLine ?? string.Empty
            });
        }
    }
}
