using System;
using ECS_Base.Mechanics.Input;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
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
using ECS_Base.Mechanics.VectorArena.Codex;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

using ECS_Base.Mechanics.Economy.Systems;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public partial class ArenaMetaSystem
    {
        private static string SavePath => ECS_Base.Mechanics.SaveLoad.SaveLocation.File("vector-arena-meta.json");
        public static bool OpenedSettingsFromPause = false;
        private static int _printerTab = 0;
        /// <summary>Unit Printer tab (0 weapons, 1 abilities, 2 attachments); playtest tours open a tab directly.</summary>
        internal static int PrinterTab { get => _printerTab; set { _printerTab = Math.Clamp(value, 0, 2); _printerFirstRow = 0; } }
        /// <summary>First visible card row on the Unit Printer (the grid scrolls once a tab has more than four rows).</summary>
        private static int _printerFirstRow = 0;
        private MouseState _previousMouse;
        private UIOpenInputGuard _inputGuard;
        /// <summary>Front end opened by gameplay (mission end / failed / game over): frames before it takes input (0.5 s).</summary>
        internal const int OpenGuardFrames = 30;
        /// <summary>A Story flow screen replaced another (debrief, cards, briefing, loadout): frames before it takes input.</summary>
        internal const int ChangeGuardFrames = 15;

        /// <summary>Screens of the Story's between-missions flow: a fresh press is needed on each, never one mashed for the last.</summary>
        private static bool GuardsScreenChange(int screen, bool isStory) =>
            screen == ArenaStorySystem.BriefingScreen || screen == ArenaStorySystem.FailedScreen || screen == ArenaStorySystem.DebriefScreen ||
            screen == ArenaStorySystem.CardScreen || (isStory && screen == 1);
        private KeyboardState _previousKeyboard;
        private readonly Action _requestExit;
        private readonly Action<bool> _setFullscreen;

        /// <param name="requestExit">Called when the player picks EXIT on the home menu (e.g. Game.Exit).</param>
        /// <param name="setFullscreen">Applies the Display setting (e.g. Game1.SetFullscreen).</param>
        public ArenaMetaSystem(Action requestExit = null, Action<bool> setFullscreen = null)
        {
            _requestExit = requestExit;
            _setFullscreen = setFullscreen;
        }

        public void Update(World world)
        {
            var mouse = InputDevices.Mouse();
            var keyboard = InputDevices.Keyboard();
            bool mouseClick = mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed;
            if (_ignoreNextLeftRelease && mouse.LeftButton == ButtonState.Released) { mouseClick = false; _ignoreNextLeftRelease = false; }
            var snapshot = new InputSnapshot(keyboard, mouse);
            // Menus may be drawn scaled (UI SCALE below 1.0): hit-test in menu layout pixels.
            var menuPointer = UIScaling.MenuPointer(new Point(mouse.X, mouse.Y));
            int wheelDelta = mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;
            bool isStory = ArenaStorySystem.IsInStoryRun(world);
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>().ToList()) // snapshot: launching a mission creates entities
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                if (!meta.Applied)
                {
                    Load(ref meta);
                    ArenaArcadeProgress.Prepare(meta); // module ranks / VOLTAGE (vector_arcade.json): owned modules are rank 1+
                    EnsureMenuHistory(ref meta);
                    ApplyToPlayer(world, meta);
                    ApplySettings(world, meta);
                    _setFullscreen?.Invoke(VectorSaveService.Settings.Fullscreen);
                    meta.Applied = true;
                    VectorCodex.Prepare(meta, StoryProgress.Save);
                    ArenaShipProgress.Prepare(StoryProgress.Save, StoryProgress.Campaign); // ships for missions cleared before ships existed
                    ArenaChallengeProgress.Prepare(meta); // Arcade challenges (vector_challenges.json): an old save keeps every weapon/ability
                    ArenaPacingProgress.Prepare(meta); // vr2 unlock pacing (vector_pacing.json): an old save keeps every enemy type
                    ArenaLeaderboards.Prepare(meta.BestScore); // local leaderboards (vector_leaderboards.json): old bests copied in once
                    ArenaAchievementProgress.Prepare(); // achievements (vector_achievements.json): what older saves prove, unlocked silently
                    StoryMedalRewards.ApplyEarned(); // medal rewards (vector_medals.json): the ship / route a medal total has reached
                }
                // vr3-flow: a front end that opened by itself (mission end, mission failed, game over) or a Story flow screen
                // (debrief, cards, briefing, loadout) takes no input for a moment, and a button held from play never clicks.
                bool pointerDown = mouse.LeftButton == ButtonState.Pressed;
                bool accepting = _inputGuard.Update(meta.HomeOpen, meta.FrontEndScreen, pointerDown, OpenGuardFrames,
                    GuardsScreenChange(meta.FrontEndScreen, isStory) ? ChangeGuardFrames : 0);
                mouseClick = _inputGuard.FilterClick(mouseClick, pointerDown);
                if (meta.FrontEndScreen != 1 && meta.FrontEndScreen != VoltageScreen) _runSetupOpen = false;
                if (meta.HomeOpen && meta.FrontEndScreen == 1 && !isStory) meta.MenuSelection = FollowLoadoutSelection(meta.MenuSelection);
                if (meta.HomeOpen)
                {
                    var cursor = world.GetComponent<UISelectionCursorComponent>(entity);
                    var command = world.GetComponent<UISelectionCommandComponent>(entity);
                    // A screen that opened by itself (Story FAILED / debrief) starts on its own default row: the cursor
                    // still held the loadout's LAUNCH row, so FAILED's first press picked LEAVE instead of RETRY.
                    if (_inputGuard.Changed) cursor.Index = meta.MenuSelection;
                    // While a Controls slot waits for a key, that key must not also navigate, confirm or go back.
                    bool capturing = false;
                    if (meta.FrontEndScreen == ControlsScreen) capturing = UpdateBindingCapture(snapshot);
                    else _captureSlot = -1;
                    if (capturing) { command = default; mouseClick = false; }
                    if (!accepting) { command = default; mouseClick = false; }
                    int selectionBefore = meta.MenuSelection;
                    if (meta.FrontEndScreen == RouteMapScreen && !capturing)
                    {
                        // Round 2 ROUTE MAP: its own input (nodes, act pages, list key); the generic menu code below is skipped.
                        UpdateRouteMap(world, ref meta, command, menuPointer, mouse.Position != _previousMouse.Position, mouseClick);
                        cursor.Index = 0; cursor.Count = 1;
                        world.AddComponent(entity, cursor);
                        goto MenusHandled;
                    }

                    if (meta.FrontEndScreen == 16)
                    {
                        // Tabs: the menu command's page keys (Q / E, Tab, Page Up / Down, LB / RB), as the prompt shows.
                        // It read raw Q / E / Tab only, so a controller's LB / RB did nothing.
                        bool tabPressed = command.PageNext;
                        bool tabBack = command.PagePrevious;
                        if (tabPressed) { _printerTab = (_printerTab + 1) % 3; meta.MenuSelection = 0; _printerFirstRow = 0; VectorAudioService.PlayUiSound(UiSound.Tab); }
                        if (tabBack) { _printerTab = (_printerTab + 2) % 3; meta.MenuSelection = 0; _printerFirstRow = 0; VectorAudioService.PlayUiSound(UiSound.Tab); }
                        // Wheel: one row of cards at a time (the grid follows the selection).
                        if (wheelDelta != 0 && meta.MenuSelection != 999)
                            meta.MenuSelection = Math.Clamp(meta.MenuSelection + (wheelDelta < 0 ? 3 : -3), 0, Math.Max(0, PrinterCount() - 1));
                    }

                    int itemCount = meta.FrontEndScreen == 0 ? HomeEntryCount :
                        meta.FrontEndScreen == 1 ? (isStory ? StoryLoadoutEntryCount : LoadoutModeEntry + 1) :
                        meta.FrontEndScreen == ShipScreen ? ArenaShips.Count :
                        meta.FrontEndScreen == ChallengeScreen ? ChallengeCount :
                        meta.FrontEndScreen == AchievementsScreen ? AchievementCount :
                        meta.FrontEndScreen == LeaderboardsScreen ? LeaderboardRowCount :
                        meta.FrontEndScreen == VoltageScreen ? VoltageEntryCount :
                        meta.FrontEndScreen == 11 ? StoryChoiceCount(world) :
                        meta.FrontEndScreen == 13 ? 2 :
                        meta.FrontEndScreen == 14 ? 1 :
                        meta.FrontEndScreen == MedalsScreen ? MedalRowCount() :
                        meta.FrontEndScreen == ArenaStorySystem.MissionSelectScreen ? MissionSelectCount() :
                        meta.FrontEndScreen == ArenaStorySystem.CardScreen ? 1 :
                        meta.FrontEndScreen == 15 ? 3 :
                        meta.FrontEndScreen == 16 ? PrinterCount() :
                        IsCodexScreen(meta.FrontEndScreen) ? CodexItemCount(meta.FrontEndScreen) :
                        meta.FrontEndScreen == 2 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length :
                        meta.FrontEndScreen == 3 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length :
                        meta.FrontEndScreen == SettingsScreen ? SettingsEntryCount :
                        meta.FrontEndScreen == ControlsScreen ? ControlsEntryCount :
                        ArenaMetaModules.Count;

                    cursor.Count = itemCount;
                    int pointerSelection = capturing ? -1 : FindPointerSelection(meta.FrontEndScreen, meta.MenuSelection, menuPointer, isStory, itemCount);
                    // The Codex scrolls: hovering selects only when the pointer moves (a resting cursor must not fight the keys).
                    bool hoverOnMove = IsCodexScreen(meta.FrontEndScreen) || meta.FrontEndScreen == ChallengeScreen || IsRecordsScreen(meta.FrontEndScreen) || meta.FrontEndScreen == SettingsScreen || meta.FrontEndScreen == MedalsScreen;
                    int hoverSelection = hoverOnMove && !mouseClick && mouse.Position == _previousMouse.Position ? -1 : pointerSelection;
                    if (hoverSelection >= 0 && hoverSelection != 999 && hoverSelection < 100)
                    {
                        meta.MenuSelection = hoverSelection;
                        cursor.Index = hoverSelection;
                    }
                    else if (hoverSelection == 999)
                    {
                        meta.MenuSelection = 999;
                    }
                    else
                    {
                        if (meta.MenuSelection == 999) meta.MenuSelection = 0;
                        meta.MenuSelection = meta.FrontEndScreen == 1 && !isStory ? NavigateArcadeLoadout(_runSetupOpen, meta.MenuSelection, command) :
                            meta.FrontEndScreen == 1 ? NavigateStoryLoadout(meta.MenuSelection, command) :
                            meta.FrontEndScreen == 4 || meta.FrontEndScreen == 5 ? NavigateModules(meta.FrontEndScreen == 4, meta.MenuSelection, command) :
                            IsCodexScreen(meta.FrontEndScreen) ? NavigateCodex(meta.FrontEndScreen, meta.MenuSelection, itemCount, command) :
                            IsGridScreen(meta.FrontEndScreen) ? UIGridNavigation.Move(meta.MenuSelection, itemCount, GridColumns(meta.FrontEndScreen), command) :
                            meta.FrontEndScreen == 15 ? Math.Clamp(command.Down ? meta.MenuSelection + 1 : command.Up ? meta.MenuSelection - 1 : meta.MenuSelection, 0, 2) :
                            meta.FrontEndScreen == 16 ? UIGridNavigation.Move(meta.MenuSelection, itemCount, 3, command) :
                            meta.FrontEndScreen == SettingsScreen ? NavigateSettings(meta.MenuSelection, command) :
                            meta.FrontEndScreen == ChallengeScreen || IsRecordsScreen(meta.FrontEndScreen) ? NavigateList(meta.MenuSelection, itemCount, command) :
                            meta.FrontEndScreen == MedalsScreen ? NavigateList(meta.MenuSelection, itemCount, command) :
                            meta.FrontEndScreen == ArenaStorySystem.MissionSelectScreen ? NavigateMissionSelect(meta.MenuSelection, itemCount, command) :
                            meta.FrontEndScreen == 11 ? NavigateList(meta.MenuSelection, itemCount, new UISelectionCommandComponent { Up = command.Left || command.Up, Down = command.Right || command.Down }) :
                            meta.FrontEndScreen == ControlsScreen ? UIGridNavigation.Move(meta.MenuSelection, itemCount, InputBindingMap.SlotsPerAction, command) :
                            cursor.Index;
                    }
                    if (meta.FrontEndScreen == 1 && !isStory) meta.MenuSelection = FollowLoadoutSelection(meta.MenuSelection);
                    bool confirm = command.Confirm || (mouseClick && pointerSelection >= 0);
                    bool back = command.Cancel;
                    // Round 1 UI sounds: the frame's most important request plays (a refused confirm plays LOCKED, not CONFIRM).
                    if (back) VectorAudioService.PlayUiSound(UiSound.Back);
                    else if (confirm) VectorAudioService.PlayUiSound(UiSound.Confirm);
                    else if (meta.MenuSelection != selectionBefore) VectorAudioService.PlayUiSound(UiSound.Move);
                    if (back)
                    {
                        if (meta.FrontEndScreen == 6 && OpenedSettingsFromPause)
                        {
                            OpenedSettingsFromPause = false;
                            PopMenuScreen(ref meta);
                            meta.HomeOpen = false;
                            ArenaPauseSystem.SetPaused(world, true);
                            world.AddComponent(entity, meta); // write back before skipping the rest: without it the run stayed under the home screen
                            continue;
                        }
                        if (meta.FrontEndScreen == ArenaStorySystem.MissionSelectScreen && BackFromMissionList(world, ref meta)) { }
                        else if (meta.FrontEndScreen == ArenaStorySystem.MissionSelectScreen)
                        {
                            ArenaStorySystem.ReturnToHome(world);
                            ResetMenuScreens(ref meta);
                        }
                        else if (meta.FrontEndScreen == 14 || meta.FrontEndScreen == ArenaStorySystem.CardScreen) StoryContinue(world, ref meta);
                        else if (meta.FrontEndScreen == 13) { ArenaStorySystem.LeaveMission(world); GoToMissionSelect(world, ref meta); }
                        else if (meta.FrontEndScreen == 1 && CloseRunSetup(ref meta, isStory)) { }
                        else if (meta.FrontEndScreen == ChallengeScreen) { PopMenuScreen(ref meta); if (meta.FrontEndScreen == 1) meta.MenuSelection = LoadoutChallengesEntry; }
                        else if (IsRecordsScreen(meta.FrontEndScreen)) { PopMenuScreen(ref meta); if (meta.FrontEndScreen == 0) meta.MenuSelection = HomeRecordsEntry; }
                        else if (meta.FrontEndScreen == ControlsScreen) { PopMenuScreen(ref meta); if (meta.FrontEndScreen == SettingsScreen) meta.MenuSelection = SetControls; }
                        else PopMenuScreen(ref meta);
                    }
                    else if (meta.FrontEndScreen == 0)
                    {
                        // else-if: an entry can change MenuSelection (STORY puts the cursor on a mission), which
                        // must not fall through into the next entry (it used to reach EXIT).
                        if (confirm && meta.MenuSelection == 0) PushMenuScreen(ref meta, 1);
                        else if (confirm && meta.MenuSelection == 1) { ArenaStorySystem.OpenStory(world); GoToMissionSelect(world, ref meta); }
                        else if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 7);
                        else if (confirm && meta.MenuSelection == 3) PushMenuScreen(ref meta, 6);
                        else if (confirm && meta.MenuSelection == 4) { VectorCodex.SaveIfDirty(); _requestExit?.Invoke(); }
                        else if (confirm && meta.MenuSelection == HomeRecordsEntry) PushMenuScreen(ref meta, AchievementsScreen);
                        else if (confirm && meta.MenuSelection == 5)
                        {
                            meta.HomeOpen = false;
                            foreach (var debugEntity in world.Query<ArenaDebugComponent, ArenaDebugSandboxComponent>())
                            {
                                var sandbox = world.GetComponent<ArenaDebugSandboxComponent>(debugEntity);
                                ArenaSandboxTools.Begin(world, ref sandbox);
                                sandbox.Active = true;
                                world.AddComponent(debugEntity, sandbox);
                                // The entity/projectile debug readout is a dev tool (F3), not part of the player's sandbox.
                            }
                        }
                    }
                    else
                    {
                        if (meta.FrontEndScreen == 1)
                        {
                            if (isStory)
                            {
                                if (confirm && meta.MenuSelection == 0) { meta.InventorySlot = 0; PushMenuScreen(ref meta, 2); }
                                if (confirm && meta.MenuSelection == 1) { meta.InventorySlot = 1; PushMenuScreen(ref meta, 2); }
                                if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 3);
                                if (confirm && meta.MenuSelection == 3) PushMenuScreen(ref meta, 15);
                                if (confirm && meta.MenuSelection == 4) PushMenuScreen(ref meta, 16);
                                if (confirm && meta.MenuSelection == LoadoutShipEntryStory) PushMenuScreen(ref meta, ShipScreen);
                                if (confirm && meta.MenuSelection == 5)
                                {
                                    ApplyToPlayer(world, meta);
                                    meta.HomeOpen = false;
                                    ArenaStorySystem.BeginCurrentMission(world);
                                }
                            }
                            else
                            {
                                // DAILY: the slots and ship show the day's fixed kit and cannot be changed.
                                bool panelWasOpen = _runSetupOpen;
                                if (HandleRunSetupConfirm(ref meta, confirm)) confirm = false;
                                bool kitLocked = DailyKitLocked() && (meta.MenuSelection <= 2 || meta.MenuSelection == LoadoutShipEntryArcade);
                                if (confirm && kitLocked) VectorAudioService.PlayUiSound(UiSound.Locked);
                                else if (confirm && meta.MenuSelection == 0) { meta.InventorySlot = 0; PushMenuScreen(ref meta, 2); }
                                else if (confirm && meta.MenuSelection == 1) { meta.InventorySlot = 1; PushMenuScreen(ref meta, 2); }
                                else if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 3);
                                else if (confirm && UILoadoutPart.ChipOf(meta.MenuSelection) >= 0)
                                {
                                    // A module chip opens the module inventory on that module.
                                    int module = LoadoutModuleAt(meta, meta.MenuSelection);
                                    PushMenuScreen(ref meta, 4);
                                    if (module >= 0) meta.MenuSelection = module;
                                }
                                else if (confirm && meta.MenuSelection == 8) PushMenuScreen(ref meta, 5);
                                else if (confirm && meta.MenuSelection == LoadoutShipEntryArcade) PushMenuScreen(ref meta, ShipScreen);
                                else if (confirm && meta.MenuSelection == LoadoutChallengesEntry) PushMenuScreen(ref meta, ChallengeScreen);
                                else if (confirm && meta.MenuSelection == 9) TryBeginArcadeRun(world, ref meta); // the selected MODE (refused while locked)
                                // The MODE part is a chip until the run setup panel opens.
                                bool modeIsStepper = panelWasOpen;
                                if (meta.MenuSelection == LoadoutModeEntry && selectionBefore == LoadoutModeEntry && modeIsStepper)
                                    UpdateLoadoutMode(command, confirm && !mouseClick, mouseClick && pointerSelection == LoadoutModeEntry ? menuPointer : (Point?)null);
                                if (meta.MenuSelection == LoadoutVoltageEntry && selectionBefore == LoadoutVoltageEntry)
                                    UpdateLoadoutVoltage(ref meta, command, confirm, mouseClick && pointerSelection == LoadoutVoltageEntry ? menuPointer : (Point?)null);
                            }
                        }
                        else if (meta.FrontEndScreen == 2)
                        {
                            if (confirm) VectorAudioService.PlayUiSound((TryEquip(world, ref meta, (ArenaLoadoutWeapon)meta.MenuSelection, isStory) ? UiSound.Equip : UiSound.Locked));
                        }
                        else if (meta.FrontEndScreen == 3)
                        {
                            if (confirm) VectorAudioService.PlayUiSound((TryEquip(world, ref meta, (ArenaLoadoutAbility)meta.MenuSelection, isStory) ? UiSound.Equip : UiSound.Locked));
                        }
                        else if (meta.FrontEndScreen == 4)
                        {
                            if (confirm && (meta.MenuSelection == 999 || pointerSelection == 999)) PopMenuScreen(ref meta);
                            else if (confirm) { ArenaMetaModules.ToggleEquipped(ref meta, meta.MenuSelection); ApplyToPlayer(world, meta); VectorAudioService.PlayUiSound(UiSound.Equip); }
                        }
                        else if (meta.FrontEndScreen == 5)
                        {
                            if (confirm && (meta.MenuSelection == 999 || pointerSelection == 999))
                            {
                                PopMenuScreen(ref meta);
                            }
                            else if (confirm) BuyModuleRank(ref meta, meta.MenuSelection);
                        }
                        else if (meta.FrontEndScreen == VoltageScreen)
                        {
                            UpdateVoltageScreen(ref meta, confirm, pointerSelection);
                        }
                        else if (meta.FrontEndScreen == ShipScreen)
                        {
                            if (!UpdateShipColors(ref meta, command)) UpdateShipScreen(ref meta, confirm, isStory); // Q / E: hull color
                        }
                        else if (meta.FrontEndScreen == MedalsScreen)
                        {
                            UpdateMedalsScreen(ref meta, command);
                        }
                        else if (IsRecordsScreen(meta.FrontEndScreen))
                        {
                            UpdateRecordsScreen(ref meta, command, mouseClick ? pointerSelection : -1);
                        }
                        else if (meta.FrontEndScreen == SettingsScreen)
                        {
                            // Music Volume is gone from the menu (there is no music); its saved field stays for old files.
                            UpdateSettingsScreen(world, ref meta, command, confirm, mouseClick && pointerSelection >= 0 ? menuPointer : (Point?)null);
                        }
                        else if (meta.FrontEndScreen == ControlsScreen)
                        {
                            if (!capturing) UpdateControlsScreen(ref meta, confirm, snapshot);
                        }
                        else if (IsCodexScreen(meta.FrontEndScreen))
                        {
                            UpdateCodexScreen(ref meta, command, confirm, pointerSelection, mouseClick, wheelDelta);
                        }
                        else if (meta.FrontEndScreen == 11 && confirm)
                        {
                            var briefed = ArenaStorySystem.CurrentMission(world);
                            if (briefed != null && briefed.HasRoutes) ArenaStorySystem.ChooseRoute(world, meta.MenuSelection);
                            PushMenuScreen(ref meta, 1);
                        }
                        else if (meta.FrontEndScreen == ArenaStorySystem.MissionSelectScreen)
                        {
                            if (UpdateMissionSelectMedals(ref meta, command)) { } // E / RB: MEDALS, Q / LB: EXPERT
                            else if (pointerSelection >= 100 && pointerSelection <= 101 && mouseClick) ChangeMissionPage(ref meta, pointerSelection == 100 ? -1 : 1);
                            else if (command.Left || command.Right) ChangeMissionPage(ref meta, command.Left ? -1 : 1);
                            else if (confirm) LaunchFromMissionSelect(world, ref meta);
                        }
                        else if (meta.FrontEndScreen == ArenaStorySystem.CardScreen && confirm) StoryContinue(world, ref meta);
                        else if (meta.FrontEndScreen == 13 && confirm)
                        {
                            if (meta.MenuSelection == 0)
                            {
                                meta.HomeOpen = false;
                                ArenaStorySystem.RetryCurrentMission(world);
                            }
                            else
                            {
                                ArenaStorySystem.LeaveMission(world);
                                GoToMissionSelect(world, ref meta);
                            }
                        }
                        else if (meta.FrontEndScreen == 14 && confirm) StoryContinue(world, ref meta);
                        else if (meta.FrontEndScreen == 15 && confirm)
                        {
                            if (meta.MenuSelection == 999 || pointerSelection == 999)
                            {
                                PopMenuScreen(ref meta);
                            }
                            else
                            {
                                foreach (var s in world.Query<ArenaStoryComponent>())
                                {
                                    var story = world.GetComponent<ArenaStoryComponent>(s);
                                    if (TryBuyStoryFirmware(ref story, meta.MenuSelection)) { VectorAudioService.PlayUiSound(UiSound.Purchase); world.AddComponent(s, story); }
                                    else VectorAudioService.PlayUiSound(UiSound.Error);
                                    ArenaStorySystem.PersistUpgrades(story);
                                    break;
                                }
                            }
                        }
                        else if (meta.FrontEndScreen == 16)
                        {
                            if (pointerSelection >= 100 && pointerSelection <= 102 && mouseClick)
                            {
                                _printerTab = pointerSelection - 100;
                                meta.MenuSelection = 0;
                                _printerFirstRow = 0;
                                VectorAudioService.PlayUiSound(UiSound.Tab);
                            }
                            else if (confirm)
                            {
                                if (meta.MenuSelection == 999 || pointerSelection == 999)
                                {
                                    PopMenuScreen(ref meta);
                                }
                                else
                                {
                                    foreach (var s in world.Query<ArenaStoryComponent>())
                                    {
                                        var story = world.GetComponent<ArenaStoryComponent>(s);
                                        if (_printerTab == 0)
                                        {
                                            var weapons = StoryPrinterWeapons;
                                            int sel = Math.Clamp(meta.MenuSelection, 0, weapons.Length - 1);
                                            bool unlocked = ModifierFlags.Has(story.UnlockedWeaponsMask, sel) || sel == 0;
                                            if (!unlocked && !StoryProgress.IsPrinterAvailable(StoryProgress.Save, StoryProgress.Campaign, weapons[sel])) VectorAudioService.PlayUiSound(UiSound.Locked);
                                            else if (!unlocked && ModifierFlags.TryPurchase(ref story.UnlockedWeaponsMask, ref story.SkillPoints, sel, StorySkillPointPrice))
                                            {
                                                VectorAudioService.PlayUiSound(UiSound.Purchase);
                                            }
                                            else if (unlocked)
                                            {
                                                meta.PrimaryWeapon = weapons[sel]; VectorAudioService.PlayUiSound(UiSound.Equip);
                                            }
                                            else VectorAudioService.PlayUiSound(UiSound.Error);
                                        }
                                        else if (_printerTab == 1)
                                        {
                                            var abilities = StoryPrinterAbilities;
                                            int sel = Math.Clamp(meta.MenuSelection, 0, abilities.Length - 1);
                                            bool unlocked = ModifierFlags.Has(story.UnlockedAbilitiesMask, sel) || sel == 0;
                                            if (!unlocked && !StoryProgress.IsPrinterAvailable(StoryProgress.Save, StoryProgress.Campaign, abilities[sel])) VectorAudioService.PlayUiSound(UiSound.Locked);
                                            else if (!unlocked && ModifierFlags.TryPurchase(ref story.UnlockedAbilitiesMask, ref story.SkillPoints, sel, StorySkillPointPrice))
                                            {
                                                VectorAudioService.PlayUiSound(UiSound.Purchase);
                                            }
                                            else if (unlocked)
                                            {
                                                meta.Ability = abilities[sel]; VectorAudioService.PlayUiSound(UiSound.Equip);
                                            }
                                            else VectorAudioService.PlayUiSound(UiSound.Error);
                                        }
                                        else if (_printerTab == 2)
                                        {
                                            int sel = Math.Clamp(meta.MenuSelection, 0, StoryAttachments.Count - 1);
                                            bool unlocked = ModifierFlags.Has(story.UnlockedAttachmentsMask, sel);
                                            if (!unlocked && ModifierFlags.TryPurchase(ref story.UnlockedAttachmentsMask, ref story.SkillPoints, sel, StorySkillPointPrice))
                                            {
                                                story.EquippedAttachment = sel + 1; VectorAudioService.PlayUiSound(UiSound.Purchase);
                                            }
                                            else if (unlocked)
                                            {
                                                story.EquippedAttachment = sel + 1; VectorAudioService.PlayUiSound(UiSound.Equip);
                                            }
                                            else VectorAudioService.PlayUiSound(UiSound.Error);
                                        }
                                        world.AddComponent(s, story);
                                        ArenaStorySystem.PersistUpgrades(story);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    cursor.Index = meta.MenuSelection;
                    cursor.Count = meta.FrontEndScreen == 0 ? HomeEntryCount :
                        meta.FrontEndScreen == 1 ? (isStory ? StoryLoadoutEntryCount : LoadoutModeEntry + 1) :
                        meta.FrontEndScreen == ShipScreen ? ArenaShips.Count :
                        meta.FrontEndScreen == ChallengeScreen ? ChallengeCount :
                        meta.FrontEndScreen == AchievementsScreen ? AchievementCount :
                        meta.FrontEndScreen == LeaderboardsScreen ? LeaderboardRowCount :
                        meta.FrontEndScreen == VoltageScreen ? VoltageEntryCount :
                        meta.FrontEndScreen == 11 ? StoryChoiceCount(world) :
                        meta.FrontEndScreen == 13 ? 2 :
                        meta.FrontEndScreen == 14 ? 1 :
                        meta.FrontEndScreen == MedalsScreen ? MedalRowCount() :
                        meta.FrontEndScreen == ArenaStorySystem.MissionSelectScreen ? MissionSelectCount() :
                        meta.FrontEndScreen == ArenaStorySystem.CardScreen ? 1 :
                        meta.FrontEndScreen == 15 ? 3 :
                        meta.FrontEndScreen == 16 ? PrinterCount() :
                        IsCodexScreen(meta.FrontEndScreen) ? CodexItemCount(meta.FrontEndScreen) :
                        meta.FrontEndScreen == 2 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length :
                        meta.FrontEndScreen == 3 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length :
                        meta.FrontEndScreen == SettingsScreen ? SettingsEntryCount :
                        meta.FrontEndScreen == ControlsScreen ? ControlsEntryCount :
                        ArenaMetaModules.Count;
                    world.AddComponent(entity, cursor);
                }
                MenusHandled:
                // The sandbox never pays: a run that used it is unranked to the end (its game over used to pay CORE and set BEST).
                if (ArenaSandboxTools.IsActive(world)) ArenaVoltageRun.MarkUnranked(world);
                SettleFinishedRun(world, ref meta);
                UpdateCodexPersistence(meta);
                world.AddComponent(entity, meta);
                world.AddComponent(entity, StackFromMeta(meta));
                var screen = world.GetComponent<UIScreenComponent>(entity);
                screen.Visible = meta.HomeOpen;
                world.AddComponent(entity, screen);
            }
            SyncMenuViews(world, isStory);
            _syncedViewState = ViewState(world);
            _previousMouse = mouse;
            _previousKeyboard = keyboard;
            _previousSnapshot = snapshot;
        }

        /// <summary>Arcade game over: pay CORE / settle VOLTAGE once (meta.RunRewarded), and save.</summary>
        private static void SettleFinishedRun(World world, ref ArenaMetaProgressionComponent meta)
        {
            if (!ArenaRunSystem.IsGameOver(world) || ArenaStorySystem.IsInStoryRun(world) || meta.RunRewarded) return;
            if (ArenaVoltageRun.SettleRun(world, ref meta, ArenaFinale.ApplyToReward(world, CalculateRunReward(world)))) // vr2-finale: loop CORE multiplier + completion CORE
            {
                Save(meta);
                ArenaArcadeProgress.Persist();
                RecordLeaderboard(world);
            }
        }

        private static void SyncMenuViews(World world, bool isStory)
        {
            SyncHearts(world);
            SyncHomeText(world);
            SyncLoadoutMenu(world, isStory);
            SyncInventoryMenu(world);
            SyncStoryMenu(world);
            SyncMainMenu(world);
            SyncCodexView(world);
            SyncEndRunText(world);
            SyncEndRunMenu(world);
        }

        /// <summary>What decides which front-end view is up: when it differs from the last sync, the menus are stale.</summary>
        private static (bool home, int screen, int selection, bool gameOver, bool story) ViewState(World world)
        {
            ArenaMetaProgressionComponent meta = default;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(entity); break; }
            return (meta.HomeOpen, meta.FrontEndScreen, meta.MenuSelection, ArenaJuice.GameOverScreen(world), ArenaStorySystem.IsInStoryRun(world));
        }

        private (bool home, int screen, int selection, bool gameOver, bool story) _syncedViewState;

        /// <summary>
        /// Late pass (<see cref="ArenaViewSyncSystem"/>, end of the update): systems after this one open screens too (Arcade
        /// game over in ArenaCombatSystem, Story FAILED / debrief in ArenaStorySystem). Their backdrop and hidden HUD read the
        /// raw state in the same frame's Draw, so without this the menu came one frame late: a dark, empty frame.
        /// </summary>
        internal void SyncViewsIfChanged(World world)
        {
            var state = ViewState(world);
            if (state == _syncedViewState) return;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent, UIScreenComponent>().ToList())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                // The results card shows the CORE paid: pay it now, not next frame (+0 CORE flashed to +3 for a frame).
                SettleFinishedRun(world, ref meta);
                world.AddComponent(entity, meta);
                world.AddComponent(entity, StackFromMeta(meta));
                var screen = world.GetComponent<UIScreenComponent>(entity);
                screen.Visible = meta.HomeOpen;
                world.AddComponent(entity, screen);
            }
            SyncMenuViews(world, state.story);
            _syncedViewState = state;
        }

        public static bool IsHomeOpen(World world)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>()) return world.GetComponent<ArenaMetaProgressionComponent>(entity).HomeOpen;
            return false;
        }

        private static Entity FindRunEntity(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>()) return entity;
            return null;
        }

        private static int GetPeakStyle(World world)
        {
            foreach (var entity in world.Query<ArenaStyleChainComponent>()) return world.GetComponent<ArenaStyleChainComponent>(entity).Peak;
            return 0;
        }

    }
}
