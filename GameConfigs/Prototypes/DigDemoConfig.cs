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
using ECS_Base.Mechanics.Audio.Systems;
using ECS_Base.Mechanics.Combat.Systems;

namespace ECS_Base.GameConfigs.Prototypes
{
    public class DigDemoConfig : IGameConfig, ECS_Base.Mechanics.Playtest.IPlaytestable
    {
        public string Name => "Dig";

        /// <summary>Autoplay footage bot (tools\playtest.cmd name 30 default dig).</summary>
        public ECS_Base.Mechanics.Playtest.IPlaytestBot CreatePlaytestBot(string name, string scenario) => new ECS_Base.Mechanics.Dig.Playtest.DigPlaytestBot();

        public void Initialize(Game1 game, World world, SystemManager systemManager)
        {
            // Sharp text/HUD at any window size; the shared CameraSystem only supplies the view matrix (DigCameraSystem moves the camera).
            ECS_Base.Mechanics.Rendering.RenderResolution.Enabled = true;
            var cameraSystem = new CameraSystem(new Vector2(Game1.VirtualWidth, Game1.VirtualHeight));
            game.CameraSystem = cameraSystem;
            systemManager.AddSystem(new DigCameraSystem(new Vector2(Game1.VirtualWidth, Game1.VirtualHeight)));

            var statsSystem = new StatsSystem();
            systemManager.AddSystem(statsSystem);
            systemManager.AddSystem(new AudioSystem());
            systemManager.AddSystem(new InvulnerabilitySystem());
            systemManager.AddSystem(new KnockbackSystem());
            systemManager.AddSystem(new DigFeedbackSystem());
            systemManager.AddSystem(new DigTerrainSystem());
            systemManager.AddSystem(new DigResourceBarSystem());
            systemManager.AddSystem(new DigBombSystem());
            systemManager.AddSystem(new ExplosionSystem());
            systemManager.AddSystem(new DigBatSystem(statsSystem));
            systemManager.AddSystem(new DigPlayerSystem(statsSystem));
            systemManager.AddSystem(new DigShopSystem());
            systemManager.AddSystem(new DigHudSystem());
            systemManager.AddSystem(new DigTerrainRenderSystem(game.GraphicsDevice, cameraSystem));
            systemManager.AddSystem(new DamageFlashSystem());

            var cameraEntity = world.CreateEntity();
            world.AddComponent(cameraEntity, new CameraComponent(Vector2.Zero, 0.82f, Vector2.Zero, 4.2f, 2f));
            world.AddComponent(cameraEntity, new FixedCameraZoomComponent()); // Game1's generic wheel zoom off: DigCameraSystem owns it
            world.AddComponent(cameraEntity, new DigCameraComponent(defaultZoom: 4.2f, maxZoom: 6f));

            const int worldWidth = 960;
            const int worldHeight = 520;
            const int surfaceY = 28;
            const int seed = 1337;
            var generated = DigWorldGenerator.Generate(worldWidth, worldHeight, surfaceY, seed);

            var terrainEntity = world.CreateEntity();
            world.AddComponent(terrainEntity, new DigWorldComponent(worldWidth, worldHeight, surfaceY, generated.Cells, generated.WallCells, seed));

            var feedbackEntity = world.CreateEntity();
            world.AddComponent(feedbackEntity, new DigFeedbackStateComponent());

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

            BuildSurfaceOutpost(world, generated.PlayerSpawn.X, surfaceY);
            SpawnDeposit(world, generated.PlayerSpawn.X + 16, surfaceY + 2, isSurface: true, conversionRate: 1f);

            foreach (var relay in generated.RelayDeposits)
                SpawnDeposit(world, relay.X, relay.Y, isSurface: false, conversionRate: 0.8f);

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
                int goldReward = bar.Type == DigResourceBarType.Gold ? 30 : 0;
                int ironReward = bar.Type == DigResourceBarType.Iron ? 24 : 0;
                world.AddComponent(entity, new PositionComponent(bar.Position.X, bar.Position.Y));
                world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, bar.Size.X, bar.Size.Y), ColliderComponent.ColliderType.Static));
                world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(bar.Size.X, bar.Size.Y)));
                world.AddComponent(entity, new DigResourceBarComponent(bar.Type, 4, goldReward, ironReward));
            }

            foreach (var shop in generated.Shops)
            {
                var keeper = world.CreateEntity();
                world.AddComponent(keeper, new PositionComponent(shop.RoomTopLeft.X + 5, shop.RoomTopLeft.Y + 10));
                world.AddComponent(keeper, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, new Color(65, 85, 100), new Vector2(5, 8)));

                SpawnShopItem(world, shop.RoomTopLeft.X + 10, shop.RoomTopLeft.Y + 15, DigShopItemType.DrillMod, 20);
                SpawnShopItem(world, shop.RoomTopLeft.X + 24, shop.RoomTopLeft.Y + 15, DigShopItemType.BombPack, 18);
                SpawnShopItem(world, shop.RoomTopLeft.X + 38, shop.RoomTopLeft.Y + 15, DigShopItemType.ReinforcedSuit, 24);
            }

            var healthBar = world.CreateEntity();
            world.AddComponent(healthBar, new UISegmentedBarComponent(new Vector2(16, 16), player.Id, 5));

            var goldDisplay = world.CreateEntity();
            world.AddComponent(goldDisplay, new UIResourceDisplayComponent(new Rectangle(16, 42, 112, 34), UIIconType.Coin, "Gold", "0", new Color(232, 190, 82)));

            var ironDisplay = world.CreateEntity();
            world.AddComponent(ironDisplay, new UIResourceDisplayComponent(new Rectangle(16, 82, 112, 34), UIIconType.Iron, "Iron", "0", new Color(176, 136, 112)));

            var debtDisplay = world.CreateEntity();
            world.AddComponent(debtDisplay, new UIResourceDisplayComponent(new Rectangle(1000, 16, 240, 42), UIIconType.Debt, "Debt", "0/300", new Color(128, 210, 184)));

            var toolPalette = world.CreateEntity();
            world.AddComponent(toolPalette, new UIToolPaletteComponent(
                new Rectangle(16, 628, 188, 52),
                new[] { UIIconType.Pickaxe, UIIconType.Drill, UIIconType.Grapple, UIIconType.Bomb },
                new[] { "Pickaxe", "Drill", "Grapple", "Bomb" },
                0,
                "Q",
                "E"));

            var prompt = world.CreateEntity();
            world.AddComponent(prompt, new UIContextPromptComponent(new Rectangle(430, 628, 420, 44)));

            var shopMenu = world.CreateEntity();
            world.AddComponent(shopMenu, new UISelectionMenuComponent(new Rectangle(320, 188, 640, 220), "Shop") { HorizontalLayout = true });

            var inventoryMenu = world.CreateEntity();
            world.AddComponent(inventoryMenu, new UISelectionMenuComponent(new Rectangle(884, 404, 356, 224), "Inventory") { ShowControls = false });

            var modalState = world.CreateEntity();
            world.AddComponent(modalState, new UIModalStateComponent("Shop", false, true));

            AddHudText(world, "Gold: 0", new Vector2(16, 36), DigHudLabelKind.Gold);
            AddHudText(world, "Iron: 0", new Vector2(16, 54), DigHudLabelKind.Iron);
            AddHudText(world, "Depth: 0", new Vector2(16, 72), DigHudLabelKind.Depth);
            AddHudText(world, "Tool: Pickaxe", new Vector2(16, 90), DigHudLabelKind.Tool);
            AddHudText(world, "Debt: 0/300", new Vector2(16, 108), DigHudLabelKind.Debt);
            AddHudText(world, string.Empty, new Vector2(16, 128), DigHudLabelKind.Context);
            AddHudText(world, string.Empty, new Vector2(16, 148), DigHudLabelKind.Inventory);
            AddHudText(world, string.Empty, new Vector2(16, 232), DigHudLabelKind.Help);
        }

        private static void AddHudText(World world, string value, Vector2 position, DigHudLabelKind kind)
        {
            var entity = world.CreateEntity();
            var text = new UITextComponent(null, value, position) { Scale = kind == DigHudLabelKind.Inventory ? 0.8f : 1f };
            world.AddComponent(entity, text);
            world.AddComponent(entity, new DigHudLabelComponent(kind));
        }

        private static void SpawnShopItem(World world, float x, float y, DigShopItemType type, int cost)
        {
            SpawnRectangle(world, x - 2, y + 4, 8, 2, new Color(78, 70, 58));
            SpawnRectangle(world, x - 1, y + 2, 6, 2, new Color(108, 96, 82));

            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, 4, 5), ColliderComponent.ColliderType.Static));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, GetShopItemColor(type), new Vector2(4, 5)));
            world.AddComponent(entity, new DigShopItemComponent(type, cost));
        }

        private static void SpawnDeposit(World world, float x, float y, bool isSurface, float conversionRate)
        {
            SpawnRectangle(world, x - 2, y + 8, 10, 3, isSurface ? new Color(46, 56, 66) : new Color(38, 44, 52));
            SpawnRectangle(world, x + 2, y - 10, 2, 18, new Color(120, 255, 210, 80));
            SpawnRectangle(world, x + 1, y - 2, 4, 4, new Color(200, 255, 235, 180));

            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ColliderComponent(new Rectangle(0, 0, 6, 10), ColliderComponent.ColliderType.Static));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, isSurface ? new Color(90, 220, 170) : new Color(110, 205, 255), new Vector2(6, 10)));
            world.AddComponent(entity, new DigDepositPointComponent(isSurface, conversionRate));
        }

        private static void BuildSurfaceOutpost(World world, float spawnX, float surfaceY)
        {
            float left = spawnX - 30;
            SpawnRectangle(world, left, surfaceY - 10, 64, 3, new Color(68, 74, 86));
            SpawnRectangle(world, left + 3, surfaceY - 18, 4, 8, new Color(74, 82, 96));
            SpawnRectangle(world, left + 56, surfaceY - 18, 4, 8, new Color(74, 82, 96));
            SpawnRectangle(world, left + 10, surfaceY - 16, 18, 6, new Color(92, 36, 36));
            SpawnRectangle(world, left + 34, surfaceY - 16, 18, 6, new Color(52, 58, 68));
        }

        private static void SpawnRectangle(World world, float x, float y, int width, int height, Color color)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(x, y));
            world.AddComponent(entity, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, color, new Vector2(width, height)));
        }

        private static Color GetShopItemColor(DigShopItemType type)
        {
            return type switch
            {
                DigShopItemType.DrillMod => new Color(100, 180, 255),
                DigShopItemType.BombPack => new Color(255, 140, 80),
                DigShopItemType.ReinforcedSuit => new Color(160, 220, 120),
                _ => Color.White
            };
        }
    }
}
