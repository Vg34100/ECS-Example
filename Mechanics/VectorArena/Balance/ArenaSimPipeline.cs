using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.Campaign.Systems;
using ECS_Base.Mechanics.Checkpoints.Systems;
using ECS_Base.Mechanics.CollapsingFloor.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Collision.Systems;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Escort.Systems;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Systems;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Telemetry;

namespace ECS_Base.Mechanics.VectorArena.Balance
{
    /// <summary>
    /// VECTOR's gameplay pipeline without graphics, audio, menus or saves: the same systems in the same order as
    /// <c>VectorArenaConfig</c>, minus <see cref="Excluded"/> (presentation, music, camera, home/meta menus that write saves,
    /// restart). Used by the headless simulator and its tests. A test compares this list with the config so a new gameplay
    /// system can't be silently left out.
    /// </summary>
    /// <summary>Drops queued menu sound requests each step (the sim has no audio; leftovers would leak into the next world on this thread).</summary>
    internal sealed class UiSoundDrain
    {
        public void Update(World world) => ECS_Base.Mechanics.Audio.UiSounds.UiSoundBus.Clear();
    }

    public static class ArenaSimPipeline
    {
        /// <summary>Config systems the simulator leaves out on purpose (they draw, play sound, steer the camera, run menus or save).</summary>
        public static readonly string[] Excluded =
        {
            "InputDeviceTrackerSystem", "ArenaMetaSystem", "ArenaMusicSystem", "ProceduralMusicSystem", "SectorCameraSystem",
            "ArenaCameraSystem", "CameraShakeSystem", "ArenaFeaturePresentationSystem", "ArenaVisualSystem", "ArenaHookPresentationSystem",
            "ArenaRewritePresentationSystem", "DarknessOverlaySystem", "ArenaSectorPresentationSystem", "ArenaBossPresentationSystem", "ArenaMenuScreenSystem", "ArenaRouteMapSystem",
            "ArenaHudSystem", "ArenaDebugSystem", "ArenaRestartSystem", "ArenaViewSyncSystem",
            "CameraSystem", "ArenaJingleSystem", "ArenaUiSoundSystem", "ArenaTutorialSystem", // reads and writes the real settings file; simulated pilots never need the tutorial
            "ArenaJuiceSystem", "ArenaJuiceRealtimeSystem", "RumbleSystem", "ArenaJuicePresentationSystem", // feel only (slow motion, impact frames, rumble)
            "ArenaAchievementSystem", // saves progress and shows toasts; no effect on play
            "ArenaFinaleScreenSystem", // vr2-finale: banners and the RUN COMPLETE panel (draw only)
            "StoryMedalSystem", // Story medals: saves, debrief reveal; no effect on play
            "StoryDefensePresentationSystem", // vr3: defended objective ring and edge arrow (draw only)
        };

        /// <summary>Adds the gameplay systems to <paramref name="systems"/> and returns their types in order.</summary>
        public static List<Type> AddSystems(SystemManager systems, ArenaTelemetrySystem telemetry)
        {
            var added = new List<Type>();
            void Add(object system) { systems.AddSystem(system); added.Add(system.GetType()); }
            var arena = new Rectangle(0, 0, 960, 540);
            var statsSystem = new StatsSystem();
            if (telemetry != null) statsSystem.Damaged = telemetry.OnDamaged;
            statsSystem.Intercept = ArenaHalo.Intercept; // HALO: an ally takes the hit

            Add(new ArenaPauseSystem());
            Add(new UINavigationSystem());
            Add(new ArenaInputSystem(new Vector2(1280, 720)));
            Add(new ArenaRewriteSystem());
            Add(new ECS_Base.Mechanics.Conversion.Systems.ChannelSystem(ArenaRewrite.IsSuspended, ArenaRewrite.Candidates,
                ArenaRewrite.IsValidTarget, ArenaRewrite.ChannelSeconds, ArenaRewrite.Complete, ArenaRewriteCasters.OnRejected));
            Add(new ArenaProgressionSystem());
            Add(new TopDownMovementSystem());
            Add(new ArenaDashSystem());
            Add(new NavigationFieldSystem(ArenaWorld.NavigationBounds));
            Add(new ArenaRelayTargetSystem());
            Add(new EscortPayloadSystem(ArenaEnemyAi.IsSuspended));
            Add(new TargetSelectionSystem());
            Add(new TargetedAttackSystem(ArenaEnemyAi.IsSuspended));
            Add(new PatternAttackSystem(ArenaEnemyAi.IsSuspended));
            Add(new OrbitDecaySystem(ArenaEnemyAi.IsSuspended));
            Add(new FiringPositionSystem(ArenaEnemyAi.IsSuspended)); // keep-range shooters pick a spot that can see the target (walls)
            Add(new TargetMovementSystem(ArenaEnemyAi.IsSuspended));
            Add(new EscortAllySystem(ArenaEnemyAi.IsSuspended, ArenaEnemyAi.CanBeEscorted));
            Add(new LeapAttackSystem(ArenaEnemyAi.IsSuspended));
            Add(new BossPatternSystem(ArenaEnemyAi.IsSuspended));
            Add(new PeriodicBossActionSystem(ArenaEnemyAi.IsSuspended));
            Add(new ECS_Base.Mechanics.BulletPatterns.Systems.SpiralEmitterSystem(Bosses.ArenaFinaleActions.SpawnPatternShot, ArenaEnemyAi.IsSuspended));
            Add(new ConfusionZoneSystem(ArenaEnemyAi.IsSuspended));
            Add(new ProximityFuseSystem(ArenaEnemyAi.IsSuspended));
            Add(new TimedLineAttackSystem(ArenaEnemyAi.IsSuspended,
                (w, caster, beam) => w.AddComponent(beam, new ArenaAttachedSourceComponent(caster.Id))));
            Add(new AnchoredSystem());
            Add(new NavigationAssistSystem(ArenaEnemyAi.IsSuspended));
            Add(new ArenaContactCooldownSystem());
            Add(new ArenaEnemyTellSystem());
            Add(new ArenaChargerTrailSystem());
            Add(new ArenaBrainSystem());
            Add(new ArenaChorusSystem());
            Add(new LinkedShieldSystem());
            Add(new FollowEntitySystem());
            Add(new OrbitEntitySystem());
            Add(new ArenaAbilityEffectSystem());
            Add(new TimedProximityChargeSystem());
            Add(new OwnerAutoFireSystem());
            Add(new ExpireAfterSystem());
            Add(new ActionLockSystem());
            Add(new ProjectileRequestSpeedScaleSystem(Faction.Enemy,
                w => ArenaVoltageRun.Stat(w, Data.ArenaVoltageStats.EnemyShotSpeed, 1f) * ArenaFinale.EnemyShotSpeed(w)));
            Add(new ArenaProjectileRequestSystem());
            Add(new ProtectionSystem());
            Add(new HealthDecaySystem(ArenaEnemyAi.IsSuspended));
            Add(new ECS_Base.Mechanics.Stats.Systems.HealthRegenSystem(ArenaEnemyAi.IsSuspended));
            Add(new ArenaHookSystem());
            Add(new ArenaWeaponSystem());
            Add(new ECS_Base.Mechanics.Echoes.Systems.EchoSystem(ArenaHooks.IsSuspended, ArenaHooks.AimOf, ArenaHooks.FireEcho, ArenaHooks.OnEchoSpawned));
            Add(new ProjectileReflectSystem(ArenaReflection.IsDashing, ArenaReflection.HostileShots, ArenaReflection.TurnAround));
            Add(new RadialImpulseSystem());
            Add(new VortexForceSystem());
            Add(new PullFieldSystem(ArenaEnemyAi.IsSuspended));
            Add(new TimedCombatModifierSystem());
            Add(new ArenaPrismSystem());
            Add(new ECS_Base.Mechanics.Difficulty.Systems.SpawnScalingSystem(ECS_Base.Mechanics.VectorArena.Data.ArenaEndlessScaling.MultiplierFor));
            Add(new ArenaRaySystem(statsSystem));
            Add(new AreaAttackSystem(statsSystem));
            Add(new ArenaAttachedHazardSystem());
            Add(new TelegraphedHazardSystem(statsSystem, (w, target, direction) => { }));
            Add(new ShockwaveRingSystem(statsSystem, ArenaEnemyAi.IsSuspended, (w, target, direction) => { }));
            Add(new LinkedBeamSystem(statsSystem, ArenaEnemyAi.IsSuspended, (w, target, direction) => { }));
            Add(new ArenaProjectileSystem());
            Add(new HomingSystem());
            Add(new ReturnToOwnerSystem());
            Add(new OrbitOwnerSystem());
            Add(new KnockbackSystem());
            Add(new ArenaProjectileWallCleanupSystem(arena));
            Add(new CollisionSystem());
            Add(new ECS_Base.Mechanics.Hazards.Systems.AdvancingWallSystem(statsSystem, ArenaEnemyAi.IsSuspended));
            Add(new Bosses.ArenaFinaleBossSystem());
            Add(new ECS_Base.Mechanics.BossParts.Systems.AttachedPartSystem(ArenaEnemyAi.IsSuspended));
            Add(new WrapAroundSystem(ArenaEnemyAi.IsSuspended));
            Add(new ShrinkingBoundsSystem(ArenaEnemyAi.IsSuspended));
            Add(new ConfineToBoundsSystem(ArenaWorld.ConfinementBounds));
            Add(new CollapsingFloorSystem(ArenaEnemyAi.IsSuspended,
                (w, walker, safe) => Story.Missions.CollapseMission.OnFell(w, walker, safe, statsSystem),
                (w, walker) => w.TryGetComponent<ArenaDashComponent>(walker, out var dash) && dash.IsDashing));
            Add(new ArenaSpikeRicochetSystem(arena));
            Add(new ArenaTrailSystem());
            Add(new ContactClashSystem(statsSystem, ArenaRewrite.IsSuspended, ArenaRewrite.BodyDamageOf));
            Add(new ArenaRewriteShotSystem(statsSystem));
            Add(statsSystem);
            Add(new DamageFlashSystem());
            Add(new InvulnerabilitySystem());
            Add(new ProjectileTravelSystem());
            Add(new ProjectileRefractionSystem(ArenaPrism.IsSuspended, ArenaPrism.SpawnSide, ArenaPrism.ScaleParent, ArenaPrism.OnRefracted));
            Add(new CombatSystem(statsSystem, new ArenaProjectileHitPolicy()));
            Add(new ECS_Base.Mechanics.Stats.Systems.HitShieldSystem(ArenaEnemyAi.IsSuspended)); // DEFLECTOR shields (vr2-upgrades)
            Add(new ArenaRoundUpgradeSystem());
            Add(new ECS_Base.Mechanics.Conversion.Systems.RewriteCasterSystem(ArenaRewriteCasters.IsSuspended, ArenaRewriteCasters.TakeBack, ArenaRewriteCasters.OnBroken));
            Add(new ECS_Base.Mechanics.Conversion.Systems.RewriteFinishSystem(ArenaEnemyAi.IsSuspended));
            Add(new ECS_Base.Mechanics.Codex.Systems.CodexTrackingSystem(() => Codex.VectorCodex.Log, ArenaEnemyAi.IsSuspended));
            Add(new ArenaFeatureSystem());
            Add(new ArenaDeathSystem());
            Add(new ArenaFinaleSystem()); // no menu entity here: simulated pilots CASH OUT at RUN COMPLETE
            Add(new ECS_Base.Mechanics.Debris.Systems.DebrisSystem(ArenaFeatures.IsSuspended, ArenaFeatures.EnemyShots, ArenaFeatures.OnShotBlocked, ArenaFeatures.OnPieceBroken));
            Add(new ArenaCritFeedbackSystem());
            Add(new ProjectileSplitSystem(ArenaShotUpgrades.SpawnSplitChild, ArenaShotUpgrades.ProjectileBudget));
            Add(new ArenaCombatSystem(statsSystem, arena));
            Add(new ArenaHaloSystem());
            Add(new ECS_Base.Mechanics.Graze.Systems.GrazeSystem(ArenaFeatures.IsSuspended, ArenaFeatures.EnemyShots, ArenaFeatures.CanGraze,
                ArenaFeatures.OnGraze, (w, player) => ArenaFeatures.OnMeterFull(w, player, statsSystem), ArenaFeatures.IsPhasing));
            Add(new ArenaStyleChainSystem());
            Add(new ArenaPickupSystem());
            Add(new ArenaRunSystem(arena));
            Add(new ArenaSectorSystem(statsSystem));
            Add(new ArenaRunEventSystem());
            Add(new ArenaMetaPerkSystem());
            Add(new ArenaBossSystem(arena));
            Add(new ArenaChallengeSystem());
            Add(new ArenaAnnouncerSystem());
            Add(new ArenaModeSystem());
            Add(new ArenaHealthDropSystem());
            Add(new ArenaLoopModifierSystem());
            Add(new ScaleWithHealthSystem());
            Add(new Bosses.ArenaFinaleActionSystem());
            Add(new ArenaBossActionRequestSystem());
            Add(new CampaignDialogueSystem());
            Add(new UplinkSystem());
            Add(new HazardGridSystem(statsSystem, ArenaEnemyAi.IsSuspended, (w, player, direction) => { }));
            Add(new CheckpointSystem(ArenaStorySystem.OnCheckpointReached, ArenaEnemyAi.IsSuspended));
            Add(new ArenaStorySystem());
            Add(new StoryExpertSystem());
            Add(new StoryDefenseSyncSystem());
            Add(new ECS_Base.Mechanics.DefendAlerts.Systems.DefendedObjectAlertSystem(StoryDefense.OnAlert, ArenaEnemyAi.IsSuspended));
            Add(new ArenaFeedbackSystem()); // expires muzzle flashes / telegraph markers (would pile up otherwise)
            if (telemetry != null) Add(telemetry);
            Add(new UiSoundDrain()); // stands in for ArenaUiSoundSystem: drops the frame's menu sound requests (thread-static queue)
            return added;
        }

        /// <summary>The gameplay entities VectorArenaConfig creates (no HUD/menu text). Returns the player.</summary>
        public static Entity CreateWorld(World world)
        {
            var arena = new Rectangle(0, 0, 960, 540);
            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(Vector2.Zero, 0.12f, Vector2.Zero, 1.5f, 1f));
            world.AddComponent(camera, new FixedCameraZoomComponent());

            var run = world.CreateEntity();
            world.AddComponent(run, new ArenaRunComponent());
            world.AddComponent(run, new ArenaStyleChainComponent());
            var story = world.CreateEntity();
            world.AddComponent(story, new ArenaStoryComponent { AwaitingBriefing = true });
            world.AddComponent(story, new CampaignRunComponent("vector-pilot"));
            world.AddComponent(world.CreateEntity(), new GameplayPauseComponent());
            world.AddComponent(world.CreateEntity(), new ArenaFinaleAutoCashOutComponent()); // vr2-finale: no menu here

            var meta = world.CreateEntity();
            world.AddComponent(meta, new ArenaMetaProgressionComponent { HomeOpen = false });

            var player = world.CreateEntity();
            world.AddComponent(player, new PositionComponent(472, 262));
            world.AddComponent(player, new VelocityComponent());
            world.AddComponent(player, new ColliderComponent(new Rectangle(0, 0, 28, 28), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(player, new ConfineToBoundsComponent());
            world.AddComponent(player, new TopDownMovementComponent(155f));
            world.AddComponent(player, new AccelerationMovementComponent(1500f, 2050f));
            // vr3-bossfeel: pushes are one capped velocity change (ArenaPlayerKnockback), never stacked every frame.
            world.AddComponent(player, new KnockbackProfileComponent(ECS_Base.Mechanics.VectorArena.Data.ArenaPlayerKnockback.MaxSpeed, impulse: true));
            world.AddComponent(player, new InputComponent());
            world.AddComponent(player, new PlayerComponent());
            world.AddComponent(player, new FactionComponent(Faction.Player));
            world.AddComponent(player, new TargetableComponent());
            world.AddComponent(player, new StatsComponent(10f, 1f, 0f, 1f));
            world.AddComponent(player, new DeathDespawnComponent(1f));
            world.AddComponent(player, new InvulnerabilityOnHitComponent(0.65f));
            world.AddComponent(player, new ArenaAimComponent(Vector2.UnitX));
            world.AddComponent(player, new ArenaWeaponComponent());
            world.AddComponent(player, new ArenaExperienceComponent());
            world.AddComponent(player, new ArenaUpgradeRanksComponent());
            world.AddComponent(player, new ExperienceComponent(6));
            world.AddComponent(player, new UIScreenComponent("vector-arena-level-up", false));
            world.AddComponent(player, new UISelectionCursorComponent(3));
            world.AddComponent(player, new UISelectionCommandComponent());
            world.AddComponent(player, new ArenaDashComponent());
            world.AddComponent(player, new ArenaTrailComponent(28));
            ArenaBoundaryHelper.CreateBoundaries(world, arena);
            return player;
        }
    }
}
