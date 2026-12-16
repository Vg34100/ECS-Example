using System;
using ECS_Base.Mechanics.Audio.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Lighting.Systems;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.GameConfigs.Prototypes
{
    /// <summary>
    /// DIG: its own game (title "DIG", saves in %LOCALAPPDATA%\Dig, no test-bed keys). Main loop `dig`: title, prison
    /// hub (iron upgrades, debt), runs with a new seed each time, summary, win at full debt then NG+ sentences.
    /// Variant prototypes `dig-dive` (endless descent, DigDiveRules) and `dig-contract` (quota days on a dig site, DigContractRules) start straight in
    /// a run and are also on the title screen. Each screen change rebuilds the world (Game1.RequestRestart).
    /// </summary>
    public class DigDemoConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable, IDigHost
    {
        private readonly DigMode _startMode;
        private DigScreenRequest _pending;
        private Game1 _game;
        private DigPlaytestScenario _scenario = new DigPlaytestScenario();
        private DigContractScenario _contractScenario = new DigContractScenario();
        /// <summary>F6 art style, kept across the per-screen world rebuilds (session only).</summary>
        private readonly ECS_Base.Mechanics.Dig.Presentation.DigArtStylePreference _artStyle = new ECS_Base.Mechanics.Dig.Presentation.DigArtStylePreference();
        /// <summary>LOAD-BEARING rock on/off (F7, scenario stress:off), kept across world rebuilds (session only).</summary>
        private readonly DigCollapsePreference _collapse = new DigCollapsePreference();
        /// <summary>HEAVY POCKETS on/off (F8, scenario heavy:) and the tremor start (scenario tremor:), kept across level rebuilds.</summary>
        private readonly DigReasonsPreference _reasons = new DigReasonsPreference();
        private readonly DigThreatPreference _threat = new DigThreatPreference(); // threat:classic|new, dev key F2
        /// <summary>Ambience mix on/off and back-wall variant (scenario ambient:/backwall:, dev keys F10/F12), kept across rebuilds.</summary>
        private readonly ECS_Base.Mechanics.Dig.Presentation.DigPresentationPreference _presentation = new ECS_Base.Mechanics.Dig.Presentation.DigPresentationPreference();

        /// <summary>Front-screen looks A/B/C (scenario title:/hubstyle:/report:/shop:, dev key F9), kept across rebuilds.</summary>
        private readonly DigFrontPreference _front = new DigFrontPreference();
        /// <summary>Builds the next shift level (map + shaded terrain) on a background thread while this one is played,
        /// so GO DEEPER does not freeze (kept across world rebuilds).</summary>
        private readonly DigLevelPrefetcher _prefetch = new DigLevelPrefetcher();

        public DigDemoConfig() : this(DigMode.Main) { }

        public DigDemoConfig(DigMode startMode)
        {
            _startMode = startMode;
            _pending = startMode == DigMode.Main
                ? new DigScreenRequest(DigScreen.Title, DigMode.Main)
                : new DigScreenRequest(DigScreen.Run, startMode, 0, 1);
        }

        public string Name => _startMode switch { DigMode.Dive => "Dig Dive", DigMode.Contract => "Dig Contract", _ => "Dig" };
        public string Title => "DIG";
        public string SaveFolder => "Dig";
        public string[] LegacySaveFiles => Array.Empty<string>();

        /// <summary>Autoplay footage bot (tools\playtest.cmd name 40 default dig [--scenario seed:7/skip:hub]).</summary>
        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario)
        {
            _scenario = DigPlaytestScenario.Parse(scenario);
            _contractScenario = DigContractScenario.Parse(scenario); // contract:/day:/banked:/dayfor:
            DigPerf.Enabled = true; // [dig-perf] level-change timings in stdout.txt
            if (_scenario.Seed != 0) _pending.Seed = _scenario.Seed;
            if (_scenario.StartScreen.HasValue) _pending.Screen = _scenario.StartScreen.Value;
            if (_scenario.LoadBearing.HasValue) _collapse.LoadBearing = _scenario.LoadBearing.Value;
            if (_scenario.HeavyPockets.HasValue) _reasons.HeavyPockets = _scenario.HeavyPockets.Value;
            if (_scenario.TremorStart.HasValue) _reasons.TremorStart = _scenario.TremorStart.Value;
            if (_scenario.TremorStyle.HasValue) _reasons.TremorStyle = _scenario.TremorStyle.Value;
            if (_scenario.FrontGap > 0f) _reasons.FrontGap = _scenario.FrontGap;
            if (_scenario.FailEvery > 0f) _reasons.FailEvery = _scenario.FailEvery;
            if (_scenario.Threat.HasValue) _threat.Mode = _scenario.Threat.Value;
            _presentation.ApplyScenario(scenario);
            _front.ApplyScenario(scenario);
            ECS_Base.Mechanics.Playtest.IPlaytestBot bot = new ECS_Base.Mechanics.Dig.Presentation.DigArtScenarioBot(scenario, new ECS_Base.Mechanics.Dig.Playtest.DigPlaytestBot(name, _scenario), _artStyle);
            if (ECS_Base.Mechanics.Dig.Presentation.DigPresentationCycleBot.Wants(scenario))
                bot = new ECS_Base.Mechanics.Dig.Presentation.DigPresentationCycleBot(scenario, bot, _presentation);
            return bot;
        }

        public void Request(DigScreenRequest request)
        {
            _pending = request;
            if (_scenario.Seed != 0 && request.Screen == DigScreen.Run && request.Seed == 0) _pending.Seed = _scenario.Seed + request.Level;
            _game?.RequestRestart();
        }

        public void Quit() => _game?.Exit();

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            _game = game;
            if (DevMode.Enabled) DigPerf.Enabled = true;
            long perf = DigPerf.Start();
            if (DigPerf.Enabled)
            {
                DigPerf.NoteRebuild(_pending.Screen + (_pending.Shift != null ? $" level {_pending.Shift.Level + 1}" : ""));
                systemManager.Timing = DigPerf.OnSystemTimed;
                systemManager.AddSystem(new DigPerfProbe()); // first: marks frame starts
            }
            // Sharp text/HUD at any window size; the shared CameraSystem only supplies the view matrix (DigCameraSystem moves the camera).
            RenderResolution.Enabled = true;
            RenderResolution.UiSampler = RenderResolution.ForceOff ? SamplerState.PointClamp : SamplerState.LinearClamp;
            game.EnableDisplayOptions();
            game.CursorGameplayActive = w => !DigFlowSystem.BlocksGameplay(w); // mouse stays in the window during a run (not on title/hub/pause)
            DigMetaStore.UseGameSave(); // tests never get here: they keep the in-memory store
            if (_scenario.Fresh) { _scenario.Fresh = false; DigMetaStore.Current = new DigMetaState(); } // footage only: autoplay saves are a sandbox
            _scenario.ApplyToMeta(DigMetaStore.Current);
            DigControls.Load(DigMetaStore.Current); // keyboard/mouse rebinds of the tool keys
            if (_scenario.AllAids) DigScanner.DevShowAll = true; // aids:all (dev builds only)
            Func<DigMetaState> meta = () => DigMetaStore.Current;
            Action save = DigMetaStore.SaveCurrent;

            var screenSize = new Vector2(Game1.VirtualWidth, Game1.VirtualHeight);
            var cameraSystem = new CameraSystem(screenSize);
            game.CameraSystem = cameraSystem;

            var statsSystem = new StatsSystem();
            systemManager.AddSystem(new ECS_Base.Mechanics.Input.InputDeviceTrackerSystem()); // prompts follow the last device
            systemManager.AddSystem(new DigFrontStyleSystem(_front)); // before the flow: menus hit-test the current look
            systemManager.AddSystem(new DigFlowSystem(this, meta, save));
            systemManager.AddSystem(new DigGemModeSystem(meta, save)); // dev F1: gems:gold / gems:resource (pick pending)
            systemManager.AddSystem(statsSystem);
            systemManager.AddSystem(new AudioSystem());
            systemManager.AddSystem(new InvulnerabilitySystem());
            systemManager.AddSystem(new KnockbackSystem());
            systemManager.AddSystem(new DigFeedbackSystem());
            systemManager.AddSystem(new DigTerrainSystem(statsSystem, _collapse));
            systemManager.AddSystem(new DigResourceBarSystem());
            systemManager.AddSystem(new DigBombSystem());
            systemManager.AddSystem(new ExplosionSystem());
            systemManager.AddSystem(new DigBatSystem(statsSystem));
            systemManager.AddSystem(new DigEnemySystem(statsSystem));
            systemManager.AddSystem(new DigCritterSystem(statsSystem)); // reasons-to-dig enemies, globs, slime, pocket recount
            systemManager.AddSystem(new ECS_Base.Mechanics.Noise.Systems.NoiseSystem());
            systemManager.AddSystem(new DigThreatSwitchSystem(_threat)); // F2: classic / new creature set (next level)
            systemManager.AddSystem(new DigHeavyPocketsSystem(_reasons)); // before the player moves: load slows walk and jump
            systemManager.AddSystem(new DigPlayerSystem(statsSystem));
            systemManager.AddSystem(new DigSupportSystem(_collapse));
            systemManager.AddSystem(new DigAidsDevToggleSystem()); // F4: all aids (dev builds only)
            systemManager.AddSystem(new DigDiveSystem(this)); // DIVE: pickups and the drop into the next segment (before the run reads the void)
            systemManager.AddSystem(new DigRunSystem(statsSystem, meta));
            systemManager.AddSystem(new DigContractSystem()); // CONTRACT days: bank in the lift cage, leave, the day clock
            systemManager.AddSystem(new DigShopSystem(meta));
            systemManager.AddSystem(new DigShiftSystem(this, meta) { Pressure = new DigTremorPressure() }); // shift levels: lift panel, pickups, tremors
            systemManager.AddSystem(new DigClaritySystem()); // first-sighting callouts, pickup popups, BANK ticker, lift count-up
            systemManager.AddSystem(new DigHudSystem(meta));
            systemManager.AddSystem(new DigLightingSystem());
            systemManager.AddSystem(new ECS_Base.Mechanics.Dig.Presentation.DigArtStyleSystem(_artStyle));
            systemManager.AddSystem(new ECS_Base.Mechanics.Dig.Presentation.DigPresentationSystem(_presentation)); // ambience mix / back-wall variant
            systemManager.AddSystem(new ECS_Base.Mechanics.Dig.Presentation.DigLookSystem()); // miner animation state, biome tint, burrower spray
            systemManager.AddSystem(new DigCameraSystem(screenSize)); // after the player moved: no lag
            systemManager.AddSystem(new CameraShakeSystem());
            systemManager.AddSystem(new DigTerrainRenderSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new DamageFlashSystem());
            // Over the world layers (shapes), under the HUD: darkness, then the feel particles (sparks read in the dark).
            game.WorldOverlaySystems.Add(new ECS_Base.Mechanics.Dig.Presentation.DigCollapseRenderSystem(game.GraphicsDevice, cameraSystem)); // props and falling rubble
            game.WorldOverlaySystems.Add(new DigCrackOverlaySystem(game.GraphicsDevice, cameraSystem)); // dig progress cracks, under the darkness
            game.WorldOverlaySystems.Add(new DarknessOverlaySystem(game.GraphicsDevice, cameraSystem));
            game.WorldOverlaySystems.Add(new ECS_Base.Mechanics.Dig.Presentation.DigGlowRenderSystem(game.GraphicsDevice, cameraSystem));
            game.WorldOverlaySystems.Add(new ECS_Base.Mechanics.Dig.Presentation.DigAmbientSystem(game.GraphicsDevice, cameraSystem)); // ambient motes / drips / glow (ambient:)
            game.WorldOverlaySystems.Add(new DigFxRenderSystem(game.GraphicsDevice, cameraSystem));
            game.ScreenOverlaySystems.Add(new DigScreenRenderSystem(game.GraphicsDevice, game.Content, meta));

            DigPerf.Lap(ref perf, "systems");
            var request = _pending;
            int seed = request.Seed != 0 ? request.Seed : WorldRandom.Get(world).Next(1, int.MaxValue);
            switch (request.Screen)
            {
                case DigScreen.Hub:
                    DigRunFactory.BuildHub(world, request.Mode);
                    EditScreen(world, (ref DigScreenComponent s) => s.NextSeed = seed);
                    _prefetch.Prefetch(DigShiftFactory.SpecFor(seed, DigShortcuts.StartLevel(DigMetaStore.Current), _threat.Mode), RasterRequest()); // START SHIFT
                    break;
                case DigScreen.Run:
                    if (request.Mode == DigMode.Main) // a shift: one world per level, the request carries the rest
                    {
                        var shift = request.Shift ?? DigShiftState.New(seed, FirstLevel());
                        DigShiftFactory.BuildLevel(world, shift, DigMetaStore.Current, _reasons, _prefetch, _threat.Mode);
                        if (!DigShiftRules.IsLast(shift.Level)) // GO DEEPER: build the next level while this one is played
                            _prefetch.Prefetch(DigShiftFactory.SpecFor(shift.Seed, shift.Level + 1, _threat.Mode), RasterRequest());
                    }
                    else if (request.Mode == DigMode.Dive) // endless shaft: one world per segment, the request carries the rest
                    {
                        var dive = request.Dive ?? DigDiveState.New(seed, _scenario.TakeStartLevel());
                        DigDiveFactory.BuildSegment(world, dive, DigMetaStore.Current, _prefetch);
                        _prefetch.Prefetch(DigDiveRules.SpecFor(dive.Seed, dive.Segment + 1), RasterRequest()); // the drop: build the next segment now
                    }
                    else if (request.Mode == DigMode.Contract) // a contract day: one world per day, the request carries the contract
                    {
                        DigContractFactory.BuildDay(world, request.Contract ?? _contractScenario.FirstContract(seed, Math.Max(1, request.Level)), DigMetaStore.Current);
                        _contractScenario.ApplyToDay(world);
                    }
                    else
                        DigRunFactory.BuildRun(world, new DigRunSetup { Mode = request.Mode, Seed = seed, Meta = DigMetaStore.Current });
                    DigPerf.Lap(ref perf, "build");
                    _scenario.ApplyToRun(world);
                    DigPerf.Lap(ref perf, "scenario");
                    break;
                default:
                    DigRunFactory.BuildBackdrop(world, seed, request.Mode);
                    EditScreen(world, (ref DigScreenComponent s) => s.MenuIndex = request.Mode == DigMode.Dive ? 1 : request.Mode == DigMode.Contract ? 2 : 0);
                    break;
            }
            // The session's look from the first frame: the restart frame draws before any system updates, and a prefetched
            // terrain raster is only adopted if the style and back wall match.
            if (_artStyle.Kind is ECS_Base.Mechanics.Dig.Presentation.DigArtStyleKind styleKind) ECS_Base.Mechanics.Dig.Presentation.DigArtStyles.Set(world, styleKind);
            ECS_Base.Mechanics.Dig.Presentation.DigPresentation.Set(world, new ECS_Base.Mechanics.Dig.Presentation.DigPresentationComponent { Ambient = _presentation.Ambient, BackWall = _presentation.BackWall });
            DigPerf.Lap(ref perf, "rest");
            DigPerf.Log($"initialize {request.Screen}: {DigPerf.TakePhases()} (ms)");
        }

        /// <summary>The look the next world will draw with, so the prefetch can shade its terrain too. Null until the
        /// hand-drawn art is loaded (the shading reads it): without it the renderer shades on the game thread as before.</summary>
        private DigRasterRequest? RasterRequest()
        {
            ECS_Base.Mechanics.Dig.Presentation.DigArtAssets.EnsureLoaded(_game?.GraphicsDevice); // once per session; the renderer would load it on its first draw anyway
            if (!ECS_Base.Mechanics.Dig.Presentation.DigArtAssets.Loaded) return null;
            var style = _artStyle.Kind ?? ECS_Base.Mechanics.Dig.Presentation.DigArtStyles.Default;
            return new DigRasterRequest(style, _presentation.BackWall);
        }

        /// <summary>A shift built without a request snapshot (skip:hub footage): the scenario's level:N, else the save's
        /// tunneller start (the hub's START SHIFT passes its own).</summary>
        private int FirstLevel()
        {
            int level = _scenario.TakeStartLevel();
            return level > 0 ? level : DigShortcuts.StartLevel(DigMetaStore.Current);
        }

        private delegate void ScreenEdit(ref DigScreenComponent screen);

        private static void EditScreen(World world, ScreenEdit edit)
        {
            foreach (var e in world.Query<DigScreenComponent>())
            {
                var screen = world.GetComponent<DigScreenComponent>(e);
                edit(ref screen);
                world.AddComponent(e, screen);
                return;
            }
        }
    }
}
