using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Audio.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Hike;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Playtest;
using ECS_Base.Mechanics.Hike.Presentation;
using ECS_Base.Mechanics.Hike.Systems;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Tutorial.Systems;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.GameConfigs.Prototypes
{
    /// <summary>
    /// HIGHPINE: a cozy open-world platformer on a small island mountain (configs "hike" / "short-hike").
    /// All game code lives in Mechanics/Hike; this file only wires the pipeline and handles title / new game /
    /// continue / quit requests by rebuilding the world.
    /// </summary>
    public class HikeConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable, IMusicShowcase, ECS_Base.Mechanics.MapExport.Data.IMapExportable
    {
        public string Name => "Highpine";
        public string Title => HikeContent.Title;
        public string SaveFolder => "Highpine";
        public string[] LegacySaveFiles => Array.Empty<string>();

        /// <summary>--render-music &lt;dir&gt;: each track for three loops (trailer and listening).</summary>
        public IReadOnlyList<MusicTrack> MusicTracks => HikeMusic.All;
        public IReadOnlyList<MusicShowcaseRender> MusicShowcase => new[]
        {
            MusicShowcaseRender.Loop("highpine-trail.wav", HikeMusic.All[0], .6f, 3),
            MusicShowcaseRender.Loop("highpine-cave.wav", HikeMusic.All[1], .6f, 3),
            MusicShowcaseRender.Loop("highpine-summit.wav", HikeMusic.All[2], .6f, 3),
        };

        private HikeStart _next = HikeStart.Title;
        private HikeScenario _scenario;
        private Game1 _game;

        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario)
        {
            _scenario = HikeScenario.Parse(scenario);
            if (_scenario.SkipTitle) _next = HikeStart.NewGame;
            return new HikePlaytestBot(name, _scenario);
        }

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            _game = game;
            RenderResolution.Enabled = true;
            RenderResolution.UiSampler = RenderResolution.ForceOff ? SamplerState.PointClamp : SamplerState.LinearClamp;
            game.EnableDisplayOptions();

            var store = new HikeFileStore();
            var start = _next;
            _next = HikeStart.Title;
            var hike = HikeSession.Build(world, store, start);
            hike.Autoplay = InputDevices.Override != null;
            if (start != HikeStart.Title) _scenario?.Apply(world, hike);
            hike.PostLook = !(_scenario?.LookOff ?? false);
            if (hike.Settings.Fullscreen != game.IsFullscreen && !hike.Autoplay) game.SetFullscreen(hike.Settings.Fullscreen);

            var font = game.Content.Load<SpriteFont>("Default");
            var tutorial = new TutorialSequenceSystem(HikeTutorial.Steps(), HikeTutorial.Suspended, null, HikeTutorial.Finished);

            systemManager.AddSystem(new InputDeviceTrackerSystem());
            systemManager.AddSystem(new HikeFlowSystem { SetFullscreen = game.SetFullscreen, IsFullscreen = () => game.IsFullscreen });
            systemManager.AddSystem(new RequestSystem(this));
            foreach (var system in HikeSession.GameplaySystems()) systemManager.AddSystem(system);
            systemManager.AddSystem(tutorial);
            systemManager.AddSystem(new HikeCameraSystem());
            systemManager.AddSystem(new ProceduralMusicSystem(HikeSession.Music, () => HikeGame.Of(world) is { } g ? g.Settings.Master * g.Settings.Music : 0f));
            systemManager.AddSystem(new HikeWorldRenderSystem(game.GraphicsDevice));
            systemManager.AddSystem(new HikeUiRenderSystem(game.GraphicsDevice, font, tutorial));
        }

        private void Handle(HikeGame hike)
        {
            var request = hike.Request;
            hike.Request = HikeRequest.None;
            switch (request)
            {
                case HikeRequest.NewGame: _next = HikeStart.NewGame; _game.RequestRestart(); break;
                case HikeRequest.Continue: _next = HikeStart.Continue; _game.RequestRestart(); break;
                case HikeRequest.ToTitle: _next = HikeStart.Title; _game.RequestRestart(); break;
                case HikeRequest.Quit: _game.Exit(); break;
            }
        }

        /// <summary>Turns the flow's requests (new game, continue, title, quit) into world rebuilds.</summary>
        public string[] ExportMap(string directory) => ECS_Base.Mechanics.Hike.Presentation.HikeMapExport.Write(directory);

        private sealed class RequestSystem : IRealtimeSystem, IAlwaysUpdateSystem
        {
            private readonly HikeConfig _config;
            public RequestSystem(HikeConfig config) { _config = config; }

            public void Update(World world, float dt)
            {
                var hike = HikeGame.Of(world);
                if (hike != null && hike.Request != HikeRequest.None) _config.Handle(hike);
            }
        }
    }
}
