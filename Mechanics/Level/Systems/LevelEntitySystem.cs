using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Gravity.Components;
using ECS_Base.Mechanics.Level.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Animation.Components;
using ECS_Base.LevelData;
using ECS_Base.Mechanics.TopDown.Legacy;
using Microsoft.Xna.Framework;
using System.Collections.Generic;
using System;
using System.Linq;

namespace ECS_Base.Mechanics.Level.Systems
{
    public class LevelEntitySystem
    {
        private HashSet<string> _spawnedLevels = new HashSet<string>();

        public void Update(World world)
        {
            // Create a copy of the entities list to avoid modification during enumeration
            var entities = world.GetEntities().ToList();

            foreach (var entity in entities)
            {
                if (world.TryGetComponent<LevelComponent>(entity, out var levelComponent) &&
                    levelComponent.IsActive)
                {
                    var level = levelComponent.LevelData;

                    // Only spawn entities once per level
                    if (!_spawnedLevels.Contains(level.Identifier))
                    {
                        if (TryGetSpawnMode(world, out var mode))
                        {
                            SpawnLevelEntities(world, level, mode);
                        }
                        else
                        {
                            SpawnLegacyPlatformerEntities(world, level);
                        }
                        _spawnedLevels.Add(level.Identifier);
                    }
                }
            }
        }

        private bool TryGetSpawnMode(World world, out LevelSpawnMode mode)
        {
            foreach (var entity in world.Query<LevelSpawnConfigComponent>())
            {
                var config = world.GetComponent<LevelSpawnConfigComponent>(entity);
                mode = config.Mode;
                return true;
            }

            mode = LevelSpawnMode.Platformer;
            return false;
        }

        private void SpawnLegacyPlatformerEntities(World world, LevelData.Level level)
        {
            Console.WriteLine($"Spawning entities for level: {level.Identifier}");

            foreach (var playerData in level.Players)
            {
                float worldX = level.X + playerData.X;
                float worldY = level.Y + playerData.Y;

                var playerEntity = world.CreateEntity();
                world.AddComponent(playerEntity, new PositionComponent(worldX, worldY));
                world.AddComponent(playerEntity, new VelocityComponent());
                world.AddComponent(playerEntity, new PlayerComponent(moveSpeed: 100f, jumpForce: 250f));
                world.AddComponent(playerEntity, new InputComponent());
                world.AddComponent(playerEntity, new GravityComponent(gravityScale: 1.0f));
                world.AddComponent(playerEntity, new ColliderComponent(
                    new Rectangle(0, 0, playerData.Width, playerData.Height),
                    ColliderComponent.ColliderType.Dynamic
                ));
                world.AddComponent(playerEntity, new GroundedComponent(false));
                world.AddComponent(playerEntity, new ShapeComponent(
                    ShapeComponent.ShapeType.Rectangle,
                    Color.Blue,
                    new Vector2(playerData.Width, playerData.Height)
                ));
                world.AddComponent(playerEntity, new CameraTargetComponent { IsActive = true });

                world.AddComponent(playerEntity, new CoyoteTimeComponent(timeWindow: 0.15f));
                world.AddComponent(playerEntity, new JumpBufferComponent(bufferWindow: 0.15f));
                world.AddComponent(playerEntity, new VariableJumpComponent(
                    minJumpTime: 0.1f,
                    maxJumpTime: 0.4f,
                    jumpCutMultiplier: 0.5f
                ));
                world.AddComponent(playerEntity, new AirControlComponent(
                    airControlFactor: 0.8f,
                    airAcceleration: 0.5f
                ));

                Console.WriteLine($"Spawned player at world position: ({worldX}, {worldY})");
            }

            foreach (var enemyData in level.Enemies)
            {
                float worldX = level.X + enemyData.X;
                float worldY = level.Y + enemyData.Y;

                var enemyEntity = world.CreateEntity();
                world.AddComponent(enemyEntity, new PositionComponent(worldX, worldY));
                world.AddComponent(enemyEntity, new ShapeComponent(
                    ShapeComponent.ShapeType.Rectangle,
                    Color.Red,
                    new Vector2(enemyData.Width, enemyData.Height)
                ));

                Console.WriteLine($"Spawned enemy at world position: ({worldX}, {worldY})");
            }
        }

        private void SpawnLevelEntities(World world, LevelData.Level level, LevelSpawnMode mode)
        {
            Console.WriteLine($"Spawning entities for level: {level.Identifier}");

            // Spawn player entities
            foreach (var playerData in level.Players)
            {
                // Convert level-relative position to world position
                float worldX = level.X + playerData.X;
                float worldY = level.Y + playerData.Y;

                if (mode == LevelSpawnMode.Topdown)
                {
                    LegacyTopDownSpawns.SpawnTopdownPlayer(world, worldX, worldY);
                }
                else
                {
                    SpawnPlatformerPlayer(world, worldX, worldY, playerData.Width, playerData.Height);
                }

                Console.WriteLine($"Spawned player at world position: ({worldX}, {worldY})");
            }

            // Spawn enemies
            foreach (var enemyData in level.Enemies)
            {
                float worldX = level.X + enemyData.X;
                float worldY = level.Y + enemyData.Y;

                if (mode == LevelSpawnMode.Topdown)
                {
                    LegacyTopDownSpawns.SpawnTopdownEnemy(world, worldX, worldY, enemyData);
                }
                else
                {
                    SpawnPlatformerEnemy(world, worldX, worldY, enemyData.Width, enemyData.Height, enemyData);
                }

                Console.WriteLine($"Spawned enemy at world position: ({worldX}, {worldY})");
            }

            foreach (var pickupData in level.Pickups)
            {
                float worldX = level.X + pickupData.X;
                float worldY = level.Y + pickupData.Y;

                if (mode == LevelSpawnMode.Topdown)
                {
                    LegacyTopDownSpawns.SpawnTopdownPickup(world, new Vector2(worldX, worldY), pickupData);
                }
                else
                {
                    SpawnPlatformerPickup(world, new Vector2(worldX, worldY), pickupData);
                }
            }

            foreach (var hazardData in level.Hazards)
            {
                float worldX = level.X + hazardData.X;
                float worldY = level.Y + hazardData.Y;

                if (mode == LevelSpawnMode.Topdown)
                {
                    LegacyTopDownSpawns.SpawnTopdownHazard(world, new Vector2(worldX, worldY), hazardData);
                }
                else
                {
                    SpawnPlatformerHazard(world, new Vector2(worldX, worldY), hazardData);
                }
            }
        }

        private void SpawnPlatformerPlayer(World world, float worldX, float worldY, int width, int height)
        {
            var playerEntity = world.CreateEntity();
            world.AddComponent(playerEntity, new PositionComponent(worldX, worldY));
            world.AddComponent(playerEntity, new VelocityComponent());
            var physics = new PlatformerPhysicsComponent(320f, 1200f);
            physics.MaxAirJumps = 1;
            world.AddComponent(playerEntity, physics);

            world.AddComponent(playerEntity, new ShapeComponent(
                ShapeComponent.ShapeType.Rectangle,
                Color.Blue,
                new Vector2(12, 20)));

            world.AddComponent(playerEntity, new ColliderComponent(
                new Rectangle(0, 0, 12, 20),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(playerEntity, new GroundedComponent(false));
            world.AddComponent(playerEntity, new CameraTargetComponent { IsActive = true });

            world.AddComponent(playerEntity, new PlatformDemoPlayerComponent());
            world.AddComponent(playerEntity, new PlayerComponent());

            world.AddComponent(playerEntity, new StatsComponent(maxHealth: 3, attack: 10f, defense: 0f, speed: 1f));
            world.AddComponent(playerEntity, new InvulnerabilityOnHitComponent(duration: 1.0f));
            world.AddComponent(playerEntity, new DamageFlashOnHitComponent(flashColor: Color.White, duration: 0.4f));
            world.AddComponent(playerEntity, new RespawnComponent(new Vector2(worldX, worldY), delay: 2.5f));
            world.AddComponent(playerEntity, new CurrencyComponent());

            CreatePlatformerUI(world, playerEntity);
        }

        private void SpawnPlatformerEnemy(World world, float worldX, float worldY, int width, int height, LevelData.LevelEntity data)
        {
            var kind = GetKind(data);
            if (string.Equals(kind, "Goomba", System.StringComparison.OrdinalIgnoreCase))
            {
                SpawnGoomba(world, new Vector2(worldX, worldY), worldX - 80, worldX + 80);
                return;
            }

            var enemyEntity = world.CreateEntity();
            world.AddComponent(enemyEntity, new PositionComponent(worldX, worldY));
            world.AddComponent(enemyEntity, new ShapeComponent(
                ShapeComponent.ShapeType.Rectangle,
                Color.Red,
                new Vector2(width, height)
            ));
        }

        private void SpawnPlatformerPickup(World world, Vector2 position, LevelData.LevelEntity data)
        {
            var kind = GetKind(data);
            if (string.Equals(kind, "Coin", System.StringComparison.OrdinalIgnoreCase))
            {
                SpawnCoin(world, position);
            }
            else if (string.Equals(kind, "Star", System.StringComparison.OrdinalIgnoreCase))
            {
                SpawnStar(world, position);
            }
            else if (string.Equals(kind, "Mushroom", System.StringComparison.OrdinalIgnoreCase))
            {
                SpawnMushroom(world, position);
            }
        }

        private void SpawnPlatformerHazard(World world, Vector2 position, LevelData.LevelEntity data)
        {
            var kind = GetKind(data);
            if (!string.Equals(kind, "Spike", System.StringComparison.OrdinalIgnoreCase))
                return;

            var damage = world.CreateEntity();
            world.AddComponent(damage, new PositionComponent { Value = position });
            world.AddComponent(damage, new ColliderComponent(new Rectangle(0, 0, 16, 16), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(damage, new ContactDamageComponent(damage: 1));
        }

        private string GetKind(LevelData.LevelEntity data)
        {
            if (data.CustomFields != null && data.CustomFields.TryGetValue("Kind", out var value))
            {
                return value?.ToString();
            }
            return null;
        }

        private void SpawnCoin(World world, Vector2 position)
        {
            var coin = world.CreateEntity();
            world.AddComponent(coin, new PositionComponent { Value = position });
            world.AddComponent(coin, new CollectibleComponent(CollectibleType.Coin, amount: 1, scoreValue: 100));
            world.AddComponent(coin, new ColliderComponent(
                new Rectangle(0, 0, 12, 12),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(coin, new WorldIconComponent(UIIconType.Coin, Color.Gold, 2));
            world.AddComponent(coin, new FloatingComponent(position, amplitude: 2.5f, speed: 2.2f));
        }

        private void SpawnStar(World world, Vector2 position)
        {
            var star = world.CreateEntity();
            world.AddComponent(star, new PositionComponent { Value = position });
            world.AddComponent(star, new CollectibleComponent(CollectibleType.Star, amount: 1, scoreValue: 1000));
            world.AddComponent(star, new ColliderComponent(
                new Rectangle(0, 0, 12, 12),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(star, new WorldIconComponent(UIIconType.Star, Color.Yellow, 3));
            world.AddComponent(star, new FloatingComponent(position, amplitude: 3.0f, speed: 1.8f));
        }

        private void SpawnGoomba(World world, Vector2 position, float minX, float maxX)
        {
            var enemy = world.CreateEntity();
            world.AddComponent(enemy, new PositionComponent { Value = position });
            world.AddComponent(enemy, new VelocityComponent());
            world.AddComponent(enemy, new PatrolComponent(minX, maxX, speed: 40f, direction: -1));
            world.AddComponent(enemy, new PlatformerPhysicsComponent(500f, 1200f));
            world.AddComponent(enemy, new GroundedComponent(false));
            world.AddComponent(enemy, new ColliderComponent(
                new Rectangle(0, 0, 14, 14),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(enemy, new ShapeComponent(
                ShapeComponent.ShapeType.Rectangle,
                new Color(155, 80, 30),
                new Vector2(14, 14)
            ));
            world.AddComponent(enemy, new ContactDamageComponent(damage: 1));
            world.AddComponent(enemy, new StatsComponent(maxHealth: 1, attack: 1f, defense: 0f, speed: 1f));
        }

        private void SpawnMushroom(World world, Vector2 position)
        {
            var powerup = world.CreateEntity();
            world.AddComponent(powerup, new PositionComponent { Value = position });
            world.AddComponent(powerup, new ColliderComponent(
                new Rectangle(0, 0, 12, 12),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(powerup, new WorldIconComponent(UIIconType.Mushroom, new Color(220, 40, 40), 3));
            world.AddComponent(powerup, new FloatingComponent(position, amplitude: 2.5f, speed: 2.0f));
            world.AddComponent(powerup, new PowerupComponent(PowerupType.MaxHealthUp, amount: 1f));
        }

        private void CreatePlatformerUI(World world, Entity player)
        {
            var ui = world.CreateEntity();
            world.AddComponent(ui, new UISegmentedBarComponent(
                position: new Vector2(16, 16),
                targetEntityId: player.Id,
                segments: 3
            ));
            if (world.TryGetComponent<UISegmentedBarComponent>(ui, out var bar))
            {
                bar.BaseSegments = 3;
                bar.BonusFillColor = new Color(220, 60, 60);
                world.AddComponent(ui, bar);
            }

            var coinsText = world.CreateEntity();
            world.AddComponent(coinsText, new UITextComponent(null, "0", new Vector2(36, 32)));
            world.AddComponent(coinsText, new UICounterComponent(player.Id, CounterType.Coins, ""));
            world.AddComponent(coinsText, new UIIconComponent(new Vector2(16, 32), UIIconType.Coin, Color.Gold, 2));

            var starsText = world.CreateEntity();
            world.AddComponent(starsText, new UITextComponent(null, "0", new Vector2(40, 50)));
            world.AddComponent(starsText, new UICounterComponent(player.Id, CounterType.Stars, ""));
            world.AddComponent(starsText, new UIIconComponent(new Vector2(16, 48), UIIconType.Star, Color.Yellow, 3));

            var scoreText = world.CreateEntity();
            world.AddComponent(scoreText, new UITextComponent(null, "Score: 0", new Vector2(16, 64)));
            world.AddComponent(scoreText, new UICounterComponent(player.Id, CounterType.Score, "Score: "));
        }

        public void ClearSpawnedLevels()
        {
            _spawnedLevels.Clear();
        }
    }
}
