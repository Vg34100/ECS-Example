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
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.Rendering.Systems;
using ECS_Base.Mechanics.Movement.Systems;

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

            var statsSystem = new StatsSystem();
            systemManager.AddSystem(statsSystem);
            systemManager.AddSystem(new InvulnerabilitySystem());
            systemManager.AddSystem(new KnockbackSystem());
            systemManager.AddSystem(new DigTerrainSystem());
            systemManager.AddSystem(new DigBombSystem());
            systemManager.AddSystem(new DigBatSystem(statsSystem));
            systemManager.AddSystem(new DigPlayerSystem(statsSystem));
            systemManager.AddSystem(new DigShopSystem());
            systemManager.AddSystem(new DigHudSystem());
            systemManager.AddSystem(new DigTerrainRenderSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new DamageFlashSystem());

            var cameraEntity = world.CreateEntity();
            world.AddComponent(cameraEntity, new CameraComponent(
                initialPosition: Vector2.Zero,
                lagFactor: 0.82f,
                offset: Vector2.Zero,
                zoom: 4.2f,
                dampeningThreshold: 2f));

            const int worldWidth = 960;
            const int worldHeight = 520;
            const int surfaceY = 28;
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
            world.AddComponent(player, new StatsComponent(maxHealth: 5f, attack: 1f, defense: 0f, speed: 1f));
            world.AddComponent(player, new DamageFlashOnHitComponent(Color.White, 0.15f));
            world.AddComponent(player, new InvulnerabilityOnHitComponent(0.7f));
            world.AddComponent(player, new DigAimVisualComponent());

            foreach (var batSpawn in generated.BatSpawns)
            {
                var bat = world.CreateEntity();
                world.AddComponent(bat, new PositionComponent(batSpawn.X, batSpawn.Y));
                world.AddComponent(bat, new VelocityComponent(0f, 0f));
                world.AddComponent(bat, new ColliderComponent(new Rectangle(0, 0, 6, 4), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(bat, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(110, 70, 150), new Vector2(6, 4)));
                world.AddComponent(bat, new DigBatComponent(batSpawn));
            }

            foreach (var bar in generated.ResourceBars)
            {
                var entity = world.CreateEntity();
                Color color = bar.Type == DigResourceBarType.Gold ? new Color(255, 200, 70) : new Color(170, 120, 95);
                int goldReward = bar.Type == DigResourceBarType.Gold ? 18 : 0;
                int ironReward = bar.Type == DigResourceBarType.Iron ? 14 : 0;
                world.AddComponent(entity, new PositionComponent(bar.Position.X, bar.Position.Y));
                world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, bar.Size.X, bar.Size.Y), ColliderComponent.ColliderType.Static));
                world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(bar.Size.X, bar.Size.Y)));
                world.AddComponent(entity, new DigResourceBarComponent(bar.Type, hitPoints: 3, goldReward, ironReward));
            }

            foreach (var shop in generated.Shops)
            {
                var keeper = world.CreateEntity();
                world.AddComponent(keeper, new PositionComponent(shop.RoomTopLeft.X + 4, shop.RoomTopLeft.Y + 5));
                world.AddComponent(keeper, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(65, 85, 100), new Vector2(5, 8)));

                SpawnShopItem(world, shop.RoomTopLeft.X + 7, shop.RoomTopLeft.Y + 8, DigShopItemType.DrillMod, 20);
                SpawnShopItem(world, shop.RoomTopLeft.X + 16, shop.RoomTopLeft.Y + 8, DigShopItemType.BombPack, 18);
                SpawnShopItem(world, shop.RoomTopLeft.X + 25, shop.RoomTopLeft.Y + 8, DigShopItemType.ReinforcedSuit, 24);
            }

            var healthBar = world.CreateEntity();
            world.AddComponent(healthBar, new UISegmentedBarComponent(new Vector2(16, 16), player.Id, 5));

            var goldText = world.CreateEntity();
            world.AddComponent(goldText, new UITextComponent(null, "Gold: 0", new Vector2(16, 36)));
            world.AddComponent(goldText, new DigHudLabelComponent(DigHudLabelKind.Gold));

            var ironText = world.CreateEntity();
            world.AddComponent(ironText, new UITextComponent(null, "Iron: 0", new Vector2(16, 54)));
            world.AddComponent(ironText, new DigHudLabelComponent(DigHudLabelKind.Iron));

            var depthText = world.CreateEntity();
            world.AddComponent(depthText, new UITextComponent(null, "Depth: 0", new Vector2(16, 72)));
            world.AddComponent(depthText, new DigHudLabelComponent(DigHudLabelKind.Depth));

            var toolText = world.CreateEntity();
            world.AddComponent(toolText, new UITextComponent(null, "Tool: Pickaxe", new Vector2(16, 90)));
            world.AddComponent(toolText, new DigHudLabelComponent(DigHudLabelKind.Tool));

            var helpText = world.CreateEntity();
            world.AddComponent(helpText, new UITextComponent(null, string.Empty, new Vector2(16, 110)));
            world.AddComponent(helpText, new DigHudLabelComponent(DigHudLabelKind.Help));
        }

        private static void SpawnShopItem(World world, float x, float y, DigShopItemType type, int cost)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, 3, 4), ColliderComponent.ColliderType.Static));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, Color.White, new Vector2(3, 4)));
            world.AddComponent(entity, new DigShopItemComponent(type, cost));
        }
    }
}
