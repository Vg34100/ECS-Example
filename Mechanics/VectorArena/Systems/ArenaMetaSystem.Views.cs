using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

using ECS_Base.Mechanics.Economy.Systems;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Copies meta/story/run state into the front-end menu components each frame.</summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Mirror player health into the HUD hearts.</summary>
        private static void SyncHearts(World world)
        {
            foreach (var entity in world.Query<UIHeartsComponent>())
            {
                var hearts = world.GetComponent<UIHeartsComponent>(entity);
                hearts.Visible = !IsHomeOpen(world);
                world.AddComponent(entity, hearts);
            }
        }

        /// <summary>Home screen header text.</summary>
        private static void SyncHomeText(World world)
        {
            foreach (var entity in world.Query<UITextComponent, ArenaHomeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
        }

        /// <summary>Arcade / story loadout screen (screen 1).</summary>
        internal static void SyncLoadoutMenu(World world, bool isStory)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaHomeMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && meta.FrontEndScreen == 1;
                isStory = ArenaStorySystem.IsInStoryRun(world);
                menu.Title = isStory ? "STORY LOADOUT" : "ARCADE LOADOUT";
                menu.Kicker = isStory ? "SELECT EQUIPMENT" : $"{meta.Currency} META CORE";
                menu.Hints = LoadoutHints();
                if (isStory)
                {
                    foreach (var s in world.Query<ArenaStoryComponent>())
                    {
                        var story = world.GetComponent<ArenaStoryComponent>(s);
                        menu.StorySP = story.SkillPoints;
                        menu.HullLevel = story.ShipHullLevel;
                        menu.PrimaryLevel = story.PrimaryFirmwareLevel;
                        menu.AbilityLevel = story.AbilityFirmwareLevel;
                        break;
                    }
                    menu.Entries = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Name, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Name, ArenaLoadouts.Ability(meta.Ability).Name, "FIRMWARE UPDATER", "UNIT PRINTER", "LAUNCH MISSION" };
                    menu.EntryKickers = new[] { "PRIMARY", "SECONDARY", "ABILITY" };
                    menu.EntryBadges = Array.Empty<string>();
                    menu.Details = new[] { "Choose primary weapon.", "Choose secondary weapon.", "Choose ability.", "Upgrade Hull, Primary Weapon, and Ability units.", "Fabricate weapon, ability, and attachment modules.", "Deploy into the authored sector mission." };
                    menu.EntryPreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability), UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.None };
                    menu.EntryPreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability), new Color(126, 225, 246), new Color(255, 214, 114), Color.White };
                    AppendShipHero(ref menu, LoadoutShipEntryStory); // entry 6
                    menu.LoadoutCornerLabel = string.Empty; // challenges are Arcade only
                    menu.LoadoutSideStepperIndex = -1; // so are modes
                }
                else
                {
                    var modules = ArenaMetaModules.All;
                    menu.Entries = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Name, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Name, ArenaLoadouts.Ability(meta.Ability).Name, modules[0].Name, modules[1].Name, modules[2].Name, modules[3].Name, modules[4].Name, "SHOP", "BEGIN ENDLESS RUN" };
                    menu.EntryKickers = new[] { "PRIMARY", "SECONDARY", "ABILITY" };
                    menu.EntryBadges = new[] { "", "", "", MetaBadge(meta, 0), MetaBadge(meta, 1), MetaBadge(meta, 2), MetaBadge(meta, 3), MetaBadge(meta, 4) };
                    // Shop button: the balance under the label (a drawn core glyph in front of it).
                    menu.Details = new[] { "Choose primary weapon.", "Choose secondary weapon.", "Choose ability.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", $"{meta.Currency} CORE", "Launch this endless run." };
                    menu.EntryPreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability), UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.None, UIPreviewShape.None };
                    menu.EntryPreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability), new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213), Color.White, Color.White, new Color(255, 176, 84) };
                    ApplyDailyKitToLoadout(ref menu, out var dailyShip); // DAILY: the day's fixed kit in the slots
                    FillLoadoutVoltage(ref menu); // entry 10
                    AppendShipHero(ref menu, LoadoutShipEntryArcade, dailyShip); // entry 11
                    FillLoadoutChallenges(ref menu); // entry 12, the corner button
                    FillLoadoutMode(ref menu); // entry 13, the MODE stepper left of VOLTAGE (also names the launch button)
                }
                menu.SelectedIndex = meta.MenuSelection;
                menu.LayoutVariant = UsesLoadoutVariant(isStory) ? VectorUiVariants.Loadout : 0;
                menu.LayoutState = LoadoutVariantState(menu.LayoutVariant);
                if (menu.LayoutVariant == 1 && _runSetupOpen)
                    menu.Hints = new[] { new UIKeyHint(UIKeyHints.Gamepad ? "D-PAD" : UIKeyHints.Arrows, "CHANGE"), UIKeyHints.Back("DONE") };
                menu.ShowControls = false;
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = true;
                world.AddComponent(entity, menu);
            }
        }

        /// <summary>Grid screens: inventories, shop, settings, codex, story debrief/firmware/printer.</summary>
        internal static void SyncInventoryMenu(World world)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaInventoryMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && ((meta.FrontEndScreen >= 2 && meta.FrontEndScreen <= 6) || (meta.FrontEndScreen >= 14 && meta.FrontEndScreen <= 16) || meta.FrontEndScreen == ControlsScreen || meta.FrontEndScreen == VoltageScreen || meta.FrontEndScreen == ShipScreen || meta.FrontEndScreen == ChallengeScreen);
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = false;
                menu.UseShopLayout = false;
                menu.UseResultsLayout = false;
                menu.UseFirmwareLayout = false;
                menu.UsePrinterLayout = false;
                menu.UseBindingsLayout = false;
                menu.UseSettingsLayout = false;
                menu.UseLadderLayout = false;
                menu.UseUpgradeTableLayout = false;
                menu.LayoutVariant = UsesInventoryVariant(meta.FrontEndScreen) ? VectorUiVariants.Inventory : 0;
                menu.ShopEquipMode = false;
                menu.EntryCurrentRanks = Array.Empty<int>();
                menu.EntryMaxRanks = Array.Empty<int>();
                menu.EntryOfferedRanks = Array.Empty<int>();
                menu.Footnote = string.Empty;
                menu.EntryKickers = Array.Empty<string>();
                menu.StatusText = string.Empty;
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
                menu.EntryBadges = Array.Empty<string>();
                menu.EntryOutlines = Array.Empty<Vector2[]>();
                menu.Kicker = string.Empty;
                menu.Hints = GridHints();
                if (meta.FrontEndScreen == 2)
                {
                    menu.Title = meta.InventorySlot == 0 ? "PRIMARY WEAPON INVENTORY" : "SECONDARY WEAPON INVENTORY";
                    var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
                    ArenaStoryComponent lockStory = default;
                    bool storyLocks = ArenaStorySystem.IsInStoryRun(world) && TryGetStory(world, out lockStory);
                    menu.Entries = weapons.Select(weapon => storyLocks && !IsStoryUnlocked(lockStory, weapon) ? "LOCKED" : ArenaLoadouts.Weapon(weapon).Name).ToArray();
                    menu.Details = weapons.Select(weapon => storyLocks && !IsStoryUnlocked(lockStory, weapon)
                        ? (Array.IndexOf(StoryPrinterWeapons, weapon) < 0 ? "Not available in Story." : "Print it at the Unit Printer first.")
                        : ArenaLoadouts.Weapon(weapon).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Color).ToArray();
                    if (!storyLocks) ApplyArcadeLocks(ref menu, weapons.Select(ArenaChallenges.Reward).ToArray(), i => ArenaChallengeProgress.IsUnlocked(weapons[i]));
                }
                else if (meta.FrontEndScreen == ShipScreen)
                {
                    FillShipMenu(ref menu);
                }
                else if (meta.FrontEndScreen == ChallengeScreen)
                {
                    FillChallengeMenu(ref menu);
                }
                else if (meta.FrontEndScreen == 3)
                {
                    menu.Title = "ABILITY INVENTORY";
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                    ArenaStoryComponent lockStory = default;
                    bool storyLocks = ArenaStorySystem.IsInStoryRun(world) && TryGetStory(world, out lockStory);
                    menu.Entries = abilities.Select(ability => storyLocks && !IsStoryUnlocked(lockStory, ability) ? "LOCKED" : ArenaLoadouts.Ability(ability).Name).ToArray();
                    menu.Details = abilities.Select(ability => storyLocks && !IsStoryUnlocked(lockStory, ability)
                        ? (Array.IndexOf(StoryPrinterAbilities, ability) < 0 ? "Not available in Story." : "Print it at the Unit Printer first.")
                        : ArenaLoadouts.Ability(ability).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                    menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                    if (!storyLocks) ApplyArcadeLocks(ref menu, abilities.Select(ArenaChallenges.Reward).ToArray(), i => ArenaChallengeProgress.IsUnlocked(abilities[i]));
                }
                else if (meta.FrontEndScreen == 4 && menu.LayoutVariant > 0)
                {
                    FillModuleTable(ref menu, meta);
                    menu.ShopEquipMode = true;
                    menu.Hints = new[] { new UIKeyHint(UIKeyHints.Gamepad ? "D-PAD" : UIKeyHints.Arrows, "BROWSE"), UIKeyHints.Confirm("EQUIP / UNEQUIP") }; // BACK is a button
                }
                else if (meta.FrontEndScreen == 4)
                {
                    menu.Title = "META INVENTORY";
                    menu.Entries = MetaNames();
                    menu.EntryBadges = MetaBadges(meta);
                    menu.Details = MetaDescriptions();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = MetaShapes();
                    menu.EntryPreviewColors = MetaColors();
                }
                else if (meta.FrontEndScreen == 5)
                {
                    menu.ScrollOffset = _shopScrollOffset;
                    menu.Title = $"{meta.Currency} META CORE AVAILABLE";
                    menu.Entries = MetaNames();
                    menu.Hints = new[] { UIKeyHints.Vertical("BROWSE"), UIKeyHints.Confirm("BUY / EQUIP"), UIKeyHints.Back() };
                    menu.Details = MetaDescriptions();
                    menu.GridColumns = 0;
                    menu.UseShopLayout = true;
                    menu.EntryPreviewShapes = MetaShapes();
                    menu.EntryPreviewColors = MetaColors();
                    // Ranks: pips per module, the next rank's price (0 = maxed), and what the next rank does.
                    var ranks = ArenaArcadeProgress.Data.ModuleRanks;
                    menu.EntryCurrentRanks = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => ArenaMetaModules.IsOwned(meta, i) ? ArenaMetaModules.Rank(meta, ranks, i) : 0).ToArray();
                    menu.EntryMaxRanks = Enumerable.Repeat(ArenaMetaModules.MaxRank, ArenaMetaModules.Count).ToArray();
                    menu.EntryCosts = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => Math.Max(0, ArenaMetaModules.NextPrice(meta, ranks, i))).ToArray();
                    menu.Details = Enumerable.Range(0, ArenaMetaModules.Count).Select(i => ShopRankLine(meta, ranks, i)).ToArray();
                    menu.SideTitle = "CURRENT LOADOUT";
                    menu.SideDetails = "Modules stay owned between runs. Buy ranks to make them stronger; equip them in the loadout.";
                    menu.EntryBadges = MetaBadges(meta);
                    if (menu.LayoutVariant > 0) menu.Hints = new[] { new UIKeyHint(UIKeyHints.Gamepad ? "D-PAD" : UIKeyHints.Arrows, "BROWSE"), UIKeyHints.Confirm("BUY RANK") }; // BACK is a button
                    menu.SidePreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability) };
                    menu.SidePreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability) };
                }
                else if (meta.FrontEndScreen == VoltageScreen)
                {
                    FillVoltageMenu(ref menu);
                }
                else if (meta.FrontEndScreen == SettingsScreen)
                {
                    FillSettingsMenu(ref menu, meta);
                }
                else if (meta.FrontEndScreen == ControlsScreen)
                {
                    FillControlsMenu(ref menu);
                }
                else if (meta.FrontEndScreen == 14)
                {
                    menu.UseResultsLayout = true;
                    menu.Title = "MISSION COMPLETE";
                    if (ArenaStorySystem.TryGetStory(world, out _, out var story) && StoryProgress.Campaign.IsValidIndex(story.LastCompletedMission))
                    {
                        var mission = StoryProgress.Campaign[story.LastCompletedMission];
                        menu.MissionDebriefName = mission.Name;
                        menu.Kicker = $"MISSION {StoryCampaign.Number(story.LastCompletedMission)}";
                        menu.MissionDebriefTime = story.LastMissionTime;
                        menu.MissionDebriefKills = story.LastMissionKills;
                        menu.MissionDebriefShips = story.LastMissionShipsLeft;
                        menu.MissionDebriefSP = story.LastMissionEarnedSP;
                        menu.EntryMaxRanks = new[] { story.LastMissionStartShips };
                        menu.Footnote = DebriefBreakdown(story, mission);
                        menu.SideDetails = story.LastBestTime > 0f ? $"BEST {FormatTime(story.LastBestTime)}" : string.Empty;
                    }
                    menu.Entries = new[] { "CONTINUE" };
                    menu.Details = new[] { "Proceed to the next briefing." };
                    menu.Hints = new[] { UIKeyHints.Confirm("CONTINUE") };
                }
                else if (meta.FrontEndScreen == 15)
                {
                    menu.UseFirmwareLayout = true;
                    menu.Title = "FIRMWARE UPDATER";
                    foreach (var s in world.Query<ArenaStoryComponent>())
                    {
                        var story = world.GetComponent<ArenaStoryComponent>(s);
                        menu.StorySP = story.SkillPoints;
                        menu.HullLevel = story.ShipHullLevel;
                        menu.PrimaryLevel = story.PrimaryFirmwareLevel;
                        menu.AbilityLevel = story.AbilityFirmwareLevel;
                        break;
                    }
                    menu.Entries = StoryFirmware.Names;
                    menu.Hints = new[] { UIKeyHints.Vertical("SELECT"), UIKeyHints.Confirm("UPGRADE") }; // BACK is a button on screen
                    menu.Details = StoryFirmware.Details;
                }
                else if (meta.FrontEndScreen == 16)
                {
                    menu.UsePrinterLayout = true;
                    menu.Title = "UNIT PRINTER";
                    menu.PrinterTab = _printerTab;
                    ArenaStoryComponent story = default;
                    foreach (var s in world.Query<ArenaStoryComponent>()) { story = world.GetComponent<ArenaStoryComponent>(s); break; }
                    menu.StorySP = story.SkillPoints;
                    if (_printerTab == 0)
                    {
                        var weapons = StoryPrinterWeapons;
                        menu.Entries = weapons.Select(w => PrinterAvailable(w) ? ArenaLoadouts.Weapon(w).Name : "LOCKED").ToArray();
                        menu.Details = weapons.Select(w => PrinterAvailable(w) ? ArenaLoadouts.Weapon(w).Description : PrinterRewardHint(StoryProgress.Campaign.RewardSource(w))).ToArray();
                        menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                        menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                        menu.EntryCurrentRanks = weapons.Select((w, idx) => ModifierFlags.Has(story.UnlockedWeaponsMask, idx) || idx == 0 ? 1 : 0).ToArray();
                        menu.EntryBadges = weapons.Select(w => w == meta.PrimaryWeapon ? "EQUIPPED" : w == meta.SecondaryWeapon ? "SECONDARY" : string.Empty).ToArray();
                    }
                    else if (_printerTab == 1)
                    {
                        var abilities = StoryPrinterAbilities;
                        menu.Entries = abilities.Select(a => PrinterAvailable(a) ? ArenaLoadouts.Ability(a).Name : "LOCKED").ToArray();
                        menu.Details = abilities.Select(a => PrinterAvailable(a) ? ArenaLoadouts.Ability(a).Description : PrinterRewardHint(StoryProgress.Campaign.RewardSource(a))).ToArray();
                        menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                        menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                        menu.EntryCurrentRanks = abilities.Select((a, idx) => ModifierFlags.Has(story.UnlockedAbilitiesMask, idx) || idx == 0 ? 1 : 0).ToArray();
                        menu.EntryBadges = abilities.Select(a => a == meta.Ability ? "EQUIPPED" : string.Empty).ToArray();
                    }
                    else
                    {
                        menu.Entries = StoryAttachments.Names.ToArray();
                        menu.EntryBadges = StoryAttachments.Names.Select((name, idx) => StoryAttachments.IsEquipped(story, idx) ? "EQUIPPED" : string.Empty).ToArray();
                        menu.Details = StoryAttachments.Details;
                        menu.EntryPreviewShapes = StoryAttachments.Shapes;
                        menu.EntryPreviewColors = StoryAttachments.Colors;
                        menu.EntryCurrentRanks = StoryAttachments.Names.Select((a, idx) => ModifierFlags.Has(story.UnlockedAttachmentsMask, idx) ? 1 : 0).ToArray();
                    }
                    menu.Hints = new[] { UIKeyHints.Key("Q / E", "LB / RB", "TAB"), new UIKeyHint(UIKeyHints.Gamepad ? "D-PAD" : UIKeyHints.Arrows, "BROWSE"), UIKeyHints.Confirm("PRINT / EQUIP") };
                    _printerFirstRow = UIMenuGeometry.PrinterFirstRow(meta.MenuSelection, menu.Entries.Length, _printerFirstRow);
                    menu.ScrollOffset = _printerFirstRow;
                }
                world.AddComponent(entity, menu);
            }
        }

        /// <summary>Story mission select, briefing, cards (act intro / complete / to be continued / ending / credits) and failure.</summary>
        private static void SyncStoryMenu(World world)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaStoryMenuComponent>().ToList())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                int screen = meta.FrontEndScreen;
                menu.Visible = meta.HomeOpen && (screen == 11 || screen == 13 || screen == ArenaStorySystem.MissionSelectScreen || screen == ArenaStorySystem.CardScreen);
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.UseStoryLayout = false;
                menu.UseMissionSelectLayout = false;
                menu.Footnote = null;
                menu.StatusText = string.Empty;
                menu.SideTitle = string.Empty;
                menu.EntryMaxRanks = Array.Empty<int>();
                menu.EntryCurrentRanks = Array.Empty<int>();
                menu.Kicker = string.Empty;
                menu.Hints = Array.Empty<UIKeyHint>();
                if (!menu.Visible) { world.AddComponent(entity, menu); continue; }

                if (screen == ArenaStorySystem.MissionSelectScreen)
                {
                    FillMissionSelect(ref menu, world);
                    world.AddComponent(entity, menu);
                    continue;
                }

                menu.UseStoryLayout = true;
                var campaign = StoryProgress.Campaign;
                if (screen == ArenaStorySystem.CardScreen)
                {
                    ArenaStorySystem.TryGetCards(world, out var cards);
                    var card = cards.Current;
                    menu.Title = card?.Title ?? string.Empty;
                    menu.Kicker = card?.Kicker ?? string.Empty;
                    menu.Details = new[] { card?.Body ?? string.Empty };
                    menu.SideTitle = card == null ? string.Empty : card.Kind switch
                    {
                        StoryCardKind.ActIntro => "INCOMING TRANSMISSION",
                        StoryCardKind.ActComplete => "TRANSMISSION LOGGED",
                        StoryCardKind.ToBeContinued => "END OF CURRENT TRANSMISSIONS",
                        StoryCardKind.Ending => "FINAL TRANSMISSION",
                        _ => campaign.Title
                    };
                    bool last = cards.Cards == null || cards.Index >= cards.Cards.Length - 1;
                    menu.Entries = new[] { !last ? "CONTINUE" : cards.Next == StoryNext.Briefing ? "TO BRIEFING" : cards.Next == StoryNext.Home ? "RETURN HOME" : "MISSION SELECT" };
                    world.AddComponent(entity, menu);
                    continue;
                }

                ArenaStorySystem.TryGetStory(world, out _, out var story);
                int index = campaign.IsValidIndex(story.Mission) ? story.Mission : 0;
                if (campaign.Count == 0) { world.AddComponent(entity, menu); continue; }
                var mission = campaign[index];
                var act = campaign.Act(mission.Act);
                int first = campaign.FirstIndexOfAct(mission.Act);
                menu.SideTitle = act != null ? $"{act.Kicker}  \u00B7  {act.Title}" : "ACT " + StoryCampaign.Roman(mission.Act);
                menu.Kicker = $"MISSION {StoryCampaign.Number(index)}";
                menu.EntryMaxRanks = new[] { campaign.LastIndexOfAct(mission.Act) - first + 1 };
                menu.EntryCurrentRanks = new[] { index - first };
                if (screen == 13)
                {
                    menu.Title = "TRANSMISSION LOST";
                    menu.Entries = new[] { "RETRY MISSION", "MISSION SELECT" };
                    menu.Details = new[] { "The signal collapsed. Re-enter this mission from the start with your kit.", "Back to the mission select. Nothing you earned is lost." };
                }
                else
                {
                    menu.Title = mission.Name;
                    if (mission.HasRoutes)
                    {
                        menu.Entries = mission.Routes.Select(r => r.Name).ToArray();
                        menu.Details = mission.Routes.Select((r, i) => mission.BriefingFor(i) + "\n" + r.Detail).ToArray();
                    }
                    else
                    {
                        menu.Entries = new[] { story.Replay ? "REPLAY MISSION" : "CONTINUE TO LOADOUT" };
                        menu.Details = new[] { mission.BriefingFor(story.Route) + (story.Replay ? "\nReplays keep your upgrades; only SP bonuses you have not earned yet pay out." : string.Empty) };
                    }
                }
                world.AddComponent(entity, menu);
            }
        }

        private static bool PrinterAvailable(ArenaLoadoutWeapon weapon) => StoryProgress.IsPrinterAvailable(StoryProgress.Save, StoryProgress.Campaign, weapon);
        private static bool PrinterAvailable(ArenaLoadoutAbility ability) => StoryProgress.IsPrinterAvailable(StoryProgress.Save, StoryProgress.Campaign, ability);
        private static string PrinterRewardHint(StoryMission source) =>
            source == null ? "Not available yet." : $"Blueprint recovered in mission {StoryCampaign.Number(StoryProgress.Campaign.IndexOf(source.Id))}, {source.Name}.";

        /// <summary>"CLEAR  +1 SP|NO SHIP LOST  MISSED|PAR 01:40  EARNED BEFORE": one chip per SP bonus ('|' separates chips; it is never drawn).</summary>
        private static string DebriefBreakdown(ArenaStoryComponent story, StoryMission mission)
        {
            string Part(int bit, string label)
            {
                bool hit = (story.LastBonusMask & bit) != 0;
                bool paid = (story.LastPaidBefore & bit) != 0;
                return paid ? $"{label}  EARNED BEFORE" : hit ? $"{label}  +1 SP" : $"{label}  MISSED";
            }
            return string.Join("|", Part(StoryProgress.BonusClear, "CLEAR"), Part(StoryProgress.BonusFleetIntact, "NO SHIP LOST"),
                Part(StoryProgress.BonusPar, $"PAR {FormatTime(mission.ParSeconds)}"));
        }

        /// <summary>Save recovery warnings collected this session (shown on the home screen).</summary>
        private static string _saveNotice;

        /// <summary>Home menu entries.</summary>
        private static void SyncMainMenu(World world)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaMainMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && meta.FrontEndScreen == 0;
                menu.Title = "VECTOR";
                menu.Entries = new[] { "ARCADE MODE", "STORY MODE", "CODEX", "SETTINGS", "EXIT", "SANDBOX" };
                menu.Details = new[] { "Build a loadout and begin an endless run.", StorySummary(), "Discover enemies, weapons, abilities, and upgrades.", "", "", "Open the card-grid sandbox to spawn and test every enemy or boss." };
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.UseHomeLayout = true;
                foreach (var notice in SafeSaveFile.TakeNotices()) _saveNotice = string.IsNullOrEmpty(_saveNotice) ? notice : _saveNotice + " " + notice;
                menu.Footnote = _saveNotice;
                world.AddComponent(entity, menu);
            }
        }

        /// <summary>Home screen line under STORY MODE: progress, or COMPLETE.</summary>
        private static string StorySummary()
        {
            var save = StoryProgress.Save;
            var campaign = StoryProgress.Campaign;
            if (save.CampaignComplete) return "COMPLETE";
            int cleared = StoryProgress.CompletedCount(save, campaign);
            if (cleared == 0) return "A dead network. One signal left.";
            int act = campaign.IsValidIndex(StoryProgress.ResumeIndex(save, campaign)) ? campaign[StoryProgress.ResumeIndex(save, campaign)].Act : 1;
            return $"ACT {StoryCampaign.Roman(act)}  \u00B7  {cleared} / {campaign.Count} MISSIONS CLEARED";
        }

        /// <summary>Arcade game-over text.</summary>
        private static void SyncEndRunText(World world)
        {
            foreach (var entity in world.Query<UITextComponent, ArenaEndRunTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                ArenaRunComponent run = default;
                foreach (var state in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(state); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
        }

        /// <summary>Arcade game-over results card.</summary>
        private static void SyncEndRunMenu(World world)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaEndRunMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                ArenaRunComponent run = default;
                foreach (var state in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(state); break; }
                menu.Visible = run.IsGameOver && !ArenaStorySystem.IsInStoryRun(world);
                menu.Title = EndRunTitle(world);
                menu.Footnote = ModeFootnote(world) ?? EndRunFootnote(world);
                var progressStat = ModeProgressStat(world, run);
                int unlockedNow = ArenaVoltageRun.UnlockedThisRun(world);
                string tierLine = unlockedNow > 0 ? $"{ArenaVoltage.TierName(unlockedNow)} UNLOCKED" : null;
                string challengeLine = ChallengeBanner(ArenaChallengeSystem.CompletedThisRun(world));
                menu.Banner = tierLine != null && challengeLine != null ? $"{tierLine}  \u00B7  {challengeLine}" : tierLine ?? challengeLine;
                menu.Entries = new[] { run.Score.ToString("N0"), $"WAVE {run.Wave:00}", $"{run.Kills} KILLS", $"{run.ElapsedTime / 60f:00}:{run.ElapsedTime % 60f:00}", $"PEAK x{GetPeakStyle(world)}", $"+{meta.LastRunReward} CORE", "NEW RUN", "MAIN MENU" };
                menu.Entries[1] = progressStat.value;
                int endTier = ArenaVoltageRun.ActiveTier(world);
                int tierBest = ArenaArcadeProgress.Data.Voltage.Best(endTier);
                string modeBest = ModeBestLine(world, run);
                menu.Details = new[] { modeBest != null ? modeBest : run.IsNewHighScore ? (endTier > 0 ? $"NEW {ArenaVoltage.TierName(endTier)} HIGH SCORE!" : "NEW HIGH SCORE!") : ArenaVoltageRun.IsUnranked(world) ? "SANDBOX RUNS ARE NOT RECORDED" : $"BEST {(endTier > 0 ? tierBest : meta.BestScore):N0}", "WAVE REACHED", "HOSTILES CLEARED", "RUN TIME", "BEST STREAK", $"TOTAL CORE {meta.Currency}", UIKeyHints.Gamepad ? "START" : "R", UIKeyHints.Gamepad ? "B" : "ESC" };
                menu.Details[1] = progressStat.label;
                Entity runEntity = FindRunEntity(world);
                if (ArenaModeRun.IsFinished(world, out string finishReason))
                {
                    // Ended by the mode's rule, not a death: no "defeated by".
                    var definition = ArenaModeRun.Current(world);
                    menu.SideTitle = definition.Name;
                    menu.SideDetails = "RUN COMPLETE";
                    menu.SidePreviewShapes = new[] { UIPreviewShape.Star };
                    menu.SidePreviewColors = new[] { definition.Accent };
                }
                else if (runEntity != null && world.TryGetComponent<ArenaDefeatRecordComponent>(runEntity, out var defeat))
                {
                    menu.SideTitle = defeat.Name;
                    menu.SideDetails = "DEFEATED BY";
                    menu.SidePreviewShapes = new[] { defeat.Shape };
                    menu.SidePreviewColors = new[] { defeat.Color };
                }
                else { menu.SideTitle = "HOSTILE FIRE"; menu.SideDetails = "DEFEATED BY"; menu.SidePreviewShapes = new[] { UIPreviewShape.Circle }; menu.SidePreviewColors = new[] { new Color(235, 90, 105) }; }
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
                menu.SelectedIndex = 2;
                menu.ShowControls = false;
                menu.UseLargeCardLayout = false;
                menu.UseRunCompleteLayout = true;
                menu.LayoutVariant = VectorUiVariants.Results;
                world.AddComponent(entity, menu);
            }
        }

        /// <summary>Loadout screens: browse, open / launch, back.</summary>
        private static UIKeyHint[] LoadoutHints() =>
            new[] { new UIKeyHint(UIKeyHints.Gamepad ? "D-PAD" : UIKeyHints.Arrows, "BROWSE"), UIKeyHints.Confirm("OPEN"), UIKeyHints.Back() };

        private static UIKeyHint[] GridHints() =>
            new[] { new UIKeyHint(UIKeyHints.Gamepad ? "D-PAD" : UIKeyHints.Arrows, "BROWSE"), UIKeyHints.Confirm("SELECT"), UIKeyHints.Back() };
    }
}
