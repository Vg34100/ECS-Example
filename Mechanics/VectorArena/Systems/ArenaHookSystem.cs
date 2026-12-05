using System;
using System.Linq;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Echoes.Systems;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.TrailLoop.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Story;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// PROTOTYPE hooks, per frame: H / Y on the Arcade loadout cycles the hook (OFF, CLOSE THE SHAPE, ECHOES, BOTH), and
    /// the player gets or loses the generic trail-loop / recorder components to match what is on. Turning ECHOES off
    /// removes its echoes. Runs before the weapons (they report shots to the recorder).
    /// </summary>
    public class ArenaHookSystem
    {
        private KeyboardState _previousKeyboard;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            bool cycle = (keyboard.IsKeyDown(Keys.H) && _previousKeyboard.IsKeyUp(Keys.H)) ||
                         (gamePad.IsConnected && gamePad.Buttons.Y == ButtonState.Pressed && _previousGamePad.Buttons.Y == ButtonState.Released);
            _previousKeyboard = keyboard;
            _previousGamePad = gamePad;
            if (cycle && IsOnArcadeLoadout(world)) CycleArcadeChoice(world);
            Sync(world);
        }

        internal static bool IsOnArcadeLoadout(World world)
        {
            if (!ArenaMetaSystem.IsHomeOpen(world) || ArenaStorySystem.IsInStoryRun(world)) return false;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
                return world.GetComponent<ArenaMetaProgressionComponent>(entity).FrontEndScreen == 1;
            return false;
        }

        /// <summary>OFF -> CLOSE THE SHAPE -> ECHOES -> BOTH -> OFF (kept for the session).</summary>
        internal static int CycleArcadeChoice(World world)
        {
            int next = 0;
            ArenaHooks.Set(world, hooks =>
            {
                next = (ArenaHooks.Choice(hooks) + 1) % ArenaHooks.ChoiceNames.Length;
                var updated = ArenaHooks.FromChoice(next);
                updated.SandboxShape = hooks.SandboxShape; updated.SandboxEchoes = hooks.SandboxEchoes;
                updated.SandboxEchoIntervalIndex = hooks.SandboxEchoIntervalIndex; updated.EchoIntervalOverride = hooks.EchoIntervalOverride;
                return updated;
            });
            ArenaHooks.SessionArcadeChoice = next;
            VectorAudioService.PlayUi();
            return next;
        }

        /// <summary>Gives the player the components of the hooks that are on and takes away the others.</summary>
        internal static void Sync(World world)
        {
            bool shape = ArenaHooks.IsShapeOn(world);
            bool echoes = ArenaHooks.IsEchoesOn(world);
            float interval = ArenaHooks.EchoInterval(world);
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                bool hasTrail = world.HasComponent<TrailLoopComponent>(player);
                if (shape && !hasTrail) world.AddComponent(player, TrailLoopComponent.Create(ArenaHookTuning.Settings));
                else if (!shape && hasTrail) world.RemoveComponent<TrailLoopComponent>(player);

                bool hasRecorder = world.HasComponent<MotionRecorderComponent>(player);
                if (echoes)
                {
                    if (!hasRecorder || !world.TryGetComponent<EchoSpawnerComponent>(player, out var spawner) || Math.Abs(spawner.Interval - interval) > .001f)
                    {
                        // New (or a new ECHO EVERY): start recording afresh so the next echo is a whole interval long.
                        world.AddComponent(player, MotionRecorderComponent.Create(ArenaHookTuning.EchoSampleInterval, interval));
                        world.AddComponent(player, new EchoSpawnerComponent(interval, ArenaHookTuning.MaxEchoes, ArenaHookTuning.EchoLoops, ArenaHookTuning.EchoDamage));
                    }
                }
                else if (hasRecorder)
                {
                    world.RemoveComponent<MotionRecorderComponent>(player);
                    world.RemoveComponent<EchoSpawnerComponent>(player);
                    EchoSystem.ClearEchoes(world, player.Id);
                }
            }
        }
    }
}
