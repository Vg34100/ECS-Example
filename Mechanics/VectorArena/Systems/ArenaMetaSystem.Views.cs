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
        private static void SyncLoadoutMenu(World world, bool isStory)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaHomeMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && meta.FrontEndScreen == 1;
                isStory = ArenaStorySystem.IsInStoryRun(world);
                menu.Title = isStory ? "STORY LOADOUT // SELECT EQUIPMENT" : $"ARCADE LOADOUT // META CORE {meta.Currency}";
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
                    menu.Entries = new[] { meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString(), "FIRMWARE UPDATER", "UNIT PRINTER", "LAUNCH MISSION" };
                    menu.Details = new[] { "Choose primary weapon.", "Choose secondary weapon.", "Choose ability.", "Upgrade Hull, Primary Weapon, and Ability units.", "Fabricate weapon, ability, and attachment modules.", "Deploy into the authored sector mission." };
                    menu.EntryPreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability), UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.None };
                    menu.EntryPreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability), new Color(126, 225, 246), new Color(255, 214, 114), Color.White };
                }
                else
                {
                    menu.Entries = new[] { meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString(), MetaLabel(meta, 0, "FIRE CIRCUIT"), MetaLabel(meta, 1, "HULL PLATING"), MetaLabel(meta, 2, "BOMB CELL"), MetaLabel(meta, 3, "RAY CAPACITOR"), MetaLabel(meta, 4, "DASH CORE"), "SHOP", "BEGIN ENDLESS RUN", meta.HardMode ? "HARD MODE: ON" : "HARD MODE: OFF" };
                    menu.Details = new[] { "Choose primary weapon.", "Choose secondary weapon.", "Choose ability.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Spend Meta Core on permanent upgrades.", "Launch this endless run.", "Hard bosses, 50% bigger waves, score x1.5." };
                    menu.EntryPreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability), UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.None, UIPreviewShape.None, UIPreviewShape.None };
                    menu.EntryPreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability), new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213), Color.White, Color.White, new Color(255, 96, 92) };
                }
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = true;
                world.AddComponent(entity, menu);
            }
        }

        /// <summary>Grid screens: inventories, shop, settings, codex, story debrief/firmware/printer.</summary>
        private static void SyncInventoryMenu(World world)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaInventoryMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                menu.Visible = meta.HomeOpen && ((meta.FrontEndScreen >= 2 && meta.FrontEndScreen <= 10) || (meta.FrontEndScreen >= 14 && meta.FrontEndScreen <= 16));
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = false;
                menu.UseShopLayout = false;
                menu.UseResultsLayout = false;
                menu.UseFirmwareLayout = false;
                menu.UsePrinterLayout = false;
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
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
                }
                else if (meta.FrontEndScreen == 4)
                {
                    menu.Title = "META INVENTORY";
                    menu.Entries = MetaNames(meta, true);
                    menu.Details = MetaDescriptions();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = MetaShapes();
                    menu.EntryPreviewColors = MetaColors();
                }
                else if (meta.FrontEndScreen == 5)
                {
                    menu.ScrollOffset = _shopScrollOffset;
                    menu.Title = $"META CORE {meta.Currency}";
                    menu.Entries = MetaNames(meta, false);
                    menu.Details = MetaDescriptions();
                    menu.GridColumns = 0;
                    menu.UseShopLayout = true;
                    menu.EntryPreviewShapes = MetaShapes();
                    menu.EntryPreviewColors = MetaColors();
                    menu.EntryCosts = Enumerable.Range(0, Enum.GetValues(typeof(ArenaMetaUpgrade)).Length).Select(i => 8 + i * 4).ToArray();
                    menu.EntryCurrentRanks = Enumerable.Range(0, Enum.GetValues(typeof(ArenaMetaUpgrade)).Length).Select(i => (meta.UnlockedMetaMask & (1 << i)) != 0 ? 1 : 0).ToArray();
                    menu.EntryMaxRanks = Enumerable.Repeat(1, Enum.GetValues(typeof(ArenaMetaUpgrade)).Length).ToArray();
                    menu.SideTitle = "CURRENT LOADOUT";
                    menu.SideDetails = $"CORE  {meta.Currency}\n\nSELECT A MODULE TO PURCHASE";
                    menu.SidePreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability) };
                    menu.SidePreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability) };
                }
                else if (meta.FrontEndScreen == 6)
                {
                    menu.Title = "SETTINGS";
                    var settings = VectorSaveService.Settings;
                    menu.Entries = new[]
                    {
                        $"POST PROCESS // {(meta.FiltersEnabled ? "ON" : "OFF")}",
                        $"REDUCED FLASHING // {(meta.ReducedFlashing ? "ON" : "OFF")}",
                        $"UI SCALE // {meta.UiScale:0.0}x",
                        $"MASTER VOLUME // {(settings.Muted ? "MUTED" : $"{(int)Math.Round(settings.MasterVolume * 100)}%")}",
                        $"SFX VOLUME // {(int)Math.Round(settings.SfxVolume * 100)}%",
                        $"MUSIC VOLUME // {(int)Math.Round(settings.MusicVolume * 100)}%",
                        $"MUTE AUDIO // {(settings.Muted ? "ON" : "OFF")}"
                    };
                    menu.Details = new[]
                    {
                        "Toggle VECTOR's vignette and chromatic presentation filter.",
                        "Reduce high-intensity flashes and camera feedback.",
                        "Cycle the menu and HUD scale.",
                        "Adjust overall master audio output level.",
                        "Adjust procedural weapon and impact sound effects volume.",
                        "Adjust background synth ambience and drone volume.",
                        "Mute or unmute all sound playback."
                    };
                    menu.GridColumns = 0;
                }
                else if (meta.FrontEndScreen == 7)
                {
                    menu.Title = "CODEX";
                    menu.Entries = new[] { "ENEMIES", "WEAPONS", "ABILITIES" };
                    menu.Details = new[] { "Encountered combat profiles and boss records.", "Unlocked weapon forms and firing behavior.", "Unlocked ability modules and their effects." };
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Hexagon };
                    menu.EntryPreviewColors = new[] { new Color(241, 102, 115), new Color(146, 218, 246), new Color(178, 121, 235) };
                }
                else if (meta.FrontEndScreen == 8)
                {
                    menu.Title = "CODEX // ENEMIES";
                    menu.Entries = Enum.GetValues(typeof(ArenaEnemyRole)).Cast<ArenaEnemyRole>().Select(role => role.ToString().ToUpper()).ToArray();
                    menu.Details = new[] { "Pursues the player.", "Keeps pressure with direct fire.", "Slow, durable close-range threat.", "Fast pursuit unit.", "Fast long-range attacker.", "Breaks into smaller threats.", "Fires broad patterns while moving.", "Stationary accurate gun platform.", "Telegraphs and leaps toward the player.", "Arms before detonating in close range.", "Stationary crossfire hazard.", "Shadows one enemy and makes it immune until the Shielder dies.", "Maintains a dangerous line hazard.", "Circles the player while pursuing.", "Trails a group; enemies inside its field take half damage.", "Ricochets when player shots knock it back.", "Edge pairs joined by a beam; kill either end to break it." };
                    menu.GridColumns = 4;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Octagon, UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Circle, UIPreviewShape.Diamond, UIPreviewShape.Diamond, UIPreviewShape.Circle, UIPreviewShape.Circle, UIPreviewShape.Plus, UIPreviewShape.Pentagon, UIPreviewShape.Hexagon, UIPreviewShape.Pentagon, UIPreviewShape.Pentagon, UIPreviewShape.RoundedSquare, UIPreviewShape.Diamond };
                    menu.EntryPreviewColors = new[] { new Color(241, 102, 115), new Color(226, 104, 183), new Color(165, 105, 68), new Color(255, 142, 90), new Color(237, 96, 105), new Color(177, 116, 225), new Color(96, 210, 201), new Color(239, 208, 74), new Color(255, 104, 65), new Color(62, 105, 202), new Color(183, 54, 151), new Color(82, 163, 239), new Color(177, 100, 232), new Color(100, 212, 181), new Color(98, 191, 126), new Color(190, 194, 207), new Color(78, 74, 96) };
                }
                else if (meta.FrontEndScreen == 9)
                {
                    menu.Title = "CODEX // WEAPONS";
                    menu.Entries = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Name).ToArray();
                    menu.Details = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Color).ToArray();
                }
                else if (meta.FrontEndScreen == 10)
                {
                    menu.Title = "CODEX // ABILITIES";
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().Select(ability => ArenaLoadouts.Ability(ability).Name).ToArray();
                    menu.Entries = abilities;
                    menu.Details = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().Select(ability => ArenaLoadouts.Ability(ability).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Hexagon, UIPreviewShape.Circle, UIPreviewShape.Triangle, UIPreviewShape.Triangle, UIPreviewShape.Diamond };
                    menu.EntryPreviewColors = new[] { new Color(255, 142, 97), new Color(135, 218, 255), new Color(113, 169, 255), new Color(178, 121, 235), new Color(247, 230, 183), new Color(255, 173, 83), new Color(126, 229, 246) };
                }
                else if (meta.FrontEndScreen == 14)
                {
                    menu.UseResultsLayout = true;
                    menu.Title = "MISSION COMPLETE";
                    foreach (var s in world.Query<ArenaStoryComponent>())
                    {
                        var story = world.GetComponent<ArenaStoryComponent>(s);
                        string[] names = { "SIGNAL WAKE", "DEBRIS RUN", "RELAY SIEGE", "THE FORK", "THE WATCHER" };
                        int completed = Math.Clamp(story.LastCompletedMission, 0, names.Length - 1);
                        menu.MissionDebriefName = $"MISSION {completed + 1:00} // {names[completed]}";
                        menu.MissionDebriefTime = story.LastMissionTime;
                        menu.MissionDebriefKills = story.LastMissionKills;
                        menu.MissionDebriefShips = story.LastMissionShipsLeft;
                        menu.MissionDebriefSP = story.LastMissionEarnedSP;
                        break;
                    }
                    menu.Entries = new[] { "CONTINUE TO LOADOUT" };
                    menu.Details = new[] { "Proceed to loadout and allocate upgrade points." };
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
                    menu.Entries = new[] { "SHIP HULL", "PRIMARY WEAPON", "ABILITY UNIT" };
                    menu.Details = new[] { "Increase max hull and thrust speed.", "Increase primary weapon damage and fire rate.", "Reduce ability cooldown and increase burst potency." };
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
                        menu.Entries = weapons.Select(w => ArenaLoadouts.Weapon(w).Name).ToArray();
                        menu.Details = weapons.Select(w => ArenaLoadouts.Weapon(w).Description).ToArray();
                        menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                        menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                        menu.EntryCurrentRanks = weapons.Select((w, idx) => (story.UnlockedWeaponsMask & (1 << idx)) != 0 || idx == 0 ? 1 : 0).ToArray();
                    }
                    else if (_printerTab == 1)
                    {
                        var abilities = StoryPrinterAbilities;
                        menu.Entries = abilities.Select(a => ArenaLoadouts.Ability(a).Name).ToArray();
                        menu.Details = abilities.Select(a => ArenaLoadouts.Ability(a).Description).ToArray();
                        menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                        menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                        menu.EntryCurrentRanks = abilities.Select((a, idx) => (story.UnlockedAbilitiesMask & (1 << idx)) != 0 || idx == 0 ? 1 : 0).ToArray();
                    }
                    else
                    {
                        string[] attNames = { "KINETIC THRUSTER", "SHIELD BUFFER", "MAGNET LENS", "REFLECTIVE COIL" };
                        string[] attDetails = { "Boost base thrust speed by +25.", "Shorten dash recharge cooldown by 30%.", "Double energy and matter pickup attraction radius.", "Pulse an electric disruption field on dash." };
                        menu.Entries = attNames;
                        menu.Details = attDetails;
                        menu.EntryPreviewShapes = new[] { UIPreviewShape.Triangle, UIPreviewShape.Hexagon, UIPreviewShape.Circle, UIPreviewShape.Diamond };
                        menu.EntryPreviewColors = new[] { new Color(130, 220, 255), new Color(115, 170, 255), new Color(255, 215, 115), new Color(180, 120, 240) };
                        menu.EntryCurrentRanks = attNames.Select((a, idx) => (story.UnlockedAttachmentsMask & (1 << idx)) != 0 ? 1 : 0).ToArray();
                    }
                }
                world.AddComponent(entity, menu);
            }
        }

        /// <summary>Story briefing, epilogue and failure cards.</summary>
        private static void SyncStoryMenu(World world)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaStoryMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                int mission = 0;
                bool rescueRoute = false;
                foreach (var story in world.Query<ArenaStoryComponent>()) { var state = world.GetComponent<ArenaStoryComponent>(story); mission = state.Mission; rescueRoute = state.RouteChoice; break; }
                string[] names = { "SIGNAL WAKE", "DEBRIS RUN", "RELAY SIEGE", "THE FORK", "THE WATCHER" };
                string[] descriptions =
                {
                    "A dead relay is calling from inside the quiet grid. Clear the first responders and bring its signal online.",
                    "The route collapses behind you. Keep moving through the debris corridor until the drive stabilizes.",
                    "A relay core is exposed. Hold the field while hostile formations test its defenses.",
                    "Two vectors open ahead: assault the source or protect the rescue route. Your choice shapes the final approach.",
                    "The Watcher has found the signal. Break its lock and finish the first transmission."
                };
                mission = Math.Clamp(mission, 0, names.Length - 1);
                bool epilogue = meta.FrontEndScreen == 12;
                bool failed = meta.FrontEndScreen == 13;
                menu.Visible = meta.HomeOpen && (meta.FrontEndScreen == 11 || epilogue || failed);
                menu.Title = failed ? "TRANSMISSION LOST" : epilogue ? "TRANSMISSION COMPLETE" : $"MISSION {mission + 1:00} // {names[mission]}";
                menu.Entries = failed ? new[] { "RETRY MISSION", "ABANDON PILOT" } : epilogue ? new[] { "RETURN TO HOME" } : mission == 3 ? new[] { "ASSAULT VECTOR", "RESCUE VECTOR" } : new[] { "LAUNCH MISSION" };
                menu.Details = failed ? new[] { "The signal collapsed, but the relay still has your last position. Re-enter this mission with your kit.", "Leave this transmission and return to VECTOR's main menu." } : epilogue ? new[] { rescueRoute ? "The rescue vector held. The first relay has answered.\nNOVA: You kept more than a signal alive today.\nTRANSMISSION 02 INCOMING." : "The assault vector broke the lock. The first relay has answered.\nNOVA: The quiet grid knows your vector now.\nTRANSMISSION 02 INCOMING." } : mission == 3
                    ? new[] { "Fast, hostile route: Chargers and Sprayers. Reach the Watcher sooner.", "Longer protective route: Warders and Shielders. The signal survives with you." }
                    : mission == 4 ? new[] { rescueRoute ? "Rescue vector: a reinforced Watcher lock. Hold your ground and restore the signal." : "Assault vector: a lighter but faster Watcher. Read its dash and finish the break." } : new[] { descriptions[mission] };
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.UseStoryLayout = true;
                menu.EntryCurrentRanks = new[] { mission };
                world.AddComponent(entity, menu);
            }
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
                menu.Entries = new[] { "ARCADE MODE", "STORY MODE // PILOT", "CODEX", "SETTINGS", "EXIT", "SANDBOX" };
                menu.Details = new[] { "Build a loadout and begin an endless run.", "", "Discover enemies, weapons, abilities, and upgrades.", "", "", "Open the card-grid sandbox to spawn and test every enemy or boss." };
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.UseHomeLayout = true;
                foreach (var notice in SafeSaveFile.TakeNotices()) _saveNotice = string.IsNullOrEmpty(_saveNotice) ? notice : _saveNotice + " " + notice;
                menu.Footnote = _saveNotice;
                world.AddComponent(entity, menu);
            }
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
                menu.Title = "GAME OVER";
                menu.Footnote = ArenaHardMode.IsActive(world) ? $"ENDLESS ARCADE // HARD MODE (SCORE x{ArenaHardMode.ScoreMultiplier:0.0}) // RESULTS" : null;
                menu.Entries = new[] { run.Score.ToString("N0"), $"WAVE {run.Wave:00}", $"{run.Kills} KILLS", $"{run.ElapsedTime / 60f:00}:{run.ElapsedTime % 60f:00}", $"PEAK x{GetPeakStyle(world)}", $"+{meta.LastRunReward} CORE", "NEW RUN", "MAIN MENU" };
                menu.Details = new[] { run.IsNewHighScore ? "NEW HIGH SCORE!" : $"BEST {meta.BestScore:N0}", "WAVE REACHED", "HOSTILES CLEARED", "RUN TIME", "BEST STREAK", $"TOTAL CORE {meta.Currency}", "R / START", "ESC / M" };
                Entity runEntity = FindRunEntity(world);
                if (runEntity != null && world.TryGetComponent<ArenaDefeatRecordComponent>(runEntity, out var defeat))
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
                world.AddComponent(entity, menu);
            }
        }
    }
}
