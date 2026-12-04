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
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public partial class ArenaMetaSystem
    {
        private static string SavePath => ECS_Base.Mechanics.SaveLoad.SaveLocation.File("vector-arena-meta.json");
        private static int _storyRouteChoice = 0;
        public static bool OpenedSettingsFromPause = false;
        private static int _shopScrollOffset = 0;
        private static int _printerTab = 0;
        private MouseState _previousMouse;
        private KeyboardState _previousKeyboard;
        private readonly Action _requestExit;

        /// <param name="requestExit">Called when the player picks EXIT on the home menu (e.g. Game.Exit).</param>
        public ArenaMetaSystem(Action requestExit = null)
        {
            _requestExit = requestExit;
        }

        public void Update(World world)
        {
            var mouse = InputDevices.Mouse();
            var keyboard = InputDevices.Keyboard();
            bool mouseClick = mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed;
            int wheelDelta = mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue;
            bool isStory = ArenaStorySystem.IsInStoryRun(world);
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                if (!meta.Applied)
                {
                    Load(ref meta);
                    EnsureMenuHistory(ref meta);
                    ApplyToPlayer(world, meta);
                    meta.Applied = true;
                }
                if (meta.HomeOpen)
                {
                    var cursor = world.GetComponent<UISelectionCursorComponent>(entity);
                    var command = world.GetComponent<UISelectionCommandComponent>(entity);

                    if (meta.FrontEndScreen == 5)
                    {
                        int maxScroll = Math.Max(0, Enum.GetValues(typeof(ArenaMetaUpgrade)).Length - 5);
                        if (wheelDelta < 0) _shopScrollOffset = Math.Min(maxScroll, _shopScrollOffset + 1);
                        else if (wheelDelta > 0) _shopScrollOffset = Math.Max(0, _shopScrollOffset - 1);
                    }
                    if (meta.FrontEndScreen == 16)
                    {
                        bool tabPressed = (keyboard.IsKeyDown(Keys.Tab) && _previousKeyboard.IsKeyUp(Keys.Tab)) ||
                                          (keyboard.IsKeyDown(Keys.E) && _previousKeyboard.IsKeyUp(Keys.E));
                        bool tabBack = (keyboard.IsKeyDown(Keys.Q) && _previousKeyboard.IsKeyUp(Keys.Q));
                        if (tabPressed) { _printerTab = (_printerTab + 1) % 3; meta.MenuSelection = 0; VectorAudioService.PlayUi(); }
                        if (tabBack) { _printerTab = (_printerTab + 2) % 3; meta.MenuSelection = 0; VectorAudioService.PlayUi(); }
                    }

                    int itemCount = meta.FrontEndScreen == 0 ? 6 :
                        meta.FrontEndScreen == 1 ? (isStory ? 6 : 11) :
                        meta.FrontEndScreen == 11 ? StoryChoiceCount(world) :
                        meta.FrontEndScreen == 12 ? 1 :
                        meta.FrontEndScreen == 13 ? 2 :
                        meta.FrontEndScreen == 14 ? 1 :
                        meta.FrontEndScreen == 15 ? 3 :
                        meta.FrontEndScreen == 16 ? (_printerTab == 2 ? 4 : 5) :
                        meta.FrontEndScreen == 2 || meta.FrontEndScreen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length :
                        meta.FrontEndScreen == 3 || meta.FrontEndScreen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length :
                        meta.FrontEndScreen == 6 ? 7 :
                        meta.FrontEndScreen == 7 ? 3 :
                        meta.FrontEndScreen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length :
                        Enum.GetValues(typeof(ArenaMetaUpgrade)).Length;

                    cursor.Count = itemCount;
                    int pointerSelection = FindPointerSelection(meta.FrontEndScreen, meta.MenuSelection, new Point(mouse.X, mouse.Y), isStory);
                    if (pointerSelection >= 0 && pointerSelection != 999 && pointerSelection < 100)
                    {
                        meta.MenuSelection = pointerSelection;
                        cursor.Index = pointerSelection;
                    }
                    else if (pointerSelection == 999)
                    {
                        meta.MenuSelection = 999;
                    }
                    else
                    {
                        if (meta.MenuSelection == 999) meta.MenuSelection = 0;
                        meta.MenuSelection = meta.FrontEndScreen == 1 ? NavigateLoadout(meta.MenuSelection, command, isStory) :
                            IsGridScreen(meta.FrontEndScreen) ? UIGridNavigation.Move(meta.MenuSelection, itemCount, GridColumns(meta.FrontEndScreen), command) :
                            meta.FrontEndScreen == 15 ? Math.Clamp(command.Down ? meta.MenuSelection + 1 : command.Up ? meta.MenuSelection - 1 : meta.MenuSelection, 0, 2) :
                            meta.FrontEndScreen == 16 ? UIGridNavigation.Move(meta.MenuSelection, itemCount, 3, command) :
                            cursor.Index;
                    }
                    bool confirm = command.Confirm || (mouseClick && pointerSelection >= 0);
                    bool back = command.Cancel;
                    if (confirm || back)
                    {
                        VectorAudioService.PlayUi();
                    }
                    if (back)
                    {
                        if (meta.FrontEndScreen == 6 && OpenedSettingsFromPause)
                        {
                            OpenedSettingsFromPause = false;
                            PopMenuScreen(ref meta);
                            meta.HomeOpen = false;
                            ArenaPauseSystem.SetPaused(true);
                            continue;
                        }
                        if (meta.FrontEndScreen == 11) ArenaStorySystem.ReturnToHome(world);
                        if (meta.FrontEndScreen == 1 && isStory) ArenaStorySystem.ReturnToHome(world);
                        if (meta.FrontEndScreen == 14) ArenaStorySystem.ReturnToHome(world);
                        PopMenuScreen(ref meta);
                    }
                    else if (meta.FrontEndScreen == 0)
                    {
                        if (confirm && meta.MenuSelection == 0) PushMenuScreen(ref meta, 1);
                        if (confirm && meta.MenuSelection == 1) { ArenaStorySystem.OpenPilot(world); PushMenuScreen(ref meta, 11); }
                        if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 7);
                        if (confirm && meta.MenuSelection == 3) PushMenuScreen(ref meta, 6);
                        if (confirm && meta.MenuSelection == 4) _requestExit?.Invoke();
                        if (confirm && meta.MenuSelection == 5)
                        {
                            meta.HomeOpen = false;
                            foreach (var debugEntity in world.Query<ArenaDebugComponent, ArenaDebugSandboxComponent>())
                            {
                                var sandbox = world.GetComponent<ArenaDebugSandboxComponent>(debugEntity);
                                sandbox.Active = true;
                                world.AddComponent(debugEntity, sandbox);
                                var debug = world.GetComponent<ArenaDebugComponent>(debugEntity); debug.Enabled = true; world.AddComponent(debugEntity, debug);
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
                                if (confirm && meta.MenuSelection == 5)
                                {
                                    ApplyToPlayer(world, meta);
                                    meta.HomeOpen = false;
                                    ArenaStorySystem.BeginCurrentMission(world, _storyRouteChoice);
                                }
                            }
                            else
                            {
                                if (confirm && meta.MenuSelection == 0) { meta.InventorySlot = 0; PushMenuScreen(ref meta, 2); }
                                if (confirm && meta.MenuSelection == 1) { meta.InventorySlot = 1; PushMenuScreen(ref meta, 2); }
                                if (confirm && meta.MenuSelection == 2) PushMenuScreen(ref meta, 3);
                                if (confirm && meta.MenuSelection >= 3 && meta.MenuSelection <= 7) PushMenuScreen(ref meta, 4);
                                if (confirm && meta.MenuSelection == 8) PushMenuScreen(ref meta, 5);
                                if (confirm && meta.MenuSelection == 9)
                                {
                                    ApplyToPlayer(world, meta);
                                    meta.HomeOpen = false;
                                }
                                if (confirm && meta.MenuSelection == 10) { meta.HardMode = !meta.HardMode; Save(meta); }
                            }
                        }
                        else if (meta.FrontEndScreen == 2)
                        {
                            var picked = (ArenaLoadoutWeapon)meta.MenuSelection;
                            if (confirm && isStory && TryGetStory(world, out var lockStory) && !IsStoryUnlocked(lockStory, picked)) VectorAudioService.PlayWarning();
                            else if (confirm) { if (meta.InventorySlot == 0) meta.PrimaryWeapon = picked; else meta.SecondaryWeapon = picked; ApplyToPlayer(world, meta); PopMenuScreen(ref meta); }
                        }
                        else if (meta.FrontEndScreen == 3)
                        {
                            var picked = (ArenaLoadoutAbility)meta.MenuSelection;
                            if (confirm && isStory && TryGetStory(world, out var lockStory) && !IsStoryUnlocked(lockStory, picked)) VectorAudioService.PlayWarning();
                            else if (confirm) { meta.Ability = picked; ApplyToPlayer(world, meta); PopMenuScreen(ref meta); }
                        }
                        else if (meta.FrontEndScreen == 4)
                        {
                            if (confirm && (meta.UnlockedMetaMask & (1 << meta.MenuSelection)) != 0) meta.EquippedMetaMask ^= 1 << meta.MenuSelection;
                            if (confirm) ApplyToPlayer(world, meta);
                        }
                        else if (meta.FrontEndScreen == 5)
                        {
                            if (confirm && (meta.MenuSelection == 999 || pointerSelection == 999))
                            {
                                PopMenuScreen(ref meta);
                            }
                            else
                            {
                                int price = 8 + meta.MenuSelection * 4;
                                if (confirm && (meta.UnlockedMetaMask & (1 << meta.MenuSelection)) == 0 && meta.Currency >= price)
                                { meta.Currency -= price; meta.UnlockedMetaMask |= 1 << meta.MenuSelection; Save(meta); }
                            }
                        }
                        else if (meta.FrontEndScreen == 6 && confirm)
                        {
                            var settings = VectorSaveService.Settings;
                            if (meta.MenuSelection == 0)
                            {
                                meta.FiltersEnabled = !meta.FiltersEnabled;
                                settings.FiltersEnabled = meta.FiltersEnabled;
                            }
                            else if (meta.MenuSelection == 1)
                            {
                                meta.ReducedFlashing = !meta.ReducedFlashing;
                                settings.ReducedFlashing = meta.ReducedFlashing;
                            }
                            else if (meta.MenuSelection == 2)
                            {
                                meta.UiScale = meta.UiScale >= 1.25f ? .9f : meta.UiScale + .1f;
                                settings.UiScale = meta.UiScale;
                            }
                            else if (meta.MenuSelection == 3)
                            {
                                settings.MasterVolume = settings.MasterVolume >= 1.0f ? 0.0f : MathF.Round(settings.MasterVolume + 0.1f, 1);
                                VectorAudioService.MasterVolume = settings.MasterVolume;
                            }
                            else if (meta.MenuSelection == 4)
                            {
                                settings.SfxVolume = settings.SfxVolume >= 1.0f ? 0.0f : MathF.Round(settings.SfxVolume + 0.1f, 1);
                                VectorAudioService.SfxVolume = settings.SfxVolume;
                            }
                            else if (meta.MenuSelection == 5)
                            {
                                settings.MusicVolume = settings.MusicVolume >= 1.0f ? 0.0f : MathF.Round(settings.MusicVolume + 0.1f, 1);
                                VectorAudioService.MusicVolume = settings.MusicVolume;
                            }
                            else if (meta.MenuSelection == 6)
                            {
                                settings.Muted = !settings.Muted;
                                VectorAudioService.Muted = settings.Muted;
                            }
                            VectorSaveService.SaveSettings();
                            ApplySettings(world, meta);
                            Save(meta);
                        }
                        else if (meta.FrontEndScreen == 7 && confirm)
                        {
                            PushMenuScreen(ref meta, meta.MenuSelection == 0 ? 8 : meta.MenuSelection == 1 ? 9 : 10);
                        }
                        else if (meta.FrontEndScreen == 11 && confirm)
                        {
                            _storyRouteChoice = meta.MenuSelection;
                            PushMenuScreen(ref meta, 1);
                        }
                        else if (meta.FrontEndScreen == 12 && confirm) { ArenaStorySystem.ReturnToHome(world); meta.FrontEndScreen = 0; meta.MenuSelection = 0; }
                        else if (meta.FrontEndScreen == 13 && confirm)
                        {
                            if (meta.MenuSelection == 0)
                            {
                                meta.HomeOpen = false;
                                ArenaStorySystem.RetryCurrentMission(world);
                            }
                            else
                            {
                                ArenaStorySystem.ReturnToHome(world);
                                meta.FrontEndScreen = 0; meta.MenuSelection = 0;
                            }
                        }
                        else if (meta.FrontEndScreen == 14 && confirm)
                        {
                            int mission = 0;
                            foreach (var s in world.Query<ArenaStoryComponent>()) { mission = world.GetComponent<ArenaStoryComponent>(s).Mission; break; }
                            if (mission >= 5)
                            {
                                PushMenuScreen(ref meta, 12);
                            }
                            else
                            {
                                PushMenuScreen(ref meta, 1);
                            }
                        }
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
                                    if (meta.MenuSelection == 0 && story.SkillPoints >= 1 && story.ShipHullLevel < 3)
                                    {
                                        story.SkillPoints--; story.ShipHullLevel++; VectorAudioService.PlayUpgrade(); world.AddComponent(s, story);
                                    }
                                    else if (meta.MenuSelection == 1 && story.SkillPoints >= 1 && story.PrimaryFirmwareLevel < 3)
                                    {
                                        story.SkillPoints--; story.PrimaryFirmwareLevel++; VectorAudioService.PlayUpgrade(); world.AddComponent(s, story);
                                    }
                                    else if (meta.MenuSelection == 2 && story.SkillPoints >= 1 && story.AbilityFirmwareLevel < 3)
                                    {
                                        story.SkillPoints--; story.AbilityFirmwareLevel++; VectorAudioService.PlayUpgrade(); world.AddComponent(s, story);
                                    }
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
                                VectorAudioService.PlayUi();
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
                                            bool unlocked = (story.UnlockedWeaponsMask & (1 << sel)) != 0 || sel == 0;
                                            if (!unlocked && story.SkillPoints >= 1)
                                            {
                                                story.SkillPoints--; story.UnlockedWeaponsMask |= (1 << sel); VectorAudioService.PlayUpgrade();
                                            }
                                            else if (unlocked)
                                            {
                                                meta.PrimaryWeapon = weapons[sel]; VectorAudioService.PlayConfirm();
                                            }
                                        }
                                        else if (_printerTab == 1)
                                        {
                                            var abilities = StoryPrinterAbilities;
                                            int sel = Math.Clamp(meta.MenuSelection, 0, abilities.Length - 1);
                                            bool unlocked = (story.UnlockedAbilitiesMask & (1 << sel)) != 0 || sel == 0;
                                            if (!unlocked && story.SkillPoints >= 1)
                                            {
                                                story.SkillPoints--; story.UnlockedAbilitiesMask |= (1 << sel); VectorAudioService.PlayUpgrade();
                                            }
                                            else if (unlocked)
                                            {
                                                meta.Ability = abilities[sel]; VectorAudioService.PlayConfirm();
                                            }
                                        }
                                        else if (_printerTab == 2)
                                        {
                                            int sel = Math.Clamp(meta.MenuSelection, 0, 3);
                                            bool unlocked = (story.UnlockedAttachmentsMask & (1 << sel)) != 0;
                                            if (!unlocked && story.SkillPoints >= 1)
                                            {
                                                story.SkillPoints--; story.UnlockedAttachmentsMask |= (1 << sel); story.EquippedAttachment = sel + 1; VectorAudioService.PlayUpgrade();
                                            }
                                            else if (unlocked)
                                            {
                                                story.EquippedAttachment = sel + 1; VectorAudioService.PlayConfirm();
                                            }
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
                    cursor.Count = meta.FrontEndScreen == 0 ? 6 :
                        meta.FrontEndScreen == 1 ? (isStory ? 6 : 11) :
                        meta.FrontEndScreen == 11 ? StoryChoiceCount(world) :
                        meta.FrontEndScreen == 12 ? 1 :
                        meta.FrontEndScreen == 13 ? 2 :
                        meta.FrontEndScreen == 14 ? 1 :
                        meta.FrontEndScreen == 15 ? 3 :
                        meta.FrontEndScreen == 16 ? (_printerTab == 2 ? 4 : 5) :
                        meta.FrontEndScreen == 2 || meta.FrontEndScreen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length :
                        meta.FrontEndScreen == 3 || meta.FrontEndScreen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length :
                        meta.FrontEndScreen == 6 ? 7 :
                        meta.FrontEndScreen == 7 ? 3 :
                        meta.FrontEndScreen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length :
                        Enum.GetValues(typeof(ArenaMetaUpgrade)).Length;
                    world.AddComponent(entity, cursor);
                }
                if (ArenaRunSystem.IsGameOver(world) && !ArenaStorySystem.IsInStoryRun(world) && !meta.RunRewarded)
                {
                    int reward = 2;
                    foreach (var run in world.Query<ArenaRunComponent>())
                    {
                        reward += world.GetComponent<ArenaRunComponent>(run).Wave + world.GetComponent<ArenaRunComponent>(run).Kills / 8;
                        if (world.TryGetComponent<ArenaStyleChainComponent>(run, out var chain)) reward += chain.Peak / 10;
                    }
                    meta.Currency += reward;
                    meta.LastRunReward = reward;
                    foreach (var runEntity in world.Query<ArenaRunComponent>())
                    {
                        var run = world.GetComponent<ArenaRunComponent>(runEntity);
                        run.IsNewHighScore = run.Score > meta.BestScore;
                        if (run.IsNewHighScore) meta.BestScore = run.Score;
                        world.AddComponent(runEntity, run);
                        break;
                    }
                    meta.RunRewarded = true;
                    Save(meta);
                }
                world.AddComponent(entity, meta);
                world.AddComponent(entity, StackFromMeta(meta));
                world.AddComponent(entity, new UnlockStateComponent(meta.UnlockedMetaMask, meta.EquippedMetaMask));
                var screen = world.GetComponent<UIScreenComponent>(entity);
                screen.Visible = meta.HomeOpen;
                world.AddComponent(entity, screen);
            }
            SyncHearts(world);
            SyncHomeText(world);
            SyncLoadoutMenu(world, isStory);
            SyncInventoryMenu(world);
            SyncStoryMenu(world);
            SyncMainMenu(world);
            SyncEndRunText(world);
            SyncEndRunMenu(world);
            _previousMouse = mouse;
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
