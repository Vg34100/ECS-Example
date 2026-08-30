// Game1.cs - Enhanced with debug system integration
using Microsoft.Xna.Framework;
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
        private bool _restartIntoGameplay;
        private bool _restartIntoSandbox;
        private RenderTarget2D _presentationTarget;
        private Effect _presentationEffect;

        // Public properties for systems that configs might need to set
        public CameraSystem CameraSystem { get; set; }
        public LevelManagerSystem LevelManagerSystem { get; set; }
        public CollisionSystem CollisionSystem { get; set; }
        public SpriteSystem SpriteSystem { get; set; }
        public GraphicsDeviceManager GraphicsDeviceManager => _graphics;

        public Game1(IGameConfig config)
        {
            _config = config;
            _graphics = new GraphicsDeviceManager(this);
            _graphics.PreferredBackBufferWidth = 1280;
            _graphics.PreferredBackBufferHeight = 720;
            Content.RootDirectory = "Content";
            IsMouseVisible = true;
            Window.Title = $"ECS-Base - {config.Name}";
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

            Initialize();
            LoadContent();
            if (_restartIntoGameplay)
            {
                foreach (var entity in _world.Query<ECS_Base.Mechanics.VectorArena.Components.ArenaMetaProgressionComponent>())
                {
                    var meta = _world.GetComponent<ECS_Base.Mechanics.VectorArena.Components.ArenaMetaProgressionComponent>(entity);
                    meta.HomeOpen = false;
                    _world.AddComponent(entity, meta);
                }
                _restartIntoGameplay = false;
            }
            if (_restartIntoSandbox)
            {
                foreach (var entity in _world.Query<ECS_Base.Mechanics.VectorArena.Components.ArenaMetaProgressionComponent>())
                {
                    var meta = _world.GetComponent<ECS_Base.Mechanics.VectorArena.Components.ArenaMetaProgressionComponent>(entity);
                    meta.HomeOpen = false;
                    _world.AddComponent(entity, meta);
                }
                foreach (var entity in _world.Query<ECS_Base.Mechanics.VectorArena.Components.ArenaDebugComponent, ECS_Base.Mechanics.VectorArena.Components.ArenaDebugSandboxComponent>())
                {
                    var sandbox = _world.GetComponent<ECS_Base.Mechanics.VectorArena.Components.ArenaDebugSandboxComponent>(entity);
                    sandbox.Active = true;
                    sandbox.MenuOpen = false;
                    _world.AddComponent(entity, sandbox);
                }
                _restartIntoSandbox = false;
            }
        }

        public void RequestRestart()
        {
            _restartRequested = true;
        }

        public void RequestRestartIntoGameplay()
        {
            _restartIntoGameplay = true;
            _restartRequested = true;
        }

        public void RequestRestartIntoSandbox()
        {
            _restartIntoSandbox = true;
            _restartRequested = true;
        }

        protected override void Initialize()
        {
            _world = new World();
            _systemManager = new SystemManager();

            // Use the configuration to initialize systems and entities
            _config.Initialize(this, _world, _systemManager);

            base.Initialize();
        }

        protected override void LoadContent()
        {
            _spriteBatch = new SpriteBatch(GraphicsDevice);
            _font = Content.Load<SpriteFont>("Default");
            _presentationEffect = Content.Load<Effect>("Presentation");
            _previousMouseWheel = Mouse.GetState().ScrollWheelValue;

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
            var mouse = Mouse.GetState();
            int wheelDelta = mouse.ScrollWheelValue - _previousMouseWheel;
            // VECTOR is composed for one fixed camera framing. Other prototypes retain
            // the shared wheel zoom unless they explicitly opt out with this marker.
            bool fixedZoom = _world.Query<ECS_Base.Mechanics.VectorArena.Components.ArenaFixedCameraZoomComponent>().Any();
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

            float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
            bool wasGameplayBlocked = UIStateUtils.IsGameplayBlocked(_world);

            // Update all systems through the system manager
            _systemManager.Update(_world, deltaTime);

            var keyboard = Keyboard.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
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
                    Restart();
                    return;
                }
            }

            _previousKeyboardState = keyboard;
            _previousGamePadState = gamePad;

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
                GraphicsDevice.SetRenderTarget(null);
                GraphicsDevice.Clear(Color.Black);
                _presentationEffect.Parameters["VignetteStrength"].SetValue(filter.VignetteStrength);
                _presentationEffect.Parameters["ChromaticOffset"].SetValue(filter.ChromaticOffset);
                _presentationEffect.Parameters["Curvature"].SetValue(filter.Curvature);
                _presentationEffect.Parameters["ScreenSize"].SetValue(new Vector2(_presentationTarget.Width, _presentationTarget.Height));
                _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, effect: _presentationEffect);
                _spriteBatch.Draw(_presentationTarget, GraphicsDevice.Viewport.Bounds, Color.White);
                _spriteBatch.End();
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
