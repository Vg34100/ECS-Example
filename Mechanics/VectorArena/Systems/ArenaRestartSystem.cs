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

        /// <summary>After a restart, skip the home screen and go straight into a run.</summary>
        private static void OpenIntoGameplay(World world)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
            {
                var meta = world.GetComponent<ArenaMetaProgressionComponent>(entity);
                meta.HomeOpen = false;
                world.AddComponent(entity, meta);
            }
        }

        /// <summary>After a restart, skip the home screen and reopen the debug sandbox.</summary>
        private static void OpenIntoSandbox(World world)
        {
            OpenIntoGameplay(world);
            foreach (var entity in world.Query<ArenaDebugComponent, ArenaDebugSandboxComponent>())
            {
                var sandbox = world.GetComponent<ArenaDebugSandboxComponent>(entity);
                ArenaSandboxTools.Begin(world, ref sandbox);
                sandbox.Active = true;
                sandbox.MenuOpen = false;
                world.AddComponent(entity, sandbox);
            }
        }

        private static bool _mainMenuRequested;

        /// <summary>
        /// Ends the Arcade run and returns to the home screen with a fresh world (pause > MAIN MENU). Only opening the
        /// home screen left the run alive: LAUNCH then resumed it (same score, damage, enemies, sandbox state).
        /// </summary>
        public static void RequestMainMenu() => _mainMenuRequested = true;

        internal static bool MainMenuRequested => _mainMenuRequested;

        public void Update(World world)
        {
            if (_mainMenuRequested)
            {
                _mainMenuRequested = false;
                _game.RequestRestart();
                return;
            }
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            var mouse = InputDevices.Mouse();
            if (ArenaRunSystem.IsGameOver(world) && !ArenaStorySystem.IsInStoryRun(world))
            {
                // Layout variants make NEW RUN the focused action: ENTER / A take it too.
                int variant = VectorUiVariants.Results;
                bool focusConfirm = variant > 0 && ((keyboard.IsKeyDown(Keys.Enter) && _previousKeyboard.IsKeyUp(Keys.Enter)) ||
                                    (gamePad.IsConnected && gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released));
                bool restart = focusConfirm || (keyboard.IsKeyDown(Keys.R) && _previousKeyboard.IsKeyUp(Keys.R)) ||
                               (gamePad.IsConnected && gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePad.Buttons.Start == ButtonState.Released) ||
                               (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && UIMenuVariantGeometry.RunCompleteButton(variant, new Rectangle(0, 0, 1280, 720), 0).Contains(UIScaling.MenuPointer(mouse.Position)));
                bool mainMenu = (keyboard.IsKeyDown(Keys.M) && _previousKeyboard.IsKeyUp(Keys.M)) ||
                                (keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape)) ||
                                (gamePad.IsConnected && gamePad.Buttons.B == ButtonState.Pressed && _previousGamePad.Buttons.B == ButtonState.Released) ||
                                (mouse.LeftButton == ButtonState.Released && _previousMouse.LeftButton == ButtonState.Pressed && UIMenuVariantGeometry.RunCompleteButton(variant, new Rectangle(0, 0, 1280, 720), 1).Contains(UIScaling.MenuPointer(mouse.Position)));
                if (restart)
                {
                    bool sandbox = world.Query<ArenaDebugSandboxComponent>().Any(entity => world.GetComponent<ArenaDebugSandboxComponent>(entity).Active);
                    _game.RequestRestart(sandbox ? OpenIntoSandbox : OpenIntoGameplay);
                }
                else if (mainMenu) _game.RequestRestart();
            }
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            _previousMouse = mouse;
        }
    }
}
