using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Checkpoints.Systems;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Collision.Systems;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Campaign.Systems;
using ECS_Base.Mechanics.Campaign.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Systems;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Presentation.Systems;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.VectorArena.Story.Systems;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Progression.Components;

using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.CollapsingFloor.Systems;
using ECS_Base.Mechanics.Escort.Systems;
using ECS_Base.Mechanics.Lighting.Systems;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Audio.Systems;
namespace ECS_Base.GameConfigs.Prototypes
{
    public class VectorArenaConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable, IMusicShowcase, IAudioExtrasShowcase
    {
        public string Name => "Vector Arena";

        /// <summary>Initialize runs on every restart: hook the codex save on exit once.</summary>
        private static bool _codexSavedOnExit;

        // VECTOR is its own game: window title, its own save folder (old ECS-Base saves are copied over once),
        // and no test-bed Esc-quits / Backspace-restarts keys.
        public string Title => "VECTOR";
        public string SaveFolder => "VectorArena";
        public string[] LegacySaveFiles => new[] { "vector-arena-meta.json", "vector_settings.json", "vector_story.json" };

        public System.Collections.Generic.IReadOnlyList<MusicTrack> MusicTracks => VectorMusicTracks.Everything;
        public System.Collections.Generic.IReadOnlyList<MusicShowcaseRender> MusicShowcase => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(VectorMusicTracks.Showcase(), VectorMusicTracks.ExtraShowcase()));
        /// <summary>--render-music also writes the round-1 jingles, UI sounds and in-key demos.</summary>
        public void RenderAudioExtras(string directory, string filter) => VectorAudioShowcase.RenderExtras(directory, filter);
        public System.Collections.Generic.IReadOnlyList<MusicOneShot> MusicOneShots => VectorReactiveMusic.OneShots;

        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario) => (name ?? "").ToLowerInvariant() switch
        {
            "pad-tour" => new ECS_Base.Mechanics.VectorArena.Playtest.VectorPadTour(), // controller-only menu walk (Steam Deck readiness)
            "screens-audit" => new ECS_Base.Mechanics.VectorArena.Playtest.VectorAuditBot(scenario), // screens-all + text readability audit
            _ => new ECS_Base.Mechanics.VectorArena.Playtest.VectorPlaytestBot(name, scenario),
        };

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            // Draw at the screen's real resolution (crisp text/icons fullscreen) with smooth-sampled UI.
            RenderResolution.Enabled = true;
            RenderResolution.UiSampler = RenderResolution.ForceOff ? SamplerState.PointClamp : SamplerState.LinearClamp;
            var arena = new Rectangle(0, 0, 960, 540);
            // Codex progress lives in vector_codex.json (tests keep the in-memory default).
            ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.UseGameSave();
            ECS_Base.Mechanics.VectorArena.Data.ArenaArcadeProgress.UseGameSave();
            ECS_Base.Mechanics.VectorArena.Data.ArenaShipProgress.UseGameSave(); // vector_ships.json
            ECS_Base.Mechanics.VectorArena.Data.StoryMedalProgress.UseGameSave(); // vector_medals.json
            ECS_Base.Mechanics.VectorArena.Data.ArenaChallengeProgress.UseGameSave(); // vector_challenges.json
            ECS_Base.Mechanics.VectorArena.Data.ArenaPacingProgress.UseGameSave(); // vector_pacing.json (vr2 unlock pacing)
            ECS_Base.Mechanics.VectorArena.Data.ArenaAchievementProgress.UseGameSave(); // vector_achievements.json
            ECS_Base.Mechanics.VectorArena.Data.ArenaLeaderboards.UseGameSave(); // vector_leaderboards.json
            ECS_Base.Mechanics.VectorArena.Data.ArenaFinaleProgress.UseGameSave(); // vector_finale.json (vr2-finale)
            // Run log (local only): one JSON-lines file per run in runs\ (tools/vector-runs.py reads them).
            ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.UseGameSave();
            ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetry.Settings = () => VectorSaveService.Settings;
            if (!_codexSavedOnExit) { _codexSavedOnExit = true; game.Exiting += (_, _) => ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.SaveIfDirty(); }
            var cameraSystem = new CameraSystem(new Vector2(
                Game1.VirtualWidth, Game1.VirtualHeight)); // the back buffer can be any size (fullscreen, resized)
            game.CameraSystem = cameraSystem;

            var statsSystem = new StatsSystem();
            var telemetry = new ECS_Base.Mechanics.VectorArena.Telemetry.ArenaTelemetrySystem();
            statsSystem.Damaged = telemetry.OnDamaged; // run log hears every hit
            statsSystem.Intercept = ECS_Base.Mechanics.VectorArena.Systems.ArenaHalo.Intercept; // HALO: an ally takes the hit
            // Display: resizable window, F11 / Alt+Enter fullscreen (persisted), Settings > Display.
            game.EnableDisplayOptions();
            game.FullscreenToggled = fullscreen => { VectorSaveService.Settings.Fullscreen = fullscreen; VectorSaveService.SaveSettings(); };
            // Mouse stays in the window during live play (always fullscreen; windowed per Settings > CONFINE MOUSE).
            game.CursorConfineSetting = () => VectorSaveService.Settings.ConfineMouse;
            game.CursorGameplayActive = w => !UIStateUtils.IsGameplayBlocked(w) && !ArenaPauseSystem.IsPaused(w);
            // First: which device the player is using (prompts show "Q" or "RB" from it).
            systemManager.AddSystem(new ECS_Base.Mechanics.Input.InputDeviceTrackerSystem());
            var metaSystem = new ArenaMetaSystem(game.Exit, game.SetFullscreen);
            systemManager.AddSystem(metaSystem);
            systemManager.AddSystem(new ArenaPauseSystem());
            systemManager.AddSystem(new UINavigationSystem());
            systemManager.AddSystem(new ArenaInputSystem(new Vector2(1280, 720)));
            // PROTOTYPE REWRITE (ArenaRewriteTuning): input -> generic channel, before movement (a channel slows the ship).
            systemManager.AddSystem(new ArenaRewriteSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.Conversion.Systems.ChannelSystem(ArenaRewrite.IsSuspended, ArenaRewrite.Candidates,
                ArenaRewrite.IsValidTarget, ArenaRewrite.ChannelSeconds, ArenaRewrite.Complete, ArenaRewriteCasters.OnRejected));
            var progressionSystem = new ArenaProgressionSystem();
            systemManager.AddSystem(progressionSystem);
            systemManager.AddSystem(new TopDownMovementSystem());
            systemManager.AddSystem(new ArenaDashSystem());
            // Enemy AI: shared behaviour systems; Vector only supplies the bounds, the gate and the recipes (ArenaEnemyRecipes).
            systemManager.AddSystem(new NavigationFieldSystem(ArenaWorld.NavigationBounds));
            systemManager.AddSystem(new ArenaRelayTargetSystem());
            systemManager.AddSystem(new EscortPayloadSystem(ArenaEnemyAi.IsSuspended)); // Story COURIER
            systemManager.AddSystem(new TargetSelectionSystem());
            systemManager.AddSystem(new TargetedAttackSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new PatternAttackSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new OrbitDecaySystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new FiringPositionSystem(ArenaEnemyAi.IsSuspended)); // keep-range shooters pick a spot that can see the target (walls)
            systemManager.AddSystem(new TargetMovementSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new EscortAllySystem(ArenaEnemyAi.IsSuspended, ArenaEnemyAi.CanBeEscorted));
            systemManager.AddSystem(new LeapAttackSystem(ArenaEnemyAi.IsSuspended));
            // Data-driven bosses (all five): recipes in ArenaBossRecipes, actions handled by ArenaBossPatternActions.
            systemManager.AddSystem(new BossPatternSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new PeriodicBossActionSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.BulletPatterns.Systems.SpiralEmitterSystem(ECS_Base.Mechanics.VectorArena.Bosses.ArenaFinaleActions.SpawnPatternShot, ArenaEnemyAi.IsSuspended)); // vr2-finale spirals
            systemManager.AddSystem(new ConfusionZoneSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ProximityFuseSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new TimedLineAttackSystem(ArenaEnemyAi.IsSuspended,
                (w, caster, beam) => w.AddComponent(beam, new ArenaAttachedSourceComponent(caster.Id))));
            systemManager.AddSystem(new AnchoredSystem());
            systemManager.AddSystem(new NavigationAssistSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ArenaContactCooldownSystem());
            systemManager.AddSystem(new ArenaEnemyTellSystem());
            systemManager.AddSystem(new ArenaChargerTrailSystem());
            systemManager.AddSystem(new ArenaBrainSystem()); // False Mind shield, drift and minions
            systemManager.AddSystem(new ArenaChorusSystem()); // THE CHORUS fragment ring, dash chains, splits, blinks
            systemManager.AddSystem(new LinkedShieldSystem()); // cores shielded while their links live (Chorus)
            systemManager.AddSystem(new FollowEntitySystem());
            systemManager.AddSystem(new OrbitEntitySystem());
            systemManager.AddSystem(new ArenaAbilityEffectSystem());
            systemManager.AddSystem(new TimedProximityChargeSystem());
            systemManager.AddSystem(new OwnerAutoFireSystem());
            systemManager.AddSystem(new ExpireAfterSystem());
            systemManager.AddSystem(new ActionLockSystem());
            // VOLTAGE HOT SHOTS: enemy shot requests fly faster (1 outside the tier).
            systemManager.AddSystem(new ProjectileRequestSpeedScaleSystem(Faction.Enemy,
                w => ArenaVoltageRun.Stat(w, ECS_Base.Mechanics.VectorArena.Data.ArenaVoltageStats.EnemyShotSpeed, 1f) * ArenaFinale.EnemyShotSpeed(w))); // + OVERCLOCK loop modifier
            systemManager.AddSystem(new ArenaProjectileRequestSystem());
            systemManager.AddSystem(new ProtectionSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.Stats.Systems.HealthDecaySystem(ArenaEnemyAi.IsSuspended)); // REWRITE allies wear out
            systemManager.AddSystem(new ECS_Base.Mechanics.Stats.Systems.HealthRegenSystem(ArenaEnemyAi.IsSuspended)); // vr2: REGEN elites
            // ECHOES (the ECHO ship's EARNED echoes, ArenaHookTuning): sync before the weapons, which report shots to the recorder.
            systemManager.AddSystem(new ArenaHookSystem());
            systemManager.AddSystem(new ArenaWeaponSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.Echoes.Systems.EchoSystem(ArenaHooks.IsSuspended, ArenaHooks.AimOf, ArenaHooks.FireEcho, ArenaHooks.OnEchoSpawned));
            // Reflective Coil (Story attachment): a dash turns enemy shots around.
            systemManager.AddSystem(new ProjectileReflectSystem(ArenaReflection.IsDashing, ArenaReflection.HostileShots, ArenaReflection.TurnAround));
            systemManager.AddSystem(new RadialImpulseSystem());
            systemManager.AddSystem(new VortexForceSystem());
            systemManager.AddSystem(new PullFieldSystem(ArenaEnemyAi.IsSuspended)); // Story SCRAP FIELD magnets (round 2 routes)
            systemManager.AddSystem(new TimedCombatModifierSystem());
            systemManager.AddSystem(new ArenaPrismSystem()); // PRISM: allies are lenses; beams/blasts fan out of them (before they resolve)
            // Endless scaling (vr2-upgrades): new hostile bodies get their wave's health before anything can damage them.
            systemManager.AddSystem(new ECS_Base.Mechanics.Difficulty.Systems.SpawnScalingSystem(ArenaEndlessScaling.MultiplierFor));
            systemManager.AddSystem(new ArenaRaySystem(statsSystem));
            systemManager.AddSystem(new AreaAttackSystem(statsSystem));
            systemManager.AddSystem(new ArenaAttachedHazardSystem());
            systemManager.AddSystem(new TelegraphedHazardSystem(statsSystem,
                (w, target, direction) => { if (w.HasComponent<PlayerComponent>(target)) ArenaImpactFeedback.PlayerHurt(w, target, direction); }));
            systemManager.AddSystem(new ShockwaveRingSystem(statsSystem, ArenaEnemyAi.IsSuspended,
                (w, target, direction) => { if (w.HasComponent<PlayerComponent>(target)) { VectorAudioService.PlayHit(); ArenaImpactFeedback.PlayerHurt(w, target, direction); } }));
            systemManager.AddSystem(new LinkedBeamSystem(statsSystem, ArenaEnemyAi.IsSuspended,
                (w, target, direction) => { if (w.HasComponent<PlayerComponent>(target)) ArenaImpactFeedback.PlayerHurt(w, target, direction); }));
            systemManager.AddSystem(new ArenaProjectileSystem());
            systemManager.AddSystem(new HomingSystem());
            systemManager.AddSystem(new ReturnToOwnerSystem());
            systemManager.AddSystem(new OrbitOwnerSystem());
            systemManager.AddSystem(new KnockbackSystem());
            systemManager.AddSystem(new ArenaProjectileWallCleanupSystem(arena));
            systemManager.AddSystem(new CollisionSystem());
            // vr2-finale: FIREWALL walls push and burn, final boss bodies, parts ride their owners, the LOCKDOWN wrap.
            systemManager.AddSystem(new ECS_Base.Mechanics.Hazards.Systems.AdvancingWallSystem(statsSystem, ArenaEnemyAi.IsSuspended,
                (w, target, direction) => { if (w.HasComponent<PlayerComponent>(target)) { VectorAudioService.PlayHit(); ArenaImpactFeedback.PlayerHurt(w, target, direction); } }));
            systemManager.AddSystem(new ECS_Base.Mechanics.VectorArena.Bosses.ArenaFinaleBossSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.BossParts.Systems.AttachedPartSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new WrapAroundSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ShrinkingBoundsSystem(ArenaEnemyAi.IsSuspended));
            // Every mode is confined (ArenaWorld.ConfinementBounds): a closing arena, Story's walled play area, or the arena.
            systemManager.AddSystem(new ConfineToBoundsSystem(ArenaWorld.ConfinementBounds));
            systemManager.AddSystem(new CollapsingFloorSystem(ArenaEnemyAi.IsSuspended, // Story COLLAPSE
                (w, walker, safe) => ECS_Base.Mechanics.VectorArena.Story.Missions.CollapseMission.OnFell(w, walker, safe, statsSystem),
                (w, walker) => w.TryGetComponent<ArenaDashComponent>(walker, out var dash) && dash.IsDashing));
            systemManager.AddSystem(new ArenaSpikeRicochetSystem(arena));
            systemManager.AddSystem(new ArenaTrailSystem());
            // REWRITE allies: ram enemies (both take damage) and take enemy shots. Before StatsSystem / ArenaDeathSystem: kills credited this frame.
            systemManager.AddSystem(new ContactClashSystem(statsSystem, ArenaRewrite.IsSuspended, ArenaRewrite.BodyDamageOf));
            systemManager.AddSystem(new ArenaRewriteShotSystem(statsSystem));
            systemManager.AddSystem(statsSystem);
            systemManager.AddSystem(new DamageFlashSystem());
            systemManager.AddSystem(new InvulnerabilitySystem());
            systemManager.AddSystem(new ProjectileTravelSystem());
            // PRISM REFRACTION: shots crossing an ally lens split into a fan, before hits resolve.
            systemManager.AddSystem(new ProjectileRefractionSystem(ArenaPrism.IsSuspended, ArenaPrism.SpawnSide, ArenaPrism.ScaleParent, ArenaPrism.OnRefracted));
            systemManager.AddSystem(new CombatSystem(statsSystem, new ArenaProjectileHitPolicy()));
            systemManager.AddSystem(new ECS_Base.Mechanics.Stats.Systems.HitShieldSystem(ArenaEnemyAi.IsSuspended)); // DEFLECTOR shields (vr2-upgrades)
            systemManager.AddSystem(new ArenaRoundUpgradeSystem());
            // Act III: the Chorus writes your allies back (enemy channel); right after CombatSystem, whose hit events break it.
            systemManager.AddSystem(new ECS_Base.Mechanics.Conversion.Systems.RewriteCasterSystem(ArenaRewriteCasters.IsSuspended,
                ArenaRewriteCasters.TakeBack, ArenaRewriteCasters.OnBroken));
            // Bosses with a rewrite finish (ECHO) are pinned at 0 instead of dying: after the damage, before codex/death.
            systemManager.AddSystem(new ECS_Base.Mechanics.Conversion.Systems.RewriteFinishSystem(ArenaEnemyAi.IsSuspended));
            // Codex: reads deaths before ArenaDeathSystem removes the bodies (it only reads; ArenaDeathSystem still owns death).
            systemManager.AddSystem(new ECS_Base.Mechanics.Codex.Systems.CodexTrackingSystem(() => ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.Log, ArenaEnemyAi.IsSuspended));
            // PROTOTYPE features (GRAZE / WRECKAGE): grazer sync and wreckage drops, before ArenaDeathSystem removes the dead.
            systemManager.AddSystem(new ArenaFeatureSystem());
            systemManager.AddSystem(new ArenaDeathSystem());
            systemManager.AddSystem(new ArenaFinaleSystem()); // vr2-finale: final fight, RUN COMPLETE, CASH OUT / LOOP (after deaths resolve)
            // WRECKAGE stops enemy shots before ArenaCombatSystem checks them against the player.
            systemManager.AddSystem(new ECS_Base.Mechanics.Debris.Systems.DebrisSystem(ArenaFeatures.IsSuspended, ArenaFeatures.EnemyShots,
                ArenaFeatures.OnShotBlocked, ArenaFeatures.OnPieceBroken));
            systemManager.AddSystem(new ArenaCritFeedbackSystem());
            systemManager.AddSystem(new ProjectileSplitSystem(ArenaShotUpgrades.SpawnSplitChild, ArenaShotUpgrades.ProjectileBudget));
            systemManager.AddSystem(new ArenaCombatSystem(statsSystem, arena));
            systemManager.AddSystem(new ArenaHaloSystem()); // round 2: HALO allies that covered a hit break here
            // GRAZE: after ArenaCombatSystem, so shots that hit this frame are gone and never count.
            systemManager.AddSystem(new ECS_Base.Mechanics.Graze.Systems.GrazeSystem(ArenaFeatures.IsSuspended, ArenaFeatures.EnemyShots, ArenaFeatures.CanGraze,
                ArenaFeatures.OnGraze, (w, player) => ArenaFeatures.OnMeterFull(w, player, statsSystem), ArenaFeatures.IsPhasing));
            systemManager.AddSystem(new ArenaStyleChainSystem());
            systemManager.AddSystem(new ArenaPickupSystem());
            // First-run Arcade tutorial (shared Tutorial mechanic, Vector steps). Before ArenaRunSystem: waves wait for it.
            systemManager.AddSystem(new ArenaTutorialSystem(arena));
            systemManager.AddSystem(new ArenaRunSystem(arena));
            systemManager.AddSystem(new ArenaSectorSystem(statsSystem)); // vr2: sectors every 10 waves (walls, hazards); right after the run director
            systemManager.AddSystem(new ArenaRunEventSystem()); // vr2: run events, before the wave's first spawn
            systemManager.AddSystem(new ArenaMetaPerkSystem()); // Arcade meta modules: QUICK START on the first live frame, ABILITY OVERFLOW bonus lost between waves
            systemManager.AddSystem(new ArenaBossSystem(arena));
            systemManager.AddSystem(new ArenaChallengeSystem()); // Arcade challenges: after the boss system (boss defeated = it was up and is gone)
            systemManager.AddSystem(new ArenaAnnouncerSystem()); // vr2: sector / event / NEW CONTACT banner
            systemManager.AddSystem(new ArenaModeSystem()); // Arcade modes: BLITZ clock, BOSS RUSH banking / level-ups (after bosses and challenges)
            systemManager.AddSystem(new ArenaAchievementSystem()); // achievements: counters, checks against the saves, toasts (after modes)
            systemManager.AddSystem(new ArenaHealthDropSystem()); // HEALTH DROPS prototype (off by default): boss drop, capsules (after bosses)
            systemManager.AddSystem(new ArenaLoopModifierSystem()); // vr2-finale loop modifiers on new enemies / capsules (after spawns and drops)
            systemManager.AddSystem(new ScaleWithHealthSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.VectorArena.Bosses.ArenaFinaleActionSystem()); // finale.* boss actions (before the shared adapter)
            systemManager.AddSystem(new ArenaBossActionRequestSystem());
            systemManager.AddSystem(new CampaignDialogueSystem());
            systemManager.AddSystem(new UplinkSystem());
            systemManager.AddSystem(new HazardGridSystem(statsSystem, ArenaEnemyAi.IsSuspended,
                (w, player, direction) => { VectorAudioService.PlayHit(); ArenaImpactFeedback.PlayerHurt(w, player, direction); }));
            systemManager.AddSystem(new CheckpointSystem(ArenaStorySystem.OnCheckpointReached, ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ArenaStorySystem());
            systemManager.AddSystem(new StoryExpertSystem()); // round 2: EXPERT MODE remix of new hostiles and Story bosses
            systemManager.AddSystem(new StoryMedalSystem()); // round 2: medal tracking, settle on clear, debrief reveal
            // vr3: defended Story objectives (relays, courier) raise alerts: alarm, radio at 50% / 25%, edge marker (drawn below).
            systemManager.AddSystem(new ECS_Base.Mechanics.VectorArena.Story.StoryDefenseSyncSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.DefendAlerts.Systems.DefendedObjectAlertSystem(ECS_Base.Mechanics.VectorArena.Story.StoryDefense.OnAlert, ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ArenaFeedbackSystem());
            // Round-1 juice: kill sparks, rumble events, clutter meter (game time); boss wreck, death beat, impact frames (real time).
            systemManager.AddSystem(new ArenaJuiceSystem());
            systemManager.AddSystem(new ArenaJuiceRealtimeSystem());
            // Controller rumble (shared): never under autoplay/tests or unfocused; strength = Settings > RUMBLE.
            systemManager.AddSystem(new ECS_Base.Mechanics.Input.Rumble.RumbleSystem(
                () => ArenaFeelSettings.RumbleScale(ArenaFeelSettings.RumbleLevel(VectorSaveService.Settings)), () => game.IsActive));
            // Round 1 audio: lazy tracks, jingles and UI sounds (never under autoplay/tests: nothing is heard there).
            VectorAudioSetup.Ensure();
            systemManager.AddSystem(new ArenaJingleSystem());
            // Procedural music: Vector picks the cue, the shared system plays it (tracks in VectorMusicTracks).
            systemManager.AddSystem(new ArenaMusicSystem());
            systemManager.AddSystem(new ProceduralMusicSystem(ArenaMusicSystem.Player, () => VectorAudioService.EffectiveMusicVolume));
            systemManager.AddSystem(new SectorCameraSystem(new Vector2(1280, 720)));
            systemManager.AddSystem(new ArenaCameraSystem(arena, new Vector2(1280, 720)));
            systemManager.AddSystem(new CameraShakeSystem());
            var featurePresentation = new ArenaFeaturePresentationSystem(game.GraphicsDevice, cameraSystem); // PROTOTYPE features: wreckage, graze
            var finaleArt = new ArenaFinaleWorldArt(game.GraphicsDevice); // vr2-finale: final boss bodies / walls on the floor
            var juicePresentation = new ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaJuicePresentationSystem(game.GraphicsDevice, cameraSystem, game.Content);
            systemManager.AddSystem(new ArenaVisualSystem(game.GraphicsDevice, cameraSystem, arena)
            {
                // Floor: wreckage, then spawn markers and kill sparks (under shots and ships).
                FloorLayer = (w, batch) => { featurePresentation.DrawFloor(w, batch); finaleArt.DrawFloor(w, batch); juicePresentation.DrawFloor(w, batch); }
            });
            systemManager.AddSystem(new ArenaHookPresentationSystem(game.GraphicsDevice, cameraSystem)); // echoes, their meter, world popups
            systemManager.AddSystem(featurePresentation);
            systemManager.AddSystem(new ArenaRewritePresentationSystem(game.GraphicsDevice, cameraSystem, game.Content)); // PROTOTYPE REWRITE: allies, channel ring
            systemManager.AddSystem(new DarknessOverlaySystem(game.GraphicsDevice, cameraSystem)); // Story DARK SECTOR: after the world, before telegraphs/HUD
            systemManager.AddSystem(new ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaSectorPresentationSystem(game.GraphicsDevice, cameraSystem)); // vr2: rising walls, strikes, elite traits, bounty
            systemManager.AddSystem(new ArenaBossPresentationSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new ECS_Base.Mechanics.VectorArena.Presentation.Systems.StoryDefensePresentationSystem(game.GraphicsDevice, cameraSystem, game.Content)); // vr3: defended objective ring + edge arrow
            systemManager.AddSystem(juicePresentation); // boss wreck, impact frames, footage rumble meter
            systemManager.AddSystem(new ArenaMenuScreenSystem(game.GraphicsDevice));
            systemManager.AddSystem(new ECS_Base.Mechanics.VectorArena.Presentation.Systems.ArenaRouteMapSystem(game.GraphicsDevice, cameraSystem, game.Content)); // round 2: ROUTE MAP (27), secret banner, faint rings
            systemManager.AddSystem(new ArenaHudSystem());
            systemManager.AddSystem(new ArenaFinaleScreenSystem(game.GraphicsDevice, game.Content)); // vr2-finale banners, radio hint, RUN COMPLETE
            systemManager.AddSystem(new ArenaDebugSystem());
            systemManager.AddSystem(new ArenaRestartSystem(game));
            systemManager.AddSystem(telemetry); // run log: after every gameplay system, before the view sync
            systemManager.AddSystem(new ArenaUiSoundSystem()); // round 1: the frame's menu sound (before the view sync, which stays last)
            // Last: menus opened by later systems this frame (game over, Story FAILED, level-up) are synced before Draw (no dark frame).
            systemManager.AddSystem(new ArenaViewSyncSystem(metaSystem, progressionSystem));

            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(Vector2.Zero, 0.12f, Vector2.Zero, 1.5f, 1f));
            world.AddComponent(camera, new FixedCameraZoomComponent());
            world.AddComponent(camera, new CameraShakeComponent(maxOffset: 14f, decayRate: 3.2f));
            world.AddComponent(camera, new CameraShakeScaleComponent(1f)); // Settings > SCREEN SHAKE (ApplySettings sets it)
            ArenaJuice.Ensure(world);

            var run = world.CreateEntity();
            world.AddComponent(run, new ArenaRunComponent());
            world.AddComponent(run, new ArenaStyleChainComponent());
            var story = world.CreateEntity();
            world.AddComponent(story, new ArenaStoryComponent { AwaitingBriefing = true });
            world.AddComponent(story, new CampaignRunComponent("vector-pilot"));

            var gameplayPause = world.CreateEntity();
            world.AddComponent(gameplayPause, new GameplayPauseComponent());

            var meta = world.CreateEntity();
            world.AddComponent(meta, new ArenaMetaProgressionComponent());
            world.AddComponent(meta, new UIScreenStackComponent(0));
            world.AddComponent(meta, new UIScreenComponent("vector-arena-front-end", true));
            world.AddComponent(meta, new UISelectionCursorComponent(4));
            world.AddComponent(meta, new UISelectionCommandComponent());

            var presentation = world.CreateEntity();
            world.AddComponent(presentation, new PresentationFilterComponent(0.18f, 0.75f, 0.012f));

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
            world.AddComponent(player, new ECS_Base.Mechanics.Codex.Components.CodexObserverComponent(ECS_Base.Mechanics.VectorArena.Codex.VectorCodex.ObserverRadius));
            world.AddComponent(player, new FactionComponent(Faction.Player));
            world.AddComponent(player, new TargetableComponent());
            world.AddComponent(player, new CameraTargetComponent(true));
            world.AddComponent(player, new StatsComponent(10f, 1f, 0f, 1f));
            // ArenaCombatSystem owns player death/game-over presentation; do not let generic combat remove the player first.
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
            world.AddComponent(player, new ArenaVisualComponent(new Vector2(28, 28), Color.White, Color.Black, 2.5f));

            ArenaBoundaryHelper.CreateBoundaries(world, arena);

            var health = world.CreateEntity();
            world.AddComponent(health, VectorHudLayout.HealthReadout(player.Id));
            var lowHealth = world.CreateEntity();
            world.AddComponent(lowHealth, new UIAlertTagComponent(new Vector2(200, 21), "HULL CRITICAL", new Color(255, 96, 104)));
            world.AddComponent(lowHealth, new ArenaLowHealthAlertComponent());

            // Wave and clock are separate elements (no inline separator): "WAVE 3" white, the time dim beside it.
            var hud = world.CreateEntity();
            world.AddComponent(hud, new UITextComponent(null, "", new Vector2(628, 16)) { Color = new Color(226, 234, 246), Scale = 1.05f, Alignment = TextAlignment.Right });
            world.AddComponent(hud, new ArenaHudTextComponent());
            var hudTime = world.CreateEntity();
            world.AddComponent(hudTime, new UITextComponent(null, "", new Vector2(652, 19)) { Color = new Color(150, 166, 192), Scale = .9f, Alignment = TextAlignment.Left });
            world.AddComponent(hudTime, new ArenaHudTimeTextComponent());
            var hudTimeBonus = world.CreateEntity(); // BLITZ "+10s" (ArenaHudSystem)
            world.AddComponent(hudTimeBonus, new UITextComponent(null, "", VectorHudLayout.TimeBonusText) { Color = VectorHudLayout.TimeBonusColor, Scale = .9f, Alignment = TextAlignment.Left });
            world.AddComponent(hudTimeBonus, new ArenaHudTimeBonusTextComponent());
            var hudMode = world.CreateEntity();
            world.AddComponent(hudMode, new UITextComponent(null, "", new Vector2(640, 40)) { Color = new Color(255, 110, 104), Scale = .7f, Alignment = TextAlignment.Center });
            world.AddComponent(hudMode, new ArenaHudModeTextComponent());
            var hardLoopBanner = world.CreateEntity(); // fed by ArenaHudSystem when the first boss loop ends
            world.AddComponent(hardLoopBanner, new UITitleCardComponent(VectorHudLayout.HardLoopBanner));
            world.AddComponent(hardLoopBanner, new ArenaHardLoopBannerComponent());
            var score = world.CreateEntity();
            world.AddComponent(score, new UITextComponent(null, "SCORE 0", new Vector2(1255, 18)) { Color = new Color(255, 220, 133), Scale = 1.35f, Alignment = TextAlignment.Right });
            world.AddComponent(score, new ArenaScoreTextComponent());
            var style = world.CreateEntity();
            world.AddComponent(style, new UITextComponent(null, "", new Vector2(1255, 50)) { Color = new Color(255, 178, 112), Scale = 1.1f, Alignment = TextAlignment.Right });
            world.AddComponent(style, new ArenaStyleTextComponent());
            var xpBar = world.CreateEntity();
            world.AddComponent(xpBar, new UIProgressBarComponent(new Rectangle(250, 684, 780, 14), 0, 1) { BackgroundColor = new Color(18, 36, 25), ForegroundColor = new Color(83, 220, 112), BorderColor = new Color(120, 200, 140), BorderThickness = 1 });
            world.AddComponent(xpBar, new ArenaXpBarComponent());
            var xpLabel = world.CreateEntity();
            world.AddComponent(xpLabel, new UITextComponent(null, "", new Vector2(252, 666)) { Color = new Color(210, 255, 218), Scale = .78f, Alignment = TextAlignment.Left });
            world.AddComponent(xpLabel, new ArenaXpLabelComponent());
            var xpValue = world.CreateEntity();
            world.AddComponent(xpValue, new UITextComponent(null, "", new Vector2(1028, 667)) { Color = new Color(140, 190, 152), Scale = .7f, Alignment = TextAlignment.Right });
            world.AddComponent(xpValue, new ArenaXpValueTextComponent());
            // Loadout cards: keycap + slot label, name, recharge readout (fed by ArenaHudSystem). Dash has a small card of its own.
            var primaryLoadout = world.CreateEntity();
            world.AddComponent(primaryLoadout, new UILoadoutDisplayComponent(VectorHudLayout.PrimaryCard, "PRIMARY"));
            world.AddComponent(primaryLoadout, new ArenaLoadoutHudSlotComponent(0));
            var secondaryLoadout = world.CreateEntity();
            world.AddComponent(secondaryLoadout, new UILoadoutDisplayComponent(VectorHudLayout.SecondaryCard, "SECONDARY"));
            world.AddComponent(secondaryLoadout, new ArenaLoadoutHudSlotComponent(1));
            var dashLoadout = world.CreateEntity();
            world.AddComponent(dashLoadout, new UILoadoutDisplayComponent(VectorHudLayout.DashCard, "DASH") { Compact = true, Shape = UIPreviewShape.Chevron });
            world.AddComponent(dashLoadout, new ArenaLoadoutHudSlotComponent(3));
            var abilityLoadout = world.CreateEntity();
            world.AddComponent(abilityLoadout, new UILoadoutDisplayComponent(VectorHudLayout.AbilityCard, "ABILITY"));
            world.AddComponent(abilityLoadout, new ArenaLoadoutHudSlotComponent(2));
            var bossBar = world.CreateEntity();
            world.AddComponent(bossBar, new UIProgressBarComponent(VectorHudLayout.BossBar, 0, 1) { BackgroundColor = new Color(44, 20, 28), ForegroundColor = new Color(236, 87, 109), BorderColor = Color.Black, BorderThickness = 2 });
            world.AddComponent(bossBar, new ArenaBossBarComponent());
            var bossName = world.CreateEntity();
            world.AddComponent(bossName, new UITextComponent(null, "", VectorHudLayout.BossName) { Color = new Color(255, 232, 210), Scale = 1f, Alignment = TextAlignment.Center });
            world.AddComponent(bossName, new ArenaBossNameTextComponent());
            var bossTag = world.CreateEntity();
            world.AddComponent(bossTag, new UITextComponent(null, "", VectorHudLayout.BossTag) { Color = new Color(176, 160, 172), Scale = .7f, Alignment = TextAlignment.Center });
            world.AddComponent(bossTag, new ArenaBossTagTextComponent());

            var debug = world.CreateEntity();
            world.AddComponent(debug, new ArenaDebugComponent());
            world.AddComponent(debug, new ArenaDebugSandboxComponent());
            world.AddComponent(debug, new UIScreenComponent("vector-arena-sandbox", false));
            var debugText = world.CreateEntity();
            world.AddComponent(debugText, new UITextComponent(null, "", VectorHudLayout.DebugReadout) { Color = new Color(155, 189, 202), Scale = .8f });
            world.AddComponent(debugText, new ArenaDebugTextComponent());
            // Sandbox: what is switched on (INVINCIBLE, AI FROZEN...) under the hearts, and the SPAWN AT CURSOR marker.
            var sandboxTags = world.CreateEntity();
            world.AddComponent(sandboxTags, new UIStatusTagRowComponent(VectorHudLayout.SandboxTags));
            world.AddComponent(sandboxTags, new ArenaSandboxTagsComponent());
            var sandboxCursor = world.CreateEntity();
            world.AddComponent(sandboxCursor, new PositionComponent(0, 0));
            world.AddComponent(sandboxCursor, new ArenaSandboxCursorComponent());

            var upgradeText = world.CreateEntity();
            world.AddComponent(upgradeText, new UITextComponent(null, "", new Vector2(385, 260)) { Color = new Color(247, 234, 205), Scale = 1.25f });
            world.AddComponent(upgradeText, new ArenaUpgradeTextComponent());

            var homeText = world.CreateEntity();
            world.AddComponent(homeText, new UITextComponent(null, "", new Vector2(410, 160)) { Color = new Color(239, 230, 207), Scale = 1.15f });
            world.AddComponent(homeText, new ArenaHomeTextComponent());
            var homeMenu = world.CreateEntity();
            world.AddComponent(homeMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "ARCADE"));
            world.AddComponent(homeMenu, new ArenaHomeMenuComponent());
            var mainMenu = world.CreateEntity();
            world.AddComponent(mainMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "VECTOR"));
            world.AddComponent(mainMenu, new ArenaMainMenuComponent());
            var codexView = world.CreateEntity(); // the Codex screens (ArenaMetaSystem.Codex)
            world.AddComponent(codexView, new UICodexViewComponent(new Rectangle(0, 0, 1280, 720)));
            var inventoryMenu = world.CreateEntity();
            world.AddComponent(inventoryMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "INVENTORY"));
            world.AddComponent(inventoryMenu, new ArenaInventoryMenuComponent());
            var debugMenu = world.CreateEntity();
            world.AddComponent(debugMenu, new UISelectionMenuComponent(UIMenuGeometry.SandboxPanel, "SANDBOX"));
            world.AddComponent(debugMenu, new ArenaDebugMenuComponent());

            var endText = world.CreateEntity();
            world.AddComponent(endText, new UITextComponent(null, "", new Vector2(435, 275)) { Color = new Color(247, 234, 205), Scale = 1.25f });
            world.AddComponent(endText, new ArenaEndRunTextComponent());
            var endMenu = world.CreateEntity();
            world.AddComponent(endMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "RUN COMPLETE"));
            world.AddComponent(endMenu, new ArenaEndRunMenuComponent());
            var storyMenu = world.CreateEntity();
            world.AddComponent(storyMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "PILOT EPISODE"));
            world.AddComponent(storyMenu, new ArenaStoryMenuComponent());
            // Story HUD: radio box above the loadout cards, objective panel top-left, mission title card (fed by ArenaStorySystem).
            var storyDialogue = world.CreateEntity();
            world.AddComponent(storyDialogue, new UIDialogueBoxComponent(VectorHudLayout.RadioBox));
            world.AddComponent(storyDialogue, new ArenaStoryDialogueTextComponent());
            var storyObjective = world.CreateEntity();
            world.AddComponent(storyObjective, new UIObjectivePanelComponent(VectorHudLayout.ObjectivePanel));
            world.AddComponent(storyObjective, new ArenaStoryObjectiveTextComponent());
            var storyTitle = world.CreateEntity();
            world.AddComponent(storyTitle, new UITitleCardComponent(VectorHudLayout.TitleCard));
            world.AddComponent(storyTitle, new ArenaStoryTitleTextComponent());
            var upgradeMenu = world.CreateEntity();
            world.AddComponent(upgradeMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "LEVEL UP"));
            world.AddComponent(upgradeMenu, new ArenaUpgradeMenuComponent());
            var finaleMenu = world.CreateEntity(); // vr2-finale: CASH OUT / LOOP and loop modifier cards
            world.AddComponent(finaleMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "RUN COMPLETE") { Visible = false });
            world.AddComponent(finaleMenu, new ArenaFinaleMenuComponent());
            world.AddComponent(finaleMenu, new UIScreenComponent("finale"));
            world.AddComponent(finaleMenu, new UISelectionCursorComponent(0));
            world.AddComponent(finaleMenu, new UISelectionCommandComponent());

            var pauseMenu = world.CreateEntity();
            world.AddComponent(pauseMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "PAUSE") { UsePauseLayout = true, Visible = false });
            world.AddComponent(pauseMenu, new ArenaPauseMenuComponent());
            world.AddComponent(pauseMenu, new UIScreenComponent("vector-arena-pause", false));

            var modal = world.CreateEntity();
            world.AddComponent(modal, new UIModalStateComponent("ArenaRunOver", false, true));
        }
    }
}
