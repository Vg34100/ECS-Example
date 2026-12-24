using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.Tutorial.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.TopDown.Systems
{
    /// <summary>
    /// THORNVALE's world (session, hero, room camera) and gameplay pipeline, shared by the config and the tests.
    /// Input, footage setup, music and drawing are added by the config around it.
    /// </summary>
    public static class TdPipeline
    {
        public static TdSession CreateWorld(World world)
        {
            var session = new TdSession();
            var sessionEntity = world.CreateEntity();
            world.AddComponent(sessionEntity, new TdSessionComponent(session));
            CreatePlayer(world);
            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(Vector2.Zero, zoom: TdTuning.Zoom));
            world.AddComponent(camera, new RoomCameraComponent(
                new Vector2(TdTiles.RoomW * TdTiles.Size, TdTiles.RoomH * TdTiles.Size), new Vector2(0f, -TdTuning.HudWorldHeight), TdTuning.ScrollSeconds));
            world.AddComponent(camera, new CameraShakeComponent(maxOffset: 3f, decayRate: 3f));
            return session;
        }

        public static Entity CreatePlayer(World world)
        {
            var player = world.CreateEntity();
            world.AddComponent(player, new PositionComponent(0f, 0f));
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            world.AddComponent(player, new ColliderComponent(new Rectangle(0, 0, TdTuning.PlayerBox, TdTuning.PlayerBox), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(player, new StatsComponent(TdTuning.StartHearts * 2));
            world.AddComponent(player, new FactionComponent(Faction.Player));
            world.AddComponent(player, new TargetableComponent());
            world.AddComponent(player, new TdBodyComponent { Kind = TdBodyKind.Player });
            world.AddComponent(player, new TdPlayerComponent { Facing = Vector2.UnitY, HookedEnemyId = -1, HookedPickupId = -1 });
            return player;
        }

        /// <summary>Adds the flow + gameplay systems in pipeline order. Returns the tutorial steps (the HUD draws them).</summary>
        public static IReadOnlyList<TutorialStep> AddGameplay(SystemManager systemManager, Action quit = null)
        {
            var stats = new StatsSystem();
            var bombs = new BombSystem(stats, spawnFromInput: false)
            {
                CanDamage = (w, bomb, target) => !w.HasComponent<TdPlayerComponent>(target) && TdCombatSystem.BlastCanDamage(w, bomb, target),
            };
            Func<World, bool> suspended = TdQuery.Frozen;
            var surface = new SurfaceCycleSystem(suspended)
            {
                IsSpotFree = (w, spot) =>
                {
                    var s = TdQuery.Session(w);
                    if (s == null) return false;
                    var tile = TdSession.TileAt(spot);
                    return s.ActiveRect.Contains(spot) && !TdTiles.BlocksWalker(s.Tile(tile)) && s.Tile(tile) != TdTiles.Grass;
                },
            };
            var tutorialSteps = TdTutorial.Steps();
            var movement = new TargetMovementSystem(suspended);

            systemManager.AddSystem(new TdFlowSystem(quit));
            systemManager.AddSystem(new TdGated("stats", stats.Update));
            systemManager.AddSystem(new TdGated("invulnerability", new InvulnerabilitySystem().Update));
            systemManager.AddSystem(new TdGated("action-lock", new ActionLockSystem().Update));
            systemManager.AddSystem(new Pitches.TdPitchInputSystem());
            systemManager.AddSystem(new TdPlayerSystem());
            var combat = new TdCombatSystem(stats);
            systemManager.AddSystem(new Gimmicks.TdGimmickSystem(combat));
            var powers = new Powers.TdPowerSystem(combat);
            systemManager.AddSystem(powers);
            systemManager.AddSystem(new TdGated("target-selection", new TargetSelectionSystem().Update));
            systemManager.AddSystem(new TdGated("target-movement", (w, dt) => movement.Update(w)));
            systemManager.AddSystem(new WanderSystem(suspended));
            systemManager.AddSystem(new LeapAttackSystem(suspended));
            systemManager.AddSystem(new FrontGuardSystem(suspended));
            systemManager.AddSystem(surface);
            systemManager.AddSystem(new TargetedAttackSystem(suspended));
            systemManager.AddSystem(new TdEnemySystem());
            systemManager.AddSystem(new TdBossSystem());
            systemManager.AddSystem(new Pitches.TdPitchSystem());
            systemManager.AddSystem(new TdGated("knockback", new KnockbackSystem().Update));
            systemManager.AddSystem(new TdBodyMoveSystem());
            systemManager.AddSystem(new Powers.TdPowerLateSystem(powers));
            systemManager.AddSystem(new TdGated("bombs", bombs.Update));
            systemManager.AddSystem(new TdGated("explosions", new ExplosionSystem().Update));
            systemManager.AddSystem(combat);
            systemManager.AddSystem(new TdPickupSystem());
            systemManager.AddSystem(new TdRoomSystem());
            systemManager.AddSystem(new TdFxSystem());
            systemManager.AddSystem(new TutorialSequenceSystem(tutorialSteps, TdTutorial.Suspended, null, TdTutorial.Finished));
            systemManager.AddSystem(new RoomCameraSystem());
            systemManager.AddSystem(new FollowCameraSystem());
            systemManager.AddSystem(new CameraShakeSystem());
            systemManager.AddSystem(new TdMusicSystem());
            return tutorialSteps;
        }
    }
}
