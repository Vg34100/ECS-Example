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
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    public class ArenaPauseSystem
    {
        /// <summary>Pause state per world. It used to be two statics: a test (or a restarted world) pausing one world
        /// froze every other world's enemy AI and boss patterns, which made boss timing tests fail at random.</summary>
        private sealed class PauseState { public bool Paused; public int Selection; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<World, PauseState> States = new();
        private static PauseState StateOf(World world) => States.GetValue(world, _ => new PauseState());
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;
        private MouseState _previousMouse;

        public static bool IsPaused(World world) => world != null && StateOf(world).Paused;
        public static void SetPaused(World world, bool paused) => StateOf(world).Paused = paused;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            var mouse = InputDevices.Mouse();
            var state = StateOf(world);

            bool canPause = !ArenaMetaSystem.IsHomeOpen(world) && !ArenaRunSystem.IsGameOver(world) && !ArenaProgressionSystem.IsUpgradeOpen(world) && !ArenaFinale.IsModalOpen(world);
            if (!canPause)
            {
                state.Paused = false;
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
                              (state.Paused && keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape));

            if (!state.Paused)
            {
                if (escPressed)
                {
                    state.Paused = true;
                    state.Selection = 0;
                    VectorAudioService.PlayUiSound(UiSound.Open);
                }
            }
            else
            {
                if (escPressed)
                {
                    state.Paused = false;
                    VectorAudioService.PlayUiSound(UiSound.Close);
                }
                else
                {
                    bool up = (keyboard.IsKeyDown(Keys.Up) && _previousKeyboard.IsKeyUp(Keys.Up)) ||
                              (keyboard.IsKeyDown(Keys.W) && _previousKeyboard.IsKeyUp(Keys.W)) ||
                              (gamePad.DPad.Up == ButtonState.Pressed && _previousGamePad.DPad.Up == ButtonState.Released);
                    bool down = (keyboard.IsKeyDown(Keys.Down) && _previousKeyboard.IsKeyUp(Keys.Down)) ||
                                (keyboard.IsKeyDown(Keys.S) && _previousKeyboard.IsKeyUp(Keys.S)) ||
                                (gamePad.DPad.Down == ButtonState.Pressed && _previousGamePad.DPad.Down == ButtonState.Released);

                    if (up) { state.Selection = (state.Selection + 2) % 3; VectorAudioService.PlayUiSound(UiSound.Move); }
                    if (down) { state.Selection = (state.Selection + 1) % 3; VectorAudioService.PlayUiSound(UiSound.Move); }

                    for (int i = 0; i < 3; i++)
                    {
                        var rect = UIMenuGeometry.PauseButton(new Rectangle(0, 0, 1280, 720), i);
                        if (rect.Contains(UIScaling.MenuPointer(mouse.Position)))
                        {
                            if (state.Selection != i) { state.Selection = i; VectorAudioService.PlayUiSound(UiSound.Move); }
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
                        ExecutePauseAction(world, state.Selection);
                    }
                }
            }

            UpdatePauseUI(world, state.Paused, state.Selection);

            if (state.Paused)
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
            var state = StateOf(world);
            VectorAudioService.PlayUiSound(UiSound.Confirm);
            if (selection == 0)
            {
                state.Paused = false;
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
                state.Paused = false;
            }
            else if (selection == 2)
            {
                state.Paused = false;
                // Quitting a Story mission goes back to the route map, not all the way home.
                bool story = ArenaStorySystem.IsInStoryRun(world);
                if (story) ArenaStorySystem.LeaveMission(world);
                else ArenaRestartSystem.RequestMainMenu(); // a fresh world: the abandoned run must not resume on LAUNCH
                foreach (var metaEntity in world.Query<ArenaMetaProgressionComponent>().ToList())
                {
                    var meta = world.GetComponent<ArenaMetaProgressionComponent>(metaEntity);
                    meta.HomeOpen = true;
                    if (story) ArenaMetaSystem.ShowRouteMap(world, ref meta); // round 2: the route map is the Story front door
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
                world.AddComponent(pauseEntity, new GameplayPauseComponent(paused || ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaFinale.IsModalOpen(world)));
            }
        }
    }
}
