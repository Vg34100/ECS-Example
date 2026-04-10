using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.GameConfigs
{
    public class DigDemoConfig : IGameConfig
    {
        public string Name => "Dig";

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            var cameraSystem = new CameraSystem(new Vector2(
                game.GraphicsDeviceManager.PreferredBackBufferWidth,
                game.GraphicsDeviceManager.PreferredBackBufferHeight));
            systemManager.AddSystem(cameraSystem);
            game.CameraSystem = cameraSystem;

            systemManager.AddSystem(new DigTerrainSystem());
            systemManager.AddSystem(new DigBatSystem());
            systemManager.AddSystem(new DigPlayerSystem());
            systemManager.AddSystem(new DigHudSystem());
            systemManager.AddSystem(new DigTerrainRenderSystem(game.GraphicsDevice, cameraSystem));

            var cameraEntity = world.CreateEntity();
            world.AddComponent(cameraEntity, new CameraComponent(
                initialPosition: Vector2.Zero,
                lagFactor: 0.82f,
                offset: Vector2.Zero,
                zoom: 4.2f,
                dampeningThreshold: 2f));

            const int worldWidth = 520;
            const int worldHeight = 300;
            const int surfaceY = 22;
            const int seed = 1337;
            var generated = DigWorldGenerator.Generate(worldWidth, worldHeight, surfaceY, seed);

            var terrainEntity = world.CreateEntity();
            world.AddComponent(terrainEntity, new DigWorldComponent(worldWidth, worldHeight, surfaceY, generated.Cells, seed));

            var player = world.CreateEntity();
            world.AddComponent(player, new PositionComponent(generated.PlayerSpawn.X, generated.PlayerSpawn.Y));
            world.AddComponent(player, new VelocityComponent(0f, 0f));
            world.AddComponent(player, new ColliderComponent(new Rectangle(0, 0, 6, 10), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(player, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(208, 226, 245), new Vector2(6, 10)));
            world.AddComponent(player, new CameraTargetComponent(true));
            world.AddComponent(player, new DigPlayerComponent(generated.PlayerSpawn));

            foreach (var batSpawn in generated.BatSpawns)
            {
                var bat = world.CreateEntity();
                world.AddComponent(bat, new PositionComponent(batSpawn.X, batSpawn.Y));
                world.AddComponent(bat, new VelocityComponent(0f, 0f));
                world.AddComponent(bat, new ColliderComponent(new Rectangle(0, 0, 6, 4), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(bat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(110, 70, 150), new Vector2(6, 4)));
                world.AddComponent(bat, new DigBatComponent(batSpawn));
            }

            var goldText = world.CreateEntity();
            world.AddComponent(goldText, new UITextComponent(null, "Gold: 0", new Vector2(16, 16)));
            world.AddComponent(goldText, new DigHudLabelComponent(DigHudLabelKind.Gold));

            var depthText = world.CreateEntity();
            world.AddComponent(depthText, new UITextComponent(null, "Depth: 0", new Vector2(16, 36)));
            world.AddComponent(depthText, new DigHudLabelComponent(DigHudLabelKind.Depth));

            var helpText = world.CreateEntity();
            world.AddComponent(helpText, new UITextComponent(null, "", new Vector2(16, 56)));
            world.AddComponent(helpText, new DigHudLabelComponent(DigHudLabelKind.Help));
        }
    }
}
