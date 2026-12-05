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
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            var mouse = InputDevices.Mouse();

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

            // Pause is rebindable (Settings > Controls); Escape always closes the pause menu, Start is fixed.
            bool pauseBinding = VectorControls.Map.WasPressed(VectorControls.Pause, new InputSnapshot(keyboard, mouse), new InputSnapshot(_previousKeyboard, _previousMouse));
            bool startPressed = gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePad.Buttons.Start == ButtonState.Released;
            bool escPressed = pauseBinding || startPressed ||
                              (_isPaused && keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape));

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
                        var rect = UIMenuGeometry.PauseButton(new Rectangle(0, 0, 1280, 720), i);
                        if (rect.Contains(UIScaling.MenuPointer(mouse.Position)))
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
                // Quitting a Story mission goes back to the mission select, not all the way home.
                bool story = ArenaStorySystem.IsInStoryRun(world);
                if (story) ArenaStorySystem.LeaveMission(world);
                else ArenaRestartSystem.RequestMainMenu(); // a fresh world: the abandoned run must not resume on LAUNCH
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>().ToList())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    meta.HomeOpen = true;
                    if (story) ArenaMetaSystem.ShowStoryScreen(ref meta, ArenaStorySystem.MissionSelectScreen);
                    else { meta.FrontEndScreen = 0; meta.MenuSelection = 0; }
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
                menu.ShowControls = false; // the pause box draws its own ENTER / ESC row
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
}
