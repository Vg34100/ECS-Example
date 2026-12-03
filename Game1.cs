// Game1.cs - Enhanced with debug system integration
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Level.Systems;
using ECS_Base.Mechanics.Collision.Systems;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Editor.Systems;
using ECS_Base.GameConfigs;
using System.Linq;
using ECS_Base.Mechanics.Playtest;

namespace ECS_Base
{
    public class Game1 : Game
    {
        private GraphicsDeviceManager _graphics;
        private SpriteBatch _spriteBatch;
        private SpriteFont _font;
        private World _world;
        private SystemManager _systemManager;
        private IGameConfig _config;
        private UISystem _uiSystem;
        private int _previousMouseWheel;
        private KeyboardState _previousKeyboardState;
        private GamePadState _previousGamePadState;
        private bool _restartRequested;
        private System.Action<World> _afterRestart;
        private RenderTarget2D _presentationTarget;
        private Effect _presentationEffect;
        private readonly PlaytestSession _playtest;

        // Public properties for systems that configs might need to set
        public CameraSystem CameraSystem { get; set; }
        public LevelManagerSystem LevelManagerSystem { get; set; }
        public CollisionSystem CollisionSystem { get; set; }
        public SpriteSystem SpriteSystem { get; set; }
        public GraphicsDeviceManager GraphicsDeviceManager => _graphics;

        public Game1(IGameConfig config, PlaytestSession playtest = null)
        {
            _config = config;
            _playtest = playtest;
            _graphics = new GraphicsDeviceManager(this);
            _graphics.PreferredBackBufferWidth = 1280;
            _graphics.PreferredBackBufferHeight = 720;
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.Title = $"ECS-Base - {config.Name}";
            if (_playtest != null)
            {
                // Autoplay steps a fixed 1/60 s per update; without --realtime it runs as fast as it can.
                IsFixedTimeStep = _playtest.Options.Realtime;
                _graphics.SynchronizeWithVerticalRetrace = _playtest.Options.Realtime;
                InactiveSleepTime = System.TimeSpan.Zero;
                Window.Title += " [autoplay]";
            }
        }

        private bool _playtestStarted;

        protected override void OnExiting(object sender, System.EventArgs args)
        {
            _playtest?.Dispose();
            base.OnExiting(sender, args);
        }

        private void Restart()
        {
            _systemManager?.Clear();

            // Clear existing entities
            if (_world != null)
            {
                var entities = _world.GetEntities().ToList();
                foreach (var entity in entities)
                {
                    _world.RemoveEntity(entity);
                }
            }

            CameraSystem = null;
            LevelManagerSystem = null;
            CollisionSystem = null;
            SpriteSystem = null;
            _uiSystem = null;

            var afterRestart = _afterRestart;
            _afterRestart = null;
            Initialize();
            LoadContent();
            afterRestart?.Invoke(_world);
        }

        /// <summary>
        /// Rebuild the world from the config at the start of the next update.
        /// <paramref name="afterRestart"/> lets a prototype adjust the fresh world (e.g. skip its title screen).
        /// </summary>
        public void RequestRestart(System.Action<World> afterRestart = null)
        {
            _afterRestart = afterRestart;
            _restartRequested = true;
        }

        protected override void Initialize()
        {
            _world = new World();
            _systemManager = new SystemManager();

            // Use the configuration to initialize systems and entities
            _config.Initialize(this, _world, _systemManager);

            base.Initialize();
            if (_playtest != null && !_playtestStarted)
            {
                _playtestStarted = true;
                _playtest.Start(this);
            }
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);
            _font = Content.Load<SpriteFont>("Default");
            _presentationEffect = Content.Load<Effect>("Presentation");
            _previousMouseWheel = InputDevices.Mouse().ScrollWheelValue;

            System.Console.WriteLine("=== LoadContent Started ===");

            // Add render systems if camera system exists
            if (CameraSystem != null)
            {
                System.Console.WriteLine("Adding render systems...");

                _systemManager.RemoveSystem<LevelTilesetLoaderSystem>();
                _systemManager.RemoveSystem<LevelRenderSystem>();
                _systemManager.RemoveSystem<RenderSystem>();
                _systemManager.RemoveSystem<SpriteSystem>();
                _systemManager.RemoveSystem<EditorOverlaySystem>();
                _systemManager.RemoveSystem<EditorUISystem>();
                _systemManager.RemoveSystem<WorldIconSystem>();
                _systemManager.RemoveSystem<RotatedRectSystem>();
                _systemManager.RemoveSystem<UISystem>();

                _systemManager.AddSystem(new LevelTilesetLoaderSystem(GraphicsDevice));
                _systemManager.AddSystem(new LevelRenderSystem(_spriteBatch, CameraSystem));
                var renderSystem = new RenderSystem(_spriteBatch, GraphicsDevice, CameraSystem);
                _systemManager.AddSystem(renderSystem);
                if (SpriteSystem != null)
                {
                    SpriteSystem = new SpriteSystem(_spriteBatch);
                    _systemManager.AddSystem(SpriteSystem);
                }
                _systemManager.AddSystem(new EditorOverlaySystem(GraphicsDevice, _spriteBatch, _font));
                _systemManager.AddSystem(new EditorUISystem(GraphicsDevice, _spriteBatch, _font));
                _systemManager.AddSystem(new WorldIconSystem(_spriteBatch, GraphicsDevice, CameraSystem));
                _systemManager.AddSystem(new RotatedRectSystem(_spriteBatch, GraphicsDevice, CameraSystem));

                // UI should render after world systems
                _uiSystem = new UISystem(GraphicsDevice, _spriteBatch, _font);
                _systemManager.AddSystem(_uiSystem);
            }

            // Load levels if level manager exists (platformer config)
            if (LevelManagerSystem != null)
            {
                System.Console.WriteLine("Loading levels...");
                // Use absolute path from the application's base directory
                var levelsPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "../../../");
                LevelManagerSystem.LoadAllLevels(_world, levelsPath, GraphicsDevice);
            }

            // Debug info
            System.Console.WriteLine("=== System Info ===");
            _systemManager.PrintSystemInfo();
            System.Console.WriteLine("=== Component Stats ===");
            _world.PrintComponentStats();
            System.Console.WriteLine($"Total entities: {_world.GetEntities().Count}");

            // Write detailed entity info to debug file
            var debugPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "debug.txt");
            System.IO.File.AppendAllText(debugPath, $"\n=== After LoadContent ===\n");
            System.IO.File.AppendAllText(debugPath, $"Total entities: {_world.GetEntities().Count}\n");

            foreach (var entity in _world.GetEntities())
            {
                System.IO.File.AppendAllText(debugPath, $"\nEntity {entity.Id}:\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Movement.Components.PositionComponent>(entity, out var pos))
                    System.IO.File.AppendAllText(debugPath, $"  Position: ({pos.Value.X}, {pos.Value.Y})\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Rendering.Components.ShapeComponent>(entity, out var shape))
                    System.IO.File.AppendAllText(debugPath, $"  Shape: {shape.Type}, Color: {shape.Color}, Size: {shape.Size}\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Camera.Components.CameraComponent>(entity, out var cam))
                    System.IO.File.AppendAllText(debugPath, $"  Camera: Pos({cam.Position.X}, {cam.Position.Y}), Zoom: {cam.Zoom}\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Level.Components.LevelComponent>(entity, out var level))
                    System.IO.File.AppendAllText(debugPath, $"  Level: {level.LevelData.Identifier}\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.PlayerController.Components.PlayerComponent>(entity, out var player))
                    System.IO.File.AppendAllText(debugPath, $"  Player: Speed={player.MoveSpeed}, Jump={player.JumpForce}\n");
            }
        }

        protected override void Update(GameTime gameTime)
        {
            if (_restartRequested)
            {
                _restartRequested = false;
                Restart();
                return;
            }

            // Mouse wheel zoom for active camera
            var mouse = InputDevices.Mouse();
            int wheelDelta = mouse.ScrollWheelValue - _previousMouseWheel;
            // Prototypes composed for one fixed camera framing opt out of wheel zoom with this marker.
            bool fixedZoom = _world.Query<ECS_Base.Mechanics.Camera.Components.FixedCameraZoomComponent>().Any();
            if (wheelDelta != 0 && !fixedZoom)
            {
                var cameraEntity = _world.GetEntities()
                    .FirstOrDefault(e => _world.TryGetComponent<ECS_Base.Mechanics.Camera.Components.CameraComponent>(e, out var cam) && cam.IsActive);

                if (cameraEntity != null && _world.TryGetComponent<ECS_Base.Mechanics.Camera.Components.CameraComponent>(cameraEntity, out var camComp))
                {
                    camComp.Zoom = MathHelper.Clamp(camComp.Zoom + (wheelDelta * 0.001f), 0.82f, 6.0f);
                    _world.AddComponent(cameraEntity, camComp);
                }
            }
            _previousMouseWheel = mouse.ScrollWheelValue;

            float deltaTime = _playtest != null ? PlaytestSession.StepSeconds : (float)gameTime.ElapsedGameTime.TotalSeconds;
            _playtest?.BeforeUpdate(_world);
            bool wasGameplayBlocked = UIStateUtils.IsGameplayBlocked(_world);

            // Update all systems through the system manager
            _systemManager.Update(_world, deltaTime);

            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            bool gameplayBlocked = UIStateUtils.IsGameplayBlocked(_world);

            if (!wasGameplayBlocked && !gameplayBlocked)
            {
                bool exitPressed = (gamePad.Buttons.Start == ButtonState.Pressed && _previousGamePadState.Buttons.Start == ButtonState.Released) ||
                                   (keyboard.IsKeyDown(Keys.Escape) && _previousKeyboardState.IsKeyUp(Keys.Escape));
                if (exitPressed)
                    Exit();

                bool restartPressed = (gamePad.Buttons.Back == ButtonState.Pressed && _previousGamePadState.Buttons.Back == ButtonState.Released) ||
                                      (keyboard.IsKeyDown(Keys.Back) && _previousKeyboardState.IsKeyUp(Keys.Back));
                if (restartPressed)
                {
                    // Record the held key first; returning without this made the next frame see a
                    // fresh press and restart a second time.
                    _previousKeyboardState = keyboard;
                    _previousGamePadState = gamePad;
                    Restart();
                    return;
                }
            }

            _previousKeyboardState = keyboard;
            _previousGamePadState = gamePad;

            if (_playtest != null)
            {
                _playtest.AfterUpdate();
                if (_playtest.IsFinished) Exit();
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            bool usePresentationFilter = TryGetPresentationFilter(out var filter);
            if (usePresentationFilter)
            {
                EnsurePresentationTarget();
                GraphicsDevice.SetRenderTarget(_presentationTarget);
            }
            else if (_playtest?.FrameTarget != null)
            {
                GraphicsDevice.SetRenderTarget(_playtest.FrameTarget);
            }

            GraphicsDevice.Clear(Color.Black);

            // Update camera matrix for sprite system
            if (SpriteSystem != null && CameraSystem != null)
            {
                SpriteSystem.SetViewMatrix(CameraSystem.GetViewMatrix(_world));
            }

            // Draw all systems through the system manager
            _systemManager.Draw(_world);

            if (usePresentationFilter)
            {
                GraphicsDevice.SetRenderTarget(_playtest?.FrameTarget);
                GraphicsDevice.Clear(Color.Black);
                _presentationEffect.Parameters["VignetteStrength"].SetValue(filter.VignetteStrength);
                _presentationEffect.Parameters["ChromaticOffset"].SetValue(filter.ChromaticOffset);
                _presentationEffect.Parameters["Curvature"].SetValue(filter.Curvature);
                _presentationEffect.Parameters["ScreenSize"].SetValue(new Vector2(_presentationTarget.Width, _presentationTarget.Height));
                _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, effect: _presentationEffect);
                _spriteBatch.Draw(_presentationTarget, GraphicsDevice.Viewport.Bounds, Color.White);
                _spriteBatch.End();
            }

            if (_playtest?.FrameTarget != null)
            {
                GraphicsDevice.SetRenderTarget(null);
                _playtest.AfterDraw();
                if (_playtest.Options.ShowWindow)
                {
                    _spriteBatch.Begin();
                    _spriteBatch.Draw(_playtest.FrameTarget, GraphicsDevice.Viewport.Bounds, Color.White);
                    _spriteBatch.End();
                }
            }

            base.Draw(gameTime);
        }

        protected override void UnloadContent()
        {
            _presentationTarget?.Dispose();
            base.UnloadContent();
        }

        private bool TryGetPresentationFilter(out PresentationFilterComponent filter)
        {
            foreach (var entity in _world.Query<PresentationFilterComponent>())
            {
                filter = _world.GetComponent<PresentationFilterComponent>(entity);
                return true;
            }
            filter = default;
            return false;
        }

        private void EnsurePresentationTarget()
        {
            int width = GraphicsDevice.PresentationParameters.BackBufferWidth;
            int height = GraphicsDevice.PresentationParameters.BackBufferHeight;
            if (_presentationTarget != null && _presentationTarget.Width == width && _presentationTarget.Height == height)
                return;
            _presentationTarget?.Dispose();
            _presentationTarget = new RenderTarget2D(GraphicsDevice, width, height);
        }
    }
}
