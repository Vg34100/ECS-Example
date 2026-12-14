using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Collision.Systems;
using ECS_Base.Mechanics.Input.Systems;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Movement.Systems;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Platformer.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.PlayerController.Systems;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Particles.Systems;
using ECS_Base.Mechanics.Interactive.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Dialogue.Systems;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.Hike.Presentation;

namespace ECS_Base.GameConfigs.Prototypes
{
    /// <summary>
    /// Vector Hike Prototype & Master 25-Feature Test Platformer Engine.
    /// Standalone Main Menu scene that loads the 10-Sector test mountain world on demand.
    /// </summary>
    public class HikeConfig : IGameConfig, ECS_Base.Mechanics.Playtest.IPlaytestable
    {
        public string Name => "Vector Hike";

        /// <summary>Footage bot for autoplay (tools\\playtest.cmd); every bot name plays the same scripted tour.</summary>
        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario) => new ECS_Base.Mechanics.Hike.Playtest.HikePlaytestBot();
        private static bool _worldInitialized = false;

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            _worldInitialized = false;
            HikeGameState.CurrentMode = HikeGameMode.MainMenu;

            var physicsSystem = new PlatformerPhysicsSystem();

            var cameraSystem = new CameraSystem(new Vector2(
                game.GraphicsDeviceManager.PreferredBackBufferWidth,
                game.GraphicsDeviceManager.PreferredBackBufferHeight
            ));
            systemManager.AddSystem(cameraSystem);
            game.CameraSystem = cameraSystem;

            // Decoupled Movement & Traversal Systems pipeline
            systemManager.AddSystem(new InputSystem());
            systemManager.AddSystem(new PlayerControllerSystem());
            systemManager.AddSystem(physicsSystem);
            systemManager.AddSystem(new GlidingSystem());
            systemManager.AddSystem(new WallClimbSystem());
            systemManager.AddSystem(new AirDashSystem());
            systemManager.AddSystem(new GroundPoundSystem());
            systemManager.AddSystem(new SlopeSurfingSystem());
            systemManager.AddSystem(new TetherSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new WindZoneSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new GravityZoneSystem());
            systemManager.AddSystem(new CampfireSystem());
            systemManager.AddSystem(new FeatherPickupSystem());

            // Interactive Environment ECS Systems
            systemManager.AddSystem(new CrumblingPlatformSystem());
            systemManager.AddSystem(new ConveyorBeltSystem());
            systemManager.AddSystem(new PhasePlatformSystem());
            systemManager.AddSystem(new SeesawPulleySystem());
            systemManager.AddSystem(new PushableBlockSystem());
            systemManager.AddSystem(new WeightSwitchSystem());
            systemManager.AddSystem(new WaterOrbSystem());
            systemManager.AddSystem(new StalactiteSystem());
            systemManager.AddSystem(new BreakableWallSystem());

            systemManager.AddSystem(new MovementSystem());
            systemManager.AddSystem(new AvatarRotationSystem());
            systemManager.AddSystem(new StaminaSystem());
            systemManager.AddSystem(new DialogueSystem());
            systemManager.AddSystem(new SonarPulseSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new HikeParticleSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new CameraShakeSystem());

            var collisionSystem = new CollisionSystem();
            systemManager.AddSystem(collisionSystem);
            game.CollisionSystem = collisionSystem;

            systemManager.AddSystem(new ParallaxBackgroundSystem(game.GraphicsDevice, cameraSystem));

            // Camera entity
            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(
                initialPosition: new Vector2(400, 500),
                lagFactor: 0.12f,
                offset: Vector2.Zero,
                zoom: 1.15f,
                dampeningThreshold: 2f
            ));
            world.AddComponent(camera, new CameraShakeComponent(maxOffset: 16f, decayRate: 2.5f));
            // Hike's dynamic zoom (wide on fast launches / the summit, close in the crystal cavern): opt-in per camera.
            world.AddComponent(camera, CameraAutoZoomComponent.Hike);

            // Register UI & Presentation Systems
            SpriteFont font = null;
            try { font = game.Content.Load<SpriteFont>("Default"); } catch { }

            systemManager.AddSystem(new HikePresentationSystem(game.GraphicsDevice, font, cameraSystem));
            systemManager.AddSystem(new DialoguePresentationSystem(game.GraphicsDevice, font));
            systemManager.AddSystem(new SummitVictorySystem(game.GraphicsDevice, font));
        }

        public static void LoadTestGymWorld(World world)
        {
            if (_worldInitialized) return;
            _worldInitialized = true;

            // Player (Vector Hiker Avatar with Air Jumps Enabled!)
            var player = world.CreateEntity();
            world.AddComponent(player, new PositionComponent(40, 620));
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            world.AddComponent(player, new InputComponent());
            world.AddComponent(player, new PlayerComponent(moveSpeed: 240f, jumpForce: 520f));
            world.AddComponent(player, new CameraTargetComponent(true));

            var phys = new PlatformerPhysicsComponent(340f, 1100f);
            phys.MaxAirJumps = 2;
            phys.AirJumpsRemaining = 2;
            world.AddComponent(player, phys);

            world.AddComponent(player, new GroundedComponent(false));
            world.AddComponent(player, new ColliderComponent(new Rectangle(0, 0, 24, 32), ColliderComponent.ColliderType.Dynamic));

            // Reusable Capabilities
            world.AddComponent(player, new GlidingComponent(maxFallSpeed: 70f, airSteerForce: 460f));
            world.AddComponent(player, new WallClimbComponent(climbSpeed: 115f, staminaCostPerSecond: 0.85f));
            world.AddComponent(player, new AirDashComponent(dashSpeed: 540f, dashDuration: 0.18f));
            world.AddComponent(player, new GroundPoundComponent(slamSpeed: 600f, impactRadius: 85f));
            world.AddComponent(player, new SlopeSurfingComponent(surfSpeedBoost: 1.6f));
            world.AddComponent(player, new AvatarRotationComponent(rotationSpeed: 12f));
            world.AddComponent(player, new StaminaComponent(segmentCount: 2, staminaPerSegment: 1.5f, rechargeRate: 4.0f));

            // Generate 10-Sector Mountain World
            HikeGeneratorSystem.GenerateVectorMountain(world);
        }
    }
}
