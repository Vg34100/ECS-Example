using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Progression.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Platformer.Data
{
    /// <summary>
    /// Entity prefabs of the old rectangle platformer (LDtk showcase): coin, star, walker enemy, max-health pickup.
    /// Moved out of the shared LevelEntitySystem so the level loader only maps LDtk kinds to prefabs.
    /// </summary>
    public static class PlatformerPrefabs
    {
        public static void Coin(World world, Vector2 position)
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

        public static void Star(World world, Vector2 position)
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

        public static void Walker(World world, Vector2 position, float minX, float maxX)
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

        public static void MaxHealthUp(World world, Vector2 position)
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
    }
}
