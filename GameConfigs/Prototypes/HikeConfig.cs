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
    /// Vector Hike Prototype: A 2D cozy adventure platformer inspired by A Short Hike.
    /// Features vertical mountain exploration, wall-climbing, gliding, air-dashing, slope-surfing, vector slingshots, sonar echo pulse, gravity caves, campfires, summit victory, CRT vector shader, parallax silhouettes, particles, and dialogue.
    /// </summary>
    public class HikeConfig : IGameConfig
    {
        public string Name => "Vector Hike";

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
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
            systemManager.AddSystem(new SlopeSurfingSystem());
            systemManager.AddSystem(new TetherSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new WindZoneSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new GravityZoneSystem());
            systemManager.AddSystem(new CampfireSystem());
            systemManager.AddSystem(new FeatherPickupSystem());
            systemManager.AddSystem(new MovementSystem());
            systemManager.AddSystem(new AvatarRotationSystem());
            systemManager.AddSystem(new StaminaSystem());
            systemManager.AddSystem(new DialogueSystem());
            systemManager.AddSystem(new SonarPulseSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new HikeParticleSystem(game.GraphicsDevice, cameraSystem));

            var collisionSystem = new CollisionSystem();
            systemManager.AddSystem(collisionSystem);
            game.CollisionSystem = collisionSystem;

            systemManager.AddSystem(new ParallaxBackgroundSystem(game.GraphicsDevice, cameraSystem));

            // Presentation CRT Shader Filter Entity
            var filter = world.CreateEntity();
            world.AddComponent(filter, new PresentationFilterComponent
            {
                VignetteStrength = 0.55f,
                ChromaticOffset = 0.0018f,
                Curvature = 0.025f
            });

            // Camera entity (tracks player smoothly with wide viewport)
            var camera = world.CreateEntity();
            world.AddComponent(camera, new CameraComponent(
                initialPosition: new Vector2(400, 500),
                lagFactor: 0.12f,
                offset: Vector2.Zero,
                zoom: 1.15f,
                dampeningThreshold: 2f
            ));

            // Player (Vector Hiker Avatar)
            var player = world.CreateEntity();
            world.AddComponent(player, new PositionComponent(40, 620));
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            world.AddComponent(player, new InputComponent());
            world.AddComponent(player, new PlayerComponent(moveSpeed: 240f, jumpForce: 520f));
            world.AddComponent(player, new CameraTargetComponent(true));
            world.AddComponent(player, new PlatformerPhysicsComponent(340f, 1100f));
            world.AddComponent(player, new GroundedComponent(false));
            world.AddComponent(player, new ColliderComponent(new Rectangle(0, 0, 24, 32), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(player, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(75, 175, 255), new Vector2(24, 32)));

            // Reusable Capabilities
            world.AddComponent(player, new GlidingComponent(maxFallSpeed: 70f, airSteerForce: 460f));
            world.AddComponent(player, new WallClimbComponent(climbSpeed: 115f, staminaCostPerSecond: 0.85f));
            world.AddComponent(player, new AirDashComponent(dashSpeed: 540f, dashDuration: 0.18f));
            world.AddComponent(player, new SlopeSurfingComponent(surfSpeedBoost: 1.6f));
            world.AddComponent(player, new AvatarRotationComponent(rotationSpeed: 12f));
            world.AddComponent(player, new StaminaComponent(segmentCount: 2, staminaPerSegment: 1.5f, rechargeRate: 4.0f));

            // Generate Mountain Environment (Vector shapes, updrafts, tether nodes, gravity caves, campfires, feathers, NPCs)
            HikeGeneratorSystem.GenerateVectorMountain(world);

            // Register UI & Presentation Systems
            SpriteFont font = null;
            try { font = game.Content.Load<SpriteFont>("Default"); } catch { }

            systemManager.AddSystem(new HikePresentationSystem(game.GraphicsDevice, font, cameraSystem));
            systemManager.AddSystem(new DialoguePresentationSystem(game.GraphicsDevice, font));
            systemManager.AddSystem(new SummitVictorySystem(game.GraphicsDevice, font));
        }
    }
}
