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
    public class ArenaDashSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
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
                foreach (var entity in world.Query<ArenaDashComponent>().ToList())
                {
                    if (!world.HasComponent<InputComponent>(entity) || !world.HasComponent<ArenaAimComponent>(entity) ||
                        !world.HasComponent<VelocityComponent>(entity) || !world.HasComponent<PositionComponent>(entity))
                        continue;
                    var dash = world.GetComponent<ArenaDashComponent>(entity);
                    var input = world.GetComponent<InputComponent>(entity);
                    input.Movement = MovementConfusion.Apply(world, entity, input.Movement); // local copy only; never written back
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
                        ArenaShotUpgrades.FireDashShot(world, entity, ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value), dash.Direction);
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
}
