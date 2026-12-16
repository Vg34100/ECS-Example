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
using ECS_Base.Mechanics.Movement.Data;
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
        private InputSnapshot _previousInput;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            var inputNow = InputSnapshot.Capture();
            var gamePad = InputDevices.GamePad();
            // Keep edge state current while a modal owns input. This prevents a held
            // gameplay button from becoming a fresh press as soon as the UI closes.
            if (ArenaProgressionSystem.IsUpgradeOpen(world) || ArenaMetaSystem.IsHomeOpen(world) || ArenaPauseSystem.IsPaused(world))
            {
                _previousInput = inputNow;
                _previousGamePad = gamePad;
                return;
            }
            bool dashPressed = VectorControls.Map.WasPressed(VectorControls.Dash, inputNow, _previousInput) ||
                               (gamePad.IsConnected && gamePad.Buttons.LeftShoulder == ButtonState.Pressed && _previousGamePad.Buttons.LeftShoulder == ButtonState.Released);
            // DASH CANCEL: a fresh trigger pull (primary or secondary), not a held trigger, ends the dash.
            bool firePressed = VectorControls.Map.WasPressed(VectorControls.Fire, inputNow, _previousInput) ||
                               VectorControls.Map.WasPressed(VectorControls.Secondary, inputNow, _previousInput) ||
                               (gamePad.IsConnected && ((gamePad.Triggers.Right > .20f && _previousGamePad.Triggers.Right <= .20f) ||
                                                        (gamePad.Triggers.Left > .20f && _previousGamePad.Triggers.Left <= .20f)));
            if (!ArenaRunSystem.IsGameOver(world))
                Step(world, deltaTime, dashPressed, firePressed);
            _previousInput = inputNow;
            _previousGamePad = gamePad;
        }

        /// <summary>
        /// One dash step for every dashing entity, given the resolved presses (tests drive this directly). With a
        /// <see cref="DashModifiersComponent"/>: stored dashes, distance, DASH CANCEL and EMERGENCY DASH (ArenaMetaPerks).
        /// </summary>
        internal static void Step(World world, float deltaTime, bool dashPressed, bool firePressed)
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
                bool hasMods = world.TryGetComponent<DashModifiersComponent>(entity, out var mods);
                if (!hasMods) mods = new DashModifiersComponent(0, 1f, false, 0f);
                dash.Cooldown = Math.Max(0f, dash.Cooldown - deltaTime);
                dash.ActiveTime = Math.Max(0f, dash.ActiveTime - deltaTime);
                dash.BufferedTime = Math.Max(0f, dash.BufferedTime - deltaTime);
                if (dash.IsDashing) dash.Elapsed += deltaTime;
                DashRules.Tick(ref mods, deltaTime, dash.Cooldown <= 0f);
                // EMERGENCY DASH: a hit gives the dash back (base and stored), on its own cooldown.
                if (hasMods && world.TryGetComponent<StatsComponent>(entity, out var stats) &&
                    DashRules.TakeHitRestore(ref mods, stats.Health, dash.Cooldown > 0f || mods.Charges.ExtraReady < mods.Charges.Extra))
                {
                    dash.Cooldown = 0f;
                    EmergencyRestored(world, entity, mods.Restores);
                }
                if (dashPressed) dash.BufferedTime = .12f;
                float speedScale = DashRules.SpeedScale(mods.DistanceScale);
                int storedUses = mods.Charges.Uses;
                if (dash.BufferedTime > 0f && (!dash.IsDashing || dash.Cooldown <= 0f) && DashRules.TryStart(ref dash.Cooldown, ref mods, CooldownOverride.Apply(world, dash.CooldownDuration)))
                {
                    if (mods.Charges.Uses != storedUses) Console.WriteLine("[vector-meta] stored dash used");
                    VectorAudioService.PlayDash();
                    dash.Direction = input.Movement.LengthSquared() > 0.01f ? Vector2.Normalize(input.Movement) : aim.Direction;
                    dash.ActiveTime = (.17f + dash.DistanceLevel * .02f) * speedScale;
                    dash.Elapsed = 0f;
                    dash.BufferedTime = 0f;
                    InvulnerabilitySystem.Grant(world, entity, .24f);
                    ArenaShotUpgrades.FireDashShot(world, entity, ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value), dash.Direction);
                }
                if (dash.IsDashing && dash.ActiveTime < .10f && input.Movement.LengthSquared() > .01f && Vector2.Dot(Vector2.Normalize(input.Movement), dash.Direction) < -.25f)
                    dash.ActiveTime = 0f;
                // DASH CANCEL: the dash stops on the trigger pull and the ship moves at its normal speed again.
                if (DashRules.ShouldCancel(mods, dash.IsDashing, dash.Elapsed, firePressed))
                {
                    dash.ActiveTime = 0f;
                    float speed = world.TryGetComponent<TopDownMovementComponent>(entity, out var movement) ? movement.MoveSpeed : 155f;
                    velocity.Value = input.Movement.LengthSquared() > .01f ? Vector2.Normalize(input.Movement) * speed : Vector2.Zero;
                    Console.WriteLine($"[vector-meta] dash cancelled by fire after {dash.Elapsed:0.000}s");
                }
                if (dash.IsDashing)
                {
                    velocity.Value = dash.Direction * (500f + dash.DistanceLevel * 50f) * speedScale;
                }
                world.AddComponent(entity, dash);
                world.AddComponent(entity, velocity);
                if (hasMods) world.AddComponent(entity, mods);
            }
        }

        /// <summary>EMERGENCY DASH feedback: a ring at the ship and a short chime (the dash card refills on the HUD).</summary>
        private static void EmergencyRestored(World world, Entity entity, int restores)
        {
            var center = ArenaWorld.GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
            var ring = world.CreateEntity();
            world.AddComponent(ring, new PositionComponent(center.X, center.Y));
            world.AddComponent(ring, new AreaEffectVisualComponent());
            VectorAudioService.PlayUplinkPulse();
            Console.WriteLine($"[vector-meta] emergency dash restored ({restores})");
        }
    }
}
