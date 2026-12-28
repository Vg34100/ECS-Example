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
            save.Discovered ??= new List<string>();
            save.SeenNear ??= new List<string>();
            save.UnlockedMissions ??= new List<string>();
            if (save.Version >= VectorStorySaveData.CurrentVersion) return false;
            if (save.Version < 2)
            {
                int furthest = Math.Max(Math.Max(save.CheckpointMission, save.HighestMission), Math.Max(legacyCheckpoint, legacyHighest));
                if (save.StoryPilotComplete || legacyComplete) furthest = Math.Max(furthest, campaign.MainEndOfAct(1) + 1);
                furthest = Math.Clamp(furthest, 0, campaign.Count);
                for (int i = 0; i < furthest; i++)
                {
                    if (campaign.IsSecretPath(i)) continue;
                    var record = Record(save, campaign, i);
                    record.Completed = true;
                    record.BonusMask |= BonusClear;
                }
                save.FurthestMission = Math.Max(save.FurthestMission, furthest);
            }
            if (save.Version < 3) MigrateRoutes(save, campaign);
            save.Version = VectorStorySaveData.CurrentVersion;
            return true;
        }

        /// <summary>
        /// Version 3 (route map): an old save's played path becomes the main line. Every completed mission whose main-line
        /// successor is completed too records that successor as the route taken. Nothing else changes (no secret is
        /// discovered, every mission that was playable stays playable through FurthestMission and the completions).
        /// </summary>
        private static void MigrateRoutes(VectorStorySaveData save, StoryCampaign campaign)
        {
            foreach (var record in save.Missions)
            {
                if (record == null || !record.Completed || !string.IsNullOrEmpty(record.NextTaken)) continue;
                string next = campaign.Graph.Next(record.Id, _ => false, preferSecret: false);
                if (next != null && (Find(save, next)?.Completed ?? false)) record.NextTaken = next;
            }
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

        /// <summary>
        /// A mission can be played when: it is the first one; it was cleared; a reward opened it (UnlockedMissions); it is on
        /// the main line at or before FurthestMission (old saves, tools); or a cleared mission leads to it through an open
        /// path (a secret path is open once its trigger is discovered). The demo plays Act I only.
        /// </summary>
        public static bool IsUnlocked(VectorStorySaveData save, StoryCampaign campaign, int index)
        {
            if (!campaign.IsValidIndex(index) || !VectorDemo.AllowsAct(campaign[index].Act)) return false;
            var mission = campaign[index];
            var graph = campaign.Graph;
            if (index == 0 || mission.Id == graph.Start) return true;
            if (Find(save, mission.Id)?.Completed ?? false) return true;
            if (save.UnlockedMissions != null && save.UnlockedMissions.Contains(mission.Id)) return true;
            if (!campaign.IsSecretPath(index) && index <= save.FurthestMission) return true;
            foreach (var edge in graph.Incoming(mission.Id))
                if ((Find(save, edge.From)?.Completed ?? false) && RouteGraphOpen(save, edge)) return true;
            return false;
        }

        private static bool RouteGraphOpen(VectorStorySaveData save, ECS_Base.Mechanics.Campaign.Data.RouteEdge edge) =>
            ECS_Base.Mechanics.Campaign.Data.RouteGraph.IsOpen(edge, key => IsDiscovered(save, key));

        public static bool IsDiscovered(VectorStorySaveData save, string key) => save?.Discovered != null && save.Discovered.Contains(key);
        public static bool IsSeenNear(VectorStorySaveData save, string key) => save?.SeenNear != null && (save.SeenNear.Contains(key) || IsDiscovered(save, key));

        /// <summary>Records a discovered secret trigger (its path opens). True if new.</summary>
        public static bool Discover(VectorStorySaveData save, string key)
        {
            if (save == null || string.IsNullOrEmpty(key)) return false;
            save.Discovered ??= new List<string>();
            if (save.Discovered.Contains(key)) return false;
            save.Discovered.Add(key);
            NoteNear(save, key);
            return true;
        }

        /// <summary>Records that the player has been near a secret trigger (the map shows its dotted path). True if new.</summary>
        public static bool NoteNear(VectorStorySaveData save, string key)
        {
            if (save == null || string.IsNullOrEmpty(key)) return false;
            save.SeenNear ??= new List<string>();
            if (save.SeenNear.Contains(key)) return false;
            save.SeenNear.Add(key);
            return true;
        }

        /// <summary>
        /// The mission that follows <paramref name="index"/> on the route: an open secret path wins, else the main line.
        /// -1 at the end of the campaign.
        /// </summary>
        public static int NextIndex(VectorStorySaveData save, StoryCampaign campaign, int index)
        {
            if (!campaign.IsValidIndex(index)) return -1;
            string next = campaign.Graph.Next(campaign[index].Id, key => IsDiscovered(save, key));
            return next == null ? -1 : campaign.IndexOf(next);
        }

        public static bool IsCompleted(VectorStorySaveData save, StoryCampaign campaign, int index) =>
            campaign.IsValidIndex(index) && (Find(save, campaign[index].Id)?.Completed ?? false);

        /// <summary>
        /// The mission to put the cursor on: walk the route from the start (the route taken where known, else the next
        /// open path) to the first unlocked mission not cleared yet; the last one on that walk if everything is clear.
        /// </summary>
        public static int ResumeIndex(VectorStorySaveData save, StoryCampaign campaign)
        {
            if (campaign.Count == 0) return 0;
            int at = Math.Max(0, campaign.IndexOf(campaign.Graph.Start));
            var seen = new HashSet<int>();
            while (seen.Add(at))
            {
                if (!IsCompleted(save, campaign, at) && IsUnlocked(save, campaign, at)) return at;
                var record = Find(save, campaign[at].Id);
                int taken = record != null && !string.IsNullOrEmpty(record.NextTaken) ? campaign.IndexOf(record.NextTaken) : -1;
                int next = taken >= 0 && IsUnlocked(save, campaign, taken) ? taken : NextIndex(save, campaign, at);
                if (next < 0 || !IsUnlocked(save, campaign, next)) break;
                at = next;
            }
            return Math.Clamp(at, 0, campaign.Count - 1);
        }

        public static int CompletedCount(VectorStorySaveData save, StoryCampaign campaign, int act = -1) =>
            Enumerable.Range(0, campaign.Count).Count(i => (act < 0 || campaign[i].Act == act) && IsCompleted(save, campaign, i));

        /// <summary>Main-line missions of an act (secret paths are detours, not extra slots).</summary>
        public static int MainSlots(StoryCampaign campaign, int act) =>
            Enumerable.Range(0, campaign.Count).Count(i => campaign[i].Act == act && !campaign.IsSecretPath(i));

        /// <summary>Main-line slots of an act that are cleared: the mission itself, or a secret mission that replaces it.</summary>
        public static int MainSlotsCleared(VectorStorySaveData save, StoryCampaign campaign, int act)
        {
            int cleared = 0;
            for (int i = 0; i < campaign.Count; i++)
            {
                if (campaign[i].Act != act || campaign.IsSecretPath(i)) continue;
                string id = campaign[i].Id;
                bool done = IsCompleted(save, campaign, i);
                if (!done && campaign.Graph != null)
                    foreach (var edge in campaign.Graph.Edges)
                        if (edge.Replaces == id && Find(save, edge.To)?.Completed == true) { done = true; break; }
                if (done) cleared++;
            }
            return cleared;
        }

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
            int next = NextIndex(save, campaign, index);
            if (next >= 0 && string.IsNullOrEmpty(record.NextTaken)) record.NextTaken = campaign[next].Id;
            // The way actually flown: a cleared mission whose recorded next is not cleared yet now leads here.
            foreach (var edge in campaign.Graph.Incoming(campaign[index].Id))
            {
                var from = Find(save, edge.From);
                if (from == null || !from.Completed || from.NextTaken == campaign[index].Id) continue;
                int recorded = string.IsNullOrEmpty(from.NextTaken) ? -1 : campaign.IndexOf(from.NextTaken);
                if (recorded < 0 || !IsCompleted(save, campaign, recorded)) from.NextTaken = campaign[index].Id;
            }
            // FurthestMission only ever names main-line missions (older builds read it as "0..n playable").
            if (!campaign.IsSecretPath(index)) save.FurthestMission = Math.Max(save.FurthestMission, index + 1);
            if (next >= 0 && !campaign.IsSecretPath(next)) save.FurthestMission = Math.Max(save.FurthestMission, next);
            // Mirror the old fields so an older build still resumes sensibly.
            save.HighestMission = Math.Max(save.HighestMission, Math.Min(index + 1, 5));
            save.CheckpointMission = Math.Min(save.FurthestMission, 4);
            var act = campaign.Act(campaign[index].Act);
            if (act != null && act.IsFinal && campaign.IsLastOfAct(index)) save.CampaignComplete = true;
            if (campaign[index].Id == StoryRouteMap.TrueEnding) save.TrueEndingComplete = true;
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
        public static StoryFlow AfterDebrief(StoryCampaign campaign, int completedIndex, bool firstClear) =>
            AfterDebrief(campaign, completedIndex, firstClear, Save);

        /// <summary>
        /// Route map version: the next mission is the route's (an open secret path wins). Inside an act: its briefing.
        /// Leaving an act: ACT COMPLETE, the next act's intro, its briefing. After the final act: the ending, then either
        /// the true-ending briefing (true route open) or the credits and home. After the true ending: its card and the
        /// credits. Replays go back to the route map.
        /// </summary>
        public static StoryFlow AfterDebrief(StoryCampaign campaign, int completedIndex, bool firstClear, VectorStorySaveData save)
        {
            var flow = new StoryFlow { Next = StoryNext.MissionSelect, Mission = Math.Max(0, completedIndex) };
            if (!campaign.IsValidIndex(completedIndex)) return flow;
            var mission = campaign[completedIndex];
            int next = save != null ? NextIndex(save, campaign, completedIndex) : (campaign.IsValidIndex(completedIndex + 1) ? completedIndex + 1 : -1);
            bool trueEnding = mission.Id == StoryRouteMap.TrueEnding;
            if (trueEnding)
            {
                // Always (replays too): the true ending is the point of the mission.
                flow.Cards.Add(new StoryCard { Kind = StoryCardKind.Ending, Title = campaign.TrueEndingTitle, Body = campaign.TrueEndingLine });
                flow.Cards.Add(new StoryCard { Kind = StoryCardKind.Credits, Title = campaign.CreditsTitle, Body = string.Join("\n", campaign.TrueCredits ?? campaign.Credits ?? Array.Empty<string>()) });
                flow.Next = StoryNext.Home;
                return flow;
            }
            if (!firstClear)
            {
                // A replay that opened a path the player has not flown yet goes straight to it.
                if (next >= 0 && campaign.IsSecretPath(next) && !IsCompleted(save, campaign, next) && campaign[next].Act == mission.Act)
                {
                    flow.Next = StoryNext.Briefing; flow.Mission = next;
                }
                return flow;
            }
            bool sameAct = next >= 0 && campaign[next].Act == mission.Act;
            if (sameAct && !campaign.IsLastOfAct(completedIndex))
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
                if (sameAct && campaign[next].Id == StoryRouteMap.TrueEnding)
                {
                    flow.Cards.Add(new StoryCard { Kind = StoryCardKind.ActIntro, Kicker = "ROUTE OPEN", Title = campaign.DeeperTitle, Body = campaign.DeeperLine });
                    flow.Next = StoryNext.Briefing; flow.Mission = next;
                    return flow;
                }
                flow.Cards.Add(new StoryCard { Kind = StoryCardKind.Credits, Title = campaign.CreditsTitle, Body = string.Join("\n", campaign.Credits ?? Array.Empty<string>()) });
                flow.Next = StoryNext.Home;
                return flow;
            }
            if (next >= 0)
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
