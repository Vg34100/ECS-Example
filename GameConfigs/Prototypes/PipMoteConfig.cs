using ECS_Base.Mechanics.Audio.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Checkpoints.Systems;
using ECS_Base.Mechanics.Companion.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Lighting.Systems;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.PipMote.Presentation;
using ECS_Base.Mechanics.PipMote.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Tutorial.Systems;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.GameConfigs.Prototypes
{
    /// <summary>
    /// PIP &amp; MOTE (config <c>platform</c>): a side-scrolling platformer with a world map, one gimmick per level, a
    /// throwable partner, sunstones, badges and a chapter boss. Every screen (title, map, level, ending) is its own
    /// world: <see cref="Go"/> stores the request and restarts. Plan: docs/platform-plan.md.
    /// </summary>
    public class PipMoteConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable, IPipHost
    {
        public string Name => "PIP & MOTE";
        public string Title => "PIP & MOTE";
        public string SaveFolder => "PipAndMote";
        public string[] LegacySaveFiles => System.Array.Empty<string>();

        private Game1 _game;
        private PipRequest _request = new PipRequest(PipScreen.Title);
        private PipSaveData _save;
        private PipScenario _scenario = new PipScenario();
        private bool _autoplay;
        private bool _fullscreenApplied;

        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario)
        {
            _autoplay = true;
            _scenario = PipScenario.Parse(scenario);
            _save = new PipSaveData { Started = true }; // footage always starts from a clean save
            if (_scenario.AllOpen) foreach (var def in PipLevels.All) if (!def.Boss) _save.Record(def.Id).Cleared = true;
            if (_scenario.Seeds >= 0) _save.Seeds = _scenario.Seeds;
            foreach (var id in _scenario.Cleared) _save.Record(id).Cleared = true;
            foreach (var id in _scenario.Secrets) { _save.Record(id).Cleared = true; _save.Record(id).SecretExit = true; }
            if (_scenario.Badges >= 0) { _save.BadgesOwned = _scenario.Badges; _save.BadgesEquipped = _scenario.Badges; }
            _save.SeenDialogue.Add("map-intro");
            _save.SeedBridge = _scenario.Bridge;
            _save.Decor = _scenario.Decor;
            if (_scenario.Level != null) Go(new PipRequest(PipScreen.Level, _scenario.Level, _scenario.Flag));
            else if (_scenario.Screen == "map") Go(new PipRequest(PipScreen.Map));
            else if (_scenario.Screen == "ending") Go(new PipRequest(PipScreen.Ending));
            return new ECS_Base.Mechanics.PipMote.Playtest.PipPlaytestBot(name, _scenario);
        }

        public void Go(PipRequest request)
        {
            _request = request;
            _game?.RequestRestart();
        }

        public void SetFullscreen(bool fullscreen) => _game?.SetFullscreen(fullscreen);
        public void Quit() => _game?.Exit();

        public void Initialize(Game1 game, World world, SystemManager systems)
        {
            _game = game;
            RenderResolution.Enabled = true;
            if (_save == null)
            {
                PipSaveStore.UseGameSave();
                _save = PipSaveStore.Load();
            }
            game.EnableDisplayOptions(); // F11 / Alt+Enter (off under autoplay), kept in the save
            game.FullscreenToggled = on => { if (_save != null) { _save.Fullscreen = on; PipSaveStore.Save(_save); } };
            if (!_fullscreenApplied)
            {
                _fullscreenApplied = true;
                if (_save.Fullscreen && !_autoplay) game.SetFullscreen(true);
            }

            var request = _request;
            var level = request.Screen == PipScreen.Level ? PipLevels.Get(request.LevelId) : null;
            var screen = request.Screen == PipScreen.Level && level == null ? PipScreen.Map : request.Screen;
            var ctx = new PipContext(_save, this, screen) { Autoplay = _autoplay, Scenario = _scenario };
            ctx.Audio.Volume = _save.SoundVolume;
            var font = game.Content.Load<SpriteFont>("Default");
            world.AddComponent(world.CreateEntity(), new ECS_Base.Mechanics.PipMote.Components.PipContextComponent(ctx));

            var camera = new CameraSystem(new Vector2(1280, 720));
            game.CameraSystem = camera;

            systems.AddSystem(new InputDeviceTrackerSystem());
            systems.AddSystem(new PipFlowSystem(ctx));
            var player = PipMusic.Player;
            if (player != null) systems.AddSystem(new ProceduralMusicSystem(player, () => ctx.Save.MusicVolume));

            PipMapSystem map = null;
            if (screen == PipScreen.Map)
            {
                map = new PipMapSystem(ctx);
                systems.AddSystem(map);
            }
            else if (screen == PipScreen.Level)
            {
                PipLevelBuilder.Build(world, ctx, level, request.StartFlag);
                bool Suspended(World w) => ctx.Suspended(w);
                systems.AddSystem(new PipHeroInputSystem(ctx));
                systems.AddSystem(new SideScrollerAiSystem(w => PipWorld.HeroCenter(w), Suspended));
                systems.AddSystem(new PipBoss(ctx));
                systems.AddSystem(new MovingSolidSystem(Suspended));
                systems.AddSystem(new ForceZoneSystem(Suspended));
                systems.AddSystem(new SideMovesSystem(Suspended));
                systems.AddSystem(new PipMoteAnchorSystem(ctx));
                systems.AddSystem(new CompanionSystem(PipMoteSystem.SolidTest(ctx), Suspended));
                systems.AddSystem(new PipMoteSystem(ctx));
                systems.AddSystem(new PipHeroSystem(ctx));
                systems.AddSystem(new PipEnemySystem(ctx));
                systems.AddSystem(new PipPickupSystem(ctx));
                systems.AddSystem(new PipPowerSystem(ctx));
                systems.AddSystem(new CheckpointSystem((w, t, c) => PipPickupSystem.FlagReached(w, ctx, t, c), Suspended));
                systems.AddSystem(new InvulnerabilitySystem());
                if (level.Id == "1-1" && !_save.TutorialDone && !_autoplay || (_autoplay && level.Id == "1-1"))
                {
                    var tutorial = TutorialSequenceSystem.Start(world, new Rectangle(440, 60, 400, 84));
                    world.AddComponent(tutorial, new UICustomDrawnComponent());
                    systems.AddSystem(new TutorialSequenceSystem(PipTutorial.Steps(ctx), Suspended, onFinished: (w, skipped) =>
                    {
                        ctx.Save.TutorialDone = true;
                        ctx.Persist();
                    }));
                }
                systems.AddSystem(new PipFxSystem(ctx));
                systems.AddSystem(new PipCamera(ctx));
                systems.AddSystem(new CameraShakeSystem());
                systems.AddSystem(new PipWorldRenderer(ctx, game.GraphicsDevice, camera, font));
                game.WorldOverlaySystems.Add(new DarknessOverlaySystem(game.GraphicsDevice, camera));
                System.Console.WriteLine($"[pip] level {level.Id} {level.Name} start flag {request.StartFlag}");
            }
            else if (screen == PipScreen.Ending) System.Console.WriteLine("[pip] ending");
            if (screen != PipScreen.Level) systems.AddSystem(new PipFxSystem(ctx));
            systems.AddSystem(new PipBarkSystem(ctx));
            game.ScreenOverlaySystems.Add(new PipScreenRenderer(ctx, game.GraphicsDevice, font, () => map));
        }
    }
}
