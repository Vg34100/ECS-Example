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
using ECS_Base.Mechanics.Rendering;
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
        private RenderTarget2D _sceneTarget;
        private Point _loggedBackBuffer;
        private bool _loggedRenderer;
        private Effect _presentationEffect;
        private readonly PlaytestSession _playtest;
        /// <summary>Set when the prototype ships as its own game: no test-bed quit/restart keys.</summary>
        private readonly IGameIdentity _identity;
        private bool _debugDumpWritten;
        // Dev display trail: frame hitches (a late frame is when a borderless-fullscreen present is most likely to show a torn image).
        private readonly System.Diagnostics.Stopwatch _frameClock = new System.Diagnostics.Stopwatch();
        private int _gen2AtLastFrame;
        private bool _restartedSinceDraw;
        private readonly CursorConfinement _cursor;

        /// <summary>Windowed-mode "confine mouse" choice (fullscreen always confines). Prototypes point it at their setting.</summary>
        public System.Func<bool> CursorConfineSetting { get; set; } = () => true;

        /// <summary>
        /// Is live play running (no menu / pause / title / results)? The cursor is only confined then.
        /// Default: no gameplay-blocking UI (UIStateUtils). Reset on restart: configs set it in Initialize.
        /// </summary>
        public System.Func<World, bool> CursorGameplayActive { get; set; }

        /// <summary>Every prototype is laid out for this frame; larger windows/fullscreen show it scaled and letterboxed.</summary>
        public const int VirtualWidth = 1280, VirtualHeight = 720;
        private bool _displayOptionsEnabled;
        private bool _isFullscreen;
        private bool _applyingDisplayChange;

        /// <summary>Called when the player toggles fullscreen with F11 / Alt+Enter (so a prototype can persist it).</summary>
        public System.Action<bool> FullscreenToggled { get; set; }
        public bool IsFullscreen => _isFullscreen;

        // Public properties for systems that configs might need to set
        public CameraSystem CameraSystem { get; set; }
        public LevelManagerSystem LevelManagerSystem { get; set; }
        public CollisionSystem CollisionSystem { get; set; }
        public SpriteSystem SpriteSystem { get; set; }
        public GraphicsDeviceManager GraphicsDeviceManager => _graphics;

        /// <summary>
        /// Draw-order hooks for configs that use the standard render stack (set <see cref="CameraSystem"/>): systems here
        /// are added after the world layers (shapes, sprites, icons, rotated rects) and before the UI, e.g. a darkness
        /// overlay that must cover entities but not the HUD. Cleared on restart; fill them in Initialize.
        /// </summary>
        public System.Collections.Generic.List<object> WorldOverlaySystems { get; } = new System.Collections.Generic.List<object>();

        /// <summary>Like <see cref="WorldOverlaySystems"/>, but added after the UI (full-screen menus over the HUD).</summary>
        public System.Collections.Generic.List<object> ScreenOverlaySystems { get; } = new System.Collections.Generic.List<object>();

        public Game1(IGameConfig config, PlaytestSession playtest = null)
        {
            _config = config;
            _playtest = playtest;
            _graphics = new GraphicsDeviceManager(this);
            _graphics.PreferredBackBufferWidth = VirtualWidth;
            _graphics.PreferredBackBufferHeight = VirtualHeight;
            Content.RootDirectory = "Content";
            // The back buffer keeps its contents when a pass renders into a target and comes back (pixel-UI layer).
            _graphics.PreparingDeviceSettings += (_, e) => e.GraphicsDeviceInformation.PresentationParameters.RenderTargetUsage = RenderTargetUsage.PreserveContents;
            Window.ClientSizeChanged += OnClientSizeChanged;
            _cursor = new CursorConfinement(new SdlCursorGrab(() => Window.Handle));
            Deactivated += (_, _) => _cursor.Release(); // alt-tab never keeps the cursor
            if (DevMode.Enabled)
            {
                DisplayDiagnostics.LogPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "debug.txt");
                Activated += (_, _) => DisplayDiagnostics.Note("window activated");
                Deactivated += (_, _) => DisplayDiagnostics.Note("window deactivated");
                _graphics.DeviceCreated += (_, _) => DisplayDiagnostics.Note("graphics device created");
                _graphics.DeviceResetting += (_, _) => DisplayDiagnostics.Note("graphics device resetting");
                _graphics.DeviceReset += (_, _) => DisplayDiagnostics.Note($"graphics device reset: back buffer {DescribeBackBuffer()}");
                _graphics.DeviceDisposing += (_, _) => DisplayDiagnostics.Note("graphics device disposing");
                SystemManager.DrawFailed += (system, message) => DisplayDiagnostics.NoteDrawError(system, message);
            }
            // Real mouse positions are window pixels; game code works in the 1280x720 frame.
            InputDevices.PointerTransform = MapPointerToVirtual;
            IsMouseVisible = true;
            _identity = config as IGameIdentity;
            Window.Title = _identity?.Title ?? $"ECS-Base - {config.Name}";
            if (NoVsync && _playtest == null) _graphics.SynchronizeWithVerticalRetrace = false;
            if (_playtest != null)
            {
                // Autoplay steps a fixed 1/60 s per update; without --realtime it runs as fast as it can.
                IsFixedTimeStep = _playtest.Options.Realtime;
                _graphics.SynchronizeWithVerticalRetrace = _playtest.Options.Realtime;
                InactiveSleepTime = System.TimeSpan.Zero;
                Window.Title += " [autoplay]";
                // The SDL window is shown once by MonoGame before Initialize can hide it: park it far off-screen
                // first so that moment never flashes on the user's monitor (--show brings it back on-screen).
                if (!_playtest.Options.ShowWindow) Window.Position = new Point(-32000, -32000);
            }
        }

        private bool _playtestStarted;

        /// <summary>
        /// Opt-in for prototypes: resizable window plus F11 / Alt+Enter fullscreen. Ignored during autoplay,
        /// which always renders the fixed 1280x720 frame into a hidden window.
        /// </summary>
        public void EnableDisplayOptions()
        {
            if (_playtest != null) return;
            _displayOptionsEnabled = true;
            Window.AllowUserResizing = true;
        }

        /// <summary>How fullscreen is made (Program sets it from the display flags). See <see cref="FullscreenStyle"/>.</summary>
        public static FullscreenStyle FullscreenStyle { get; set; } = FullscreenStyle.BorderlessWindow;
        private Point _windowedPosition;

        /// <summary>
        /// Fullscreen over the monitor the window is on (borderless window by default, see <see cref="FullscreenStyle"/>),
        /// or back to a 1280x720 window. No-op in autoplay.
        /// </summary>
        public void SetFullscreen(bool fullscreen)
        {
            if (_playtest != null || fullscreen == _isFullscreen) return;
            _isFullscreen = fullscreen;
            var primary = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
            var style = FullscreenStyle;
            if (fullscreen)
            {
                _windowedPosition = Window.Position;
                // The window's own monitor, not the primary one: fullscreen covers the monitor the window is on.
                var bounds = WindowDisplay.ChooseFullscreenBounds(WindowDisplay.DisplayBoundsOf(Window.Handle), new Point(primary.Width, primary.Height));
                if (style == FullscreenStyle.BorderlessWindow)
                {
                    var window = WindowDisplay.BorderlessWindowBounds(bounds, WindowDisplay.BorderlessOverscan);
                    Window.IsBorderless = true;
                    _graphics.HardwareModeSwitch = false;
                    _graphics.IsFullScreen = false;
                    _graphics.PreferredBackBufferWidth = window.Width;
                    _graphics.PreferredBackBufferHeight = window.Height;
                    ApplyDisplayChange();
                    Window.Position = window.Location;
                }
                else
                {
                    // Desktop = SDL fullscreen-desktop (no mode change); Exclusive = a real mode switch at the monitor size.
                    _graphics.HardwareModeSwitch = style == FullscreenStyle.Exclusive;
                    _graphics.PreferredBackBufferWidth = bounds.Width;
                    _graphics.PreferredBackBufferHeight = bounds.Height;
                    _graphics.IsFullScreen = true;
                    ApplyDisplayChange();
                }
            }
            else
            {
                _graphics.IsFullScreen = false;
                if (style == FullscreenStyle.BorderlessWindow) Window.IsBorderless = false;
                _graphics.PreferredBackBufferWidth = VirtualWidth;
                _graphics.PreferredBackBufferHeight = VirtualHeight;
                ApplyDisplayChange();
                if (style == FullscreenStyle.BorderlessWindow) Window.Position = _windowedPosition;
            }
            ResyncBackBufferToWindow("fullscreen");
            DisplayDiagnostics.Note($"fullscreen {(fullscreen ? "on" : "off")} ({style}{(style == FullscreenStyle.BorderlessWindow ? $", overscan {WindowDisplay.BorderlessOverscan}" : "")}): back buffer {DescribeBackBuffer()}");
        }

        private void ApplyDisplayChange()
        {
            _applyingDisplayChange = true;
            try { _graphics.ApplyChanges(); }
            finally { _applyingDisplayChange = false; }
        }

        /// <summary>
        /// Fullscreen only: if the window's client area and the back buffer disagree (second monitor of another size,
        /// DPI or taskbar change), size the back buffer to the window instead of drawing a mis-sized frame.
        /// </summary>
        private void ResyncBackBufferToWindow(string reason)
        {
            if (!_isFullscreen || GraphicsDevice == null) return;
            var pp = GraphicsDevice.PresentationParameters;
            var client = Window.ClientBounds;
            if (!WindowDisplay.NeedsBackBufferResync(new Point(pp.BackBufferWidth, pp.BackBufferHeight), client)) return;
            DisplayDiagnostics.Note($"{reason}: back buffer {pp.BackBufferWidth}x{pp.BackBufferHeight} != window {client.Width}x{client.Height}, resizing");
            _graphics.PreferredBackBufferWidth = client.Width;
            _graphics.PreferredBackBufferHeight = client.Height;
            ApplyDisplayChange();
        }

        private string DescribeBackBuffer()
        {
            var pp = GraphicsDevice.PresentationParameters;
            var client = Window.ClientBounds;
            return $"{pp.BackBufferWidth}x{pp.BackBufferHeight}, window {client.Width}x{client.Height}, fullscreen {_isFullscreen}";
        }

        private void OnClientSizeChanged(object sender, System.EventArgs args)
        {
            if (_applyingDisplayChange || _playtest != null) return;
            if (_isFullscreen) { ResyncBackBufferToWindow("fullscreen window resized"); return; }
            var bounds = Window.ClientBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return; // minimised
            if (bounds.Width == _graphics.PreferredBackBufferWidth && bounds.Height == _graphics.PreferredBackBufferHeight) return;
            _graphics.PreferredBackBufferWidth = bounds.Width;
            _graphics.PreferredBackBufferHeight = bounds.Height;
            ApplyDisplayChange();
            DisplayDiagnostics.Note($"window resized: back buffer {DescribeBackBuffer()}");
        }

        private Letterbox OutputLetterbox()
        {
            var pp = GraphicsDevice.PresentationParameters;
            return Letterbox.Fit(pp.BackBufferWidth, pp.BackBufferHeight, VirtualWidth, VirtualHeight);
        }

        /// <summary>Window pixel -> 1280x720 game pixel (window may be resized, fullscreen, or not match the back buffer yet).</summary>
        private Point MapPointerToVirtual(Point window)
        {
            if (GraphicsDevice == null) return window;
            var pp = GraphicsDevice.PresentationParameters;
            var client = Window.ClientBounds;
            float sx = client.Width > 0 ? pp.BackBufferWidth / (float)client.Width : 1f;
            float sy = client.Height > 0 ? pp.BackBufferHeight / (float)client.Height : 1f;
            var mapped = OutputLetterbox().ToVirtual(new Vector2(window.X * sx, window.Y * sy));
            return new Point((int)System.MathF.Floor(mapped.X), (int)System.MathF.Floor(mapped.Y));
        }

        protected override void OnExiting(object sender, System.EventArgs args)
        {
            _cursor.Release();
            DisplayDiagnostics.FlushSummary();
            _playtest?.Dispose();
            ECS_Base.Mechanics.Audio.Music.ProceduralMusicPlayer.DisposeAll();
            base.OnExiting(sender, args);
        }

        private void Restart()
        {
            var restartTimer = System.Diagnostics.Stopwatch.StartNew();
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
            WorldOverlaySystems.Clear();
            ScreenOverlaySystems.Clear();
            LevelManagerSystem = null;
            CollisionSystem = null;
            SpriteSystem = null;
            _uiSystem = null;

            CursorGameplayActive = null;
            var afterRestart = _afterRestart;
            _afterRestart = null;
            // Only the world and the render stack: base.Initialize() (MonoGame) also re-applies the screen mode (SDL window
            // size/position, fullscreen) every time, a window poke on every game over / main menu (findings.md "Dark flash").
            BuildWorld();
            LoadContent();
            DisplayDiagnostics.Note("restart");
            _restartedSinceDraw = true;
            afterRestart?.Invoke(_world);
            System.Console.WriteLine($"[restart] {restartTimer.ElapsedMilliseconds} ms");
            if (_playtest != null && _playtest.Options.GpuCensus) LogGpuCensus();
        }

        private int _restartCount;
        private float _forcedRestartClock;

        /// <summary>Restart-leak measurement (--gpu-census / --restart-every): live GPU objects right after a restart,
        /// first as they are (undisposed garbage included), then after a GC (what is really kept alive).</summary>
        private void LogGpuCensus()
        {
            _restartCount++;
            var raw = GraphicsResourceCensus.Count(GraphicsDevice, collectFirst: false);
            var kept = GraphicsResourceCensus.Count(GraphicsDevice, collectFirst: true);
            System.Console.WriteLine($"[gpu] restart {_restartCount} undisposed: {GraphicsResourceCensus.Format(raw)}");
            System.Console.WriteLine($"[gpu] restart {_restartCount} after GC: {GraphicsResourceCensus.Format(kept)}");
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

        private void BuildWorld()
        {
            _world = new World();
            _systemManager = new SystemManager();

            // Use the configuration to initialize systems and entities
            _config.Initialize(this, _world, _systemManager);
            if (_playtest?.Options.Perf == true)
            {
                _profiler ??= new FrameProfiler { Context = () => $"{_world?.GetEntities().Count ?? 0} entities" };
                _systemManager.Timing = _profiler.OnSystemTimed;
            }
        }

        private FrameProfiler _profiler;

        protected override void Initialize()
        {
            BuildWorld();
            base.Initialize(); // first start only: also calls LoadContent
            if (_playtest != null && !_playtestStarted)
            {
                _playtestStarted = true;
                _playtest.Start(this);
            }
        }

        protected override void LoadContent()
        {
            _spriteBatch?.Dispose(); // restarts reload the render stack (the old systems are gone with the old world)
            _spriteBatch = new SpriteBatch(GraphicsDevice);
            _font = Content.Load<SpriteFont>("Default");
            var largerFonts = new System.Collections.Generic.List<SpriteFont>();
            foreach (int size in new[] { 24, 40, 64 })
            {
                try { largerFonts.Add(Content.Load<SpriteFont>($"Default{size}")); }
                catch (Microsoft.Xna.Framework.Content.ContentLoadException) { }
            }
            UIFonts.SetLargerSizes(largerFonts);
            // Presentation.fx is not in Content.mgcb (it only compiles with the Windows toolchain), so a fresh checkout
            // has no Presentation.xnb: run without the CRT filter instead of crashing.
            if (Mechanics.Rendering.PostProcess.PostProcessStack.ColorEffect == null)
            {
                try { Mechanics.Rendering.PostProcess.PostProcessStack.ColorEffect = Content.Load<Effect>("PostProcessColor"); }
                catch (Microsoft.Xna.Framework.Content.ContentLoadException) { System.Console.WriteLine("[presentation] GPU color pass missing: retro looks read the scene back on the CPU"); }
            }
            try { _presentationEffect ??= Content.Load<Effect>("Presentation"); }
            catch (Microsoft.Xna.Framework.Content.ContentLoadException ex)
            {
                System.Console.WriteLine($"[presentation] CRT filter disabled: {ex.Message}");
            }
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

                foreach (var overlay in WorldOverlaySystems) _systemManager.AddSystem(overlay);

                // UI should render after world systems
                _uiSystem = new UISystem(GraphicsDevice, _spriteBatch, _font);
                _systemManager.AddSystem(_uiSystem);
                foreach (var overlay in ScreenOverlaySystems) _systemManager.AddSystem(overlay);
            }

            // Load levels if level manager exists (platformer config)
            if (LevelManagerSystem != null)
            {
                System.Console.WriteLine("Loading levels...");
                // Use absolute path from the application's base directory
                var levelsPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "../../../");
                LevelManagerSystem.LoadAllLevels(_world, levelsPath, GraphicsDevice);
            }

            // Debug info: first load only (restarts used to spend seconds here: one file open per dumped line).
            if (_debugDumpWritten) return;
            _debugDumpWritten = true;
            var dump = new System.Text.StringBuilder();
            System.Console.WriteLine("=== System Info ===");
            _systemManager.PrintSystemInfo();
            System.Console.WriteLine("=== Component Stats ===");
            _world.PrintComponentStats();
            System.Console.WriteLine($"Total entities: {_world.GetEntities().Count}");

            // Write detailed entity info to debug file
            var debugPath = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "debug.txt");
            dump.Append($"\n=== After LoadContent ===\n");
            dump.Append($"Total entities: {_world.GetEntities().Count}\n");

            foreach (var entity in _world.GetEntities())
            {
                dump.Append($"\nEntity {entity.Id}:\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Movement.Components.PositionComponent>(entity, out var pos))
                    dump.Append($"  Position: ({pos.Value.X}, {pos.Value.Y})\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Rendering.Components.ShapeComponent>(entity, out var shape))
                    dump.Append($"  Shape: {shape.Type}, Color: {shape.Color}, Size: {shape.Size}\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Camera.Components.CameraComponent>(entity, out var cam))
                    dump.Append($"  Camera: Pos({cam.Position.X}, {cam.Position.Y}), Zoom: {cam.Zoom}\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.Level.Components.LevelComponent>(entity, out var level))
                    dump.Append($"  Level: {level.LevelData.Identifier}\n");

                if (_world.TryGetComponent<ECS_Base.Mechanics.PlayerController.Components.PlayerComponent>(entity, out var player))
                    dump.Append($"  Player: Speed={player.MoveSpeed}, Jump={player.JumpForce}\n");
            }
            System.IO.File.AppendAllText(debugPath, dump.ToString());
        }

        protected override void Update(GameTime gameTime)
        {
            if (_playtest != null && _playtest.Options.RestartEvery > 0)
            {
                _forcedRestartClock += PlaytestSession.StepSeconds;
                if (_forcedRestartClock >= _playtest.Options.RestartEvery)
                {
                    _forcedRestartClock = 0f;
                    _restartRequested = true;
                }
            }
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

            _profiler?.EndFrame(); // closes the previous update + draw (--perf)
            // Update all systems through the system manager
            _systemManager.Update(_world, deltaTime);

            var keyboard = InputDevices.Keyboard();
            var gamePad = InputDevices.GamePad();
            bool gameplayBlocked = UIStateUtils.IsGameplayBlocked(_world);

            // Test-bed keys (Esc/Start quit, Backspace/Back restart). A real game (IGameIdentity) quits from its own menu;
            // there, restart is a dev-only tool.
            bool testBedKeys = _identity == null;
            if (!testBedKeys && DevMode.Enabled && !wasGameplayBlocked && !gameplayBlocked &&
                keyboard.IsKeyDown(Keys.Back) && _previousKeyboardState.IsKeyUp(Keys.Back))
            {
                _previousKeyboardState = keyboard;
                _previousGamePadState = gamePad;
                Restart();
                return;
            }
            if (testBedKeys && !wasGameplayBlocked && !gameplayBlocked)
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

            // Dev: Ctrl+Alt+M marks "I just saw a glitch" in debug.txt, with the frame summary up to that moment.
            if (DisplayDiagnostics.Enabled && keyboard.IsKeyDown(Keys.M) && _previousKeyboardState.IsKeyUp(Keys.M) &&
                (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl)) &&
                (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)))
            {
                DisplayDiagnostics.Note($"USER MARK (Ctrl+Alt+M): back buffer {DescribeBackBuffer()}");
                DisplayDiagnostics.FlushSummary();
            }

            if (_displayOptionsEnabled)
            {
                bool alt = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt);
                bool toggle = (keyboard.IsKeyDown(Keys.F11) && _previousKeyboardState.IsKeyUp(Keys.F11)) ||
                              (alt && keyboard.IsKeyDown(Keys.Enter) && _previousKeyboardState.IsKeyUp(Keys.Enter));
                if (toggle)
                {
                    SetFullscreen(!_isFullscreen);
                    FullscreenToggled?.Invoke(_isFullscreen);
                }
            }

            _previousKeyboardState = keyboard;
            _previousGamePadState = gamePad;
            UpdateCursorConfinement();

            if (_playtest != null)
            {
                _playtest.AfterUpdate();
                if (_playtest.IsFinished) Exit();
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            bool usePresentationFilter = TryGetPresentationFilter(out var filter) && _presentationEffect != null;
            var pp = GraphicsDevice.PresentationParameters;
            if (DisplayDiagnostics.Enabled)
            {
                if (!_loggedRenderer)
                {
                    _loggedRenderer = true;
                    DisplayDiagnostics.Note($"renderer: {DisplayDiagnostics.OpenGlRenderer()}; vsync {_graphics.SynchronizeWithVerticalRetrace}, fixed step {IsFixedTimeStep}, fullscreen style {FullscreenStyle}, color pass {(Mechanics.Rendering.PostProcess.PostProcessStack.ColorEffect != null && !Mechanics.Rendering.PostProcess.PostProcessStack.ForceCpuColor ? "gpu" : "cpu")}");
                }
                NoteHitch();
            }
            if (DisplayDiagnostics.Enabled && (pp.BackBufferWidth != _loggedBackBuffer.X || pp.BackBufferHeight != _loggedBackBuffer.Y))
            {
                _loggedBackBuffer = new Point(pp.BackBufferWidth, pp.BackBufferHeight);
                DisplayDiagnostics.Note($"draw: back buffer {DescribeBackBuffer()}");
            }
            bool backBufferIsVirtual = pp.BackBufferWidth == VirtualWidth && pp.BackBufferHeight == VirtualHeight;
            // Final image goes to the autoplay frame (always 1280x720) or the back buffer.
            RenderTarget2D output = _playtest?.FrameTarget;
            // The world draws into a 1280x720 scene target when it needs a post pass: the CRT filter,
            // or scaling into a back buffer of another size (resized window, fullscreen).
            bool outputIsVirtual = output == null || (output.Width == VirtualWidth && output.Height == VirtualHeight);
            bool viaScene = usePresentationFilter || (output == null && !backBufferIsVirtual) || !outputIsVirtual;
            // Native resolution (opt-in): the scene target matches the letterboxed output, and draw code scales
            // its 1280x720 layout up through RenderResolution.Matrix instead of the finished image being stretched.
            // (Autoplay --size records a bigger frame the same way.)
            Rectangle letterbox = output != null ? Letterbox.Fit(output.Width, output.Height, VirtualWidth, VirtualHeight).Destination : OutputLetterbox().Destination;
            bool native = viaScene && RenderResolution.Enabled && !RenderResolution.ForceOff && letterbox.Width > 0 && letterbox.Height > 0;
            if (viaScene)
            {
                if (native) EnsureSceneTarget(letterbox.Width, letterbox.Height);
                else EnsureSceneTarget(VirtualWidth, VirtualHeight);
                GraphicsDevice.SetRenderTarget(_sceneTarget);
            }
            else
            {
                // Direct to the back buffer (or the autoplay frame): say so every frame, so a target a draw system left
                // bound last frame can never swallow this one (a black window until something unbinds it).
                GraphicsDevice.SetRenderTarget(output);
            }
            RenderTarget2D expectedTarget = viaScene ? _sceneTarget : output;

            GraphicsDevice.Clear(Color.Black);

            RenderResolution.BeginFrame(native ? letterbox.Width / (float)VirtualWidth : 1f);
            // Update camera matrix for sprite system
            if (SpriteSystem != null && CameraSystem != null)
            {
                SpriteSystem.SetViewMatrix(CameraSystem.GetViewMatrix(_world));
            }

            // Draw all systems through the system manager
            try
            {
                _systemManager.Draw(_world);
                Mechanics.Rendering.PostProcess.PixelUiLayer.EndActive();
            }
            finally { RenderResolution.EndFrame(); }
            CheckRenderTargetAfterSystems(expectedTarget);

            if (viaScene)
            {
                GraphicsDevice.SetRenderTarget(output);
                GraphicsDevice.Clear(Color.Black);
                Rectangle destination = letterbox;
                if (usePresentationFilter)
                {
                    _presentationEffect.Parameters["VignetteStrength"].SetValue(filter.VignetteStrength);
                    _presentationEffect.Parameters["ChromaticOffset"].SetValue(filter.ChromaticOffset);
                    _presentationEffect.Parameters["Curvature"].SetValue(filter.Curvature);
                    // Fringe is measured in scene pixels, so the look is the same at any output size.
                    // (Virtual pixels: with native resolution the scene target is bigger but the fringe must not shrink.)
                    _presentationEffect.Parameters["ScreenSize"].SetValue(new Vector2(VirtualWidth, VirtualHeight));
                    _spriteBatch.Begin(samplerState: SamplerState.LinearClamp, effect: _presentationEffect);
                }
                else _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
                _spriteBatch.Draw(_sceneTarget, destination, Color.White);
                _spriteBatch.End();
            }

            if (_playtest?.FrameTarget != null)
            {
                GraphicsDevice.SetRenderTarget(null);
                _playtest.AfterDraw();
                if (_playtest.Options.ShowWindow)
                {
                    GraphicsDevice.Clear(Color.Black);
                    _spriteBatch.Begin(samplerState: SamplerState.LinearClamp);
                    _spriteBatch.Draw(_playtest.FrameTarget, OutputLetterbox().Destination, Color.White);
                    _spriteBatch.End();
                }
            }

            if (ProbeFrames && output == null) ProbeBackBuffer();
            base.Draw(gameTime);
        }

        /// <summary>
        /// --probe-frames (dev): reads the finished back buffer every frame (before Present) and logs frames that are much
        /// darker than the frames around them, to tell "the game drew a black frame" from "the screen showed one".
        /// </summary>
        public static bool ProbeFrames { get; set; }

        /// <summary>--no-vsync: present without waiting for the vertical blank (display glitch comparisons).</summary>
        public static bool NoVsync { get; set; }
        private Color[] _probePixels, _probePrevious;

        private void SaveProbe(string name, Color[] pixels, int w, int h)
        {
            try
            {
                string dir = _playtest?.Options.OutputDirectory ?? System.AppDomain.CurrentDomain.BaseDirectory;
                using var texture = new Texture2D(GraphicsDevice, w, h);
                texture.SetData(pixels);
                using var file = System.IO.File.Create(System.IO.Path.Combine(dir, name));
                texture.SaveAsPng(file, w, h);
            }
            catch (System.Exception ex) { System.Console.WriteLine($"[probe] save failed: {ex.Message}"); }
        }
        private readonly System.Collections.Generic.Queue<float> _probeRecent = new System.Collections.Generic.Queue<float>();
        private int _probeFrames, _probeDips;
        private float _probeMin = float.MaxValue;

        private void ProbeBackBuffer()
        {
            var pp = GraphicsDevice.PresentationParameters;
            int w = pp.BackBufferWidth, h = pp.BackBufferHeight;
            if (_probePixels == null || _probePixels.Length != w * h) _probePixels = new Color[w * h];
            try { GraphicsDevice.GetBackBufferData(_probePixels); }
            catch (System.Exception ex) { System.Console.WriteLine($"[probe] back buffer read failed: {ex.Message}"); ProbeFrames = false; return; }
            long sum = 0;
            int n = 0;
            for (int i = 0; i < _probePixels.Length; i += 61) { var c = _probePixels[i]; sum += c.R * 3 + c.G * 6 + c.B; n++; }
            float luma = sum / (10f * System.Math.Max(1, n));
            _probeFrames++;
            if (luma < _probeMin) _probeMin = luma;
            if (_probeRecent.Count >= 8)
            {
                float avg = 0f;
                foreach (var v in _probeRecent) avg += v;
                avg /= _probeRecent.Count;
                if (avg > 20f && luma < avg * .5f)
                {
                    _probeDips++;
                    System.Console.WriteLine($"[probe] frame {_probeFrames}: luma {luma:0} vs recent {avg:0}");
                    if (_probeDips <= 6)
                    {
                        SaveProbe($"probe-{_probeFrames}-dark.png", _probePixels, w, h);
                        if (_probePrevious != null) SaveProbe($"probe-{_probeFrames}-before.png", _probePrevious, w, h);
                    }
                }
                _probeRecent.Dequeue();
            }
            _probeRecent.Enqueue(luma);
            _probePrevious ??= new Color[_probePixels.Length];
            if (_probePrevious.Length == _probePixels.Length) System.Array.Copy(_probePixels, _probePrevious, _probePixels.Length);
            if (_probeFrames % 600 == 0) System.Console.WriteLine($"[probe] {_probeFrames} frames, {_probeDips} dark dips, min luma {_probeMin:0}");
        }

        /// <summary>Keeps the cursor in the window during live play (see <see cref="CursorConfinement"/>).</summary>
        private void UpdateCursorConfinement()
        {
            bool simulated = _playtest != null || InputDevices.Override != null;
            bool gameplay = !simulated && (CursorGameplayActive?.Invoke(_world) ?? !UIStateUtils.IsGameplayBlocked(_world));
            bool before = _cursor.IsConfined;
            _cursor.Update(new CursorConfinementState(IsActive, _isFullscreen, CursorConfineSetting?.Invoke() ?? true, gameplay, simulated));
            if (before != _cursor.IsConfined) DisplayDiagnostics.Note($"cursor {(_cursor.IsConfined ? "confined" : "released")}");
        }

        /// <summary>
        /// Draw systems must leave the target they found bound (post-process stacks, map bakes...). One that throws
        /// mid-pass or forgets leaves its own target bound: the rest of the frame would vanish into it (black frames).
        /// Logged (dev) and put back every time.
        /// </summary>
        private void CheckRenderTargetAfterSystems(RenderTarget2D expected)
        {
            RenderTarget2D bound = null;
            if (GraphicsDevice.RenderTargetCount > 0) bound = GraphicsDevice.GetRenderTargets()[0].RenderTarget as RenderTarget2D;
            if (bound == expected) return;
            DisplayDiagnostics.NoteRenderTargetLeak(bound == null ? "back buffer" : $"{bound.Width}x{bound.Height} target", expected == null ? "back buffer" : $"{expected.Width}x{expected.Height} target");
            GraphicsDevice.SetRenderTarget(expected);
        }

        private void NoteHitch()
        {
            double ms = _frameClock.IsRunning ? _frameClock.Elapsed.TotalMilliseconds : 0;
            _frameClock.Restart();
            DisplayDiagnostics.NoteFrame(ms, _isFullscreen);
            int gen2 = System.GC.CollectionCount(2);
            if (ms > 100)
                DisplayDiagnostics.Note($"hitch {ms:0} ms between frames (gen2 GCs +{gen2 - _gen2AtLastFrame}{(_restartedSinceDraw ? ", world restart" : "")}, fullscreen {_isFullscreen})");
            _gen2AtLastFrame = gen2;
            _restartedSinceDraw = false;
        }

        protected override void UnloadContent()
        {
            _sceneTarget?.Dispose();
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

        private void EnsureSceneTarget(int width, int height)
        {
            if (_sceneTarget != null && !_sceneTarget.IsDisposed && _sceneTarget.Width == width && _sceneTarget.Height == height) return;
            DisplayDiagnostics.Note($"scene target {(_sceneTarget == null ? "created" : "resized")} {width}x{height} (was {(_sceneTarget == null ? "none" : $"{_sceneTarget.Width}x{_sceneTarget.Height}")})");
            _sceneTarget?.Dispose();
            // Depth so 3D prototypes still work when a resized window routes them through the scene target.
            // PreserveContents: a post-process pass (pixel-UI layer) switches away and back mid-frame; a discard target
            // would come back cleared, losing the scene already drawn into it.
            _sceneTarget = new RenderTarget2D(GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
        }
    }
}
