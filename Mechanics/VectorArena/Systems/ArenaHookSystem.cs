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
    /// removes its echoes. ECHOES runs in the chosen variant (<see cref="ArenaEchoMode"/>); EARNED is also tracked here
    /// (kills charge, hits shatter). Runs before the weapons (they report shots to the recorder).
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
            if (!ArenaHooks.IsSuspended(world))
                foreach (var player in world.Query<PlayerComponent, EchoChargeComponent>().ToList()) ArenaHooks.TrackEarned(world, player);
        }

        internal static bool IsOnArcadeLoadout(World world)
        {
            if (!ArenaMetaSystem.IsHomeOpen(world) || ArenaStorySystem.IsInStoryRun(world)) return false;
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
                return world.GetComponent<ArenaMetaProgressionComponent>(entity).FrontEndScreen == 1;
            return false;
        }

        /// <summary>OFF -> CLOSE THE SHAPE -> ECHOES -> BOTH -> REWRITE -> OFF (kept for the session).</summary>
        internal static int CycleArcadeChoice(World world)
        {
            int next = 0;
            ArenaHooks.Set(world, hooks =>
            {
                next = (ArenaHooks.Choice(hooks) + 1) % ArenaHooks.ChoiceNames.Length;
                var updated = ArenaHooks.FromChoice(next);
                updated.SandboxShape = hooks.SandboxShape; updated.SandboxEchoes = hooks.SandboxEchoes;
                updated.SandboxEchoIntervalIndex = hooks.SandboxEchoIntervalIndex; updated.EchoIntervalOverride = hooks.EchoIntervalOverride;
                updated.EchoMode = hooks.EchoMode;
                updated.SandboxRewrite = hooks.SandboxRewrite;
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
            var mode = ArenaHooks.EchoMode(world);
            var desired = ArenaHooks.EchoSpawnerFor(mode, ArenaHooks.EchoInterval(world));
            foreach (var player in world.Query<PlayerComponent>().ToList())
            {
                bool hasTrail = world.HasComponent<TrailLoopComponent>(player);
                if (shape && !hasTrail) world.AddComponent(player, TrailLoopComponent.Create(ArenaHookTuning.Settings));
                else if (!shape && hasTrail) world.RemoveComponent<TrailLoopComponent>(player);

                bool hasRecorder = world.HasComponent<MotionRecorderComponent>(player);
                if (echoes)
                {
                    bool hasSpawner = world.TryGetComponent<EchoSpawnerComponent>(player, out var spawner);
                    bool sameKind = hasSpawner && spawner.Silent == desired.Silent && spawner.MaxEchoes == desired.MaxEchoes && spawner.Loops == desired.Loops &&
                                    Math.Abs(spawner.ReplaySeconds - desired.ReplaySeconds) < .001f;
                    if (!hasRecorder || !sameKind || Math.Abs(spawner.Interval - desired.Interval) > .001f)
                    {
                        // New (or a new mode / ECHO EVERY): start recording afresh so the next echo is a whole replay long.
                        // A different mode also takes the old mode's echoes away.
                        if (hasSpawner && !sameKind) EchoSystem.ClearEchoes(world, player.Id);
                        world.AddComponent(player, MotionRecorderComponent.Create(ArenaHookTuning.EchoSampleInterval, desired.ReplayLength));
                        world.AddComponent(player, desired);
                    }
                    bool earned = mode == ArenaEchoMode.Earned;
                    if (earned && !world.HasComponent<EchoChargeComponent>(player)) world.AddComponent(player, new EchoChargeComponent(ArenaHookTuning.EarnedKillsNeeded));
                    else if (!earned && world.HasComponent<EchoChargeComponent>(player))
                    {
                        world.RemoveComponent<EchoChargeComponent>(player);
                        world.RemoveComponent<ArenaEchoWatchComponent>(player);
                    }
                }
                else if (hasRecorder)
                {
                    world.RemoveComponent<MotionRecorderComponent>(player);
                    world.RemoveComponent<EchoSpawnerComponent>(player);
                    world.RemoveComponent<EchoChargeComponent>(player);
                    world.RemoveComponent<ArenaEchoWatchComponent>(player);
                    EchoSystem.ClearEchoes(world, player.Id);
                }
            }
        }
    }
}
