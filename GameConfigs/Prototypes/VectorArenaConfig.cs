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
    public class VectorArenaConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable, IMusicShowcase
    {
        public string Name => "Vector Arena";

        // VECTOR is its own game: window title, its own save folder (old ECS-Base saves are copied over once),
        // and no test-bed Esc-quits / Backspace-restarts keys.
        public string Title => "VECTOR";
        public string SaveFolder => "VectorArena";
        public string[] LegacySaveFiles => new[] { "vector-arena-meta.json", "vector_settings.json", "vector_story.json" };

        public System.Collections.Generic.IReadOnlyList<MusicTrack> MusicTracks => VectorMusicTracks.All;
        public System.Collections.Generic.IReadOnlyList<MusicShowcaseRender> MusicShowcase => VectorMusicTracks.Showcase();

        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario) => new ECS_Base.Mechanics.VectorArena.Playtest.VectorPlaytestBot(name, scenario);

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            // Draw at the screen's real resolution (crisp text/icons fullscreen) with smooth-sampled UI.
            RenderResolution.Enabled = true;
            RenderResolution.UiSampler = RenderResolution.ForceOff ? SamplerState.PointClamp : SamplerState.LinearClamp;
            var arena = new Rectangle(0, 0, 960, 540);
            var cameraSystem = new CameraSystem(new Vector2(
                Game1.VirtualWidth, Game1.VirtualHeight)); // the back buffer can be any size (fullscreen, resized)
            game.CameraSystem = cameraSystem;

            var statsSystem = new StatsSystem();
            // Display: resizable window, F11 / Alt+Enter fullscreen (persisted), Settings > Display.
            game.EnableDisplayOptions();
            game.FullscreenToggled = fullscreen => { VectorSaveService.Settings.Fullscreen = fullscreen; VectorSaveService.SaveSettings(); };
            systemManager.AddSystem(new ArenaMetaSystem(game.Exit, game.SetFullscreen));
            systemManager.AddSystem(new ArenaPauseSystem());
            systemManager.AddSystem(new UINavigationSystem());
            systemManager.AddSystem(new ArenaInputSystem(new Vector2(1280, 720)));
            systemManager.AddSystem(new ArenaProgressionSystem());
            systemManager.AddSystem(new TopDownMovementSystem());
            systemManager.AddSystem(new ArenaDashSystem());
            // Enemy AI: shared behaviour systems; Vector only supplies the bounds, the gate and the recipes (ArenaEnemyRecipes).
            systemManager.AddSystem(new NavigationFieldSystem(ArenaWorld.NavigationBounds));
            systemManager.AddSystem(new ArenaRelayTargetSystem());
            systemManager.AddSystem(new EscortPayloadSystem(ArenaEnemyAi.IsSuspended)); // Story COURIER
            systemManager.AddSystem(new TargetSelectionSystem());
            systemManager.AddSystem(new TargetedAttackSystem());
            systemManager.AddSystem(new PatternAttackSystem());
            systemManager.AddSystem(new OrbitDecaySystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new TargetMovementSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new EscortAllySystem(ArenaEnemyAi.IsSuspended, ArenaEnemyAi.CanBeEscorted));
            systemManager.AddSystem(new LeapAttackSystem(ArenaEnemyAi.IsSuspended));
            // Data-driven bosses (all five): recipes in ArenaBossRecipes, actions handled by ArenaBossPatternActions.
            systemManager.AddSystem(new BossPatternSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new PeriodicBossActionSystem(ArenaEnemyAi.IsSuspended));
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
            systemManager.AddSystem(new ArenaProjectileRequestSystem());
            systemManager.AddSystem(new ProtectionSystem());
            systemManager.AddSystem(new ArenaWeaponSystem());
            // Reflective Coil (Story attachment): a dash turns enemy shots around.
            systemManager.AddSystem(new ProjectileReflectSystem(ArenaReflection.IsDashing, ArenaReflection.HostileShots, ArenaReflection.TurnAround));
            systemManager.AddSystem(new RadialImpulseSystem());
            systemManager.AddSystem(new VortexForceSystem());
            systemManager.AddSystem(new TimedCombatModifierSystem());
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
            // Story sectors are walled, so confinement is off there, except inside a closing arena (THE THRONE).
            systemManager.AddSystem(new ShrinkingBoundsSystem(ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ConfineToBoundsSystem(world => ArenaStorySystem.IsInStoryRun(world) ? ShrinkingBoundsSystem.Current(world) : ArenaWorld.NavigationBounds(world)));
            systemManager.AddSystem(new CollapsingFloorSystem(ArenaEnemyAi.IsSuspended, // Story COLLAPSE
                (w, walker, safe) => ECS_Base.Mechanics.VectorArena.Story.Missions.CollapseMission.OnFell(w, walker, safe, statsSystem),
                (w, walker) => w.TryGetComponent<ArenaDashComponent>(walker, out var dash) && dash.IsDashing));
            systemManager.AddSystem(new ArenaSpikeRicochetSystem(arena));
            systemManager.AddSystem(new ArenaTrailSystem());
            systemManager.AddSystem(statsSystem);
            systemManager.AddSystem(new DamageFlashSystem());
            systemManager.AddSystem(new InvulnerabilitySystem());
            systemManager.AddSystem(new ProjectileTravelSystem());
            systemManager.AddSystem(new CombatSystem(statsSystem, new ArenaProjectileHitPolicy()));
            systemManager.AddSystem(new ArenaDeathSystem());
            systemManager.AddSystem(new ArenaCritFeedbackSystem());
            systemManager.AddSystem(new ProjectileSplitSystem(ArenaShotUpgrades.SpawnSplitChild));
            systemManager.AddSystem(new ArenaCombatSystem(statsSystem, arena));
            systemManager.AddSystem(new ArenaStyleChainSystem());
            systemManager.AddSystem(new ArenaPickupSystem());
            // First-run Arcade tutorial (shared Tutorial mechanic, Vector steps). Before ArenaRunSystem: waves wait for it.
            systemManager.AddSystem(new ArenaTutorialSystem(arena));
            systemManager.AddSystem(new ArenaRunSystem(arena));
            systemManager.AddSystem(new ArenaBossSystem(arena));
            systemManager.AddSystem(new ScaleWithHealthSystem());
            systemManager.AddSystem(new ArenaBossActionRequestSystem());
            systemManager.AddSystem(new CampaignDialogueSystem());
            systemManager.AddSystem(new UplinkSystem());
            systemManager.AddSystem(new HazardGridSystem(statsSystem, ArenaEnemyAi.IsSuspended,
                (w, player, direction) => { VectorAudioService.PlayHit(); ArenaImpactFeedback.PlayerHurt(w, player, direction); }));
            systemManager.AddSystem(new CheckpointSystem(ArenaStorySystem.OnCheckpointReached, ArenaEnemyAi.IsSuspended));
            systemManager.AddSystem(new ArenaStorySystem());
            systemManager.AddSystem(new ArenaFeedbackSystem());
            // Procedural music: Vector picks the cue, the shared system plays it (tracks in VectorMusicTracks).
            systemManager.AddSystem(new ArenaMusicSystem());
            systemManager.AddSystem(new ProceduralMusicSystem(ArenaMusicSystem.Player, () => VectorAudioService.EffectiveMusicVolume));
            systemManager.AddSystem(new SectorCameraSystem(new Vector2(1280, 720)));
            systemManager.AddSystem(new ArenaCameraSystem(arena, new Vector2(1280, 720)));
            systemManager.AddSystem(new CameraShakeSystem());
            systemManager.AddSystem(new ArenaVisualSystem(game.GraphicsDevice, cameraSystem, arena));
            systemManager.AddSystem(new DarknessOverlaySystem(game.GraphicsDevice, cameraSystem)); // Story DARK SECTOR: after the world, before telegraphs/HUD
            systemManager.AddSystem(new ArenaBossPresentationSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new ArenaMenuScreenSystem(game.GraphicsDevice));
            systemManager.AddSystem(new ArenaStoryOverlaySystem(game.GraphicsDevice));
            systemManager.AddSystem(new ArenaHudSystem());
            systemManager.AddSystem(new ArenaDebugSystem());
            systemManager.AddSystem(new ArenaRestartSystem(game));

            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(Vector2.Zero, 0.12f, Vector2.Zero, 1.5f, 1f));
            world.AddComponent(camera, new FixedCameraZoomComponent());
            world.AddComponent(camera, new CameraShakeComponent(maxOffset: 14f, decayRate: 3.2f));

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
            world.AddComponent(player, new InputComponent());
            world.AddComponent(player, new PlayerComponent());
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
            world.AddComponent(health, new UIHeartsComponent(new Vector2(22, 18), player.Id, 2, 26, 8));

            var hud = world.CreateEntity();
            world.AddComponent(hud, new UITextComponent(null, "ARENA: 0", new Vector2(640, 22)) { Color = new Color(218, 228, 240), Scale = 1.05f, Alignment = TextAlignment.Center });
            world.AddComponent(hud, new ArenaHudTextComponent());
            var score = world.CreateEntity();
            world.AddComponent(score, new UITextComponent(null, "SCORE 0", new Vector2(1255, 18)) { Color = new Color(255, 220, 133), Scale = 1.35f, Alignment = TextAlignment.Right });
            world.AddComponent(score, new ArenaScoreTextComponent());
            var style = world.CreateEntity();
            world.AddComponent(style, new UITextComponent(null, "", new Vector2(1255, 50)) { Color = new Color(255, 178, 112), Scale = 1.1f, Alignment = TextAlignment.Right });
            world.AddComponent(style, new ArenaStyleTextComponent());
            var xpBar = world.CreateEntity();
            world.AddComponent(xpBar, new UIProgressBarComponent(new Rectangle(250, 682, 780, 18), 0, 1) { BackgroundColor = new Color(18, 36, 25), ForegroundColor = new Color(83, 220, 112), BorderColor = new Color(192, 255, 203), BorderThickness = 2 });
            world.AddComponent(xpBar, new ArenaXpBarComponent());
            var xpLabel = world.CreateEntity();
            world.AddComponent(xpLabel, new UITextComponent(null, "", new Vector2(640, 662)) { Color = new Color(210, 255, 218), Scale = .82f, Alignment = TextAlignment.Center });
            world.AddComponent(xpLabel, new ArenaXpLabelComponent());
            var primaryLoadout = world.CreateEntity();
            world.AddComponent(primaryLoadout, new UILoadoutDisplayComponent(new Rectangle(18, 604, 190, 58), "RT // PRIMARY"));
            world.AddComponent(primaryLoadout, new ArenaLoadoutHudSlotComponent(0));
            var secondaryLoadout = world.CreateEntity();
            world.AddComponent(secondaryLoadout, new UILoadoutDisplayComponent(new Rectangle(216, 604, 190, 58), "LT // SECONDARY"));
            world.AddComponent(secondaryLoadout, new ArenaLoadoutHudSlotComponent(1));
            var abilityLoadout = world.CreateEntity();
            world.AddComponent(abilityLoadout, new UILoadoutDisplayComponent(new Rectangle(1072, 604, 190, 58), "RB // ABILITY"));
            world.AddComponent(abilityLoadout, new ArenaLoadoutHudSlotComponent(2));
            var bossBar = world.CreateEntity();
            world.AddComponent(bossBar, new UIProgressBarComponent(new Rectangle(320, 70, 640, 16), 0, 1) { BackgroundColor = new Color(44, 20, 28), ForegroundColor = new Color(236, 87, 109), BorderColor = Color.Black, BorderThickness = 2 });
            world.AddComponent(bossBar, new ArenaBossBarComponent());
            var bossName = world.CreateEntity();
            world.AddComponent(bossName, new UITextComponent(null, "", new Vector2(640, 50)) { Color = new Color(255, 232, 210), Scale = 1f, Alignment = TextAlignment.Center });
            world.AddComponent(bossName, new ArenaBossNameTextComponent());

            var debug = world.CreateEntity();
            world.AddComponent(debug, new ArenaDebugComponent());
            world.AddComponent(debug, new ArenaDebugSandboxComponent());
            world.AddComponent(debug, new UIScreenComponent("vector-arena-sandbox", false));
            var debugText = world.CreateEntity();
            world.AddComponent(debugText, new UITextComponent(null, "", new Vector2(18, 165)) { Color = new Color(155, 189, 202), Scale = .8f });
            world.AddComponent(debugText, new ArenaDebugTextComponent());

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
            var inventoryMenu = world.CreateEntity();
            world.AddComponent(inventoryMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "INVENTORY"));
            world.AddComponent(inventoryMenu, new ArenaInventoryMenuComponent());
            var debugMenu = world.CreateEntity();
            world.AddComponent(debugMenu, new UISelectionMenuComponent(new Rectangle(260, 110, 760, 500), "SANDBOX"));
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
            var storyDialogue = world.CreateEntity();
            world.AddComponent(storyDialogue, new UITextComponent(null, "", new Vector2(640, 608)) { Color = new Color(224, 239, 255), Scale = .82f, Alignment = TextAlignment.Center });
            world.AddComponent(storyDialogue, new ArenaStoryDialogueTextComponent());
            var storyObjective = world.CreateEntity();
            world.AddComponent(storyObjective, new UITextComponent(null, "", new Vector2(640, 108)) { Color = new Color(185, 224, 241), Scale = .75f, Alignment = TextAlignment.Center });
            world.AddComponent(storyObjective, new ArenaStoryObjectiveTextComponent());
            var storyTitle = world.CreateEntity();
            world.AddComponent(storyTitle, new UITextComponent(null, "", new Vector2(640, 245)) { Color = new Color(255, 224, 141), Scale = 1.15f, Alignment = TextAlignment.Center });
            world.AddComponent(storyTitle, new ArenaStoryTitleTextComponent());
            var upgradeMenu = world.CreateEntity();
            world.AddComponent(upgradeMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "LEVEL UP"));
            world.AddComponent(upgradeMenu, new ArenaUpgradeMenuComponent());

            var pauseMenu = world.CreateEntity();
            world.AddComponent(pauseMenu, new UISelectionMenuComponent(new Rectangle(0, 0, 1280, 720), "PAUSE") { UsePauseLayout = true, Visible = false });
            world.AddComponent(pauseMenu, new ArenaPauseMenuComponent());
            world.AddComponent(pauseMenu, new UIScreenComponent("vector-arena-pause", false));

            var modal = world.CreateEntity();
            world.AddComponent(modal, new UIModalStateComponent("ArenaRunOver", false, true));
        }
    }
}
