using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.VectorArena.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Small Vector Arena lookups and factories shared by many arena systems.</summary>
    public static class ArenaWorld
    {
        internal static bool TryGetPlayer(World world, out Entity player, out Vector2 position)
        {
            foreach (var entity in world.Query<PlayerComponent, PositionComponent>())
            {
                player = entity;
                position = GetCenter(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                return true;
            }
            player = null;
            position = Vector2.Zero;
            return false;
        }

        /// <summary>The player's max health (0 without a player): the HUD lays out the top-left column from it.</summary>
        internal static float PlayerMaxHealth(World world)
        {
            foreach (var entity in world.Query<PlayerComponent, ECS_Base.Mechanics.Stats.Components.StatsComponent>())
                return world.GetComponent<ECS_Base.Mechanics.Stats.Components.StatsComponent>(entity).MaxHealth;
            return 0f;
        }

        /// <summary>
        /// Where the player (and other ConfineToBounds bodies) must stay, in every mode: a closing arena (THE THRONE,
        /// THE ARCHITECT) wins; Story uses the inside of the mission's outer walls (StoryKit.AddOuterWalls records it);
        /// Arcade and the sandbox use the arena. vr3-bossfeel: Story used to have no confinement at all outside THE THRONE,
        /// so a hard enough shove carried the ship through an outer wall (the Insect in HIVE).
        /// </summary>
        public static Rectangle? ConfinementBounds(World world)
        {
            if (ECS_Base.Mechanics.Movement.Systems.ShrinkingBoundsSystem.Current(world) is Rectangle closing) return closing;
            if (ArenaStorySystem.IsInStoryRun(world)) return PlayArea.Current(world);
            return NavigationBounds(world);
        }

        /// <summary>Playable bounds for enemy navigation: the current camera sector, else the default arena.</summary>
        public static Rectangle NavigationBounds(World world)
        {
            foreach (var camera in world.Query<SectorCameraComponent>())
                return world.GetComponent<SectorCameraComponent>(camera).SectorBounds;
            return new Rectangle(0, 0, 960, 540);
        }

        internal static Vector2 GetCenter(World world, Entity entity, Vector2 position) => EntityBounds.Center(world, entity, position);

        /// <summary>Creates an arena projectile (presentation + arena hit rules) and returns it.</summary>
        internal static Entity SpawnProjectile(World world, Vector2 center, Vector2 direction, bool playerOwned, Color color, float damage, float speed, int pierces, float lifetime = 2.4f)
        {
            if (direction.LengthSquared() < 0.001f) return null;
            direction.Normalize();
            var projectile = world.CreateEntity();
            int size = playerOwned ? 6 : 10;
            world.AddComponent(projectile, new PositionComponent(center.X - size / 2f, center.Y - size / 2f));
            world.AddComponent(projectile, new VelocityComponent(direction.X * speed, direction.Y * speed));
            world.AddComponent(projectile, new ColliderComponent(new Rectangle(0, 0, size, size), ColliderComponent.ColliderType.Dynamic));
            world.AddComponent(projectile, new ArenaProjectileComponent(playerOwned, damage, lifetime, pierces, direction));
            if (playerOwned)
                world.AddComponent(projectile, new ProjectileComponent(damage, lifetime, direction * speed, ProjectileComponent.ProjectileOwner.Player));
            return projectile;
        }
    }
}
