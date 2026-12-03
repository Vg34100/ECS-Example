using System;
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
    public class ArenaMetaSystem
    {
        private static readonly string SavePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ECS-Base", "vector-arena-meta.json");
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
            var mouse = Mouse.GetState();
            var keyboard = Keyboard.GetState();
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
                        meta.FrontEndScreen == 1 ? (isStory ? 6 : 10) :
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
                            }
                        }
                        else if (meta.FrontEndScreen == 2)
                        {
                            if (confirm) { if (meta.InventorySlot == 0) meta.PrimaryWeapon = (ArenaLoadoutWeapon)meta.MenuSelection; else meta.SecondaryWeapon = (ArenaLoadoutWeapon)meta.MenuSelection; ApplyToPlayer(world, meta); PopMenuScreen(ref meta); }
                        }
                        else if (meta.FrontEndScreen == 3)
                        {
                            if (confirm) { meta.Ability = (ArenaLoadoutAbility)meta.MenuSelection; ApplyToPlayer(world, meta); PopMenuScreen(ref meta); }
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
                                            var weapons = new[] { ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.SpreadShot, ArenaLoadoutWeapon.Piercer, ArenaLoadoutWeapon.MineLayer, ArenaLoadoutWeapon.RayGun };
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
                                            var abilities = new[] { ArenaLoadoutAbility.Bomb, ArenaLoadoutAbility.DashBurst, ArenaLoadoutAbility.Repulse, ArenaLoadoutAbility.Freeze, ArenaLoadoutAbility.Decoy };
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
                        meta.FrontEndScreen == 1 ? (isStory ? 6 : 10) :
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
            foreach (var entity in world.Query<UIHeartsComponent>())
            {
                var hearts = world.GetComponent<UIHeartsComponent>(entity);
                hearts.Visible = !IsHomeOpen(world);
                world.AddComponent(entity, hearts);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaHomeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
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
                    menu.Entries = new[] { meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString(), MetaLabel(meta, 0, "FIRE CIRCUIT"), MetaLabel(meta, 1, "HULL PLATING"), MetaLabel(meta, 2, "BOMB CELL"), MetaLabel(meta, 3, "RAY CAPACITOR"), MetaLabel(meta, 4, "DASH CORE"), "SHOP", "BEGIN ENDLESS RUN" };
                    menu.Details = new[] { "Choose primary weapon.", "Choose secondary weapon.", "Choose ability.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Open meta inventory.", "Spend Meta Core on permanent upgrades.", "Launch this endless run." };
                    menu.EntryPreviewShapes = new[] { WeaponPreview(meta.PrimaryWeapon), WeaponPreview(meta.SecondaryWeapon), AbilityPreview(meta.Ability), UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.None, UIPreviewShape.None };
                    menu.EntryPreviewColors = new[] { ArenaLoadouts.Weapon(meta.PrimaryWeapon).Color, ArenaLoadouts.Weapon(meta.SecondaryWeapon).Color, AbilityColor(meta.Ability), new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213), Color.White, Color.White };
                }
                menu.SelectedIndex = meta.MenuSelection;
                menu.ShowControls = false;
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = true;
                world.AddComponent(entity, menu);
            }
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
                    menu.Entries = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Name).ToArray();
                    menu.Details = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = weapons.Select(weapon => ArenaLoadouts.Weapon(weapon).Color).ToArray();
                }
                else if (meta.FrontEndScreen == 3)
                {
                    menu.Title = "ABILITY INVENTORY";
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                    menu.Entries = abilities.Select(ability => ArenaLoadouts.Ability(ability).Name).ToArray();
                    menu.Details = abilities.Select(ability => ArenaLoadouts.Ability(ability).Description).ToArray();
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
                    menu.Details = new[] { "Pursues the player.", "Keeps pressure with direct fire.", "Slow, durable close-range threat.", "Fast pursuit unit.", "Fast long-range attacker.", "Breaks into smaller threats.", "Fires broad patterns while moving.", "Stationary accurate gun platform.", "Telegraphs and leaps toward the player.", "Arms before detonating in close range.", "Stationary crossfire hazard.", "Protects another enemy with a field.", "Maintains a dangerous line hazard.", "Circles the player while pursuing.", "Projects a protective enemy field.", "Ricochets when player shots knock it back." };
                    menu.GridColumns = 4;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Octagon, UIPreviewShape.Triangle, UIPreviewShape.Diamond, UIPreviewShape.Circle, UIPreviewShape.Diamond, UIPreviewShape.Diamond, UIPreviewShape.Circle, UIPreviewShape.Circle, UIPreviewShape.Plus, UIPreviewShape.Pentagon, UIPreviewShape.Hexagon, UIPreviewShape.Pentagon, UIPreviewShape.Pentagon, UIPreviewShape.RoundedSquare };
                    menu.EntryPreviewColors = new[] { new Color(241, 102, 115), new Color(226, 104, 183), new Color(165, 105, 68), new Color(255, 142, 90), new Color(237, 96, 105), new Color(177, 116, 225), new Color(96, 210, 201), new Color(239, 208, 74), new Color(255, 104, 65), new Color(62, 105, 202), new Color(183, 54, 151), new Color(82, 163, 239), new Color(177, 100, 232), new Color(100, 212, 181), new Color(98, 191, 126), new Color(190, 194, 207) };
                }
                else if (meta.FrontEndScreen == 9)
                {
                    menu.Title = "CODEX // WEAPONS";
                    menu.Entries = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Name).ToArray();
                    menu.Details = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().Select(weapon => ArenaLoadouts.Weapon(weapon).Description).ToArray();
                    menu.GridColumns = 3;
                    menu.EntryPreviewShapes = new[] { UIPreviewShape.Circle, UIPreviewShape.Circle, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.Octagon };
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
                        var weapons = new[] { ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.SpreadShot, ArenaLoadoutWeapon.Piercer, ArenaLoadoutWeapon.MineLayer, ArenaLoadoutWeapon.RayGun };
                        menu.Entries = weapons.Select(w => ArenaLoadouts.Weapon(w).Name).ToArray();
                        menu.Details = weapons.Select(w => ArenaLoadouts.Weapon(w).Description).ToArray();
                        menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                        menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                        menu.EntryCurrentRanks = weapons.Select((w, idx) => (story.UnlockedWeaponsMask & (1 << idx)) != 0 || idx == 0 ? 1 : 0).ToArray();
                    }
                    else if (_printerTab == 1)
                    {
                        var abilities = new[] { ArenaLoadoutAbility.Bomb, ArenaLoadoutAbility.DashBurst, ArenaLoadoutAbility.Repulse, ArenaLoadoutAbility.Freeze, ArenaLoadoutAbility.Decoy };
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
                world.AddComponent(entity, menu);
            }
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
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaEndRunMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaMetaProgressionComponent meta = default;
                foreach (var state in world.Query<ArenaMetaProgressionComponent>()) { meta = world.GetComponent<ArenaMetaProgressionComponent>(state); break; }
                ArenaRunComponent run = default;
                foreach (var state in world.Query<ArenaRunComponent>()) { run = world.GetComponent<ArenaRunComponent>(state); break; }
                menu.Visible = run.IsGameOver && !ArenaStorySystem.IsInStoryRun(world);
                menu.Title = "GAME OVER";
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

        private static int NavigateLoadout(int selected, UISelectionCommandComponent command, bool isStory = false)
        {
            if (isStory)
            {
                if (command.Left)
                {
                    if (selected == 1) return 0;
                    if (selected == 2) return 1;
                    if (selected == 4) return 3;
                }
                if (command.Right)
                {
                    if (selected == 0) return 1;
                    if (selected == 1) return 2;
                    if (selected == 3) return 4;
                }
                if (command.Down)
                {
                    if (selected == 0 || selected == 1) return 3;
                    if (selected == 2) return 4;
                    if (selected == 3 || selected == 4) return 5;
                }
                if (command.Up)
                {
                    if (selected == 3) return 0;
                    if (selected == 4) return 2;
                    if (selected == 5) return 3;
                }
                return selected;
            }
            if (command.Left)
            {
                if (selected == 1) return 0; if (selected == 2) return 1;
                if (selected >= 4 && selected <= 7) return selected - 1;
                if (selected == 3) return 8;
            }
            if (command.Right)
            {
                if (selected == 0) return 1; if (selected == 1) return 2;
                if (selected >= 3 && selected <= 6) return selected + 1;
                if (selected == 8) return 3;
            }
            if (command.Down)
            {
                if (selected <= 2) return selected + 3;
                if (selected >= 3 && selected <= 8) return 9;
            }
            if (command.Up)
            {
                if (selected >= 3 && selected <= 5) return selected - 3;
                if (selected >= 6 && selected <= 7) return 2;
                if (selected == 8) return 0;
                if (selected == 9) return 5;
            }
            return selected;
        }

        private static void EnsureMenuHistory(ref ArenaMetaProgressionComponent meta)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Ensure(ref stack);
            CopyStackToMeta(ref meta, stack);
        }

        public static void PushMenuScreen(ref ArenaMetaProgressionComponent meta, int nextScreen)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Push(ref stack, nextScreen);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
        }

        public static void PopMenuScreen(ref ArenaMetaProgressionComponent meta)
        {
            var stack = StackFromMeta(meta);
            UIScreenStack.Pop(ref stack);
            CopyStackToMeta(ref meta, stack);
            meta.MenuSelection = 0;
        }

        // Serialization currently keeps menu history alongside VECTOR loadout state. These
        // adapters deliberately make that data a storage detail while shared UI owns the behavior.
        public static UIScreenStackComponent StackFromMeta(ArenaMetaProgressionComponent meta)
        {
            var stack = new UIScreenStackComponent(meta.FrontEndScreen);
            stack.History = meta.MenuHistory;
            stack.Count = meta.MenuHistoryCount;
            return stack;
        }

        public static void CopyStackToMeta(ref ArenaMetaProgressionComponent meta, UIScreenStackComponent stack)
        {
            meta.FrontEndScreen = stack.Current;
            meta.MenuHistory = stack.History;
            meta.MenuHistoryCount = stack.Count;
        }

        private static int FindPointerSelection(int screen, int selected, Point point, bool isStory = false)
        {
            if (screen == 0)
            {
                for (int i = 0; i < 5; i++) if (new Rectangle(420, 232 + i * 58, 440, 48).Contains(point)) return i;
                return new Rectangle(1095, 640, 150, 55).Contains(point) ? 5 : -1;
            }
            if (screen == 1)
            {
                for (int i = 0; i < 3; i++) if (new Rectangle(207 + i * 298, 270, 270, 112).Contains(point)) return i;
                if (isStory)
                {
                    if (new Rectangle(250, 418, 370, 84).Contains(point)) return 3;
                    if (new Rectangle(660, 418, 370, 84).Contains(point)) return 4;
                    return new Rectangle(430, 646, 420, 42).Contains(point) ? 5 : -1;
                }
                else
                {
                    if (new Rectangle(70, 418, 110, 78).Contains(point)) return 8;
                    for (int i = 0; i < 5; i++) if (new Rectangle(285 + i * 182, 418, 170, 78).Contains(point)) return i + 3;
                    return new Rectangle(430, 646, 420, 42).Contains(point) ? 9 : -1;
                }
            }
            if (screen == 11 || screen == 13)
            {
                if (new Rectangle(342, 545, 596, 58).Contains(point)) return 0;
                if (new Rectangle(264, 545, 364, 58).Contains(point)) return 0;
                return new Rectangle(652, 545, 364, 58).Contains(point) ? 1 : -1;
            }
            if (screen == 14)
            {
                return new Rectangle(470, 535, 340, 42).Contains(point) ? 0 : -1;
            }
            if (screen == 15)
            {
                if (new Rectangle(1280 - 200, 720 - 60, 140, 36).Contains(point)) return 999;
                for (int i = 0; i < 3; i++)
                    if (new Rectangle(80, 130 + i * 140, 1120, 120).Contains(point)) return i;
                return -1;
            }
            if (screen == 16)
            {
                if (new Rectangle(1280 - 200, 720 - 60, 140, 36).Contains(point)) return 999;
                for (int t = 0; t < 3; t++)
                    if (new Rectangle(70 + t * 202, 84, 190, 34).Contains(point)) return 100 + t;
                int count = _printerTab == 2 ? 4 : 5;
                for (int i = 0; i < count; i++)
                {
                    int col = i % 3, row = i / 3;
                    if (new Rectangle(70 + col * 177, 132 + row * 107, 165, 95).Contains(point)) return i;
                }
                if (new Rectangle(764, 487, 412, 44).Contains(point)) return selected;
                return -1;
            }
            if (screen == 5)
            {
                if (new Rectangle(1280 - 220, 720 - 65, 170, 38).Contains(point)) return 999;
                const int visibleRows = 5;
                int count = Enum.GetValues(typeof(ArenaMetaUpgrade)).Length;
                for (int i = 0; i < visibleRows; i++)
                {
                    int idx = _shopScrollOffset + i;
                    if (idx >= count) break;
                    if (new Rectangle(70, 145 + i * 96, 675, 86).Contains(point)) return idx;
                }
                return -1;
            }
            if (IsGridScreen(screen))
                return FindGridPointer(point, MenuItemCount(screen), GridColumns(screen));
            return -1;
        }

        private static bool IsGridScreen(int screen) => screen == 2 || screen == 3 || screen == 4 || screen == 7 || screen == 8 || screen == 9 || screen == 10;
        private static int GridColumns(int screen) => screen == 8 ? 4 : screen == 2 || screen == 3 || screen == 4 || screen == 7 || screen == 9 || screen == 10 ? 3 : 1;
        private static int MenuItemCount(int screen) => screen == 0 ? 6 : screen == 1 ? 10 : screen == 13 ? 2 : screen == 14 ? 1 : screen == 15 ? 3 : screen == 16 ? (_printerTab == 2 ? 4 : 5) : screen == 2 || screen == 9 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : screen == 3 || screen == 10 ? Enum.GetValues(typeof(ArenaLoadoutAbility)).Length : screen == 6 ? 7 : screen == 7 ? 3 : screen == 8 ? Enum.GetValues(typeof(ArenaEnemyRole)).Length : Enum.GetValues(typeof(ArenaMetaUpgrade)).Length;

        private static int StoryChoiceCount(World world)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>()) return world.GetComponent<ArenaStoryComponent>(entity).Mission == 3 ? 2 : 1;
            return 1;
        }

        private static int FindGridPointer(Point point, int count, int columns)
        {
            const int width = 1280, height = 720, gap = 10;
            int rows = (count + columns - 1) / columns;
            int cardWidth = (width - 28 - gap * (columns - 1)) / columns;
            int cardHeight = Math.Max(72, (height - 70 - gap * (rows - 1)) / Math.Max(1, rows));
            for (int i = 0; i < count; i++)
            {
                int column = i % columns, row = i / columns;
                if (new Rectangle(14 + column * (cardWidth + gap), 42 + row * (cardHeight + gap), cardWidth, cardHeight).Contains(point)) return i;
            }
            return -1;
        }

        private static void ApplySettings(World world, ArenaMetaProgressionComponent meta)
        {
            foreach (var entity in world.Query<PresentationFilterComponent>())
            {
                var filter = world.GetComponent<PresentationFilterComponent>(entity);
                if (!meta.FiltersEnabled) { filter.VignetteStrength = 0f; filter.ChromaticOffset = 0f; filter.Curvature = 0f; }
                else { filter.VignetteStrength = .18f; filter.ChromaticOffset = .75f; filter.Curvature = .012f; }
                world.AddComponent(entity, filter);
            }
        }

        private static void ApplyToPlayer(World world, ArenaMetaProgressionComponent meta)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent, StatsComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.FireRateLevel = (meta.EquippedMetaMask & 1) != 0 ? 1 + meta.FireLevel : meta.FireLevel;
                weapon.SpreadLevel = 0;
                weapon.ProjectileDamage = 2f;
                weapon.AbilityInterval = (meta.EquippedMetaMask & 4) != 0 ? Math.Max(3f, 6f - meta.BombLevel * .55f) : Math.Max(3f, 8f - meta.BombLevel * .55f);
                weapon.SecondaryInterval = (meta.EquippedMetaMask & 8) != 0 ? .85f : 1.2f;
                var stats = world.GetComponent<StatsComponent>(player);
                stats.MaxHealth = 10f + meta.HullLevel * 2f + ((meta.EquippedMetaMask & 2) != 0 ? 2f : 0f);
                stats.Health = stats.MaxHealth;
                world.AddComponent(player, weapon);
                world.AddComponent(player, stats);
                world.AddComponent(player, new ArenaLoadoutComponent(meta.PrimaryWeapon, meta.SecondaryWeapon, meta.Ability));
                world.AddComponent(player, new LoadoutSlotsComponent(meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString()));
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = (meta.EquippedMetaMask & 16) != 0 ? .42f : .65f; world.AddComponent(player, dash); }
                if (world.TryGetComponent<TopDownMovementComponent>(player, out var movement)) { movement.MoveSpeed = (meta.EquippedMetaMask & 32) != 0 ? 185f : 155f; world.AddComponent(player, movement); }
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience))
                {
                    experience.Required = 6;
                    experience.Current = 0;
                    experience.Level = 0;
                    experience.Choosing = false;
                    world.AddComponent(player, experience);
                }
            }
        }

        private static string[] MetaNames(ArenaMetaProgressionComponent meta, bool stateful)
        {
            string[] names = { "FIRE CIRCUIT", "HULL PLATING", "BOMB CELL", "RAY CAPACITOR", "DASH CORE", "KINETIC DRIVE", "MAGNET LENS", "SCORE RELAY" };
            return stateful ? names.Select((name, index) => MetaLabel(meta, index, name)).ToArray() : names;
        }

        private static string[] MetaDescriptions() => new[]
        {
            "Faster primary weapon cadence.", "Increase maximum hull integrity.", "Improve bomb recharge and blast output.", "Shorten secondary weapon recovery.",
            "Shorten dash recovery time.", "Increase base movement speed.", "Increase XP pickup magnet range.", "Increase score earned from every run."
        };

        private static UIPreviewShape[] MetaShapes() => new[]
        { UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.Plus, UIPreviewShape.Pentagon, UIPreviewShape.RoundedSquare };

        private static Color[] MetaColors() => new[]
        { new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213), new Color(124, 228, 240), new Color(178, 121, 235), new Color(255, 215, 115) };

        private static string MetaLabel(ArenaMetaProgressionComponent meta, int index, string name)
        {
            bool unlocked = (meta.UnlockedMetaMask & (1 << index)) != 0;
            bool equipped = (meta.EquippedMetaMask & (1 << index)) != 0;
            return unlocked ? (equipped ? "[EQUIPPED] " + name : "[OWNED] " + name) : "[LOCKED] " + name;
        }

        private static UIPreviewShape WeaponPreview(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.RayGun => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.MineLayer => UIPreviewShape.Octagon,
            ArenaLoadoutWeapon.Lance => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Boomerang => UIPreviewShape.Pentagon,
            ArenaLoadoutWeapon.OrbitShot => UIPreviewShape.Circle,
            _ => UIPreviewShape.Octagon
        };

        private static UIPreviewShape AbilityPreview(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon,
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.Shield or ArenaLoadoutAbility.TimeSlow => UIPreviewShape.Hexagon,
            ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle,
            ArenaLoadoutAbility.Blink or ArenaLoadoutAbility.PhaseDash => UIPreviewShape.Diamond,
            ArenaLoadoutAbility.Drone => UIPreviewShape.Pentagon,
            ArenaLoadoutAbility.Decoy => UIPreviewShape.RoundedSquare,
            ArenaLoadoutAbility.Repulse => UIPreviewShape.Circle,
            _ => UIPreviewShape.Triangle
        };

        private static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new Color(255, 142, 97),
            ArenaLoadoutAbility.Freeze => new Color(135, 218, 255),
            ArenaLoadoutAbility.Shield => new Color(113, 169, 255),
            ArenaLoadoutAbility.BlackHole => new Color(178, 121, 235),
            ArenaLoadoutAbility.DashBurst => new Color(255, 173, 83),
            ArenaLoadoutAbility.PhaseDash => new Color(126, 229, 246),
            ArenaLoadoutAbility.Blink => new Color(213, 169, 255),
            ArenaLoadoutAbility.Overdrive => new Color(255, 211, 112),
            ArenaLoadoutAbility.Repulse => new Color(255, 150, 118),
            ArenaLoadoutAbility.Decoy => new Color(194, 142, 239),
            ArenaLoadoutAbility.TimeSlow => new Color(106, 193, 246),
            ArenaLoadoutAbility.Drone => new Color(135, 218, 255),
            ArenaLoadoutAbility.MissileBarrage => new Color(255, 150, 105),
            _ => new Color(247, 230, 183)
        };

        private static void Load(ref ArenaMetaProgressionComponent meta)
        {
            try
            {
                VectorSaveService.LoadSettings();
                VectorAudioService.MasterVolume = VectorSaveService.Settings.MasterVolume;
                VectorAudioService.SfxVolume = VectorSaveService.Settings.SfxVolume;
                VectorAudioService.MusicVolume = VectorSaveService.Settings.MusicVolume;
                VectorAudioService.Muted = VectorSaveService.Settings.Muted;
                if (!File.Exists(SavePath)) return;
                var saved = JsonSerializer.Deserialize<ArenaMetaProgressionComponent>(File.ReadAllText(SavePath), new JsonSerializerOptions { IncludeFields = true });
                meta.Currency = saved.Currency; meta.FireLevel = saved.FireLevel; meta.HullLevel = saved.HullLevel; meta.BombLevel = saved.BombLevel;
                meta.PrimaryWeapon = saved.PrimaryWeapon; meta.SecondaryWeapon = saved.SecondaryWeapon; meta.Ability = saved.Ability; meta.UnlockedMetaMask = saved.UnlockedMetaMask == 0 ? 1 : saved.UnlockedMetaMask; meta.EquippedMetaMask = saved.EquippedMetaMask; meta.FiltersEnabled = saved.FiltersEnabled; meta.ReducedFlashing = saved.ReducedFlashing; meta.UiScale = saved.UiScale <= 0f ? 1f : saved.UiScale; meta.MenuHistory = saved.MenuHistory; meta.MenuHistoryCount = saved.MenuHistoryCount;
                meta.StoryCheckpoint = Math.Clamp(saved.StoryCheckpoint, 0, 4); meta.StoryHighestMission = Math.Clamp(saved.StoryHighestMission, 0, 5); meta.StoryPilotComplete = saved.StoryPilotComplete;
                meta.CampaignSkillPoints = saved.CampaignSkillPoints; meta.CampaignHullRanks = saved.CampaignHullRanks; meta.CampaignCapacitorRanks = saved.CampaignCapacitorRanks; meta.CampaignPhaseRanks = saved.CampaignPhaseRanks; meta.CampaignKineticRanks = saved.CampaignKineticRanks; meta.CampaignMagnetRanks = saved.CampaignMagnetRanks;
                meta.CampaignPrimaryWeapon = saved.CampaignPrimaryWeapon; meta.CampaignSecondaryWeapon = saved.CampaignSecondaryWeapon; meta.CampaignAbility = saved.CampaignAbility;
                if (VectorSaveService.Story != null)
                {
                    if (meta.CampaignSkillPoints == 0 && VectorSaveService.Story.SkillPoints > 0) meta.CampaignSkillPoints = VectorSaveService.Story.SkillPoints;
                    if (meta.CampaignHullRanks == 0 && VectorSaveService.Story.HullRanks > 0) meta.CampaignHullRanks = VectorSaveService.Story.HullRanks;
                }
            }
            catch { }
        }

        /// <summary>Explicit persistence boundary for campaign systems; they never own the save format.</summary>
        public static void SaveProgress(ArenaMetaProgressionComponent meta) => Save(meta);

        private static void Save(ArenaMetaProgressionComponent meta)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                File.WriteAllText(SavePath, JsonSerializer.Serialize(meta, new JsonSerializerOptions { IncludeFields = true }));
                // Story SkillPoints are owned by ArenaStorySystem.PersistUpgrades; the legacy
                // meta.CampaignSkillPoints field is never set and used to zero them here.
                VectorSaveService.Story.HullRanks = meta.CampaignHullRanks;
                VectorSaveService.Story.CapacitorRanks = meta.CampaignCapacitorRanks;
                VectorSaveService.Story.PhaseRanks = meta.CampaignPhaseRanks;
                VectorSaveService.Story.KineticRanks = meta.CampaignKineticRanks;
                VectorSaveService.Story.MagnetRanks = meta.CampaignMagnetRanks;
                VectorSaveService.Story.PrimaryWeapon = (int)meta.CampaignPrimaryWeapon;
                VectorSaveService.Story.SecondaryWeapon = (int)meta.CampaignSecondaryWeapon;
                VectorSaveService.Story.Ability = (int)meta.CampaignAbility;
                VectorSaveService.Story.CheckpointMission = meta.StoryCheckpoint;
                VectorSaveService.Story.HighestMission = meta.StoryHighestMission;
                VectorSaveService.Story.StoryPilotComplete = meta.StoryPilotComplete;
                VectorSaveService.SaveStory();
                VectorSaveService.SaveSettings();
            }
            catch { }
        }
    }
}
