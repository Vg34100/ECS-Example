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
    public class ArenaInputSystem
    {
        private readonly Vector2 _screenCenter;

        public ArenaInputSystem(Vector2 screenSize)
        {
            _screenCenter = screenSize * 0.5f;
        }

        public void Update(World world)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var mouse = Mouse.GetState();
            foreach (var entity in world.Query<InputComponent, ArenaAimComponent>())
            {
                var input = world.GetComponent<InputComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                if (ArenaRunSystem.IsGameOver(world))
                {
                    input.Movement = Vector2.Zero;
                    world.AddComponent(entity, input);
                    continue;
                }
                Vector2 movement = Vector2.Zero;
                var bindings = VectorSaveService.Settings?.KeyBindings;
                var moveLeft = bindings?.MoveLeft ?? Keys.A;
                var moveRight = bindings?.MoveRight ?? Keys.D;
                var moveUp = bindings?.MoveUp ?? Keys.W;
                var moveDown = bindings?.MoveDown ?? Keys.S;

                if (keyboard.IsKeyDown(moveLeft) || keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) movement.X -= 1f;
                if (keyboard.IsKeyDown(moveRight) || keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) movement.X += 1f;
                if (keyboard.IsKeyDown(moveUp) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) movement.Y -= 1f;
                if (keyboard.IsKeyDown(moveDown) || keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) movement.Y += 1f;
                if (gamePad.IsConnected && gamePad.ThumbSticks.Left.LengthSquared() > 0.04f)
                    movement = new Vector2(gamePad.ThumbSticks.Left.X, -gamePad.ThumbSticks.Left.Y);
                input.Movement = movement;

                Vector2 controllerAim = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                // A connected controller owns aim. Do not let an off-screen mouse override its last stick direction.
                Vector2 nextAim = gamePad.IsConnected ? controllerAim : GetMouseAim(world, entity, mouse);
                float aimThreshold = gamePad.IsConnected ? 0.08f : 36f;
                if (nextAim.LengthSquared() > aimThreshold)
                {
                    nextAim.Normalize();
                    aim.Direction = nextAim;
                    aim.HasAim = true;
                }
                world.AddComponent(entity, input);
                world.AddComponent(entity, aim);
            }
        }

        private Vector2 GetMouseAim(World world, Entity player, MouseState mouse)
        {
            Vector2 mouseWorld = new Vector2(mouse.X, mouse.Y);
            foreach (var cameraEntity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(cameraEntity);
                mouseWorld = (mouseWorld / camera.Zoom) + camera.Position;
                break;
            }
            if (!world.TryGetComponent<PositionComponent>(player, out var position))
                return new Vector2(mouse.X, mouse.Y) - _screenCenter;
            Vector2 playerCenter = position.Value;
            if (world.TryGetComponent<ColliderComponent>(player, out var collider))
                playerCenter += new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return mouseWorld - playerCenter;
        }
    }

    public class ArenaPauseSystem
    {
        private static bool _isPaused;
        private static int _pauseSelection;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;

        public static bool IsPaused(World world) => _isPaused;
        public static void SetPaused(bool paused) => _isPaused = paused;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var mouse = Mouse.GetState();

            bool canPause = !ArenaMetaSystem.IsHomeOpen(world) && !ArenaRunSystem.IsGameOver(world) && !ArenaProgressionSystem.IsUpgradeOpen(world);
            if (!canPause)
            {
                _isPaused = false;
                UpdatePauseUI(world, false, 0);
                _previousKeyboard = keyboard;
                _previousGamePad = gamePad;
                _previousMouse = mouse;
                return;
            }

            bool escPressed = (keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape)) ||
                              (gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePad.Buttons.Start == ButtonState.Released);

            if (!_isPaused)
            {
                if (escPressed)
                {
                    _isPaused = true;
                    _pauseSelection = 0;
                    VectorAudioService.PlayUi();
                }
            }
            else
            {
                if (escPressed)
                {
                    _isPaused = false;
                    VectorAudioService.PlayUi();
                }
                else
                {
                    bool up = (keyboard.IsKeyDown(Keys.Up) && _previousKeyboard.IsKeyUp(Keys.Up)) ||
                              (keyboard.IsKeyDown(Keys.W) && _previousKeyboard.IsKeyUp(Keys.W)) ||
                              (gamePad.DPad.Up == ButtonState.Pressed && _previousGamePad.DPad.Up == ButtonState.Released);
                    bool down = (keyboard.IsKeyDown(Keys.Down) && _previousKeyboard.IsKeyUp(Keys.Down)) ||
                                (keyboard.IsKeyDown(Keys.S) && _previousKeyboard.IsKeyUp(Keys.S)) ||
                                (gamePad.DPad.Down == ButtonState.Pressed && _previousGamePad.DPad.Down == ButtonState.Released);

                    if (up) { _pauseSelection = (_pauseSelection + 2) % 3; VectorAudioService.PlayUi(); }
                    if (down) { _pauseSelection = (_pauseSelection + 1) % 3; VectorAudioService.PlayUi(); }

                    for (int i = 0; i < 3; i++)
                    {
                        var rect = new Rectangle(486, 300 + i * 64, 308, 48);
                        if (rect.Contains(mouse.Position))
                        {
                            if (_pauseSelection != i) _pauseSelection = i;
                            if (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed)
                            {
                                ExecutePauseAction(world, i);
                            }
                        }
                    }

                    bool enterPressed = (keyboard.IsKeyDown(Keys.Enter) && _previousKeyboard.IsKeyUp(Keys.Enter)) ||
                                        (keyboard.IsKeyDown(Keys.Space) && _previousKeyboard.IsKeyUp(Keys.Space)) ||
                                        (gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released);
                    if (enterPressed)
                    {
                        ExecutePauseAction(world, _pauseSelection);
                    }
                }
            }

            UpdatePauseUI(world, _isPaused, _pauseSelection);

            if (_isPaused)
            {
                foreach (var inputEntity in world.Query<InputComponent>())
                {
                    var input = world.GetComponent<InputComponent>(inputEntity);
                    input.Movement = Vector2.Zero;
                    world.AddComponent(inputEntity, input);
                }
                foreach (var entity in world.Query<VelocityComponent>())
                {
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                }
            }

            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            _previousMouse = mouse;
        }

        private static void ExecutePauseAction(World world, int selection)
        {
            VectorAudioService.PlayUi();
            if (selection == 0)
            {
                _isPaused = false;
            }
            else if (selection == 1)
            {
                ArenaMetaSystem.OpenedSettingsFromPause = true;
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    meta.HomeOpen = true;
                    ArenaMetaSystem.PushMenuScreen(ref meta, 6);
                    world.AddComponent(metaEntity, meta);
                    break;
                }
                _isPaused = false;
            }
            else if (selection == 2)
            {
                _isPaused = false;
                if (ArenaStorySystem.IsInStoryRun(world))
                {
                    ArenaStorySystem.ReturnToHome(world);
                }
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    meta.HomeOpen = true;
                    meta.FrontEndScreen = 0;
                    meta.MenuSelection = 0;
                    world.AddComponent(metaEntity, meta);
                }
            }
        }

        private static void UpdatePauseUI(World world, bool paused, int selection)
        {
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaPauseMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                menu.Visible = paused;
                menu.SelectedIndex = selection;
                menu.UsePauseLayout = true;
                world.AddComponent(entity, menu);
            }
            foreach (var entity in world.Query<UIScreenComponent, ArenaPauseMenuComponent>())
            {
                var screen = world.GetComponent<UIScreenComponent>(entity);
                screen.Visible = paused;
                world.AddComponent(entity, screen);
            }
            foreach (var pauseEntity in world.Query<GameplayPauseComponent>())
            {
                world.AddComponent(pauseEntity, new GameplayPauseComponent(paused || ArenaProgressionSystem.IsUpgradeOpen(world)));
            }
        }
    }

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

    public static class ArenaBoundaryHelper
    {
        public static void CreateBoundaries(World world, Rectangle arena)
        {
            RemoveBoundaries(world);
            CreateBoundary(world, arena.Left - 16, arena.Top - 16, arena.Width + 32, 16);
            CreateBoundary(world, arena.Left - 16, arena.Bottom, arena.Width + 32, 16);
            CreateBoundary(world, arena.Left - 16, arena.Top, 16, arena.Height);
            CreateBoundary(world, arena.Right, arena.Top, 16, arena.Height);
        }

        public static void RemoveBoundaries(World world)
        {
            foreach (var entity in world.Query<ArenaBoundaryWallComponent>().ToList())
            {
                world.RemoveEntity(entity);
            }
        }

        private static void CreateBoundary(World world, int x, int y, int width, int height)
        {
            var wall = world.CreateEntity();
            world.AddComponent(wall, new ArenaBoundaryWallComponent());
            world.AddComponent(wall, new PositionComponent(x, y));
            world.AddComponent(wall, new ColliderComponent(new Rectangle(0, 0, width, height), ColliderComponent.ColliderType.Static));
            world.AddComponent(wall, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(53, 67, 84), new Vector2(width, height)));
        }
    }

    public class ArenaRunSystem
    {
        private readonly Random _random = new(42042);
        private readonly Rectangle _arena;

        public ArenaRunSystem(Rectangle arena)
        {
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaStorySystem.IsActive(world)) return;
            foreach (var debug in world.Query<ArenaDebugSandboxComponent>()) if (world.GetComponent<ArenaDebugSandboxComponent>(debug).Active) return;
            ResolvePendingSpawns(world, deltaTime);
            // Spawning enemies adds entities, so snapshot the run state before mutating the World's live entity list.
            foreach (var entity in world.Query<ArenaRunComponent>().ToList())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                if (run.IsGameOver)
                    continue;
                run.ElapsedTime += deltaTime;
                if (run.SpawnRemaining <= 0 && CountEnemies(world) == 0)
                {
                    run.Intermission -= deltaTime;
                    if (run.Intermission <= 0f)
                    {
                        run.Wave++;
                        run.SpawnRemaining = 4 + run.Wave * 2;
                        run.SpawnTimer = 0f;
                        run.Intermission = 1.25f;
                    }
                }
                else if (run.SpawnRemaining > 0)
                {
                    run.SpawnTimer -= deltaTime;
                    if (run.SpawnTimer <= 0f)
                    {
                        ScheduleEnemySpawn(world, _arena, ArenaRules.PickEnemyRole(run.ElapsedTime + run.Wave * 8f, (float)_random.NextDouble()), FindPlayerPosition(world));
                        run.SpawnRemaining--;
                        run.SpawnTimer = MathHelper.Clamp(0.52f - run.Wave * 0.012f, 0.18f, 0.52f);
                    }
                }
                float styleBonus = world.TryGetComponent<ArenaStyleChainComponent>(entity, out var chain) ? chain.BonusScore : 0f;
                float scoreMultiplier = 1f;
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                    if ((world.GetComponent<ArenaMetaProgressionComponent>(metaEntity).EquippedMetaMask & 128) != 0) scoreMultiplier = 1.2f;
                run.Score = (int)(ArenaRules.CalculateScore(run.Kills, run.ElapsedTime, styleBonus) * scoreMultiplier);
                world.AddComponent(entity, run);
            }
        }

        public static bool IsGameOver(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
                return world.GetComponent<ArenaRunComponent>(entity).IsGameOver;
            return false;
        }

        private Vector2 FindPlayerPosition(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
                return world.GetComponent<PositionComponent>(entity).Value;
            return new Vector2(_arena.Center.X, _arena.Center.Y);
        }

        private static int CountEnemies(World world)
        {
            int count = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                // Spikes are persistent hazards. They may remain from a prior wave, but never hold
                // the director hostage; every combat enemy and boss continues to gate progression.
                if (enemy.Role != ArenaEnemyRole.Spikes && !world.GetComponent<StatsComponent>(entity).IsDead) count++;
            }
            foreach (var pending in world.Query<ArenaPendingSpawnComponent>())
                if (world.GetComponent<ArenaPendingSpawnComponent>(pending).Role != ArenaEnemyRole.Spikes) count++;
            return count;
        }

        private static void ResolvePendingSpawns(World world, float deltaTime)
        {
            var resolve = new List<Entity>();
            foreach (var entity in world.Query<ArenaPendingSpawnComponent>())
            {
                var pending = world.GetComponent<ArenaPendingSpawnComponent>(entity);
                pending.Remaining -= deltaTime;
                if (pending.Remaining <= 0f) resolve.Add(entity); else world.AddComponent(entity, pending);
            }
            foreach (var entity in resolve)
            {
                var pending = world.GetComponent<ArenaPendingSpawnComponent>(entity);
                SpawnEnemyAt(world, pending.Role, pending.Position);
                world.RemoveEntity(entity);
            }
        }

        internal static Entity SpawnEnemy(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            return SpawnEnemyAt(world, role, FindSafeSpawn(arena, playerPosition));
        }

        private static void ScheduleEnemySpawn(World world, Rectangle arena, ArenaEnemyRole role, Vector2 playerPosition)
        {
            Vector2 spawn = FindSafeSpawn(arena, playerPosition);
            var pending = world.CreateEntity();
            world.AddComponent(pending, new ArenaPendingSpawnComponent(role, spawn));
            world.AddComponent(pending, new PositionComponent(spawn.X, spawn.Y));

            // The feedback system owns and expires telegraph entities. Keep that visual entity
            // separate from the queued spawn so expiry cannot delete the pending enemy first.
            var telegraph = world.CreateEntity();
            world.AddComponent(telegraph, new PositionComponent(spawn.X, spawn.Y));
            world.AddComponent(telegraph, new ArenaSpawnTelegraphComponent(.62f, ArenaArchetypes.Enemy(role).Size.Length() * .55f));
        }

        private static Vector2 FindSafeSpawn(Rectangle arena, Vector2 playerPosition)
        {
            const float safeDistance = 160f;
            int marginX = Math.Min(62, arena.Width / 4);
            int marginY = Math.Min(62, arena.Height / 4);
            int minX = arena.Left + marginX;
            int maxX = arena.Right - marginX;
            int minY = arena.Top + marginY;
            int maxY = arena.Bottom - marginY;
            if (minX >= maxX) { minX = arena.Left; maxX = arena.Right; }
            if (minY >= maxY) { minY = arena.Top; maxY = arena.Bottom; }
            if (minX >= maxX) maxX = minX + 1;
            if (minY >= maxY) maxY = minY + 1;
            Vector2 spawn = Vector2.Zero;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                spawn = new Vector2(Random.Shared.Next(minX, maxX), Random.Shared.Next(minY, maxY));
                if (Vector2.DistanceSquared(spawn, playerPosition) >= safeDistance * safeDistance) break;
            }
            return spawn;
        }

        internal static Entity SpawnEnemyAt(World world, ArenaEnemyRole role, Vector2 spawn)
        {
            var definition = ArenaArchetypes.Enemy(role);
            var enemy = world.CreateEntity();
            Vector2 size = definition.Size;
            world.AddComponent(enemy, new PositionComponent(spawn.X - size.X / 2f, spawn.Y - size.Y / 2f));
            world.AddComponent(enemy, new VelocityComponent());
            world.AddComponent(enemy, new ColliderComponent(new Rectangle(0, 0, (int)size.X, (int)size.Y), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(enemy, new StatsComponent(definition.Health, 1f, 0f, 1f));
            world.AddComponent(enemy, new DamageFlashOnHitComponent(Color.White, .12f));
            world.AddComponent(enemy, new EnemyComponent());
            world.AddComponent(enemy, new FactionComponent(Faction.Enemy));
            world.AddComponent(enemy, new SeekTargetComponent(Faction.Player));
            world.AddComponent(enemy, new DeathDespawnComponent(1f));
            world.AddComponent(enemy, new ArenaEnemyComponent(role, definition.Speed, definition.PreferredRange));
            if (role == ArenaEnemyRole.Orbiter)
                world.AddComponent(enemy, new OrbitTargetComponent(definition.Speed, definition.PreferredRange));
            if (role is ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker or ArenaEnemyRole.Splitter or ArenaEnemyRole.Tank)
                world.AddComponent(enemy, new ChaseTargetComponent(definition.Speed));
            if (role is ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker or ArenaEnemyRole.Splitter)
                world.AddComponent(enemy, new ArenaSteeringCadenceComponent(role == ArenaEnemyRole.Chaser ? .16f : .12f, (float)Random.Shared.NextDouble() * .14f));
            if (role == ArenaEnemyRole.Charger)
            {
                world.AddComponent(enemy, new ArenaLeapChargeComponent());
                world.AddComponent(enemy, new ArenaDashComponent());
                world.AddComponent(enemy, new ArenaTrailComponent(20));
            }
            if (role == ArenaEnemyRole.Sprayer)
                world.AddComponent(enemy, new TimedTargetedFireComponent(1.35f, 260f, 1f, 110f, Faction.Player, 2, .20f));
            if (role == ArenaEnemyRole.Shooter)
            {
                world.AddComponent(enemy, new MaintainRangeComponent(definition.Speed, definition.PreferredRange));
                world.AddComponent(enemy, new TimedTargetedFireComponent(1.28f, 270f, 1f, 135f, Faction.Player));
            }
            if (role == ArenaEnemyRole.Hunter)
            {
                world.AddComponent(enemy, new MaintainRangeComponent(definition.Speed, definition.PreferredRange, 42f));
                world.AddComponent(enemy, new TimedTargetedFireComponent(1.85f, 450f, 2f, 210f, Faction.Player));
            }
            if (role == ArenaEnemyRole.Turret)
                world.AddComponent(enemy, new TimedTargetedFireComponent(.8f, 280f, 1f, 145f, Faction.Player));
            if (role == ArenaEnemyRole.Walls)
                world.AddComponent(enemy, new TimedRadialFireComponent(1.15f, 4, 1f, 105f, Faction.Enemy, size * .5f));
            if (role == ArenaEnemyRole.Bomber)
                world.AddComponent(enemy, new ArenaBomberFuseComponent());
            if (role == ArenaEnemyRole.Shielder)
                world.AddComponent(enemy, new NearbyAllyProtectionComponent(definition.PreferredRange, .28f, 0f, Faction.Enemy));
            if (role == ArenaEnemyRole.Warder)
                world.AddComponent(enemy, new AreaAllyProtectionComponent(definition.PreferredRange, .28f, .68f, Faction.Enemy));
            if (role == ArenaEnemyRole.Splitter)
                world.AddComponent(enemy, new SplitOnDeathComponent(3, new Vector2(12, 12), 2f, 92f));
            world.AddComponent(enemy, new ArenaVisualComponent(size, definition.Color, Color.Black, 2f, definition.Glyph));
            AddVisualMotion(world, enemy, role);
            return enemy;
        }

        private static void AddVisualMotion(World world, Entity enemy, ArenaEnemyRole role)
        {
            var motion = role switch
            {
                ArenaEnemyRole.Chaser => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin, .75f),
                ArenaEnemyRole.Shooter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .065f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Sprayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .055f, pulseFrequency: 2.45f),
                ArenaEnemyRole.Tank => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Wave, bankAngle: .14f, pulseFrequency: 1.25f),
                ArenaEnemyRole.Turret => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget),
                ArenaEnemyRole.Walls => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .045f, pulseFrequency: 1.2f),
                ArenaEnemyRole.Rayer => new ArenaVisualMotionComponent(ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .085f, pulseFrequency: 2.0f),
                ArenaEnemyRole.Hunter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .26f),
                ArenaEnemyRole.Seeker => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank, bankAngle: .18f),
                ArenaEnemyRole.Orbiter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ConstantSpin | ArenaVisualMotionMode.Wave, 1.1f, bankAngle: .12f, pulseFrequency: 3.4f),
                ArenaEnemyRole.Spikes => new ArenaVisualMotionComponent(ArenaVisualMotionMode.KnockbackSpin | ArenaVisualMotionMode.Pulse, spinRate: 5.2f, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Charger => new ArenaVisualMotionComponent(ArenaVisualMotionMode.ChargeAnticipation | ArenaVisualMotionMode.FaceTarget | ArenaVisualMotionMode.Pulse, pulseAmount: .04f, pulseFrequency: 1.4f),
                ArenaEnemyRole.Bomber => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .07f, pulseFrequency: 2.6f),
                ArenaEnemyRole.Warder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .14f, pulseAmount: .10f, pulseFrequency: 1.5f),
                ArenaEnemyRole.Shielder => new ArenaVisualMotionComponent(ArenaVisualMotionMode.MovementBank | ArenaVisualMotionMode.Pulse, bankAngle: .16f, pulseAmount: .09f, pulseFrequency: 1.9f),
                ArenaEnemyRole.Splitter => new ArenaVisualMotionComponent(ArenaVisualMotionMode.Pulse, pulseAmount: .11f, pulseFrequency: 2.1f),
                _ => new ArenaVisualMotionComponent(ArenaVisualMotionMode.None)
            };
            if (motion.Mode != ArenaVisualMotionMode.None) world.AddComponent(enemy, motion);
        }
    }

    /// <summary>Maintains a readable kill/style chain for score chasing.</summary>
    public class ArenaStyleChainSystem
    {
        public void Update(World world, float deltaTime)
        {
            bool damaged = false;
            foreach (var player in world.Query<PlayerComponent, ArenaHurtFeedbackComponent>()) { damaged = true; break; }
            foreach (var entity in world.Query<ArenaStyleChainComponent>())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                if (damaged) { chain.Count = 0; chain.Remaining = 0f; }
                else if (chain.Remaining > 0f)
                {
                    chain.Remaining = Math.Max(0f, chain.Remaining - deltaTime);
                    if (chain.Remaining <= 0f) chain.Count = 0;
                }
                world.AddComponent(entity, chain);
            }
        }

        public static void RegisterKill(World world)
        {
            foreach (var entity in world.Query<ArenaStyleChainComponent>())
            {
                var chain = world.GetComponent<ArenaStyleChainComponent>(entity);
                chain.Count++;
                chain.Peak = Math.Max(chain.Peak, chain.Count);
                chain.Remaining = Math.Min(5f, 2.4f + chain.Count * .12f);
                chain.BonusScore += 12f + chain.Count * 4f;
                world.AddComponent(entity, chain);
                return;
            }
        }
    }

    public class ArenaDashSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            // Keep edge state current while a modal owns input. This prevents a held
            // gameplay button from becoming a fresh press as soon as the UI closes.
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world))
            {
                _previousKeyboard = keyboard;
                _previousGamePad = gamePad;
                return;
            }
            var dashKey = VectorSaveService.Settings?.KeyBindings?.Dash ?? Keys.LeftShift;
            bool dashPressed = (keyboard.IsKeyDown(dashKey) && _previousKeyboard.IsKeyUp(dashKey)) ||
                               (keyboard.IsKeyDown(Keys.LeftShift) && _previousKeyboard.IsKeyUp(Keys.LeftShift)) ||
                               (gamePad.IsConnected && gamePad.Buttons.LeftShoulder == ButtonState.Pressed && _previousGamePad.Buttons.LeftShoulder == ButtonState.Released);
            if (!ArenaRunSystem.IsGameOver(world))
            {
                foreach (var entity in world.Query<ArenaDashComponent>())
                {
                    if (!world.HasComponent<InputComponent>(entity) || !world.HasComponent<ArenaAimComponent>(entity) ||
                        !world.HasComponent<VelocityComponent>(entity) || !world.HasComponent<PositionComponent>(entity))
                        continue;
                    var dash = world.GetComponent<ArenaDashComponent>(entity);
                    var input = world.GetComponent<InputComponent>(entity);
                    var aim = world.GetComponent<ArenaAimComponent>(entity);
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    dash.Cooldown = Math.Max(0f, dash.Cooldown - deltaTime);
                    dash.ActiveTime = Math.Max(0f, dash.ActiveTime - deltaTime);
                    dash.BufferedTime = Math.Max(0f, dash.BufferedTime - deltaTime);
                    if (dashPressed) dash.BufferedTime = .12f;
                    if (dash.BufferedTime > 0f && dash.Cooldown <= 0f)
                    {
                        VectorAudioService.PlayDash();
                        dash.Direction = input.Movement.LengthSquared() > 0.01f ? Vector2.Normalize(input.Movement) : aim.Direction;
                        dash.ActiveTime = .17f + dash.DistanceLevel * .02f;
                        dash.Cooldown = dash.CooldownDuration;
                        dash.BufferedTime = 0f;
                        InvulnerabilitySystem.Grant(world, entity, .24f);
                    }
                    if (dash.IsDashing && dash.ActiveTime < .10f && input.Movement.LengthSquared() > .01f && Vector2.Dot(Vector2.Normalize(input.Movement), dash.Direction) < -.25f)
                        dash.ActiveTime = 0f;
                    if (dash.IsDashing)
                    {
                        velocity.Value = dash.Direction * (500f + dash.DistanceLevel * 50f);
                    }
                    world.AddComponent(entity, dash);
                    world.AddComponent(entity, velocity);
                }
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

    }

    public class ArenaTrailSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaTrailComponent, PositionComponent, VelocityComponent, ArenaDashComponent>())
            {
                var trail = world.GetComponent<ArenaTrailComponent>(entity);
                var dash = world.GetComponent<ArenaDashComponent>(entity);
                bool isPlayer = world.HasComponent<PlayerComponent>(entity);
                if (!isPlayer && !dash.IsDashing)
                {
                    trail.Count = 0;
                    trail.AfterimageTimer = 0f;
                    world.AddComponent(entity, trail);
                    continue;
                }
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + new Vector2(14f, 14f);
                if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual))
                    center = world.GetComponent<PositionComponent>(entity).Value + visual.DisplaySize * .5f;
                Vector2 velocity = world.GetComponent<VelocityComponent>(entity).Value;
                trail.FlowTime += deltaTime;
                trail.HeadPosition = center;
                trail.HasHeadPosition = true;
                trail.AfterimageTimer = Math.Max(0f, trail.AfterimageTimer - deltaTime);

                for (int i = 0; i < trail.Count; i++)
                {
                    var point = trail.GetOldest(i);
                    point.Age += deltaTime;
                    trail.SetOldest(i, point);
                }

                float speed = velocity.Length();
                float targetStrength = MathHelper.Clamp((speed - 28f) / 360f, 0f, 1f);
                trail.Strength = MathHelper.Lerp(trail.Strength, targetStrength, MathHelper.Clamp(deltaTime * 9f, 0f, 1f));
                float speedFraction = MathHelper.Clamp((speed - 25f) / 405f, 0f, 1f);
                float emissionInterval = MathHelper.Lerp(.20f, .055f, speedFraction);
                // A dash must not inherit a long walk cooldown and leave a blank gap behind it.
                trail.AfterimageTimer = Math.Min(trail.AfterimageTimer, emissionInterval);
                // Ghost frames own their lifetime after emission; slowing down must not pull old frames along or erase them.
                float maxAge = .62f;
                while (trail.Count > 0 && trail.GetOldest(0).Age > maxAge)
                {
                    int oldest = (trail.Head - trail.Count + trail.Points.Length) % trail.Points.Length;
                    trail.Count--;
                }

                if (speed > 12f && trail.AfterimageTimer <= 0f)
                {
                    trail.Add(center);
                    trail.AfterimageTimer = emissionInterval;
                }

                world.AddComponent(entity, trail);
            }
        }
    }

    /// <summary>Turns the charger's high-speed phase into a visible dash state without giving enemies player input.</summary>
    public class ArenaChargerTrailSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<ArenaEnemyComponent, ArenaDashComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.Role != ArenaEnemyRole.Charger) continue;
                var dash = world.GetComponent<ArenaDashComponent>(entity);
                dash.ActiveTime = Math.Max(0f, dash.ActiveTime - deltaTime);
                if (world.GetComponent<VelocityComponent>(entity).Value.LengthSquared() >= 150f * 150f)
                    dash.ActiveTime = .12f;
                world.AddComponent(entity, dash);
            }
        }
    }

    public class ArenaCameraSystem
    {
        private readonly Rectangle _arena;
        private readonly Vector2 _screenSize;

        public ArenaCameraSystem(Rectangle arena, Vector2 screenSize)
        {
            _arena = arena;
            _screenSize = screenSize;
        }

        public void Update(World world, float deltaTime)
        {
            Entity cameraEntity = null;
            CameraComponent camera = default;
            foreach (var entity in world.Query<CameraComponent>())
            {
                cameraEntity = entity;
                camera = world.GetComponent<CameraComponent>(entity);
                break;
            }
            if (cameraEntity == null) return;
            if (world.Query<SectorCameraComponent>().Any()) return;

            foreach (var entity in world.Query<PlayerComponent, PositionComponent, VelocityComponent>())
            {
                var position = world.GetComponent<PositionComponent>(entity).Value;
                var velocity = world.GetComponent<VelocityComponent>(entity).Value;
                Vector2 viewport = _screenSize / camera.Zoom;
                Vector2 drag = velocity * 0.16f;
                if (world.TryGetComponent<ArenaHurtFeedbackComponent>(entity, out var hurt))
                    drag += hurt.NudgeDirection * (hurt.Lifetime / hurt.InitialLifetime) * 6f;
                Vector2 target = position + new Vector2(8f, 8f) - viewport * 0.5f + drag;
                float maxX = Math.Max(_arena.Left, _arena.Right - viewport.X);
                float maxY = Math.Max(_arena.Top, _arena.Bottom - viewport.Y);
                target.X = MathHelper.Clamp(target.X, _arena.Left, maxX);
                target.Y = MathHelper.Clamp(target.Y, _arena.Top, maxY);
                camera.Position = Vector2.Lerp(camera.Position, target, MathHelper.Clamp(deltaTime * 4f, 0f, 1f));
                camera.TargetPosition = target;
                world.AddComponent(cameraEntity, camera);
                return;
            }
        }
    }

    public class ArenaEnemySystem
    {
        private static int _cachedWallHash = 0;
        private static List<Vector2> _cachedCorners = new();
        private static float[,] _cachedGraphDist = new float[0, 0];

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerPosition)) return;

            Rectangle activeArena = new Rectangle(0, 0, 960, 540);
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }

            // Collect all static obstacles in the world
            var staticWalls = new List<Rectangle>();
            foreach (var wEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                var col = world.GetComponent<ColliderComponent>(wEntity);
                if (col.Type != ColliderComponent.ColliderType.Static) continue;
                var pos = world.GetComponent<PositionComponent>(wEntity).Value;
                staticWalls.Add(new Rectangle((int)pos.X + col.Bounds.X, (int)pos.Y + col.Bounds.Y, col.Bounds.Width, col.Bounds.Height));
            }

            int wallHash = staticWalls.Count;
            for (int i = 0; i < staticWalls.Count; i++)
            {
                var w = staticWalls[i];
                wallHash = HashCode.Combine(wallHash, w.X, w.Y, w.Width, w.Height);
            }
            wallHash = HashCode.Combine(wallHash, activeArena.X, activeArena.Y, activeArena.Width, activeArena.Height);

            if (wallHash != _cachedWallHash)
            {
                _cachedWallHash = wallHash;
                _cachedCorners = BuildCorners(staticWalls, activeArena);
                _cachedGraphDist = BuildVisibilityGraph(_cachedCorners, staticWalls);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, VelocityComponent>().ToList())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                Vector2 targetPosition = playerPosition;
                if (world.HasComponent<ArenaStoryRelayTargetComponent>(entity) && ArenaAttachedHazardSystem.TryGetStoryRelayCenter(world, out var relayCenter))
                    targetPosition = relayCenter;

                Vector2 enemyCenter = GetCenter(world, entity, position.Value);
                float bodyRadius = 14f;
                if (world.TryGetComponent<ColliderComponent>(entity, out var colComp))
                    bodyRadius = MathF.Max(colComp.Bounds.Width, colComp.Bounds.Height) * 0.5f;

                // Boss phase actions own their action timing, but contact cooldown and obstacle pathfinding must run.
                if (world.HasComponent<ArenaBossComponent>(entity))
                {
                    if (enemy.ContactCooldown > 0f)
                    {
                        enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                        world.AddComponent(entity, enemy);
                    }

                    // If dashing at high speed, apply wall avoidance so the boss slides along walls instead of halting.
                    if (velocity.Value.LengthSquared() > 180f * 180f)
                    {
                        float currentSpeed = velocity.Value.Length();
                        Vector2 avoidDir = ApplyWallAvoidance(enemyCenter, velocity.Value / currentSpeed, staticWalls, activeArena, bodyRadius, targetPosition);
                        velocity.Value = avoidDir * currentSpeed;
                        world.AddComponent(entity, velocity);
                    }
                    // If recovering or maneuvering (low non-zero speed), actively steer around obstacles using visibility graph.
                    else if (velocity.Value.LengthSquared() > 0.01f)
                    {
                        Vector2 steer = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                        velocity.Value = steer * 35f;
                        world.AddComponent(entity, velocity);
                    }
                    continue;
                }

                if (world.HasComponent<ActionLockComponent>(entity))
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                    continue;
                }

                enemy.ContactCooldown = Math.Max(0f, enemy.ContactCooldown - deltaTime);
                enemy.ShotCooldown = Math.Max(0f, enemy.ShotCooldown - deltaTime);

                // Chargers and leap archetypes
                if (world.TryGetComponent<ArenaLeapChargeComponent>(entity, out var leap))
                {
                    leap.Cooldown = Math.Max(0f, leap.Cooldown - deltaTime);
                    Vector2 leapOffset = targetPosition - enemyCenter;
                    float leapDistance = leapOffset.Length();
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);

                    if (leap.IsWindingUp)
                    {
                        leap.WindupRemaining -= deltaTime;
                        velocity.Value = Vector2.Zero;
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var windingVisual)) { windingVisual.FillColor = new Color(255, 224, 178); world.AddComponent(entity, windingVisual); }
                        if (leap.WindupRemaining <= 0f) leap.LeapRemaining = enemy.Role == ArenaEnemyRole.Charger ? .42f : .32f;
                    }
                    else if (leap.IsLeaping)
                    {
                        leap.LeapRemaining -= deltaTime;
                        velocity.Value = leap.Direction * (enemy.Role == ArenaEnemyRole.Charger ? 355f : 300f);
                    }
                    else if (leap.Cooldown <= 0f && hasLos && leapDistance < (enemy.Role == ArenaEnemyRole.Charger ? 285f : 240f) && leapDistance > 38f)
                    {
                        leap.Direction = leapDistance > .01f ? leapOffset / leapDistance : Vector2.UnitX;
                        leap.WindupRemaining = enemy.Role == ArenaEnemyRole.Charger ? .38f : .24f;
                        leap.Cooldown = enemy.Role == ArenaEnemyRole.Charger ? 2.0f : 2.7f;
                        velocity.Value = Vector2.Zero;
                    }
                    else
                    {
                        Vector2 steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                        float moveSpeed = enemy.Speed;
                        if (enemy.Role == ArenaEnemyRole.Charger && leapDistance < 210f && hasLos)
                            moveSpeed *= 2.2f;
                        velocity.Value = steerDir * moveSpeed;
                    }

                    if (!leap.IsWindingUp && world.TryGetComponent<ArenaVisualComponent>(entity, out var recoveredVisual))
                    {
                        recoveredVisual.FillColor = enemy.Role == ArenaEnemyRole.Charger
                            ? new Color(255, 104, 65)
                            : new Color(113, 205, 123);
                        world.AddComponent(entity, recoveredVisual);
                    }
                    world.AddComponent(entity, leap);
                    world.AddComponent(entity, velocity);
                    world.AddComponent(entity, enemy);
                    continue;
                }

                // Bombers
                if (enemy.Role == ArenaEnemyRole.Bomber && world.TryGetComponent<ArenaBomberFuseComponent>(entity, out var fuse))
                {
                    float bomberDistance = Vector2.Distance(targetPosition, enemyCenter);
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    if (!fuse.Armed && bomberDistance < 92f && hasLos) { fuse.Armed = true; fuse.Remaining = .78f; }
                    if (fuse.Armed)
                    {
                        fuse.Remaining -= deltaTime;
                        velocity.Value = Vector2.Zero;
                        if (world.TryGetComponent<ArenaVisualComponent>(entity, out var visual)) { visual.FillColor = Color.Lerp(new Color(62, 105, 202), new Color(255, 100, 86), 1f - MathHelper.Clamp(fuse.Remaining / .78f, 0f, 1f)); world.AddComponent(entity, visual); }
                        if (fuse.Remaining <= 0f)
                        {
                            Vector2 origin = enemyCenter;
                            for (int i = 0; i < 8; i++) SpawnProjectile(world, origin, new Vector2(MathF.Cos(i * MathF.Tau / 8f), MathF.Sin(i * MathF.Tau / 8f)), false, new Color(238, 72, 82), 1.2f, 145f, 0, 3f);
                            stats.Health = 0f; stats.IsDead = true; world.AddComponent(entity, stats);
                        }
                        world.AddComponent(entity, fuse);
                        world.AddComponent(entity, velocity);
                        world.AddComponent(entity, enemy);
                        continue;
                    }
                    world.AddComponent(entity, fuse);
                }

                // Stationary roles
                if (enemy.Role == ArenaEnemyRole.Turret || enemy.Role == ArenaEnemyRole.Walls ||
                    (enemy.Role == ArenaEnemyRole.Spikes && !world.HasComponent<KnockbackComponent>(entity)))
                {
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Shooter and Hunter range keeping (only if configured with a MaintainRangeComponent)
                if ((enemy.Role == ArenaEnemyRole.Shooter || enemy.Role == ArenaEnemyRole.Hunter) && world.HasComponent<MaintainRangeComponent>(entity))
                {
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    float dist = Vector2.Distance(enemyCenter, targetPosition);
                    float preferredRange = enemy.PreferredRange > 10f ? enemy.PreferredRange : (enemy.Role == ArenaEnemyRole.Hunter ? 360f : 185f);
                    float tolerance = enemy.Role == ArenaEnemyRole.Hunter ? 42f : 28f;

                    Vector2 steerDir;
                    if (!hasLos)
                    {
                        // Flank around obstacles to gain line of sight
                        steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    }
                    else if (dist > preferredRange + tolerance)
                    {
                        // Advance toward target
                        steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    }
                    else if (dist < preferredRange - tolerance)
                    {
                        // Back away while respecting walls
                        Vector2 backDir = Vector2.Normalize(enemyCenter - targetPosition);
                        steerDir = ApplyWallAvoidance(enemyCenter, backDir, staticWalls, activeArena, bodyRadius, targetPosition);
                    }
                    else
                    {
                        // Gentle strafe in combat range
                        Vector2 toT = Vector2.Normalize(targetPosition - enemyCenter);
                        Vector2 strafe = new Vector2(-toT.Y, toT.X) * 0.45f;
                        steerDir = ApplyWallAvoidance(enemyCenter, strafe, staticWalls, activeArena, bodyRadius, targetPosition);
                    }

                    velocity.Value = steerDir * enemy.Speed;
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Orbiter
                if (enemy.Role == ArenaEnemyRole.Orbiter)
                {
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    Vector2 steerDir;
                    if (!hasLos)
                    {
                        steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    }
                    else
                    {
                        Vector2 toT = targetPosition - enemyCenter;
                        float dist = toT.Length();
                        Vector2 norm = dist > 0.01f ? toT / dist : Vector2.UnitX;
                        Vector2 tangent = new Vector2(-norm.Y, norm.X);
                        float desiredDist = enemy.PreferredRange > 10f ? enemy.PreferredRange : 115f;
                        float radialCorrection = MathHelper.Clamp((dist - desiredDist) / MathF.Max(1f, desiredDist), -0.55f, 0.55f);
                        steerDir = Vector2.Normalize(tangent + norm * radialCorrection);
                        steerDir = ApplyWallAvoidance(enemyCenter, steerDir, staticWalls, activeArena, bodyRadius, targetPosition);
                    }
                    velocity.Value = steerDir * enemy.Speed;
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Rayer
                if (enemy.Role == ArenaEnemyRole.Rayer)
                {
                    bool hasLos = HasClearLineOfSight(enemyCenter, targetPosition, staticWalls);
                    Vector2 steerDir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                    velocity.Value = steerDir * enemy.Speed;

                    if (enemy.ShotCooldown <= 0f && hasLos)
                    {
                        var beam = world.CreateEntity();
                        Vector2 beamOrigin = enemyCenter;
                        Vector2 toT = targetPosition - enemyCenter;
                        Vector2 fireDir = toT.LengthSquared() > 0.01f ? Vector2.Normalize(toT) : Vector2.UnitX;
                        world.AddComponent(beam, new PositionComponent(beamOrigin.X, beamOrigin.Y));
                        world.AddComponent(beam, new TelegraphedLineHazardComponent(fireDir, 1200f, 13f, 2f, Faction.Player));
                        world.AddComponent(beam, new ArenaAttachedSourceComponent(entity.Id));
                        enemy.ShotCooldown = 2.3f;
                    }
                    world.AddComponent(entity, enemy);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Core chasing and maneuvering archetypes (Chaser, Seeker, Splitter, Tank, Sprayer, Shielder, Warder)
                Vector2 dir = GetVisibilityGraphSteering(enemyCenter, targetPosition, velocity.Value, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
                velocity.Value = dir * enemy.Speed;
                world.AddComponent(entity, enemy);
                world.AddComponent(entity, velocity);
            }
        }

        private static List<Vector2> BuildCorners(List<Rectangle> walls, Rectangle arena)
        {
            var corners = new List<Vector2>();
            const float clearance = 54f;
            const float safetyMargin = 6f;

            for (int i = 0; i < walls.Count; i++)
            {
                var w = walls[i];

                // Skip full-span perimeter boundary walls of the arena
                if (w.Width >= arena.Width - 10 && (w.Top <= arena.Top + 4 || w.Bottom >= arena.Bottom - 4)) continue;
                if (w.Height >= arena.Height - 10 && (w.Left <= arena.Left + 4 || w.Right >= arena.Right - 4)) continue;

                Vector2[] candidates = new Vector2[4]
                {
                    new Vector2(w.Left - clearance, w.Top - clearance),
                    new Vector2(w.Right + clearance, w.Top - clearance),
                    new Vector2(w.Right + clearance, w.Bottom + clearance),
                    new Vector2(w.Left - clearance, w.Bottom + clearance)
                };

                for (int c = 0; c < 4; c++)
                {
                    var p = candidates[c];

                    // Must be within playable arena bounds
                    if (p.X < arena.Left + 18f || p.X > arena.Right - 18f ||
                        p.Y < arena.Top + 18f || p.Y > arena.Bottom - 18f)
                        continue;

                    // Must not be inside any static wall
                    bool insideSolid = false;
                    for (int j = 0; j < walls.Count; j++)
                    {
                        var other = walls[j];
                        if (p.X >= other.Left - safetyMargin && p.X <= other.Right + safetyMargin &&
                            p.Y >= other.Top - safetyMargin && p.Y <= other.Bottom + safetyMargin)
                        {
                            insideSolid = true;
                            break;
                        }
                    }

                    if (!insideSolid && !corners.Contains(p))
                        corners.Add(p);
                }
            }

            return corners;
        }

        private static float[,] BuildVisibilityGraph(List<Vector2> corners, List<Rectangle> walls)
        {
            int N = corners.Count;
            float[,] dist = new float[N, N];

            for (int i = 0; i < N; i++)
            {
                for (int j = 0; j < N; j++)
                {
                    dist[i, j] = (i == j) ? 0f : float.PositiveInfinity;
                }
            }

            for (int i = 0; i < N; i++)
            {
                for (int j = i + 1; j < N; j++)
                {
                    if (HasClearLineOfSight(corners[i], corners[j], walls))
                    {
                        float d = Vector2.Distance(corners[i], corners[j]);
                        dist[i, j] = d;
                        dist[j, i] = d;
                    }
                }
            }

            // Floyd-Warshall all-pairs shortest paths
            for (int k = 0; k < N; k++)
            {
                for (int i = 0; i < N; i++)
                {
                    float dik = dist[i, k];
                    if (float.IsInfinity(dik)) continue;

                    for (int j = 0; j < N; j++)
                    {
                        float dkj = dist[k, j];
                        if (float.IsInfinity(dkj)) continue;

                        if (dik + dkj < dist[i, j])
                        {
                            dist[i, j] = dik + dkj;
                        }
                    }
                }
            }

            return dist;
        }

        private static Vector2 GetVisibilityGraphSteering(
            Vector2 pos,
            Vector2 target,
            Vector2 currentVel,
            List<Rectangle> walls,
            Rectangle arena,
            List<Vector2> corners,
            float[,] graphDist,
            float bodyRadius)
        {
            Vector2 toTarget = target - pos;
            float distToTarget = toTarget.Length();
            if (distToTarget < 0.001f) return Vector2.Zero;

            Vector2 directDir = toTarget / distToTarget;

            // 1. Direct line of sight to target: if unobstructed by walls, go directly to target!
            if (HasClearLineOfSight(pos, target, walls))
            {
                return ApplyWallAvoidance(pos, directDir, walls, arena, bodyRadius, target);
            }

            if (corners.Count == 0 || graphDist.GetLength(0) != corners.Count)
            {
                return ApplyWallAvoidance(pos, directDir, walls, arena, bodyRadius, target);
            }

            int N = corners.Count;

            // 2. Identify which corners are directly visible from Target
            Span<bool> targetVisible = stackalloc bool[N];
            int targetVisibleCount = 0;
            for (int j = 0; j < N; j++)
            {
                targetVisible[j] = HasClearLineOfSight(corners[j], target, walls);
                if (targetVisible[j]) targetVisibleCount++;
            }

            // 3. Evaluate visible corners from Enemy and pick the one with shortest total path to Target
            Vector2 currentDir = currentVel.LengthSquared() > 1f ? Vector2.Normalize(currentVel) : directDir;
            int bestCornerIndex = -1;
            float bestTotalDist = float.MaxValue;

            for (int i = 0; i < N; i++)
            {
                if (!HasClearLineOfSight(pos, corners[i], walls))
                    continue;

                float distToCornerI = Vector2.Distance(pos, corners[i]);
                float bestDistIToTarget = float.MaxValue;

                if (targetVisible[i])
                {
                    bestDistIToTarget = Vector2.Distance(corners[i], target);
                }
                else if (targetVisibleCount > 0)
                {
                    for (int j = 0; j < N; j++)
                    {
                        if (!targetVisible[j]) continue;
                        float dGraph = graphDist[i, j];
                        if (float.IsInfinity(dGraph)) continue;
                        float dTotal = dGraph + Vector2.Distance(corners[j], target);
                        if (dTotal < bestDistIToTarget)
                            bestDistIToTarget = dTotal;
                    }
                }
                else
                {
                    // Fallback if target is in a pocket with no direct corner LOS
                    for (int j = 0; j < N; j++)
                    {
                        float dGraph = graphDist[i, j];
                        if (float.IsInfinity(dGraph)) continue;
                        float dTotal = dGraph + Vector2.Distance(corners[j], target);
                        if (dTotal < bestDistIToTarget)
                            bestDistIToTarget = dTotal;
                    }
                }

                if (bestDistIToTarget < float.MaxValue)
                {
                    float totalPath = distToCornerI + bestDistIToTarget;

                    // Hysteresis alignment bonus to prevent flip-flopping between symmetric corners
                    Vector2 toCornerDir = (corners[i] - pos) / MathF.Max(0.001f, distToCornerI);
                    float align = Vector2.Dot(currentDir, toCornerDir);
                    totalPath -= align * 30f;

                    if (totalPath < bestTotalDist)
                    {
                        bestTotalDist = totalPath;
                        bestCornerIndex = i;
                    }
                }
            }

            Vector2 chosenDir = directDir;
            if (bestCornerIndex >= 0)
            {
                Vector2 toCorner = corners[bestCornerIndex] - pos;
                float d = toCorner.Length();
                chosenDir = d > 0.001f ? toCorner / d : directDir;
            }

            return ApplyWallAvoidance(pos, chosenDir, walls, arena, bodyRadius, target);
        }

        internal static bool HasClearLineOfSight(Vector2 p0, Vector2 p1, List<Rectangle> walls)
        {
            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;
            if (dx * dx + dy * dy < 1f) return true;

            for (int i = 0; i < walls.Count; i++)
            {
                var wall = walls[i];
                if (LineIntersectsBox(p0, p1, wall, 0.5f, out _))
                    return false;
            }
            return true;
        }

        private static bool LineIntersectsBox(Vector2 p0, Vector2 p1, Rectangle rect, float inflation, out float hitT)
        {
            hitT = 1f;
            float minX = rect.Left - inflation;
            float maxX = rect.Right + inflation;
            float minY = rect.Top - inflation;
            float maxY = rect.Bottom + inflation;

            float dx = p1.X - p0.X;
            float dy = p1.Y - p0.Y;

            float tMin = 0f;
            float tMax = 1f;

            if (MathF.Abs(dx) < 1e-6f)
            {
                if (p0.X < minX || p0.X > maxX) return false;
            }
            else
            {
                float invDx = 1f / dx;
                float t1 = (minX - p0.X) * invDx;
                float t2 = (maxX - p0.X) * invDx;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) return false;
            }

            if (MathF.Abs(dy) < 1e-6f)
            {
                if (p0.Y < minY || p0.Y > maxY) return false;
            }
            else
            {
                float invDy = 1f / dy;
                float t1 = (minY - p0.Y) * invDy;
                float t2 = (maxY - p0.Y) * invDy;
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                if (t1 > tMin) tMin = t1;
                if (t2 < tMax) tMax = t2;
                if (tMin > tMax) return false;
            }

            if (tMax < 0.01f || tMin > 0.99f) return false;

            hitT = MathF.Max(0f, tMin);
            return true;
        }

        private static Vector2 ApplyWallAvoidance(
            Vector2 pos,
            Vector2 dir,
            List<Rectangle> walls,
            Rectangle arena,
            float bodyRadius,
            Vector2 target)
        {
            if (dir.LengthSquared() < 0.001f) return dir;
            Vector2 result = dir;

            float touchDist = bodyRadius + 8f;
            for (int i = 0; i < walls.Count; i++)
            {
                var wall = walls[i];
                float nearX = MathHelper.Clamp(pos.X, wall.Left, wall.Right);
                float nearY = MathHelper.Clamp(pos.Y, wall.Top, wall.Bottom);
                Vector2 diff = pos - new Vector2(nearX, nearY);
                float distSq = diff.LengthSquared();

                if (distSq < touchDist * touchDist && distSq > 0.0001f)
                {
                    float dist = MathF.Sqrt(distSq);
                    Vector2 normal = diff / dist;

                    if (pos.X >= wall.Left && pos.X <= wall.Right && pos.Y >= wall.Top && pos.Y <= wall.Bottom)
                    {
                        float dLeft = pos.X - wall.Left;
                        float dRight = wall.Right - pos.X;
                        float dTop = pos.Y - wall.Top;
                        float dBottom = wall.Bottom - pos.Y;
                        float minD = MathF.Min(MathF.Min(dLeft, dRight), MathF.Min(dTop, dBottom));
                        if (minD == dLeft) normal = -Vector2.UnitX;
                        else if (minD == dRight) normal = Vector2.UnitX;
                        else if (minD == dTop) normal = -Vector2.UnitY;
                        else normal = Vector2.UnitY;
                    }

                    float dot = Vector2.Dot(result, normal);
                    if (dot < 0f)
                    {
                        Vector2 tangent = result - normal * dot;
                        if (tangent.LengthSquared() < 0.01f)
                        {
                            Vector2 wallTangent = new Vector2(-normal.Y, normal.X);
                            Vector2 toT = target - pos;
                            if (Vector2.Dot(wallTangent, toT) < 0f) wallTangent = -wallTangent;
                            tangent = wallTangent;
                        }
                        else
                        {
                            tangent = Vector2.Normalize(tangent);
                        }

                        result = Vector2.Normalize(tangent + normal * 0.35f);
                    }
                }
            }

            float arenaMargin = bodyRadius + 6f;
            if (pos.X < arena.Left + arenaMargin && result.X < 0f) result.X = 0.4f;
            if (pos.X > arena.Right - arenaMargin && result.X > 0f) result.X = -0.4f;
            if (pos.Y < arena.Top + arenaMargin && result.Y < 0f) result.Y = 0.4f;
            if (pos.Y > arena.Bottom - arenaMargin && result.Y > 0f) result.Y = -0.4f;

            if (result.LengthSquared() > 0.001f)
                result.Normalize();

            return result;
        }

        internal static bool TryGetPlayer(World world, out Entity player, out Vector2 position)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                position = GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            position = Vector2.Zero;
            return false;
        }

        internal static Vector2 GetCenter(World world, Entity entity, Vector2 position)
        {
            if (world.TryGetComponent<ColliderComponent>(entity, out var collider))
                return position + new Vector2(collider.Bounds.Width, collider.Bounds.Height) * 0.5f;
            return position;
        }

        internal static Vector2 GetSmartSteering(World world, Vector2 fromPos, Vector2 targetPos, Vector2 currentVel, float bodyRadius)
        {
            Vector2 direct = targetPos - fromPos;
            if (direct.LengthSquared() < 0.001f) return Vector2.UnitX;
            Vector2 directDir = Vector2.Normalize(direct);

            Rectangle activeArena = new Rectangle(0, 0, 960, 540);
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }

            var staticWalls = new List<Rectangle>();
            foreach (var wEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                var col = world.GetComponent<ColliderComponent>(wEntity);
                if (col.Type != ColliderComponent.ColliderType.Static) continue;
                var pos = world.GetComponent<PositionComponent>(wEntity).Value;
                staticWalls.Add(new Rectangle((int)pos.X + col.Bounds.X, (int)pos.Y + col.Bounds.Y, col.Bounds.Width, col.Bounds.Height));
            }

            if (HasClearLineOfSight(fromPos, targetPos, staticWalls))
            {
                return ApplyWallAvoidance(fromPos, directDir, staticWalls, activeArena, bodyRadius, targetPos);
            }

            if (_cachedCorners.Count == 0 || _cachedGraphDist.GetLength(0) != _cachedCorners.Count)
            {
                _cachedCorners = BuildCorners(staticWalls, activeArena);
                _cachedGraphDist = BuildVisibilityGraph(_cachedCorners, staticWalls);
            }

            return GetVisibilityGraphSteering(fromPos, targetPos, currentVel, staticWalls, activeArena, _cachedCorners, _cachedGraphDist, bodyRadius);
        }

        /// <summary>Creates an arena presentation for a generic projectile request and returns the created entity.</summary>
        internal static Entity SpawnProjectile(World world, Vector2 center, Vector2 direction, bool playerOwned, Color color, float damage, float speed, int pierces, float lifetime = 2.4f)
        {
            if (direction.LengthSquared() < 0.001f) return null;
            direction.Normalize();
            var projectile = world.CreateEntity();
            int size = playerOwned ? 6 : 10;
            world.AddComponent(projectile, new PositionComponent(center.X - size / 2f, center.Y - size / 2f));
            world.AddComponent(projectile, new VelocityComponent(direction.X * speed, direction.Y * speed));
            world.AddComponent(projectile, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(projectile, new ArenaProjectileComponent(playerOwned, damage, lifetime, pierces, direction));
            if (playerOwned)
                world.AddComponent(projectile, new ProjectileComponent((int)MathF.Ceiling(damage), lifetime, direction * speed, ProjectileComponent.ProjectileOwner.Player));
            return projectile;
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle); float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }
    }

    /// <summary>Maintains a charging line hazard at its emitter's center rather than leaving it behind when the emitter moves.</summary>
    public class ArenaAttachedHazardSystem
    {
        public void Update(World world)
        {
            foreach (var hazard in world.Query<ArenaAttachedSourceComponent, PositionComponent>())
            {
                var attached = world.GetComponent<ArenaAttachedSourceComponent>(hazard);
                Entity source = EntityLookup.Find(world, attached.SourceId);
                if (source == null || !world.TryGetComponent<PositionComponent>(source, out var sourcePosition)) continue;
                var position = world.GetComponent<PositionComponent>(hazard);
                position.Value = ArenaEnemySystem.GetCenter(world, source, sourcePosition.Value);
                world.AddComponent(hazard, position);
            }
        }

        internal static bool TryGetStoryRelayCenter(World world, out Vector2 center)
        {
            foreach (var relay in world.Query<ArenaStoryRelayComponent, PositionComponent>())
            {
                center = world.GetComponent<PositionComponent>(relay).Value + new Vector2(12f);
                return true;
            }
            center = Vector2.Zero;
            return false;
        }
    }

    /// <summary>Vector Arena presentation adapter for reusable combat projectile requests.</summary>
    public class ArenaProjectileRequestSystem
    {
        public void Update(World world)
        {
            var remove = new List<Entity>();

            var staticWalls = new List<Rectangle>();
            foreach (var wEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                var col = world.GetComponent<ColliderComponent>(wEntity);
                if (col.Type != ColliderComponent.ColliderType.Static) continue;
                var pos = world.GetComponent<PositionComponent>(wEntity).Value;
                staticWalls.Add(new Rectangle((int)pos.X + col.Bounds.X, (int)pos.Y + col.Bounds.Y, col.Bounds.Width, col.Bounds.Height));
            }

            // This adapter spawns a projectile for each request, so it must snapshot the live entity list first.
            foreach (var requestEntity in world.Query<ProjectileSpawnRequestComponent, PositionComponent>().ToList())
            {
                var request = world.GetComponent<ProjectileSpawnRequestComponent>(requestEntity);
                Vector2 spawnPos = world.GetComponent<PositionComponent>(requestEntity).Value;

                // Do not fire blindly into a wall
                if (request.OwnerFaction == Faction.Enemy && staticWalls.Count > 0)
                {
                    float maxCheckDist = 45f;
                    if (ArenaEnemySystem.TryGetPlayer(world, out _, out var playerPos))
                    {
                        maxCheckDist = Vector2.Distance(spawnPos, playerPos) + 12f;
                        if (ArenaAttachedHazardSystem.TryGetStoryRelayCenter(world, out var relayCenter))
                        {
                            float distToRelay = Vector2.Distance(spawnPos, relayCenter);
                            if (distToRelay < maxCheckDist) maxCheckDist = distToRelay + 12f;
                        }
                    }

                    if (!ArenaEnemySystem.HasClearLineOfSight(spawnPos, spawnPos + request.Direction * MathF.Max(30f, maxCheckDist), staticWalls))
                    {
                        remove.Add(requestEntity);
                        continue;
                    }
                }

                Color color = request.OwnerFaction == Faction.Enemy ? new Color(238, 72, 82) : Color.White;
                ArenaEnemySystem.SpawnProjectile(world, spawnPos, request.Direction, request.OwnerFaction == Faction.Player, color, request.Damage, request.Speed, 0, 3.6f);
                remove.Add(requestEntity);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }

    public class ArenaWeaponSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var keyboard = Keyboard.GetState();
            // Keyboard: Configurable primary, secondary, ability. Mouse/controller remain available too.
            var bindings = VectorSaveService.Settings?.KeyBindings;
            var primaryKey = bindings?.FirePrimary ?? Keys.Space;
            var secondaryKey = bindings?.FireSecondary ?? Keys.E;
            var abilityKey = bindings?.Ability ?? Keys.Q;

            bool primaryHeld = mouse.LeftButton == ButtonState.Pressed || keyboard.IsKeyDown(primaryKey) || keyboard.IsKeyDown(Keys.Space) || (gamePad.IsConnected && gamePad.Triggers.Right > 0.20f);
            bool secondaryHeld = mouse.RightButton == ButtonState.Pressed || keyboard.IsKeyDown(secondaryKey) || keyboard.IsKeyDown(Keys.E) || (gamePad.IsConnected && gamePad.Triggers.Left > 0.20f);
            // Weapons are distinct commitments: holding both cannot become a free DPS stack.
            if (primaryHeld) secondaryHeld = false;
            bool abilityPressed = (keyboard.IsKeyDown(abilityKey) && _previousKeyboard.IsKeyUp(abilityKey)) ||
                (keyboard.IsKeyDown(Keys.Q) && _previousKeyboard.IsKeyUp(Keys.Q)) ||
                (gamePad.IsConnected && gamePad.Buttons.RightShoulder == ButtonState.Pressed && _previousGamePad.Buttons.RightShoulder == ButtonState.Released);
            foreach (var entity in world.Query<ArenaWeaponComponent, ArenaAimComponent, PositionComponent>().ToList())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(entity);
                var aim = world.GetComponent<ArenaAimComponent>(entity);
                weapon.FireCooldown = Math.Max(0f, weapon.FireCooldown - deltaTime);
                weapon.SecondaryCooldown = Math.Max(0f, weapon.SecondaryCooldown - deltaTime);
                weapon.AbilityCooldown = Math.Max(0f, weapon.AbilityCooldown - deltaTime);
                var loadout = world.TryGetComponent<ArenaLoadoutComponent>(entity, out var equipped)
                    ? equipped
                    : new ArenaLoadoutComponent(ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.RayGun, ArenaLoadoutAbility.Bomb);
                if (primaryHeld && aim.HasAim && weapon.FireCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    weapon.FireCooldown = FireWeapon(world, entity, center, aim.Direction, loadout.Primary, weapon) * (world.TryGetComponent<TimedCombatModifierComponent>(entity, out var modifier) ? modifier.FireRateMultiplier : 1f)
                        * (loadout.Primary == ArenaLoadoutWeapon.RayGun ? weapon.RayCooldownScale : 1f);
                }
                if (secondaryHeld && aim.HasAim && weapon.SecondaryCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    weapon.SecondaryCooldown = FireWeapon(world, entity, center, aim.Direction, loadout.Secondary, weapon) * (world.TryGetComponent<TimedCombatModifierComponent>(entity, out var modifier) ? modifier.FireRateMultiplier : 1f)
                        * (loadout.Secondary == ArenaLoadoutWeapon.RayGun ? weapon.RayCooldownScale : 1f);
                }
                if (abilityPressed && weapon.AbilityCooldown <= 0f)
                {
                    var center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    var definition = ArenaLoadouts.Ability(loadout.Ability);
                    if (loadout.Ability == ArenaLoadoutAbility.Bomb)
                    {
                        SpawnBombCluster(world, center, weapon.AreaRadiusBonus);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Freeze)
                    {
                        var freeze = world.CreateEntity();
                        world.AddComponent(freeze, new ArenaFreezeFieldComponent(entity.Id));
                        world.AddComponent(freeze, new PositionComponent(center.X, center.Y));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Shield)
                    {
                        world.AddComponent(entity, new TimedDamageModifierComponent(0f, 3.2f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.BlackHole)
                    {
                        var hole = world.CreateEntity();
                        world.AddComponent(hole, new PositionComponent(center.X + aim.Direction.X * 88f, center.Y + aim.Direction.Y * 88f));
                        world.AddComponent(hole, new ArenaBlackHoleComponent(5f, 220f, 285f));
                        world.AddComponent(hole, new VortexForceComponent(5f, 220f, 285f, Faction.Enemy));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Blink && world.TryGetComponent<PositionComponent>(entity, out var position))
                    {
                        // Keep Blink readable and safe: a shorter, eased-feeling relocation with a visible departure/arrival burst.
                        var departure = world.CreateEntity();
                        world.AddComponent(departure, new PositionComponent(center.X, center.Y));
                        world.AddComponent(departure, new AreaEffectVisualComponent());
                        position.Value += aim.Direction * 112f;
                        world.AddComponent(entity, position);
                        InvulnerabilitySystem.Grant(world, entity, .18f);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.DashBurst && world.TryGetComponent<ArenaDashComponent>(entity, out var dashBurst))
                    {
                        dashBurst.Direction = aim.Direction;
                        dashBurst.ActiveTime = .34f;
                        world.AddComponent(entity, dashBurst);
                        InvulnerabilitySystem.Grant(world, entity, .38f);
                        var burst = world.CreateEntity();
                        world.AddComponent(burst, new PositionComponent(center.X, center.Y));
                        world.AddComponent(burst, new AreaEffectVisualComponent());
                        world.AddComponent(burst, new AreaDamageComponent(92f, 12f, Faction.Enemy, 0f, .18f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.PhaseDash && world.TryGetComponent<ArenaDashComponent>(entity, out var phaseDash))
                    {
                        phaseDash.Direction = aim.Direction;
                        phaseDash.ActiveTime = .56f;
                        world.AddComponent(entity, phaseDash);
                        InvulnerabilitySystem.Grant(world, entity, .88f);
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Overdrive)
                        world.AddComponent(entity, new TimedCombatModifierComponent(5f, .58f));
                    else if (loadout.Ability == ArenaLoadoutAbility.Repulse)
                    {
                        var impulse = world.CreateEntity();
                        world.AddComponent(impulse, new PositionComponent(center.X, center.Y));
                        world.AddComponent(impulse, new AreaEffectVisualComponent());
                        world.AddComponent(impulse, new RadialImpulseComponent(245f, 780f, 7f, Faction.Enemy));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Decoy)
                    {
                        var decoy = world.CreateEntity();
                        Vector2 decoyPosition = center + aim.Direction * 110f;
                        world.AddComponent(decoy, new PositionComponent(decoyPosition.X - 11f, decoyPosition.Y - 11f));
                        world.AddComponent(decoy, new ColliderComponent(new Rectangle(0, 0, 22, 22), ColliderComponent.ColliderType.Dynamic));
                        world.AddComponent(decoy, new FactionComponent(Faction.Player));
                        world.AddComponent(decoy, new TargetableComponent());
                        world.AddComponent(decoy, new ExpireAfterComponent(5.5f));
                        world.AddComponent(decoy, new ArenaVisualComponent(new Vector2(22, 22), new Color(178, 121, 235), Color.Black, 2f, ArenaGlyphType.Diamond));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.TimeSlow)
                    {
                        var slowField = world.CreateEntity();
                        world.AddComponent(slowField, new PositionComponent(center.X, center.Y));
                        world.AddComponent(slowField, new ArenaTimeSlowFieldComponent());
                        foreach (var enemy in world.Query<ArenaEnemyComponent>()) world.AddComponent(enemy, new ActionLockComponent(2.8f));
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.MissileBarrage)
                    {
                        for (int missile = -3; missile <= 3; missile++)
                        {
                            var shot = ArenaEnemySystem.SpawnProjectile(world, center, Rotate(aim.Direction, missile * .075f), true, new Color(255, 150, 105), 6f, 365f, 2, 3.6f);
                            if (shot != null) world.AddComponent(shot, new ChainOnHitComponent(1, 86f, .45f, Faction.Enemy));
                        }
                    }
                    else if (loadout.Ability == ArenaLoadoutAbility.Drone)
                    {
                        var drone = world.CreateEntity(); world.AddComponent(drone, new PositionComponent(center.X, center.Y));
                        world.AddComponent(drone, new OwnerAutoFireComponent(entity.Id, 8f, .45f, 240f, 2f, 340f, Faction.Enemy, Faction.Player, new Vector2(34f, -30f)));
                        world.AddComponent(drone, new ArenaVisualComponent(new Vector2(15, 15), new Color(135, 218, 255), Color.Black, 2f, ArenaGlyphType.Diamond));
                    }
                    weapon.AbilityCooldown = definition.Cooldown * weapon.AbilityCooldownScale;
                }
                world.AddComponent(entity, weapon);
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
        }

        private static Vector2 Rotate(Vector2 vector, float angle)
        {
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            return new Vector2(vector.X * cos - vector.Y * sin, vector.X * sin + vector.Y * cos);
        }

        private static void SpawnBombCluster(World world, Vector2 center, float radiusBonus)
        {
            // A fast, overlapping cluster reads as a violent local detonation rather than one expanding polygon.
            const int count = 5;
            for (int i = 0; i < count; i++)
            {
                float angle = i * MathF.Tau / count + .21f;
                float distance = i == 0 ? 0f : 34f + (i % 2) * 22f;
                Vector2 offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                var bomb = world.CreateEntity();
                world.AddComponent(bomb, new PositionComponent(center.X + offset.X, center.Y + offset.Y));
                world.AddComponent(bomb, new AreaEffectVisualComponent());
                world.AddComponent(bomb, new AreaDamageComponent(76f + radiusBonus * .52f, i == 0 ? 10f : 3f, Faction.Enemy, i * .05f, .32f));
            }
            VectorAudioService.PlayExplosion();
        }

        private static float FireWeapon(World world, Entity owner, Vector2 center, Vector2 direction, ArenaLoadoutWeapon weapon, ArenaWeaponComponent upgrades)
        {
            VectorAudioService.PlayLaser();
            var definition = ArenaLoadouts.Weapon(weapon);
            if (weapon == ArenaLoadoutWeapon.Pulse)
            {
                var pulse = world.CreateEntity();
                world.AddComponent(pulse, new PositionComponent(center.X, center.Y));
                world.AddComponent(pulse, new AreaEffectVisualComponent());
                world.AddComponent(pulse, new AreaDamageComponent(104f + upgrades.AreaRadiusBonus, definition.Damage + upgrades.ProjectileDamage * .35f, Faction.Enemy, 0f, .42f));
            }
            else if (weapon == ArenaLoadoutWeapon.MineLayer)
            {
                var mine = world.CreateEntity();
                world.AddComponent(mine, new PositionComponent(center.X + direction.X * 38f, center.Y + direction.Y * 38f));
                world.AddComponent(mine, new TimedProximityChargeComponent(.45f, 4f, 58f + upgrades.AreaRadiusBonus * .35f, definition.Damage + upgrades.ProjectileDamage * .35f, Faction.Enemy));
                world.AddComponent(mine, new ArenaVisualComponent(new Vector2(18, 18), definition.Color, Color.Black, 2f, ArenaGlyphType.Octagon));
            }
            else if (definition.IsRay)
            {
                var ray = world.CreateEntity();
                world.AddComponent(ray, new PositionComponent(center.X, center.Y));
                float range = weapon == ArenaLoadoutWeapon.Lance ? 620f : 355f;
                float thickness = weapon == ArenaLoadoutWeapon.Lance ? 8f : 24f;
                world.AddComponent(ray, new ArenaRayComponent(direction, range, definition.Damage + upgrades.ProjectileDamage * .45f, definition.Lifetime));
                world.AddComponent(ray, new LineDamageComponent(direction, range, thickness, definition.Damage + upgrades.ProjectileDamage * .45f, Faction.Enemy));
            }
            else
            {
                int projectileCount = definition.Projectiles + upgrades.SpreadLevel;
                int middle = (projectileCount - 1) / 2;
                float spread = definition.Spread > 0f ? definition.Spread : .11f;
                for (int i = 0; i < projectileCount; i++)
                {
                    Vector2 shotDirection = Rotate(direction, (i - middle) * spread);
                    var spawned = ArenaEnemySystem.SpawnProjectile(world, center, shotDirection, true, definition.Color, definition.Damage + upgrades.ProjectileDamage * .20f, definition.Speed + upgrades.ProjectileSpeedBonus, definition.Pierces + upgrades.PierceLevel, definition.Lifetime);
                    if (spawned == null) continue;
                    if (weapon == ArenaLoadoutWeapon.Ricochet)
                    {
                        world.AddComponent(spawned, new BoundsBounceComponent(3));
                    }
                    if (weapon == ArenaLoadoutWeapon.Boomerang)
                    {
                        world.AddComponent(spawned, new ReturnToOwnerComponent(owner.Id));
                    }
                    if (weapon == ArenaLoadoutWeapon.OrbitShot)
                    {
                        world.AddComponent(spawned, new OrbitOwnerComponent(owner.Id, i == 0 ? 0f : MathF.PI));
                    }
                    if (weapon == ArenaLoadoutWeapon.ArcGun)
                        world.AddComponent(spawned, new ChainOnHitComponent(2, 112f, .62f, Faction.Enemy));
                }
            }
            if (world.TryGetComponent<ArenaVisualComponent>(owner, out var visual)) { visual.RecoilTimer = .10f; world.AddComponent(owner, visual); }
            var flash = world.CreateEntity();
            world.AddComponent(flash, new PositionComponent(center.X + direction.X * 10f, center.Y + direction.Y * 10f));
            world.AddComponent(flash, new ArenaMuzzleFlashComponent(direction));
            return Math.Max(.075f, definition.Cooldown - upgrades.FireRateLevel * .025f);
        }
    }

    /// <summary>Resolves temporary player-created world effects without coupling their creation to weapon input.</summary>
    public class ArenaAbilityEffectSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removeEffects = new List<Entity>();
            foreach (var field in world.Query<ArenaFreezeFieldComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                freeze.Remaining -= deltaTime;
                Entity owner = EntityLookup.Find(world, freeze.OwnerId);
                if (owner != null && world.TryGetComponent<PositionComponent>(owner, out var ownerPosition))
                {
                    Vector2 ownerCenter = ArenaEnemySystem.GetCenter(world, owner, ownerPosition.Value);
                    world.AddComponent(field, new PositionComponent(ownerCenter.X, ownerCenter.Y));
                }
                if (freeze.Remaining <= 0f) removeEffects.Add(field); else world.AddComponent(field, freeze);
            }
            foreach (var field in world.Query<ArenaTimeSlowFieldComponent>())
            {
                var slow = world.GetComponent<ArenaTimeSlowFieldComponent>(field);
                slow.Remaining -= deltaTime;
                if (slow.Remaining <= 0f) removeEffects.Add(field); else world.AddComponent(field, slow);
            }
            foreach (var field in world.Query<ArenaFreezeFieldComponent, PositionComponent>())
            {
                var freeze = world.GetComponent<ArenaFreezeFieldComponent>(field);
                Vector2 center = world.GetComponent<PositionComponent>(field).Value;
                foreach (var enemy in world.Query<ArenaEnemyComponent, PositionComponent>())
                {
                    Vector2 enemyCenter = ArenaEnemySystem.GetCenter(world, enemy, world.GetComponent<PositionComponent>(enemy).Value);
                    if (Vector2.DistanceSquared(center, enemyCenter) <= freeze.Radius * freeze.Radius)
                    {
                        world.AddComponent(enemy, new ActionLockComponent(.14f));
                        if (world.TryGetComponent<VelocityComponent>(enemy, out var velocity)) { velocity.Value = Vector2.Zero; world.AddComponent(enemy, velocity); }
                    }
                }
            }

            foreach (var hole in world.Query<ArenaBlackHoleComponent, PositionComponent>())
            {
                var effect = world.GetComponent<ArenaBlackHoleComponent>(hole);
                effect.Remaining -= deltaTime;
                if (effect.Remaining <= 0f) { removeEffects.Add(hole); continue; }
                world.AddComponent(hole, effect);
            }
            foreach (var entity in removeEffects.Distinct()) world.RemoveEntity(entity);
        }
    }

    public class ArenaRaySystem
    {
        private readonly StatsSystem _stats;
        public ArenaRaySystem(StatsSystem stats) { _stats = stats; }
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaRayComponent, PositionComponent>())
            {
                var ray = world.GetComponent<ArenaRayComponent>(entity);
                if (!ray.HasHit)
                {
                    Vector2 rayStart = world.GetComponent<PositionComponent>(entity).Value;
                    Vector2 rayDir = ray.Direction;
                    if (rayDir.LengthSquared() > 0.001f) rayDir.Normalize();
                    float range = ray.Range;
                    float halfThick = 14f;
                    if (world.TryGetComponent<LineDamageComponent>(entity, out var lineComp))
                    {
                        halfThick = lineComp.HalfWidth;
                        lineComp.HasApplied = true;
                        world.AddComponent(entity, lineComp);
                    }

                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != Faction.Enemy) continue;
                        var stats = world.GetComponent<StatsComponent>(target);
                        if (stats.IsDead) continue;

                        Vector2 enemyPos = world.GetComponent<PositionComponent>(target).Value;
                        Vector2 center = ArenaEnemySystem.GetCenter(world, target, enemyPos);
                        float bodyRadius = 12f;
                        if (world.TryGetComponent<ColliderComponent>(target, out var col))
                            bodyRadius = MathF.Max(col.Bounds.Width, col.Bounds.Height) * 0.5f;

                        Vector2 toCenter = center - rayStart;
                        float proj = Vector2.Dot(toCenter, rayDir);
                        if (proj >= -bodyRadius && proj <= range + bodyRadius)
                        {
                            float clampedProj = Math.Clamp(proj, 0f, range);
                            Vector2 closest = rayStart + rayDir * clampedProj;
                            float distSq = (center - closest).LengthSquared();
                            float hitRadius = bodyRadius + halfThick;
                            if (distSq <= hitRadius * hitRadius)
                            {
                                // StatsSystem applies Shielder/Warder protection; don't pre-scale here.
                                _stats.ApplyDamage(world, target, ray.Damage, entity);
                                VectorAudioService.PlayHit();
                            }
                        }
                    }
                    ray.HasHit = true;
                }

                ray.Lifetime -= deltaTime;
                if (ray.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, ray);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }

    public class ArenaProjectileSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                projectile.PreviousPosition = position.Value;
                projectile.Lifetime -= deltaTime;
                if (world.TryGetComponent<VelocityComponent>(entity, out var velocity) && velocity.Value.LengthSquared() < 1f)
                    projectile.StationaryTime += deltaTime;
                else
                    projectile.StationaryTime = 0f;
                if (projectile.Lifetime <= 0f || projectile.StationaryTime > 0.04f)
                    removals.Add(entity);
                else
                    world.AddComponent(entity, projectile);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }

    /// <summary>
    /// Checks projectile trajectories against outer arena bounds and static geometry.
    /// Runs before CollisionSystem so normal projectiles are destroyed upon wall contact without sliding,
    /// and ricochet projectiles reflect their incoming velocity vector cleanly away from the wall.
    /// </summary>
    public class ArenaProjectileWallCleanupSystem
    {
        private readonly Rectangle _arena;
        public ArenaProjectileWallCleanupSystem(Rectangle arena) { _arena = arena; }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;

            var remove = new HashSet<Entity>();
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }

            // Collect all static obstacles in the world
            var staticWalls = new List<Rectangle>();
            foreach (var wEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                var col = world.GetComponent<ColliderComponent>(wEntity);
                if (col.Type != ColliderComponent.ColliderType.Static) continue;
                var pos = world.GetComponent<PositionComponent>(wEntity).Value;
                staticWalls.Add(new Rectangle((int)pos.X + col.Bounds.X, (int)pos.Y + col.Bounds.Y, col.Bounds.Width, col.Bounds.Height));
            }

            float dt = MathF.Max(deltaTime, 0.016f);

            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                if (remove.Contains(entity)) continue;
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                var posComp = world.GetComponent<PositionComponent>(entity);
                var position = posComp.Value;
                var collider = world.GetComponent<ColliderComponent>(entity).Bounds;

                bool hasVelocity = world.TryGetComponent<VelocityComponent>(entity, out var velocity);
                if (!hasVelocity) continue;

                Vector2 vel = velocity.Value;
                if (projectile.PreviousPosition != Vector2.Zero && vel.LengthSquared() < 1f)
                {
                    remove.Add(entity);
                    continue;
                }

                bool hasBounce = world.TryGetComponent<BoundsBounceComponent>(entity, out var bounce) && bounce.RemainingBounces > 0;

                Vector2 nextPos = position + vel * dt;
                Rectangle curBounds = new Rectangle((int)position.X + collider.X, (int)position.Y + collider.Y, collider.Width, collider.Height);
                Rectangle nextBounds = new Rectangle((int)nextPos.X + collider.X, (int)nextPos.Y + collider.Y, collider.Width, collider.Height);
                Rectangle sweptBounds = Rectangle.Union(curBounds, nextBounds);
                sweptBounds.Inflate(2, 2);

                // 1. Check outer active arena boundaries
                bool hitLeft = nextBounds.Left <= activeArena.Left || curBounds.Left <= activeArena.Left;
                bool hitRight = nextBounds.Right >= activeArena.Right || curBounds.Right >= activeArena.Right;
                bool hitTop = nextBounds.Top <= activeArena.Top || curBounds.Top <= activeArena.Top;
                bool hitBottom = nextBounds.Bottom >= activeArena.Bottom || curBounds.Bottom >= activeArena.Bottom;
                bool touchedArenaEdge = hitLeft || hitRight || hitTop || hitBottom;

                if (touchedArenaEdge)
                {
                    if (hasBounce)
                    {
                        float speedX = MathF.Abs(vel.X) > 10f ? MathF.Abs(vel.X) : 450f;
                        float speedY = MathF.Abs(vel.Y) > 10f ? MathF.Abs(vel.Y) : 450f;

                        if (hitLeft)
                        {
                            velocity.Value.X = speedX;
                            posComp.Value.X = activeArena.Left - collider.X + 3f;
                        }
                        else if (hitRight)
                        {
                            velocity.Value.X = -speedX;
                            posComp.Value.X = activeArena.Right - collider.Width - collider.X - 3f;
                        }

                        if (hitTop)
                        {
                            velocity.Value.Y = speedY;
                            posComp.Value.Y = activeArena.Top - collider.Y + 3f;
                        }
                        else if (hitBottom)
                        {
                            velocity.Value.Y = -speedY;
                            posComp.Value.Y = activeArena.Bottom - collider.Height - collider.Y - 3f;
                        }

                        projectile.Direction = velocity.Value.LengthSquared() > 0.001f ? Vector2.Normalize(velocity.Value) : Vector2.UnitX;
                        bounce.RemainingBounces--;
                        if (bounce.RemainingBounces <= 0)
                            world.RemoveComponent<BoundsBounceComponent>(entity);
                        else
                            world.AddComponent(entity, bounce);

                        world.AddComponent(entity, velocity);
                        world.AddComponent(entity, posComp);
                        world.AddComponent(entity, projectile);
                        VectorAudioService.PlayHit();
                        continue;
                    }
                    else
                    {
                        remove.Add(entity);
                        continue;
                    }
                }

                // 2. Check interior in-room static obstacles
                foreach (var wallBounds in staticWalls)
                {
                    if (sweptBounds.Intersects(wallBounds))
                    {
                        if (hasBounce)
                        {
                            float overlapLeft = curBounds.Right - wallBounds.Left;
                            float overlapRight = wallBounds.Right - curBounds.Left;
                            float overlapTop = curBounds.Bottom - wallBounds.Top;
                            float overlapBottom = wallBounds.Bottom - curBounds.Top;

                            float minOverlapX = MathF.Min(MathF.Abs(overlapLeft), MathF.Abs(overlapRight));
                            float minOverlapY = MathF.Min(MathF.Abs(overlapTop), MathF.Abs(overlapBottom));

                            float speedX = MathF.Abs(vel.X) > 10f ? MathF.Abs(vel.X) : 450f;
                            float speedY = MathF.Abs(vel.Y) > 10f ? MathF.Abs(vel.Y) : 450f;

                            if (minOverlapX < minOverlapY)
                            {
                                if (vel.X > 0f || (vel.X == 0f && overlapLeft < overlapRight))
                                {
                                    velocity.Value.X = -speedX;
                                    posComp.Value.X = wallBounds.Left - collider.Width - collider.X - 3f;
                                }
                                else
                                {
                                    velocity.Value.X = speedX;
                                    posComp.Value.X = wallBounds.Right - collider.X + 3f;
                                }
                            }
                            else
                            {
                                if (vel.Y > 0f || (vel.Y == 0f && overlapTop < overlapBottom))
                                {
                                    velocity.Value.Y = -speedY;
                                    posComp.Value.Y = wallBounds.Top - collider.Height - collider.Y - 3f;
                                }
                                else
                                {
                                    velocity.Value.Y = speedY;
                                    posComp.Value.Y = wallBounds.Bottom - collider.Y + 3f;
                                }
                            }

                            projectile.Direction = velocity.Value.LengthSquared() > 0.001f ? Vector2.Normalize(velocity.Value) : Vector2.UnitX;
                            bounce.RemainingBounces--;
                            if (bounce.RemainingBounces <= 0)
                                world.RemoveComponent<BoundsBounceComponent>(entity);
                            else
                                world.AddComponent(entity, bounce);

                            world.AddComponent(entity, velocity);
                            world.AddComponent(entity, posComp);
                            world.AddComponent(entity, projectile);
                            VectorAudioService.PlayHit();
                        }
                        else
                        {
                            remove.Add(entity);
                        }
                        break;
                    }
                }
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }

    /// <summary>Restores a reflected impulse after shared collision resolution stops a knocked-back Spike at an arena wall.</summary>
    public class ArenaSpikeRicochetSystem
    {
        private readonly Rectangle _arena;
        public ArenaSpikeRicochetSystem(Rectangle arena) { _arena = arena; }

        public void Update(World world)
        {
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }
            foreach (var entity in world.Query<ArenaEnemyComponent, KnockbackComponent, PositionComponent, VelocityComponent>())
            {
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.Role != ArenaEnemyRole.Spikes) continue;
                if (!world.TryGetComponent<ColliderComponent>(entity, out var colliderComponent)) continue;
                var knockback = world.GetComponent<KnockbackComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = colliderComponent.Bounds;
                float left = position.Value.X + collider.X;
                float right = left + collider.Width;
                float top = position.Value.Y + collider.Y;
                float bottom = top + collider.Height;
                const float restitution = .82f;
                bool bounced = false;

                if (left <= activeArena.Left + .5f && knockback.Velocity.X < 0f)
                {
                    position.Value.X = activeArena.Left - collider.X;
                    knockback.Velocity.X = MathF.Abs(knockback.Velocity.X) * restitution;
                    velocity.Value.X = knockback.Velocity.X;
                    bounced = true;
                }
                else if (right >= activeArena.Right - .5f && knockback.Velocity.X > 0f)
                {
                    position.Value.X = activeArena.Right - collider.Width - collider.X;
                    knockback.Velocity.X = -MathF.Abs(knockback.Velocity.X) * restitution;
                    velocity.Value.X = knockback.Velocity.X;
                    bounced = true;
                }
                if (top <= activeArena.Top + .5f && knockback.Velocity.Y < 0f)
                {
                    position.Value.Y = activeArena.Top - collider.Y;
                    knockback.Velocity.Y = MathF.Abs(knockback.Velocity.Y) * restitution;
                    velocity.Value.Y = knockback.Velocity.Y;
                    bounced = true;
                }
                else if (bottom >= activeArena.Bottom - .5f && knockback.Velocity.Y > 0f)
                {
                    position.Value.Y = activeArena.Bottom - collider.Height - collider.Y;
                    knockback.Velocity.Y = -MathF.Abs(knockback.Velocity.Y) * restitution;
                    velocity.Value.Y = knockback.Velocity.Y;
                    bounced = true;
                }
                if (!bounced) continue;
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
                world.AddComponent(entity, knockback);
            }
        }
    }

    public class ArenaCombatSystem
    {
        private readonly StatsSystem _stats;
        private readonly Rectangle _arena;

        public ArenaCombatSystem(StatsSystem stats, Rectangle arena)
        {
            _stats = stats;
            _arena = arena;
        }

        public void Update(World world, float deltaTime)
        {
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (ArenaRunSystem.IsGameOver(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerBounds)) return;
            var removals = new List<Entity>();
            Rectangle activeArena = _arena;
            foreach (var cam in world.Query<SectorCameraComponent>()) { activeArena = world.GetComponent<SectorCameraComponent>(cam).SectorBounds; break; }
            foreach (var entity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(entity);
                if (!Bounds(world, entity).Intersects(activeArena))
                {
                    removals.Add(entity);
                    continue;
                }
                Rectangle bounds = SweptBounds(world, entity, projectile.PreviousPosition);
                if (!projectile.IsPlayerOwned && bounds.Intersects(playerBounds))
                {
                    bool phasing = world.TryGetComponent<StatsComponent>(player, out var playerDamageStats) && playerDamageStats.IsInvulnerable;
                    if (phasing && world.TryGetComponent<ArenaDashComponent>(player, out var phaseDash) && phaseDash.IsDashing && !world.HasComponent<ArenaPerfectPhaseComponent>(entity))
                    {
                        if (Vector2.DistanceSquared(playerBounds.Center.ToVector2(), Bounds(world, entity).Center.ToVector2()) <= 20f * 20f)
                        {
                            phaseDash.Cooldown = Math.Max(0f, phaseDash.Cooldown - .18f);
                            world.AddComponent(player, phaseDash);
                            world.AddComponent(entity, new ArenaPerfectPhaseComponent());
                        }
                    }
                    if (!phasing && _stats.ApplyDamage(world, player, projectile.Damage, entity) > 0f)
                    {
                        VectorAudioService.PlayHit();
                        world.AddComponent(player, new ArenaHurtFeedbackComponent(projectile.Direction));
                        RecordDefeatThreat(world, entity, "HOSTILE SHOT", UIPreviewShape.Circle, new Color(235, 90, 105));
                    }
                    // A dash is a true phase: bullets remain in play and pass through the player rather than
                    // being silently consumed at the collision point.
                    if (!phasing) removals.Add(entity);
                }
                if (!removals.Contains(entity)) world.AddComponent(entity, projectile);
            }

            foreach (var entity in world.Query<ArenaEnemyComponent, PositionComponent, ColliderComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead)
                    continue;
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (enemy.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, entity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, entity).Center.ToVector2();
                float contactDamage = enemy.Role == ArenaEnemyRole.Tank ? 2f : 1f;
                bool isBoss = world.HasComponent<ArenaBossComponent>(entity);
                if (isBoss) contactDamage = 2f;
                if (_stats.ApplyDamage(world, player, contactDamage, entity) > 0f)
                {
                    VectorAudioService.PlayHit();
                    world.AddComponent(player, new ArenaHurtFeedbackComponent(nudge));
                    var definition = ArenaArchetypes.Enemy(enemy.Role);
                    RecordDefeatThreat(world, entity, enemy.Role.ToString().ToUpper(), ToPreviewShape(definition.Glyph), definition.Color);
                    if (enemy.Role == ArenaEnemyRole.Spikes || isBoss)
                    {
                        Vector2 direction = nudge.LengthSquared() > .001f ? Vector2.Normalize(nudge) : Vector2.UnitX;
                        world.AddComponent(player, new KnockbackComponent(direction * 180f, 8f));
                    }
                }
                enemy.ContactCooldown = 0.7f;
                world.AddComponent(entity, enemy);
            }
            foreach (var ghostEntity in world.Query<ArenaBrainGhostComponent, PositionComponent, ColliderComponent>())
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(ghostEntity);
                if (ghost.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, ghostEntity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, ghostEntity).Center.ToVector2();
                if (_stats.ApplyDamage(world, player, 1f, ghostEntity) > 0f)
                {
                    VectorAudioService.PlayHit();
                    world.AddComponent(player, new ArenaHurtFeedbackComponent(nudge));
                    RecordDefeatThreat(world, ghostEntity, "FALSE MIND ECHO", UIPreviewShape.Octagon, new Color(164, 92, 220));
                }
                ghost.ContactCooldown = .75f;
                world.AddComponent(ghostEntity, ghost);
            }
            // Mirrors are intentionally not damageable enemies.  A player shot reveals a
            // wrong choice by provoking one committed lunge, rather than silently passing
            // through and making the feint inconsequential.
            foreach (var projectileEntity in world.Query<ArenaProjectileComponent, PositionComponent, ColliderComponent>())
            {
                var projectile = world.GetComponent<ArenaProjectileComponent>(projectileEntity);
                if (!projectile.IsPlayerOwned || removals.Contains(projectileEntity)) continue;
                Rectangle projectileBounds = SweptBounds(world, projectileEntity, projectile.PreviousPosition);
                foreach (var ghostEntity in world.Query<ArenaBrainGhostComponent, PositionComponent, ColliderComponent>())
                {
                    if (!projectileBounds.Intersects(Bounds(world, ghostEntity))) continue;
                    var ghost = world.GetComponent<ArenaBrainGhostComponent>(ghostEntity);
                    Vector2 origin = Bounds(world, ghostEntity).Center.ToVector2();
                    Vector2 direction = playerBounds.Center.ToVector2() - origin;
                    ghost.DashDirection = direction.LengthSquared() > .001f ? Vector2.Normalize(direction) : Vector2.UnitX;
                    ghost.DashRemaining = .46f;
                    world.AddComponent(ghostEntity, ghost);
                    removals.Add(projectileEntity);
                    break;
                }
            }
            foreach (var creeperEntity in world.Query<ArenaBrainCreeperComponent, PositionComponent, ColliderComponent>())
            {
                var creeper = world.GetComponent<ArenaBrainCreeperComponent>(creeperEntity);
                if (creeper.ContactCooldown > 0f || !playerBounds.Intersects(Bounds(world, creeperEntity))) continue;
                Vector2 nudge = playerBounds.Center.ToVector2() - Bounds(world, creeperEntity).Center.ToVector2();
                if (_stats.ApplyDamage(world, player, 1f, creeperEntity) > 0f)
                {
                    world.AddComponent(player, new ArenaHurtFeedbackComponent(nudge));
                    RecordDefeatThreat(world, creeperEntity, "FALSE MIND CREEPER", UIPreviewShape.Circle, new Color(164, 92, 220));
                }
                creeper.ContactCooldown = .65f;
                world.AddComponent(creeperEntity, creeper);
            }

            if (world.TryGetComponent<StatsComponent>(player, out var playerStats) && (playerStats.IsDead || playerStats.Health <= 0f))
                SetGameOver(world);
            foreach (var entity in removals)
                if (world.GetEntities().Contains(entity)) world.RemoveEntity(entity);
        }

        internal static void SpawnPickup(World world, Vector2 position, ArenaEnemyRole role)
        {
            var pickup = world.CreateEntity();
            ArenaEnergyType type = ArenaEnergyType.Chaser;
            Color color = new Color(104, 220, 238);
            world.AddComponent(pickup, new PositionComponent(position.X - 4, position.Y - 4));
            world.AddComponent(pickup, new ColliderComponent(new Rectangle(0, 0, 8, 8), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(pickup, new ArenaPickupComponent(type));
            world.AddComponent(pickup, new ArenaVisualComponent(new Vector2(8, 8), color, Color.Black, 1f, ArenaGlyphType.Pickup));
        }

        internal static void IncrementKills(World world)
        {
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.Kills++;
                world.AddComponent(entity, run);
                ArenaStyleChainSystem.RegisterKill(world);
                return;
            }
        }

        private static void SetGameOver(World world)
        {
            VectorAudioService.PlayExplosion();
            foreach (var entity in world.Query<ArenaRunComponent>())
            {
                var run = world.GetComponent<ArenaRunComponent>(entity);
                run.IsGameOver = true;
                world.AddComponent(entity, run);
            }
            foreach (var entity in world.Query<UIModalStateComponent>())
            {
                var modal = world.GetComponent<UIModalStateComponent>(entity);
                modal.IsOpen = true;
                world.AddComponent(entity, modal);
            }
        }

        private static void RecordDefeatThreat(World world, Entity source, string fallbackName, UIPreviewShape fallbackShape, Color fallbackColor)
        {
            string name = fallbackName;
            UIPreviewShape shape = fallbackShape;
            Color color = fallbackColor;
            if (source != null && world.TryGetComponent<ArenaBossComponent>(source, out var boss))
            {
                var definition = ArenaBossArchetypes.Boss(boss.Kind);
                name = definition.Name;
                shape = UIPreviewShape.Octagon;
                color = definition.Color;
            }
            foreach (var run in world.Query<ArenaRunComponent>())
                world.AddComponent(run, new ArenaDefeatRecordComponent(name, shape, color));
        }

        private static UIPreviewShape ToPreviewShape(ArenaGlyphType glyph) => glyph switch
        {
            ArenaGlyphType.Triangle => UIPreviewShape.Triangle,
            ArenaGlyphType.Diamond => UIPreviewShape.Diamond,
            ArenaGlyphType.Octagon => UIPreviewShape.Octagon,
            ArenaGlyphType.Circle => UIPreviewShape.Circle,
            ArenaGlyphType.Pentagon => UIPreviewShape.Pentagon,
            ArenaGlyphType.Hexagon => UIPreviewShape.Hexagon,
            ArenaGlyphType.Plus => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        private static bool TryGetPlayer(World world, out Entity player, out Rectangle bounds)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent, ColliderComponent>())
            {
                player = entity;
                bounds = Bounds(world, entity);
                return true;
            }
            player = null;
            bounds = Rectangle.Empty;
            return false;
        }

        private static Rectangle Bounds(World world, Entity entity)
        {
            var pos = world.GetComponent<PositionComponent>(entity);
            var collider = world.GetComponent<ColliderComponent>(entity);
            return new Rectangle((int)pos.Value.X + collider.Bounds.X, (int)pos.Value.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
        }

        private static Rectangle SweptBounds(World world, Entity entity, Vector2 previousPosition)
        {
            var current = Bounds(world, entity);
            if (previousPosition == Vector2.Zero) return current;
            var collider = world.GetComponent<ColliderComponent>(entity);
            var previous = new Rectangle((int)previousPosition.X + collider.Bounds.X, (int)previousPosition.Y + collider.Bounds.Y, collider.Bounds.Width, collider.Bounds.Height);
            return Rectangle.Union(previous, current);
        }
    }

    public class ArenaPickupSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaStorySystem.IsInStoryRun(world))
            {
                foreach (var pickup in world.Query<ArenaPickupComponent>().ToList()) world.RemoveEntity(pickup);
                return;
            }
            if (ArenaRunSystem.IsGameOver(world) || ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaPauseSystem.IsPaused(world)) return;
            if (!TryGetPlayer(world, out var player, out var playerCenter)) return;
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaPickupComponent, PositionComponent>())
            {
                var pickup = world.GetComponent<ArenaPickupComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                Vector2 center = position.Value + new Vector2(4f, 4f);
                Vector2 toPlayer = playerCenter - center;
                float distance = toPlayer.Length();
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    if ((meta.EquippedMetaMask & 64) != 0) pickup.MagnetRange = 145f;
                    if (meta.CampaignMagnetRanks > 0) pickup.MagnetRange = Math.Max(pickup.MagnetRange, 88f + meta.CampaignMagnetRanks * 35f);
                }
                if (distance < pickup.MagnetRange && distance > 1f)
                {
                    position.Value += toPlayer / distance * pickup.MagnetSpeed * deltaTime;
                    world.AddComponent(entity, position);
                }
                if (distance < 13f)
                {
                    AddExperience(world, player);
                    removals.Add(entity);
                }
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static bool TryGetPlayer(World world, out Entity player, out Vector2 center)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            center = Vector2.Zero;
            return false;
        }

        private static void AddExperience(World world, Entity player)
        {
            if (!world.TryGetComponent<ArenaExperienceComponent>(player, out var experience)) return;
            experience.Current++;
            if (experience.Current >= experience.Required && !experience.Choosing)
            {
                experience.Choosing = true;
                var choices = ArenaProgressionSystem.AvailableUpgrades(world, player);
                experience.First = choices[0];
                experience.Second = choices[1];
                experience.Third = choices[2];
                experience.InputLockout = .35f;
            }
            world.AddComponent(player, experience);
            SyncSharedExperience(world, player, experience);
        }

        private static void SyncSharedExperience(World world, Entity player, ArenaExperienceComponent arenaExperience)
        {
            var experience = world.TryGetComponent<ExperienceComponent>(player, out var existing) ? existing : new ExperienceComponent(arenaExperience.Required);
            experience.Current = arenaExperience.Current;
            experience.Required = arenaExperience.Required;
            experience.Level = arenaExperience.Level;
            world.AddComponent(player, experience);
        }
    }

    public class ArenaDeathSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removals = new List<Entity>();
            // Death effects create pickup/shard/child entities; materialize before mutating the World's live list.
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent, PositionComponent>().ToList())
            {
                var stats = world.GetComponent<StatsComponent>(entity);
                var enemy = world.GetComponent<ArenaEnemyComponent>(entity);
                if (!stats.IsDead || enemy.IsResolved) continue;

                enemy.IsResolved = true;
                world.AddComponent(entity, enemy);
                VectorAudioService.PlayExplosion();
                Vector2 center = ArenaEnemySystem.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                if (!ArenaStorySystem.IsInStoryRun(world) && !world.HasComponent<ArenaNoExperienceDropComponent>(entity))
                {
                    int drops = world.HasComponent<ArenaBossComponent>(entity) ? 7 : 1;
                    for (int i = 0; i < drops; i++)
                    {
                        float angle = drops == 1 ? 0f : i * MathF.Tau / drops;
                        ArenaCombatSystem.SpawnPickup(world, center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (drops == 1 ? 0f : 22f), enemy.Role);
                    }
                }
                var visual = world.TryGetComponent<ArenaVisualComponent>(entity, out var existingVisual)
                    ? existingVisual : new ArenaVisualComponent(new Vector2(24f), Color.White, Color.Black);
                SpawnDeathBurst(world, center, visual.FillColor, visual.Glyph, enemy.Role, entity.Id);
                if (world.TryGetComponent<SplitOnDeathComponent>(entity, out var split))
                    SpawnSplitChildren(world, center, split);
                if (world.TryGetComponent<ArenaWormSegmentComponent>(entity, out var worm))
                    SplitWormAtDestroyedSegment(world, entity, worm);
                ArenaCombatSystem.IncrementKills(world);
                removals.Add(entity);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }

        private static void SpawnDeathBurst(World world, Vector2 center, Color accent, ArenaGlyphType glyph, ArenaEnemyRole role, int seed)
        {
            ArenaDeathEffectStyle style = role switch
            {
                ArenaEnemyRole.Chaser or ArenaEnemyRole.Seeker => ArenaDeathEffectStyle.ImpactStar,
                ArenaEnemyRole.Hunter or ArenaEnemyRole.Spikes => ArenaDeathEffectStyle.ShapeShatter,
                ArenaEnemyRole.Splitter or ArenaEnemyRole.Orbiter => ArenaDeathEffectStyle.PixelBurst,
                ArenaEnemyRole.Shooter => ArenaDeathEffectStyle.ShockCollapse,
                ArenaEnemyRole.Shielder => ArenaDeathEffectStyle.Hybrid,
                ArenaEnemyRole.Turret or ArenaEnemyRole.Warder => ArenaDeathEffectStyle.ShockCollapse,
                _ => ArenaDeathEffectStyle.Hybrid
            };
            if (style is ArenaDeathEffectStyle.ImpactStar or ArenaDeathEffectStyle.Hybrid)
            {
                for (int i = 0; i < (style == ArenaDeathEffectStyle.Hybrid ? 3 : 5); i++)
                {
                    float angle = seed * .37f + i * MathF.Tau / (style == ArenaDeathEffectStyle.Hybrid ? 3 : 5);
                    var shard = world.CreateEntity();
                    world.AddComponent(shard, new PositionComponent(center.X, center.Y));
                    world.AddComponent(shard, new ArenaShardComponent(new Vector2(MathF.Cos(angle), MathF.Sin(angle)), 145f, 13f, accent, .22f));
                }
            }
            if (style is ArenaDeathEffectStyle.ShockCollapse or ArenaDeathEffectStyle.Hybrid)
            {
                var ring = world.CreateEntity();
                world.AddComponent(ring, new PositionComponent(center.X, center.Y));
                world.AddComponent(ring, new ArenaDeathRingComponent(8f, style == ArenaDeathEffectStyle.Hybrid ? 92f : 126f, accent));
            }
            if (style == ArenaDeathEffectStyle.GhostStamp)
                SpawnDeathFragment(world, center + new Vector2(5f, 6f), Vector2.Zero, glyph, accent, 30f, .34f, 0f);
            if (style is ArenaDeathEffectStyle.ShapeShatter or ArenaDeathEffectStyle.PixelBurst or ArenaDeathEffectStyle.Hybrid)
            {
                int count = style == ArenaDeathEffectStyle.Hybrid ? 3 : style == ArenaDeathEffectStyle.PixelBurst ? 9 : 5;
                ArenaGlyphType fragmentGlyph = style == ArenaDeathEffectStyle.PixelBurst ? ArenaGlyphType.Square : glyph;
                for (int i = 0; i < count; i++)
                {
                    float angle = seed * .21f + i * MathF.Tau / count;
                    Vector2 velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (style == ArenaDeathEffectStyle.ShapeShatter ? 118f : 142f);
                    SpawnDeathFragment(world, center, velocity, fragmentGlyph, accent, style == ArenaDeathEffectStyle.PixelBurst ? 7f : 13f, .30f, style == ArenaDeathEffectStyle.PixelBurst ? 0f : angle);
                }
            }
        }

        private static void SpawnDeathFragment(World world, Vector2 center, Vector2 velocity, ArenaGlyphType glyph, Color color, float size, float lifetime, float rotation)
        {
            var fragment = world.CreateEntity();
            world.AddComponent(fragment, new PositionComponent(center.X - size * .5f, center.Y - size * .5f));
            world.AddComponent(fragment, new ArenaDeathFragmentComponent(velocity, color, lifetime));
            var visual = new ArenaVisualComponent(new Vector2(size), color, Color.Transparent, 0f, glyph) { Rotation = rotation };
            world.AddComponent(fragment, visual);
        }

        private static void SpawnSplitChildren(World world, Vector2 center, SplitOnDeathComponent split)
        {
            for (int i = 0; i < split.Count; i++)
            {
                float angle = i * MathF.Tau / split.Count;
                var child = world.CreateEntity();
                world.AddComponent(child, new PositionComponent(center.X + MathF.Cos(angle) * 8f, center.Y + MathF.Sin(angle) * 8f));
                world.AddComponent(child, new VelocityComponent());
                world.AddComponent(child, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(child, new StatsComponent(split.ChildHealth, 1f, 0f, 1f));
                world.AddComponent(child, new EnemyComponent());
                world.AddComponent(child, new FactionComponent(Faction.Enemy));
                world.AddComponent(child, new DeathDespawnComponent(1f));
                world.AddComponent(child, new ArenaEnemyComponent(ArenaEnemyRole.Hunter, split.ChildSpeed));
                world.AddComponent(child, new ArenaVisualComponent(new Vector2(12, 12), new Color(213, 150, 239), Color.Black, 1f, ArenaGlyphType.Triangle));
            }
        }

        private static void SplitWormAtDestroyedSegment(World world, Entity destroyed, ArenaWormSegmentComponent worm)
        {
            // Only the direct child needs to become a new head; its own followers remain connected to it.
            foreach (var segment in world.Query<FollowEntityComponent, ArenaWormSegmentComponent>().ToList())
            {
                var follow = world.GetComponent<FollowEntityComponent>(segment);
                if (follow.LeaderId != destroyed.Id) continue;
                world.RemoveComponent<FollowEntityComponent>(segment);
                world.AddComponent(segment, new SeekTargetComponent(Faction.Player));
                world.AddComponent(segment, new ArenaLeapChargeComponent(.9f));
                if (world.TryGetComponent<ArenaEnemyComponent>(segment, out var enemy))
                {
                    enemy.Speed = worm.HeadSpeed;
                    world.AddComponent(segment, enemy);
                }
            }
        }
    }

    public class ArenaFeedbackSystem
    {
        public void Update(World world, float deltaTime)
        {
            var removals = new List<Entity>();
            foreach (var entity in world.Query<ArenaMuzzleFlashComponent>())
            {
                var flash = world.GetComponent<ArenaMuzzleFlashComponent>(entity);
                flash.Lifetime -= deltaTime;
                if (flash.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, flash);
            }
            foreach (var entity in world.Query<ArenaSpawnTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaSpawnTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in world.Query<ArenaDashTelegraphComponent>())
            {
                var telegraph = world.GetComponent<ArenaDashTelegraphComponent>(entity);
                telegraph.Lifetime -= deltaTime;
                if (telegraph.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, telegraph);
            }
            foreach (var entity in world.Query<ArenaShardComponent, PositionComponent>())
            {
                var shard = world.GetComponent<ArenaShardComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                shard.Lifetime -= deltaTime;
                position.Value += shard.Direction * shard.Speed * deltaTime;
                if (shard.Lifetime <= 0f) removals.Add(entity); else { world.AddComponent(entity, shard); world.AddComponent(entity, position); }
            }
            foreach (var entity in world.Query<ArenaSplatterComponent>())
            {
                var splatter = world.GetComponent<ArenaSplatterComponent>(entity);
                splatter.Lifetime -= deltaTime;
                if (splatter.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, splatter);
            }
            foreach (var entity in world.Query<ArenaDeathFragmentComponent, PositionComponent, ArenaVisualComponent>())
            {
                var fragment = world.GetComponent<ArenaDeathFragmentComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var visual = world.GetComponent<ArenaVisualComponent>(entity);
                fragment.Lifetime -= deltaTime;
                position.Value += fragment.Velocity * deltaTime;
                fragment.Velocity *= MathF.Exp(-deltaTime * 6f);
                float fade = MathHelper.Clamp(fragment.Lifetime / fragment.InitialLifetime, 0f, 1f);
                visual.FillColor = new Color(fragment.Color.R, fragment.Color.G, fragment.Color.B, (byte)(fade * 255f));
                visual.Rotation += deltaTime * 5f;
                if (fragment.Lifetime <= 0f) removals.Add(entity); else { world.AddComponent(entity, fragment); world.AddComponent(entity, position); world.AddComponent(entity, visual); }
            }
            foreach (var entity in world.Query<ArenaDeathRingComponent>())
            {
                var ring = world.GetComponent<ArenaDeathRingComponent>(entity);
                ring.Lifetime -= deltaTime;
                ring.Radius += ring.Growth * deltaTime;
                if (ring.Lifetime <= 0f) removals.Add(entity); else world.AddComponent(entity, ring);
            }
            foreach (var entity in world.Query<ArenaHurtFeedbackComponent>())
            {
                var hurt = world.GetComponent<ArenaHurtFeedbackComponent>(entity);
                hurt.Lifetime -= deltaTime;
                if (hurt.Lifetime <= 0f) world.RemoveComponent<ArenaHurtFeedbackComponent>(entity); else world.AddComponent(entity, hurt);
            }
            foreach (var entity in world.Query<ArenaBrainGhostComponent>())
            {
                var ghost = world.GetComponent<ArenaBrainGhostComponent>(entity);
                ghost.Remaining -= deltaTime;
                ghost.ContactCooldown = Math.Max(0f, ghost.ContactCooldown - deltaTime);
                if (ghost.Remaining <= 0f) removals.Add(entity); else world.AddComponent(entity, ghost);
            }
            foreach (var entity in removals) world.RemoveEntity(entity);
        }
    }

    public class ArenaProgressionSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaStorySystem.IsInStoryRun(world))
            {
                bool isStoryPaused = ArenaPauseSystem.IsPaused(world);
                foreach (var pauseEntity in world.Query<GameplayPauseComponent>()) world.AddComponent(pauseEntity, new GameplayPauseComponent(isStoryPaused));
                foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent, UIScreenComponent>())
                {
                    var experience = world.GetComponent<ArenaExperienceComponent>(player); experience.Choosing = false; world.AddComponent(player, experience);
                    var screen = world.GetComponent<UIScreenComponent>(player); screen.Visible = false; world.AddComponent(player, screen);
                }
                foreach (var menuEntity in world.Query<UISelectionMenuComponent, ArenaUpgradeMenuComponent>())
                {
                    var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity); menu.Visible = false; world.AddComponent(menuEntity, menu);
                }
                return;
            }
            bool upgradeOpen = IsUpgradeOpen(world);
            bool isPaused = upgradeOpen || ArenaPauseSystem.IsPaused(world);
            foreach (var pauseEntity in world.Query<GameplayPauseComponent>())
                world.AddComponent(pauseEntity, new GameplayPauseComponent(isPaused));
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
            {
                var experience = world.GetComponent<ArenaExperienceComponent>(player);
                var screen = world.GetComponent<UIScreenComponent>(player);
                screen.Visible = experience.Choosing;
                world.AddComponent(player, screen);
                if (!experience.Choosing) continue;
                experience.InputLockout = Math.Max(0f, experience.InputLockout - deltaTime);
                foreach (var inputEntity in world.Query<InputComponent>())
                {
                    var input = world.GetComponent<InputComponent>(inputEntity);
                    input.Movement = Vector2.Zero;
                    world.AddComponent(inputEntity, input);
                }
                // Freeze every already-moving body before movement systems run this frame.
                foreach (var entity in world.Query<VelocityComponent>())
                {
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                }
                var cursor = world.GetComponent<UISelectionCursorComponent>(player);
                var command = world.GetComponent<UISelectionCommandComponent>(player);
                cursor.Count = 3;
                experience.SelectedIndex = cursor.Index;
                int choice = experience.InputLockout <= 0f && command.Confirm ? experience.SelectedIndex + 1 : 0;
                if (choice != 0)
                {
                    ApplyUpgrade(world, player, choice == 1 ? experience.First : choice == 2 ? experience.Second : experience.Third);
                    experience.Current -= experience.Required;
                    experience.Level++;
                    experience.Required = 6 + experience.Level * 3;
                    experience.Choosing = false;
                }
                // Persist the lockout countdown and selection cursor even before a choice is made.
                world.AddComponent(player, experience);
                cursor.Index = experience.SelectedIndex;
                world.AddComponent(player, cursor);
                var sharedExperience = world.TryGetComponent<ExperienceComponent>(player, out var existing) ? existing : new ExperienceComponent(experience.Required);
                sharedExperience.Current = experience.Current;
                sharedExperience.Required = experience.Required;
                sharedExperience.Level = experience.Level;
                world.AddComponent(player, sharedExperience);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaUpgradeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaExperienceComponent experience = default;
                foreach (var experiencePlayer in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(experiencePlayer); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaUpgradeMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaExperienceComponent experience = default;
                foreach (var experiencePlayer in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(experiencePlayer); break; }
                menu.Visible = experience.Choosing;
                menu.Title = "LEVEL UP // CHOOSE A MODULE";
                Entity player = null;
                foreach (var candidate in world.Query<PlayerComponent, ArenaExperienceComponent>()) { player = candidate; break; }
                menu.Entries = new[] { UpgradeLabel(world, player, experience.First), UpgradeLabel(world, player, experience.Second), UpgradeLabel(world, player, experience.Third) };
                menu.Details = new[] { UpgradeDescription(experience.First) + "\nA / ENTER SELECT", UpgradeDescription(experience.Second) + "\nA / ENTER SELECT", UpgradeDescription(experience.Third) + "\nA / ENTER SELECT" };
                menu.EntryPreviewShapes = new[] { UpgradePreview(experience.First), UpgradePreview(experience.Second), UpgradePreview(experience.Third) };
                menu.EntryPreviewColors = new[] { UpgradeColor(experience.First), UpgradeColor(experience.Second), UpgradeColor(experience.Third) };
                menu.EntryCurrentRanks = new[] { UpgradeRank(world, player, experience.First), UpgradeRank(world, player, experience.Second), UpgradeRank(world, player, experience.Third) };
                menu.EntryMaxRanks = new[] { UpgradeMaxRank(experience.First), UpgradeMaxRank(experience.Second), UpgradeMaxRank(experience.Third) };
                menu.HorizontalLayout = true;
                menu.UseLargeCardLayout = true;
                menu.SelectedIndex = experience.SelectedIndex;
                menu.ShowControls = false;
                world.AddComponent(entity, menu);
            }
        }

        public static bool IsUpgradeOpen(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
                return world.GetComponent<ArenaExperienceComponent>(player).Choosing;
            return false;
        }

        private static readonly Random UpgradeRandom = new Random();

        /// <summary>
        /// Three distinct random upgrade offers from the upgrades the player can still rank up.
        /// Pads with ReinforcedHull (a heal) when fewer than three remain.
        /// </summary>
        internal static ArenaUpgradeKind[] AvailableUpgrades(World world, Entity player, Random random = null)
        {
            var available = new List<ArenaUpgradeKind>
            {
                ArenaUpgradeKind.RapidFire, ArenaUpgradeKind.PowerShot, ArenaUpgradeKind.SpreadShot,
                ArenaUpgradeKind.PiercingRounds, ArenaUpgradeKind.SwiftBolts, ArenaUpgradeKind.AbilityCapacitor,
                ArenaUpgradeKind.BlastRadius, ArenaUpgradeKind.DashDrive, ArenaUpgradeKind.ReinforcedHull
            };
            if (world.TryGetComponent<ArenaLoadoutComponent>(player, out var loadout) &&
                (loadout.Primary == ArenaLoadoutWeapon.RayGun || loadout.Secondary == ArenaLoadoutWeapon.RayGun))
                available.Add(ArenaUpgradeKind.RayCapacitor);
            if (world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null)
                available = available.Where(upgrade => (int)upgrade >= ranks.Ranks.Length || ranks.Ranks[(int)upgrade] < UpgradeMaxRank(upgrade)).ToList();
            random ??= UpgradeRandom;
            // Fisher-Yates shuffle, then take the first three distinct upgrades.
            for (int i = available.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (available[i], available[j]) = (available[j], available[i]);
            }
            var offers = available.Take(3).ToList();
            while (offers.Count < 3) offers.Add(ArenaUpgradeKind.ReinforcedHull);
            return offers.ToArray();
        }

        private static string Describe(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "RAPID FIRE  // faster primary shots",
            ArenaUpgradeKind.PowerShot => "POWER SHOT  // +1 primary damage",
            ArenaUpgradeKind.SpreadShot => "SPLIT SHOT  // add two side rounds",
            ArenaUpgradeKind.RayCapacitor => "RAY CAPACITOR  // ray recharges faster",
            ArenaUpgradeKind.PiercingRounds => "PIERCING ROUNDS  // shots pass through +1 target",
            ArenaUpgradeKind.SwiftBolts => "SWIFT BOLTS  // projectile speed +45",
            ArenaUpgradeKind.AbilityCapacitor => "ABILITY CAPACITOR  // ability recharges faster",
            ArenaUpgradeKind.BlastRadius => "BLAST RADIUS  // pulse and bomb area +20",
            ArenaUpgradeKind.DashDrive => "DASH DRIVE  // recharge faster and travel farther",
            _ => "REINFORCED HULL  // restore 2 health"
        };

        internal static string UpgradeName(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "RAPID FIRE",
            ArenaUpgradeKind.PowerShot => "POWER SHOT",
            ArenaUpgradeKind.SpreadShot => "SPLIT SHOT",
            ArenaUpgradeKind.RayCapacitor => "RAY CAPACITOR",
            ArenaUpgradeKind.PiercingRounds => "PIERCING ROUNDS",
            ArenaUpgradeKind.SwiftBolts => "SWIFT BOLTS",
            ArenaUpgradeKind.AbilityCapacitor => "ABILITY CAPACITOR",
            ArenaUpgradeKind.BlastRadius => "BLAST RADIUS",
            ArenaUpgradeKind.DashDrive => "DASH DRIVE",
            _ => "REINFORCED HULL"
        };

        internal static string UpgradeDescription(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "Increase primary firing cadence.",
            ArenaUpgradeKind.PowerShot => "Increase primary projectile damage.",
            ArenaUpgradeKind.SpreadShot => "Add two extra side rounds per level.",
            ArenaUpgradeKind.PiercingRounds => "Each projectile pierces one additional enemy.",
            ArenaUpgradeKind.SwiftBolts => "Increase projectile travel speed by 45.",
            ArenaUpgradeKind.AbilityCapacitor => "Shorten the equipped ability's recharge.",
            ArenaUpgradeKind.RayCapacitor => "Shorten secondary ray recharge.",
            ArenaUpgradeKind.BlastRadius => "Increase bomb and pulse radius by 20.",
            ArenaUpgradeKind.DashDrive => "Shorten recharge and extend dash distance.",
            _ => "Restore two points of hull integrity."
        };

        internal static UIPreviewShape UpgradePreview(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => UIPreviewShape.Triangle,
            ArenaUpgradeKind.PowerShot => UIPreviewShape.Octagon,
            ArenaUpgradeKind.SpreadShot => UIPreviewShape.Diamond,
            ArenaUpgradeKind.PiercingRounds => UIPreviewShape.Hexagon,
            ArenaUpgradeKind.SwiftBolts => UIPreviewShape.Triangle,
            ArenaUpgradeKind.AbilityCapacitor => UIPreviewShape.Circle,
            ArenaUpgradeKind.RayCapacitor => UIPreviewShape.Diamond,
            ArenaUpgradeKind.BlastRadius => UIPreviewShape.Circle,
            ArenaUpgradeKind.DashDrive => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        internal static Color UpgradeColor(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => new Color(248, 221, 112),
            ArenaUpgradeKind.PowerShot => new Color(244, 126, 104),
            ArenaUpgradeKind.SpreadShot => new Color(157, 226, 213),
            ArenaUpgradeKind.PiercingRounds => new Color(135, 218, 255),
            ArenaUpgradeKind.SwiftBolts => new Color(255, 185, 95),
            ArenaUpgradeKind.AbilityCapacitor => new Color(178, 121, 235),
            ArenaUpgradeKind.RayCapacitor => new Color(247, 230, 183),
            ArenaUpgradeKind.BlastRadius => new Color(255, 142, 97),
            ArenaUpgradeKind.DashDrive => new Color(124, 228, 240),
            _ => new Color(192, 255, 203)
        };

        internal static int UpgradeMaxRank(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire or ArenaUpgradeKind.PowerShot or ArenaUpgradeKind.ReinforcedHull => 4,
            ArenaUpgradeKind.SpreadShot or ArenaUpgradeKind.PiercingRounds or ArenaUpgradeKind.SwiftBolts or
                ArenaUpgradeKind.AbilityCapacitor or ArenaUpgradeKind.RayCapacitor or ArenaUpgradeKind.BlastRadius or ArenaUpgradeKind.DashDrive => 3,
            _ => 1
        };

        internal static string UpgradeLabel(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            int rank = 0;
            if (player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length)
                rank = ranks.Ranks[(int)upgrade];
            return $"{UpgradeName(upgrade)}  {rank}/{UpgradeMaxRank(upgrade)}";
        }

        private static int UpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            if (player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) &&
                ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length)
                return ranks.Ranks[(int)upgrade];
            return 0;
        }

        internal static void ApplyUpgrade(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            var ranks = world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var existingRanks) ? existingRanks : new ArenaUpgradeRanksComponent();
            if (ranks.Ranks == null || ranks.Ranks.Length != Enum.GetValues(typeof(ArenaUpgradeKind)).Length) ranks = new ArenaUpgradeRanksComponent();
            int index = (int)upgrade;
            if (ranks.Ranks[index] >= UpgradeMaxRank(upgrade)) return;
            ranks.Ranks[index]++;
            world.AddComponent(player, ranks);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel++; break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage += 1f; break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel++; break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel++; break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus += 45f; break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval = Math.Max(.35f, weapon.SecondaryInterval - .2f); break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval = Math.Max(3f, weapon.AbilityInterval - .8f); break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus += 20f; break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = Math.Max(.22f, dash.CooldownDuration - .06f); dash.DistanceLevel++; world.AddComponent(player, dash); }
                    break;
                case ArenaUpgradeKind.ReinforcedHull:
                    if (world.TryGetComponent<StatsComponent>(player, out var stats)) { stats.Health = Math.Min(stats.MaxHealth, stats.Health + 2f); world.AddComponent(player, stats); }
                    break;
            }
                world.AddComponent(player, weapon);
        }

        internal static void ChangeUpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade, int direction)
        {
            if (direction > 0) { ApplyUpgrade(world, player, upgrade); return; }
            if (!world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) || ranks.Ranks == null) return;
            int index = (int)upgrade;
            if (index >= ranks.Ranks.Length || ranks.Ranks[index] <= 0) return;
            ranks.Ranks[index]--;
            world.AddComponent(player, ranks);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel = Math.Max(0, weapon.FireRateLevel - 1); break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage = Math.Max(0f, weapon.ProjectileDamage - 1f); break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel = Math.Max(0, weapon.SpreadLevel - 1); break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel = Math.Max(0, weapon.PierceLevel - 1); break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus = Math.Max(0f, weapon.ProjectileSpeedBonus - 45f); break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval += .2f; break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval += .8f; break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus = Math.Max(0f, weapon.AreaRadiusBonus - 20f); break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration += .06f; dash.DistanceLevel = Math.Max(0, dash.DistanceLevel - 1); world.AddComponent(player, dash); }
                    break;
            }
            world.AddComponent(player, weapon);
        }
    }

    public class ArenaDebugSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            bool toggle = keyboard.IsKeyDown(Keys.F3) && _previousKeyboard.IsKeyUp(Keys.F3);
            var gamePad = GamePad.GetState(PlayerIndex.One);
            ArenaDebugComponent debug = default;
            Entity state = null;
            foreach (var entity in world.Query<ArenaDebugComponent>()) { state = entity; debug = world.GetComponent<ArenaDebugComponent>(entity); break; }
            if (state != null && toggle) { debug.Enabled = !debug.Enabled; world.AddComponent(state, debug); }
            ArenaDebugSandboxComponent sandboxState = default;
            bool sandbox = state != null && world.TryGetComponent<ArenaDebugSandboxComponent>(state, out sandboxState) && sandboxState.Active;
            if (state != null && world.TryGetComponent<UIScreenComponent>(state, out var sandboxScreen))
            {
                sandboxScreen.Visible = sandbox && sandboxState.MenuOpen;
                world.AddComponent(state, sandboxScreen);
            }
            if (sandbox)
            {
                bool menuToggle = (keyboard.IsKeyDown(Keys.M) && _previousKeyboard.IsKeyUp(Keys.M)) ||
                    (gamePad.IsConnected && gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);
                if (menuToggle) { sandboxState.MenuOpen = !sandboxState.MenuOpen; sandboxState.Selection = 0; world.AddComponent(state, sandboxState); }
                if (sandboxState.MenuOpen)
                {
                    int roleCount = Enum.GetValues(typeof(ArenaEnemyRole)).Length;
                    int count = sandboxState.Page == 0 ? 3 : sandboxState.Page == 1 ? roleCount + 3 : sandboxState.Page == 2 ? Enum.GetValues(typeof(ArenaUpgradeKind)).Length : sandboxState.Page == 3 ? 3 : sandboxState.Page == 4 || sandboxState.Page == 5 ? Enum.GetValues(typeof(ArenaLoadoutWeapon)).Length : Enum.GetValues(typeof(ArenaLoadoutAbility)).Length;
                    int step = sandboxState.Page == 1 ? 4 : 1;
                    int mouseSelection = FindDebugPointerSelection(sandboxState, count, new Point(mouse.X, mouse.Y));
                    if (mouseSelection >= 0) sandboxState.Selection = mouseSelection;
                    if ((keyboard.IsKeyDown(Keys.Down) && _previousKeyboard.IsKeyUp(Keys.Down)) || (gamePad.DPad.Down == ButtonState.Pressed && _previousGamePad.DPad.Down == ButtonState.Released)) sandboxState.Selection = (sandboxState.Selection + step) % count;
                    if ((keyboard.IsKeyDown(Keys.Up) && _previousKeyboard.IsKeyUp(Keys.Up)) || (gamePad.DPad.Up == ButtonState.Pressed && _previousGamePad.DPad.Up == ButtonState.Released)) sandboxState.Selection = (sandboxState.Selection + count - step) % count;
                    bool right = (keyboard.IsKeyDown(Keys.Right) && _previousKeyboard.IsKeyUp(Keys.Right)) || (gamePad.DPad.Right == ButtonState.Pressed && _previousGamePad.DPad.Right == ButtonState.Released);
                    bool left = (keyboard.IsKeyDown(Keys.Left) && _previousKeyboard.IsKeyUp(Keys.Left)) || (gamePad.DPad.Left == ButtonState.Pressed && _previousGamePad.DPad.Left == ButtonState.Released);
                    if (sandboxState.Page == 1 && right) sandboxState.Selection = (sandboxState.Selection + 1) % count;
                    if (sandboxState.Page == 1 && left) sandboxState.Selection = (sandboxState.Selection + count - 1) % count;
                    bool accept = (keyboard.IsKeyDown(Keys.Enter) && _previousKeyboard.IsKeyUp(Keys.Enter)) || (gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released) ||
                                  (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && mouseSelection >= 0);
                    bool back = (keyboard.IsKeyDown(Keys.Back) && _previousKeyboard.IsKeyUp(Keys.Back)) || (keyboard.IsKeyDown(Keys.Delete) && _previousKeyboard.IsKeyUp(Keys.Delete)) || (gamePad.Buttons.B == ButtonState.Pressed && _previousGamePad.Buttons.B == ButtonState.Released);
                    if (back) { sandboxState.Page = sandboxState.Page >= 4 ? 3 : 0; sandboxState.Selection = 0; }
                    else if (accept && sandboxState.Page == 0) { sandboxState.Page = sandboxState.Selection + 1; sandboxState.Selection = 0; }
                    else if (accept && sandboxState.Page == 1)
                    {
                        int index = sandboxState.Selection;
                        if (index < Enum.GetValues(typeof(ArenaEnemyRole)).Length)
                        {
                            Vector2 playerPosition = new Vector2(480, 270);
                            foreach (var player in world.Query<PlayerComponent, PositionComponent>()) { playerPosition = world.GetComponent<PositionComponent>(player).Value; break; }
                            ArenaRunSystem.SpawnEnemy(world, new Rectangle(0, 0, 960, 540), (ArenaEnemyRole)index, playerPosition);
                        }
                        else if (index < roleCount + 3)
                        {
                            int bossIndex = index - roleCount;
                            int wave = bossIndex == 0 ? 5 : bossIndex == 1 ? 10 : 15;
                            foreach (var runEntity in world.Query<ArenaRunComponent>()) { var run = world.GetComponent<ArenaRunComponent>(runEntity); run.Wave = wave; run.SpawnRemaining = 0; run.BossSpawnedWave = -1; world.AddComponent(runEntity, run); }
                        }
                    }
                    else if (sandboxState.Page == 2 && (left || right))
                    {
                        foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent>())
                            ArenaProgressionSystem.ChangeUpgradeRank(world, player, (ArenaUpgradeKind)sandboxState.Selection, right ? 1 : -1);
                    }
                    else if (accept && sandboxState.Page == 3) { sandboxState.Page = sandboxState.Selection + 4; sandboxState.Selection = 0; }
                    else if (accept && (sandboxState.Page == 4 || sandboxState.Page == 5 || sandboxState.Page == 6))
                    {
                        foreach (var player in world.Query<PlayerComponent, ArenaLoadoutComponent>())
                        {
                            var loadout = world.GetComponent<ArenaLoadoutComponent>(player);
                            if (sandboxState.Page == 4) loadout.Primary = (ArenaLoadoutWeapon)sandboxState.Selection;
                            else if (sandboxState.Page == 5) loadout.Secondary = (ArenaLoadoutWeapon)sandboxState.Selection;
                            else loadout.Ability = (ArenaLoadoutAbility)sandboxState.Selection;
                            world.AddComponent(player, loadout);
                        }
                    }
                    world.AddComponent(state, sandboxState);
                }
            }
            foreach (var menuEntity in world.Query<UISelectionMenuComponent, ArenaDebugMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity);
                menu.Visible = sandbox && sandboxState.MenuOpen;
                menu.SelectedIndex = sandboxState.Selection;
                menu.ShowControls = true;
                menu.HorizontalLayout = false;
                menu.GridColumns = 0;
                menu.UseLoadoutLayout = false;
                menu.UseUpgradeTableLayout = false;
                menu.EntryPreviewShapes = Array.Empty<UIPreviewShape>();
                menu.EntryPreviewColors = Array.Empty<Color>();
                menu.EntryCurrentRanks = Array.Empty<int>();
                menu.EntryMaxRanks = Array.Empty<int>();
                if (sandboxState.Page == 0)
                {
                    menu.Title = "SANDBOX // M CLOSE";
                    menu.Entries = new[] { "ENEMIES + BOSSES", "RUN UPGRADES", "WEAPONS + ABILITIES" };
                    menu.Details = new[] { "Choose a hostile design or any boss to spawn in the arena.", "Inspect and change every in-run upgrade rank.", "Swap equipped weapons and abilities while testing." };
                }
                else if (sandboxState.Page == 1)
                {
                    menu.Title = "SANDBOX // ENEMIES + BOSSES // DELETE BACK";
                    string[] all = Enum.GetNames(typeof(ArenaEnemyRole));
                    menu.Entries = all.Concat(new[] { "THE WATCHER", "THE DIVIDER", "THE FALSE MIND" }).ToArray();
                    menu.EntryPreviewShapes = new UIPreviewShape[all.Length + 3];
                    menu.EntryPreviewColors = new Color[all.Length + 3];
                    for (int i = 0; i < all.Length; i++) { var definition = ArenaArchetypes.Enemy((ArenaEnemyRole)i); menu.EntryPreviewShapes[i] = ToPreviewShape(definition.Glyph); menu.EntryPreviewColors[i] = definition.Color; }
                    for (int i = 0; i < 3; i++) { var definition = ArenaBossArchetypes.Boss((ArenaBossKind)i); menu.EntryPreviewShapes[all.Length + i] = UIPreviewShape.Octagon; menu.EntryPreviewColors[all.Length + i] = definition.Color; }
                    menu.Details = new[] { "Arrow keys / D-pad move the grid. ENTER / A spawns the selected card." };
                    menu.GridColumns = 4;
                }
                else if (sandboxState.Page == 2)
                {
                    menu.Title = "SANDBOX // RUN UPGRADES // DELETE BACK";
                    var upgrades = Enum.GetValues(typeof(ArenaUpgradeKind)).Cast<ArenaUpgradeKind>().ToArray();
                    Entity player = null;
                    foreach (var candidate in world.Query<PlayerComponent, ArenaWeaponComponent>()) { player = candidate; break; }
                    menu.Entries = upgrades.Select(ArenaProgressionSystem.UpgradeName).ToArray();
                    menu.Details = upgrades.Select(ArenaProgressionSystem.UpgradeDescription).ToArray();
                    menu.EntryPreviewShapes = upgrades.Select(ArenaProgressionSystem.UpgradePreview).ToArray();
                    menu.EntryPreviewColors = upgrades.Select(ArenaProgressionSystem.UpgradeColor).ToArray();
                    menu.EntryCurrentRanks = upgrades.Select(upgrade => UpgradeRank(world, player, upgrade)).ToArray();
                    menu.EntryMaxRanks = upgrades.Select(ArenaProgressionSystem.UpgradeMaxRank).ToArray();
                    menu.UseUpgradeTableLayout = true;
                    menu.ShowControls = false;
                }
                else if (sandboxState.Page == 3)
                {
                    menu.Title = "SANDBOX // LOADOUT TEST // DELETE BACK";
                    menu.Entries = new[] { "PRIMARY WEAPON", "SECONDARY WEAPON", "ABILITY" };
                    menu.Details = new[] { "Swap the right-trigger weapon.", "Swap the left-trigger weapon.", "Swap the right-bumper ability." };
                }
                else if (sandboxState.Page == 4 || sandboxState.Page == 5)
                {
                    bool primary = sandboxState.Page == 4;
                    var weapons = Enum.GetValues(typeof(ArenaLoadoutWeapon)).Cast<ArenaLoadoutWeapon>().ToArray();
                    menu.Title = primary ? "SANDBOX // PRIMARY WEAPON // DELETE BACK" : "SANDBOX // SECONDARY WEAPON // DELETE BACK";
                    menu.Entries = weapons.Select(w => ArenaLoadouts.Weapon(w).Name).ToArray();
                    menu.Details = weapons.Select(w => ArenaLoadouts.Weapon(w).Description).ToArray();
                    menu.EntryPreviewShapes = weapons.Select(WeaponPreview).ToArray();
                    menu.EntryPreviewColors = weapons.Select(w => ArenaLoadouts.Weapon(w).Color).ToArray();
                    menu.GridColumns = 3;
                }
                else
                {
                    var abilities = Enum.GetValues(typeof(ArenaLoadoutAbility)).Cast<ArenaLoadoutAbility>().ToArray();
                    menu.Title = "SANDBOX // ABILITY // DELETE BACK";
                    menu.Entries = abilities.Select(a => ArenaLoadouts.Ability(a).Name).ToArray();
                    menu.Details = abilities.Select(a => ArenaLoadouts.Ability(a).Description).ToArray();
                    menu.EntryPreviewShapes = abilities.Select(AbilityPreview).ToArray();
                    menu.EntryPreviewColors = abilities.Select(AbilityColor).ToArray();
                    menu.GridColumns = 3;
                }
                world.AddComponent(menuEntity, menu);
            }
            int enemies = 0, projectiles = 0, beams = 0, freezeFields = 0, blackHoles = 0;
            foreach (var entity in world.Query<ArenaEnemyComponent, StatsComponent>()) if (!world.GetComponent<StatsComponent>(entity).IsDead) enemies++;
            foreach (var entity in world.Query<ArenaProjectileComponent>()) projectiles++;
            foreach (var entity in world.Query<TelegraphedLineHazardComponent>()) beams++;
            foreach (var entity in world.Query<ArenaFreezeFieldComponent>()) freezeFields++;
            foreach (var entity in world.Query<ArenaBlackHoleComponent>()) blackHoles++;
            foreach (var entity in world.Query<UITextComponent, ArenaDebugTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                text.Text = debug.Enabled
                    ? $"DEBUG SANDBOX {(sandbox ? "ACTIVE" : "OVERLAY")}  |  M OPEN PANEL\nENTITIES {world.GetEntities().Count}  ENEMIES {enemies}  PROJECTILES {projectiles}  BEAMS {beams}\nEFFECTS  FREEZE {freezeFields}  BLACK HOLE {blackHoles}\nPAD {(gamePad.IsConnected ? "CONNECTED" : "NONE")}  AIM {gamePad.ThumbSticks.Right.X:0.00}, {-gamePad.ThumbSticks.Right.Y:0.00}\nTRIGGERS L {gamePad.Triggers.Left:0.00}  R {gamePad.Triggers.Right:0.00}"
                    : string.Empty;
                world.AddComponent(entity, text);
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            _previousMouse = mouse;
        }

        private static int FindDebugPointerSelection(ArenaDebugSandboxComponent sandbox, int count, Point point)
        {
            var bounds = new Rectangle(260, 110, 760, 500);
            if (!bounds.Contains(point)) return -1;
            if (sandbox.Page == 0)
            {
                int index = (point.Y - (bounds.Y + 38)) / 26;
                return index >= 0 && index < 3 ? index : -1;
            }
            if (sandbox.Page == 1)
            {
                const int columns = 4, gap = 10;
                int rows = (count + columns - 1) / columns;
                int cardWidth = (bounds.Width - 28 - gap * (columns - 1)) / columns;
                int cardHeight = Math.Max(72, (bounds.Height - 70 - gap * (rows - 1)) / Math.Max(1, rows));
                int column = (point.X - (bounds.X + 14)) / (cardWidth + gap);
                int row = (point.Y - (bounds.Y + 42)) / (cardHeight + gap);
                int index = row * columns + column;
                return column >= 0 && column < columns && row >= 0 && index < count ? index : -1;
            }
            if (sandbox.Page == 2)
            {
                int index = (point.Y - (bounds.Y + 42)) / 62;
                return index >= 0 && index < count ? index : -1;
            }
            if (sandbox.Page >= 4)
            {
                const int columns = 3, gap = 10;
                int rows = (count + columns - 1) / columns;
                int cardWidth = (bounds.Width - 28 - gap * (columns - 1)) / columns;
                int cardHeight = Math.Max(72, (bounds.Height - 70 - gap * (rows - 1)) / Math.Max(1, rows));
                int column = (point.X - (bounds.X + 14)) / (cardWidth + gap);
                int row = (point.Y - (bounds.Y + 42)) / (cardHeight + gap);
                int index = row * columns + column;
                return column is >= 0 and < columns && row >= 0 && index < count ? index : -1;
            }
            return -1;
        }

        private static UIPreviewShape ToPreviewShape(ArenaGlyphType glyph) => glyph switch
        {
            ArenaGlyphType.Triangle => UIPreviewShape.Triangle,
            ArenaGlyphType.Diamond or ArenaGlyphType.Pickup => UIPreviewShape.Diamond,
            ArenaGlyphType.Octagon => UIPreviewShape.Octagon,
            ArenaGlyphType.Circle => UIPreviewShape.Circle,
            ArenaGlyphType.Pentagon => UIPreviewShape.Pentagon,
            ArenaGlyphType.Hexagon => UIPreviewShape.Hexagon,
            ArenaGlyphType.Plus => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        private static int UpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            return player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length
                ? ranks.Ranks[(int)upgrade] : 0;
        }

        private static UIPreviewShape WeaponPreview(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.RayGun => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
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
    }

    public class ArenaRestartSystem
    {
        private readonly ECS_Base.Game1 _game;
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;

        public ArenaRestartSystem(ECS_Base.Game1 game)
        {
            _game = game;
        }

        public void Update(World world)
        {
            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            var mouse = Mouse.GetState();
            if (ArenaRunSystem.IsGameOver(world) && !ArenaStorySystem.IsInStoryRun(world))
            {
                bool restart = (keyboard.IsKeyDown(Keys.R) && _previousKeyboard.IsKeyUp(Keys.R)) ||
                               (gamePad.IsConnected && gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePad.Buttons.Start == ButtonState.Released) ||
                               (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && new Rectangle(288, 530, 704, 45).Contains(mouse.Position));
                bool mainMenu = (keyboard.IsKeyDown(Keys.M) && _previousKeyboard.IsKeyUp(Keys.M)) ||
                                (keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape)) ||
                                (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && new Rectangle(288, 586, 704, 45).Contains(mouse.Position));
                if (restart)
                {
                    bool sandbox = world.Query<ArenaDebugSandboxComponent>().Any(entity => world.GetComponent<ArenaDebugSandboxComponent>(entity).Active);
                    if (sandbox) _game.RequestRestartIntoSandbox(); else _game.RequestRestartIntoGameplay();
                }
                else if (mainMenu) _game.RequestRestart();
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            _previousMouse = mouse;
        }
    }
}
