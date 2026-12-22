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
using Microsoft.Xna.Framework;
using System.Collections.Generic;
using System;
using System.Linq;

namespace ECS_Base.Mechanics.TopDown.Legacy
{
    /// <summary>
    /// The archived LDtk top-down demos' spawn recipes (player, enemies, pickups, hazards, UI), moved out of the
    /// shared LevelEntitySystem. Used only by the Archive configs (legacy-topdown, legacy-topdown-shooter).
    /// </summary>
    public static class LegacyTopDownSpawns
    {
        public static void SpawnTopdownPlayer(World world, float worldX, float worldY)
        {
            var playerEntity = world.CreateEntity();
            world.AddComponent(playerEntity, new PositionComponent(worldX, worldY));
            world.AddComponent(playerEntity, new VelocityComponent());
            world.AddComponent(playerEntity, new TopDownMovementComponent(moveSpeed: 100f));
            world.AddComponent(playerEntity, new InputComponent());
            world.AddComponent(playerEntity, new ColliderComponent(
                new Rectangle(0, 0, 12, 16),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(playerEntity, new ShapeComponent(
                ShapeComponent.ShapeType.Rectangle,
                Color.Blue,
                new Vector2(12, 16)
            ));
            world.AddComponent(playerEntity, new PlayerComponent(moveSpeed: 100f, jumpForce: 0f));
            world.AddComponent(playerEntity, new StatsComponent(maxHealth: 6, attack: 10f, defense: 0f, speed: 1f));
            world.AddComponent(playerEntity, new InvulnerabilityOnHitComponent(duration: 0.8f));
            world.AddComponent(playerEntity, new DamageFlashOnHitComponent(flashColor: Color.White, duration: 0.35f));
            world.AddComponent(playerEntity, new RespawnComponent(new Vector2(worldX, worldY), delay: 2.0f));
            world.AddComponent(playerEntity, new CurrencyComponent());
            world.AddComponent(playerEntity, new AmmoComponent(arrows: 10, bombs: 3));
            world.AddComponent(playerEntity, new MeleeWeaponComponent(damage: 2f, range: 36f, attackSpeed: 0.4f));
            world.AddComponent(playerEntity, new ShieldComponent(damageMultiplier: 0f));
            world.AddComponent(playerEntity, new CameraTargetComponent { IsActive = true });

            CreateTopdownUIAndIndicators(world, playerEntity);
        }

        public static void SpawnTopdownEnemy(World world, float worldX, float worldY, LevelData.LevelEntity data)
        {
            var enemyEntity = world.CreateEntity();
            world.AddComponent(enemyEntity, new PositionComponent(worldX, worldY));
            world.AddComponent(enemyEntity, new VelocityComponent());
            world.AddComponent(enemyEntity, new ColliderComponent(
                new Rectangle(0, 0, 12, 12),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(enemyEntity, new ShapeComponent(
                ShapeComponent.ShapeType.Rectangle,
                Color.Red,
                new Vector2(12, 12)
            ));
            var kind = GetKind(data);
            bool canShoot = string.Equals(kind, "Shooter", System.StringComparison.OrdinalIgnoreCase);
            bool isSlime = string.Equals(kind, "Chaser", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, "Slime", System.StringComparison.OrdinalIgnoreCase);
            world.AddComponent(enemyEntity, new EnemyComponent(
                chaseRange: 300f,
                stopDistance: isSlime ? 12f : 28f,
                chaseSpeed: isSlime ? 28f : 60f,
                separationRadius: isSlime ? 0f : 20f,
                canShoot: canShoot
            ));
            world.AddComponent(enemyEntity, new StatsComponent(maxHealth: 2, attack: 1f, defense: 0f, speed: 1f));
            world.AddComponent(enemyEntity, new DamageFlashOnHitComponent(flashColor: Color.White, duration: 0.25f));
            world.AddComponent(enemyEntity, new ContactDamageComponent(damage: 1f));
            if (!canShoot && isSlime)
            {
                world.AddComponent(enemyEntity, new TopdownSlimeVisualComponent());
                world.AddComponent(enemyEntity, new SlimeMovementComponent(hopDuration: 0.20f, pauseDuration: 0.35f, lungeSpeedMultiplier: 3.0f));
                world.AddComponent(enemyEntity, new DeathDespawnComponent(0.3f));
            }
        }

        public static void SpawnTopdownPickup(World world, Vector2 position, LevelData.LevelEntity data)
        {
            var kind = GetKind(data);
            if (string.Equals(kind, "Rupee", System.StringComparison.OrdinalIgnoreCase))
            {
                var rupee = world.CreateEntity();
                world.AddComponent(rupee, new PositionComponent { Value = position });
                world.AddComponent(rupee, new CollectibleComponent(CollectibleType.Rupee, amount: 1, scoreValue: 10));
                world.AddComponent(rupee, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(rupee, new WorldIconComponent(UIIconType.Rupee, Color.LawnGreen, 2));
                world.AddComponent(rupee, new FloatingComponent(position, amplitude: 2.0f, speed: 1.8f));
            }
            else if (string.Equals(kind, "Heart", System.StringComparison.OrdinalIgnoreCase))
            {
                var heart = world.CreateEntity();
                world.AddComponent(heart, new PositionComponent { Value = position });
                world.AddComponent(heart, new PowerupComponent(PowerupType.Heal, amount: 1f));
                world.AddComponent(heart, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(heart, new WorldIconComponent(UIIconType.Star, Color.Pink, 2));
                world.AddComponent(heart, new FloatingComponent(position, amplitude: 2.0f, speed: 1.6f));
            }
            else if (string.Equals(kind, "Arrow", System.StringComparison.OrdinalIgnoreCase))
            {
                var arrow = world.CreateEntity();
                world.AddComponent(arrow, new PositionComponent { Value = position });
                world.AddComponent(arrow, new CollectibleComponent(CollectibleType.Arrow, amount: 5, scoreValue: 0));
                world.AddComponent(arrow, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(arrow, new WorldIconComponent(UIIconType.Arrow, Color.White, 2));
                world.AddComponent(arrow, new FloatingComponent(position, amplitude: 2.0f, speed: 1.6f));
            }
            else if (string.Equals(kind, "Bomb", System.StringComparison.OrdinalIgnoreCase))
            {
                var bomb = world.CreateEntity();
                world.AddComponent(bomb, new PositionComponent { Value = position });
                world.AddComponent(bomb, new CollectibleComponent(CollectibleType.Bomb, amount: 1, scoreValue: 0));
                world.AddComponent(bomb, new ColliderComponent(new Rectangle(0, 0, 12, 12), ColliderComponent.ColliderType.Dynamic));
                world.AddComponent(bomb, new WorldIconComponent(UIIconType.Bomb, Color.DarkGray, 2));
                world.AddComponent(bomb, new FloatingComponent(position, amplitude: 2.0f, speed: 1.6f));
            }
        }

        public static void SpawnTopdownHazard(World world, Vector2 position, LevelData.LevelEntity data)
        {
            // no-op for now
        }

        public static void CreateTopdownUIAndIndicators(World world, Entity player)
        {
            var ui = world.CreateEntity();
            world.AddComponent(ui, new UIHeartsComponent(
                position: new Vector2(48, 16),
                targetEntityId: player.Id,
                unitsPerHeart: 2,
                heartSize: 16,
                heartSpacing: 4
            ));

            var rupeesText = world.CreateEntity();
            world.AddComponent(rupeesText, new UITextComponent(null, "Rupees: 0", new Vector2(16, 36)));
            world.AddComponent(rupeesText, new UICounterComponent(player.Id, CounterType.Rupees, "Rupees: "));
            world.AddComponent(rupeesText, new UIIconComponent(new Vector2(16, 36), UIIconType.Rupee, Color.LawnGreen, 2));

            var arrowsText = world.CreateEntity();
            world.AddComponent(arrowsText, new UITextComponent(null, "0", new Vector2(36, 56)));
            world.AddComponent(arrowsText, new UICounterComponent(player.Id, CounterType.Arrows, ""));
            world.AddComponent(arrowsText, new UIIconComponent(new Vector2(16, 56), UIIconType.Arrow, Color.White, 2));

            var bombsText = world.CreateEntity();
            world.AddComponent(bombsText, new UITextComponent(null, "0", new Vector2(36, 72)));
            world.AddComponent(bombsText, new UICounterComponent(player.Id, CounterType.Bombs, ""));
            world.AddComponent(bombsText, new UIIconComponent(new Vector2(16, 72), UIIconType.Bomb, Color.Black, 2));

            var swordIcon = world.CreateEntity();
            world.AddComponent(swordIcon, new UIIconComponent(new Vector2(200, 16), UIIconType.Star, Color.White, 2));
            world.AddComponent(swordIcon, new UIActionIndicatorComponent(player.Id, ActionType.Sword, Color.White, new Color(80, 80, 80)));

            var shieldIcon = world.CreateEntity();
            world.AddComponent(shieldIcon, new UIIconComponent(new Vector2(220, 16), UIIconType.Star, Color.White, 2));
            world.AddComponent(shieldIcon, new UIActionIndicatorComponent(player.Id, ActionType.Shield, Color.Cyan, new Color(80, 80, 80)));

            var bowIcon = world.CreateEntity();
            world.AddComponent(bowIcon, new UIIconComponent(new Vector2(240, 16), UIIconType.Arrow, Color.White, 2));
            world.AddComponent(bowIcon, new UIActionIndicatorComponent(player.Id, ActionType.Bow, Color.Yellow, new Color(80, 80, 80)));

            var facing = world.CreateEntity();
            world.AddComponent(facing, new PositionComponent(0, 0));
            world.AddComponent(facing, new Rendering.Components.WorldIconComponent(UIIconType.Arrow, Color.White, 1));
            world.AddComponent(facing, new FacingIndicatorComponent(player.Id, distance: 16f, offset: Vector2.Zero));

            var shield = world.CreateEntity();
            world.AddComponent(shield, new PositionComponent(0, 0));
            world.AddComponent(shield, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, Color.Transparent, new Vector2(28, 8)));
            world.AddComponent(shield, new ShieldVisualComponent(player.Id, new Vector2(28, 8), distance: 12f, color: new Color(120, 200, 255, 160)));

            var bow = world.CreateEntity();
            world.AddComponent(bow, new PositionComponent(0, 0));
            world.AddComponent(bow, new ShapeComponent(ShapeComponent.ShapeType.Rectangle, Color.Transparent, new Vector2(12, 4)));
            world.AddComponent(bow, new BowVisualComponent(player.Id, new Vector2(12, 4), distance: 10f, timeRemaining: 0f, color: new Color(255, 220, 120, 180)));
        }

        private static string GetKind(LevelData.LevelEntity data)
        {
            if (data.CustomFields != null && data.CustomFields.TryGetValue("Kind", out var value))
            {
                return value?.ToString();
            }
            return null;
        }
    }
}
