using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Audio.Systems;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Camera3D.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Creatures3D.Systems;
using ECS_Base.Mechanics.DayCycle.Components;
using ECS_Base.Mechanics.DayCycle.Systems;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.GardenCrew.Data;
using ECS_Base.Mechanics.GardenCrew.Playtest;
using ECS_Base.Mechanics.GardenCrew.Presentation;
using ECS_Base.Mechanics.GardenCrew.Systems;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Movement3D.Systems;
using ECS_Base.Mechanics.Navigation.Systems;
using ECS_Base.Mechanics.Particles.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Rendering3D.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Tutorial.Data;
using ECS_Base.Mechanics.Tutorial.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.GameConfigs.Prototypes
{
    /// <summary>
    /// GARDEN CREW (CLI "pikmin" / "garden"): a 3D little-helpers game. A keeper pulls up a crew of garden helpers,
    /// throws them at loot, walls, plates and creatures, and gets everyone home before dusk. Every day is its own world
    /// (rebuilt from the save); the session object carries the save, settings and banners across rebuilds.
    /// </summary>
    public class GardenCrewConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable, ECS_Base.Mechanics.MapExport.Data.IMapExportable
    {
        /// <summary>Headless whole-garden map (<c>--export-map &lt;dir&gt;</c>).</summary>
        public string[] ExportMap(string directory) => ECS_Base.Mechanics.GardenCrew.Presentation.GardenMapExport.Export(directory);

        private readonly GardenSession _session = new GardenSession();
        private Game1 _game;
        private bool _booted;
        private bool _autoplay;

        public string Name => "Garden Crew";
        public string Title => GardenRules.Title;
        public string SaveFolder => "GardenCrew";
        public string[] LegacySaveFiles => Array.Empty<string>();

        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario)
        {
            _autoplay = true;
            _session.Scenario = GardenScenario.Parse(scenario);
            return new GardenPlaytestBot(name, _session);
        }

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            _game = game;
            RenderResolution.Enabled = true;
            RenderResolution.UiSampler = SamplerState.LinearClamp;
            game.EnableDisplayOptions();
            game.CursorGameplayActive = GardenFlow.IsPlaying;
            if (!_booted) Boot(game);

            var font = game.Content.Load<SpriteFont>("Default");
            Func<World, bool> suspended = GardenFlow.IsSuspended;
            var tutorialSteps = GardenTutorial.Steps(_session);

            // Flow + input first, then the keeper, the squad, creatures, garden rules, the clock, camera and drawing.
            systemManager.AddSystem(new InputDeviceTrackerSystem());
            systemManager.AddSystem(new GardenFlowSystem(_session));
            systemManager.AddSystem(new SquadCleanupSystemProxy());
            systemManager.AddSystem(new GardenInputSystem(_session));
            systemManager.AddSystem(new PlayerInput3DSystem(suspended, KeeperMove));
            systemManager.AddSystem(new Knockback3DSystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Squad.Systems.SquadCommandSystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Squad.Systems.SquadMovementSystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Squad.Systems.SquadCarrySystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Squad.Systems.SquadWorkSiteSystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Squad.Systems.SquadAttackSystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Squad.Systems.SquadRangedSystem(suspended));
            systemManager.AddSystem(new ECS_Base.Mechanics.Hazard3D.Systems.TimedCycleSystem(suspended));
            var combat = new GardenCombatSystem(_session);
            systemManager.AddSystem(new CreatureBrainSystem(combat, suspended));
            systemManager.AddSystem(new InvulnerabilitySystem());
            systemManager.AddSystem(new GroundNavigationSystem(GardenRules.BoundsMin, GardenRules.BoundsMax, suspended));
            systemManager.AddSystem(combat);
            systemManager.AddSystem(new GardenWorldSystem(_session));
            var nestSystem = new GardenNestSystem(_session);
            systemManager.AddSystem(nestSystem);
            systemManager.AddSystem(new GardenGoalsSystem(_session, nestSystem));
            systemManager.AddSystem(new DayClockSystem(suspended));
            systemManager.AddSystem(new GardenDaySystem(_session));
            systemManager.AddSystem(new TutorialSequenceSystem(tutorialSteps, suspended, null, (w, skipped) =>
            {
                _session.Settings.TutorialDone = true;
                GardenSaveStore.SaveSettings(_session.Settings);
            }));
            systemManager.AddSystem(new ThirdPersonCameraSystem());
            systemManager.AddSystem(new Particle3DSystem());
            systemManager.AddSystem(new GardenFeedbackSystem());
            systemManager.AddSystem(new GardenMusicSystem());
            systemManager.AddSystem(new ProceduralMusicSystem(GardenMusicSystem.Player, () => _session.Settings.MusicVolume));
            systemManager.AddSystem(new GardenRenderSystem(game.GraphicsDevice, () => _session.Look));
            systemManager.AddSystem(new GardenHudSystem(game.GraphicsDevice, font, _session, tutorialSteps));

            BuildWorld(world, tutorialSteps);
        }

        private void Boot(Game1 game)
        {
            _booted = true;
            GardenSaveStore.UseGameSave(); // tests never get here: they keep the in-memory store
            _session.Settings = GardenSaveStore.LoadSettings() ?? new GardenSettings();
            GardenControls.Load(_session.Settings);
            GardenSounds.Volume = _session.Settings.SfxVolume;
            var saved = GardenSaveStore.LoadProgress();
            _session.HasSave = saved != null;
            _session.RequestRebuild = () => _game?.RequestRestart();
            _session.Quit = () => _game?.Exit();
            _session.SetFullscreen = on => _game?.SetFullscreen(on);
            if (_session.Settings.Fullscreen && !_autoplay) game.SetFullscreen(true);

            var sc = _session.Scenario;
            if (sc.SkipTitle)
            {
                // Footage: autoplay saves are a sandbox copy, so a scenario may start from anywhere.
                _session.Progress = sc.Fresh || saved == null ? GardenSaveStore.NewGame() : saved;
                if (sc.Fresh) _session.Progress = GardenSaveStore.NewGame();
                sc.ApplyTo(_session.Progress);
                if (sc.TutorialOff) _session.Settings.TutorialDone = true;
                _session.Report = new GardenDayReport { Day = _session.Progress.Day };
                _session.PendingScreen = GardenScreen.Playing;
            }
            else if (sc.Fresh) { _session.HasSave = false; }
        }

        private void BuildWorld(World world, IReadOnlyList<TutorialStep> tutorialSteps)
        {
            var sc = _session.Scenario;
            float dayLength = sc.DayLength > 0f ? sc.DayLength : GardenRules.DayLength;
            var built = GardenLayout.Build(world, _session.Progress, dayLength);
            GardenSessionView.Progress = _session.Progress;

            var screen = _session.PendingScreen;
            if (_autoplay) Console.WriteLine($"[garden] build day {_session.Progress.Day} screen {screen} scenario '{sc.Raw}' applied {sc.Applied}/{sc.AppliedDay}");
            var flow = world.CreateEntity();
            world.AddComponent(flow, new GardenFlowComponent { Screen = screen, ReturnTo = GardenScreen.Title });
            GardenFlow.Set(world, screen);

            if (screen == GardenScreen.Playing)
            {
                // Footage setup applies to the scenario's first day (autoplay restarts the world once at startup).
                if (!sc.Applied || sc.AppliedDay == _session.Progress.Day)
                {
                    sc.Applied = true;
                    sc.AppliedDay = _session.Progress.Day;
                    if (sc.Elapsed > 0f)
                        foreach (var ce in world.Query<DayClockComponent>().ToList())
                        {
                            var clock = world.GetComponent<DayClockComponent>(ce);
                            clock.Elapsed = MathF.Min(sc.Elapsed, clock.Length - 1f);
                            world.AddComponent(ce, clock);
                        }
                    if (sc.KeeperAt.HasValue && built.Keeper != null) MoveKeeperAndSquad(world, built.Keeper, sc.KeeperAt.Value);
                    if (sc.Lab == "aim" && built.Keeper != null)
                    {
                        GardenLab.SpawnAim(world, built.Keeper, sc.CameraYaw ?? 0f);
                        _session.Banners.Clear();
                        _session.QuietBanners = new System.Collections.Generic.HashSet<string>();
                    }
                    if ((sc.Lab == "helpers" || sc.Lab == "lineup") && built.Keeper != null)
                    {
                        GardenLab.Lineup = sc.Lab == "lineup";
                        GardenLab.Spawn(world, _session.Progress, built.Keeper, sc.CameraYaw ?? 0f);
                        _session.Banners.Clear();
                        _session.QuietBanners = new System.Collections.Generic.HashSet<string> { "PUDDLE SOAKED UP", "DUG UP", "HATCHED" };
                    }
                    if (sc.Lineup && built.Keeper != null)
                        GardenLineup.Spawn(world, world.GetComponent<Transform3DComponent>(built.Keeper).Position, sc.CameraYaw ?? 0f);
                    if (sc.PieceNear)
                        foreach (var te in world.Query<TreasureComponent>().ToList())
                        {
                            if (!GardenTreasures.Get(world.GetComponent<TreasureComponent>(te).TreasureId).FromBoss) continue;
                            var tt = world.GetComponent<Transform3DComponent>(te);
                            tt.Position = new Vector3(2f, ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.Height(world, new Vector3(2f, 0f, -16f)) + .5f, -16f);
                            world.AddComponent(te, tt);
                        }
                    if (built.Camera != null && (sc.CameraYaw.HasValue || sc.CameraZoom >= 0))
                    {
                        var rig = world.GetComponent<ThirdPersonRigComponent>(built.Camera);
                        if (sc.CameraYaw.HasValue) rig.YawTarget = sc.CameraYaw.Value;
                        if (sc.CameraZoom >= 0) rig.Zoom = Math.Clamp(sc.CameraZoom, 0, 2);
                        world.AddComponent(built.Camera, rig);
                    }
                }
                if (_session.Progress.Day == 1 && !_session.Settings.TutorialDone && !sc.TutorialOff)
                    TutorialSequenceSystem.Start(world);
                _session.Banner($"DAY {_session.Progress.Day}", DayIntro(), new Color(255, 244, 210), 4f);
                GardenNest.Teach(_session);
            }
            else if (screen == GardenScreen.Title && built.Camera != null)
            {
                // Title backdrop: the camp from a slow orbiting camera, far zoom.
                var rig = world.GetComponent<ThirdPersonRigComponent>(built.Camera);
                rig.Zoom = 2;
                rig.YawTarget = .6f;
                world.AddComponent(built.Camera, rig);
            }
        }

        private string DayIntro()
        {
            var p = _session.Progress;
            if (p.Day == 1) return "Pull up the helpers by the nest. Bring food home to grow the crew.";
            if (!p.Has(GardenFlag.BridgeBuilt)) return "Twigs on the lawn can bridge the stream.";
            if (!p.IsUnlocked(HelperKind.Golem)) return "Sleeping stones lie past the bridge, in the rockery.";
            if (!p.Has(GardenFlag.ShedWallBroken)) return "Golems can break the cracked wall into the shed.";
            if (!p.IsUnlocked(HelperKind.Fairy)) return "Leaf buds grow in the dark of the shed.";
            if (p.DialPieces < GardenTreasures.DialPieces) return $"Dial pieces home: {p.DialPieces} of {GardenTreasures.DialPieces}.";
            return "The sundial is whole.";
        }

        private static void MoveKeeperAndSquad(World world, Entity keeper, Vector3 at)
        {
            var t = world.GetComponent<Transform3DComponent>(keeper);
            var terrain = ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.For(world);
            var delta = new Vector3(at.X - t.Position.X, 0f, at.Z - t.Position.Z);
            t.Position += delta;
            t.Position.Y = ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.Height(terrain, t.Position) + .5f;
            world.AddComponent(keeper, t);
            foreach (var e in world.Query<ECS_Base.Mechanics.Squad.Components.SquadMemberComponent>().ToList())
            {
                var m = world.GetComponent<ECS_Base.Mechanics.Squad.Components.SquadMemberComponent>(e);
                if (m.LeaderId != keeper.Id) continue;
                var mt = world.GetComponent<Transform3DComponent>(e);
                mt.Position += delta;
                mt.Position.Y = ECS_Base.Mechanics.Terrain3D.Data.TerrainGround.Height(terrain, mt.Position) + .3f;
                world.AddComponent(e, mt);
            }
        }

        private static Vector2 KeeperMove(World world)
        {
            foreach (var e in world.Query<KeeperComponent>())
                if (world.GetComponent<KeeperComponent>(e).KnockedOut) return Vector2.Zero;
            return GardenInputSystem.MoveInput(world);
        }

        /// <summary>Runs the shared squad cleanup at the top of the frame (events from last frame are read by then).</summary>
        private sealed class SquadCleanupSystemProxy
        {
            private readonly ECS_Base.Mechanics.Squad.Systems.SquadCleanupSystem _inner = new ECS_Base.Mechanics.Squad.Systems.SquadCleanupSystem();
            public void Update(World world, float deltaTime) { if (GardenFlow.IsPlaying(world)) _inner.Update(world); }
        }
    }
}
