using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.AI.Systems;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.Music;
using ECS_Base.Mechanics.Audio.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Rendering;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.TopDown.Components;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Playtest;
using ECS_Base.Mechanics.TopDown.Presentation;
using ECS_Base.Mechanics.TopDown.Systems;
using ECS_Base.Mechanics.Tutorial.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.GameConfigs.Prototypes
{
    /// <summary>
    /// THORNVALE: a top-down action adventure in the screen-by-screen tradition (5x5 overworld, 2 dungeons, sword +
    /// three key items). Game code in Mechanics/TopDown; reuses the shared AI recipes, Navigation, Stats,
    /// Invulnerability, HitStop, AttackWindup, bombs, room camera and the shell pieces (saves, music, tutorial).
    /// </summary>
    public class ThornvaleConfig : IGameConfig, IGameIdentity, ECS_Base.Mechanics.Playtest.IPlaytestable
    {
        private static ProceduralMusicPlayer _music;
        private Game1 _game;
        private TdScenario _scenario;

        public string Name => "THORNVALE";
        public string Title => "THORNVALE";
        public string SaveFolder => "Thornvale";
        public string[] LegacySaveFiles => Array.Empty<string>();

        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario)
        {
            _scenario = TdScenario.Parse(scenario);
            return new TdPlaytestBot(name, _scenario);
        }

        private static ProceduralMusicPlayer Music
        {
            get
            {
                if (_music == null)
                {
                    _music = new ProceduralMusicPlayer { CrossfadeSeconds = 1.6f, StemFadeSeconds = 1.5f };
                    _music.LoadAsync(TdMusicTracks.All);
                }
                return _music;
            }
        }

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            _game = game;
            RenderResolution.Enabled = true;
            RenderResolution.UiSampler = RenderResolution.ForceOff ? SamplerState.PointClamp : SamplerState.LinearClamp;
            game.EnableDisplayOptions();
            game.CursorGameplayActive = w => TdQuery.Session(w)?.Screen == TdScreen.Play;
            TdSaveStore.UseGameSave(); // tests never get here: they keep the in-memory store
            TdSounds.Bank.Volume = () => TdSaveStore.Settings.SfxVolume;
            TdFlowSystem.SetFullscreen = game.SetFullscreen; // ignored under autoplay
            game.FullscreenToggled = on => { TdSaveStore.Settings.Fullscreen = on; TdSaveStore.SaveSettings(); };
            if (TdSaveStore.Settings.Fullscreen && !game.IsFullscreen) game.SetFullscreen(true);

            var screenSize = new Vector2(Game1.VirtualWidth, Game1.VirtualHeight);
            var cameraSystem = new CameraSystem(screenSize);
            game.CameraSystem = cameraSystem;

            TdPipeline.CreateWorld(world);

            // Pipeline (insertion order = update order).
            systemManager.AddSystem(new ECS_Base.Mechanics.Input.InputDeviceTrackerSystem()); // prompts follow the last device
            systemManager.AddSystem(new TdInputSystem());
            systemManager.AddSystem(new TdScenarioSystem(() => _scenario)); // footage setup (autoplay only)
            var tutorialSteps = TdPipeline.AddGameplay(systemManager, () => _game?.Exit());
            systemManager.AddSystem(new ProceduralMusicSystem(Music, () => TdSaveStore.Settings.MusicVolume));

            game.WorldOverlaySystems.Add(new TdWorldRenderSystem(game.GraphicsDevice, cameraSystem));
            game.ScreenOverlaySystems.Add(new TdHudRenderSystem(game.GraphicsDevice, game.Content, tutorialSteps));
            game.ScreenOverlaySystems.Add(new TdPitchScreenRenderSystem(game.GraphicsDevice, game.Content));
        }
    }
}
