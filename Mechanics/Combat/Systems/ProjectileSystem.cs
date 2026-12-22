using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Collision.Components;
using Microsoft.Xna.Framework;
using System;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Handles projectile spawning and lifetime
    /// Spawns projectiles when attack button is pressed
    /// </summary>
    public class ProjectileSystem
    {
        private const float SHOOT_DELAY = 0.3f; // Time between shots, per shooter (ShooterStateComponent)

        public void Update(World world, float deltaTime)
        {
            // Handle projectile shooting from each shooter (its own cooldown and aim)
            foreach (var entity in world.Query<InputComponent, PositionComponent>().ToList())
            {
                var input = world.GetComponent<InputComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                world.TryGetComponent<ShooterStateComponent>(entity, out var shooter);
                shooter.Cooldown -= deltaTime;

                // Aim = facing, locked on the first frame the shoot button is held (walk to strafe while holding it),
                // not the walk direction: the shot no longer swings around with the movement keys.
                if (!input.ShootHeld) shooter.AimLocked = false;
                else if (!shooter.AimLocked)
                {
                    shooter.Aim = world.TryGetComponent<FacingComponent>(entity, out var facing) && facing.Direction.LengthSquared() > 0.01f
                        ? facing.Direction : (input.Movement.LengthSquared() > 0.01f ? input.Movement : Vector2.UnitX);
                    shooter.AimLocked = true;
                }

                if (input.ShootHeld && shooter.Cooldown <= 0f)
                {
                    bool hasAmmo = true;
                    if (world.TryGetComponent<ECS_Base.Mechanics.Progression.Components.AmmoComponent>(entity, out var ammo))
                    {
                        if (ammo.Arrows <= 0) hasAmmo = false;
                        else
                        {
                            ammo.Arrows -= 1;
                            world.AddComponent(entity, ammo);
                        }
                    }
                    if (hasAmmo)
                    {
                        SpawnProjectile(world, position.Value, shooter.Aim);
                        shooter.Cooldown = SHOOT_DELAY;
                    }
                }
                if (shooter.Cooldown < 0f) shooter.Cooldown = 0f;
                world.AddComponent(entity, shooter);
            }

            // Update projectile lifetimes and check for wall collisions
            var entitiesToRemove = new System.Collections.Generic.List<Entity>();
            foreach (var entity in world.GetEntities())
            {
                if (!world.TryGetComponent<ProjectileComponent>(entity, out var projectile))
                    continue;

                projectile.TimeAlive += deltaTime;

                // Check if projectile hit a wall (velocity changed significantly from initial)
                bool hitWall = false;
                if (world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                {
                    // If either velocity component changed significantly, we hit a wall
                    // Swept collision removes velocity along collision normal
                    float xDiff = Math.Abs(velocity.Value.X - projectile.InitialVelocity.X);
                    float yDiff = Math.Abs(velocity.Value.Y - projectile.InitialVelocity.Y);

                    // If either axis lost significant velocity, destroy the projectile
                    if (xDiff > 50f || yDiff > 50f)
                    {
                        hitWall = true;
                    }
                }

                if (projectile.TimeAlive >= projectile.Lifetime || hitWall)
                {
                    entitiesToRemove.Add(entity);
                }
                else
                {
                    world.AddComponent(entity, projectile);
                }
            }

            // Remove expired or collided projectiles
            foreach (var entity in entitiesToRemove)
            {
                world.RemoveEntity(entity);
            }
        }

        private void SpawnProjectile(World world, Vector2 position, Vector2 direction)
        {
            // Default direction if not moving
            if (direction.LengthSquared() < 0.01f)
            {
                direction = new Vector2(1, 0); // Shoot right by default
            }
            else
            {
                direction.Normalize();
            }

            Vector2 projectileVelocity = new Vector2(direction.X * 250f, direction.Y * 250f);

            var projectile = world.CreateEntity();
            world.AddComponent(projectile, new PositionComponent(position.X + 8, position.Y + 8)); // Offset from player center
            world.AddComponent(projectile, new VelocityComponent(projectileVelocity.X, projectileVelocity.Y)); // Fast!
            world.AddComponent(projectile, new ProjectileComponent(
                damage: 2,
                lifetime: 2.0f,
                initialVelocity: projectileVelocity,
                owner: ProjectileComponent.ProjectileOwner.Player
            ));
            world.AddComponent(projectile, new ColliderComponent(
                new Rectangle(0, 0, 4, 4),
                ColliderComponent.ColliderType.Dynamic
            ));
            world.AddComponent(projectile, new ShapeComponent(
                ShapeComponent.ShapeType.Rectangle,
                Color.Yellow,
                new Vector2(4, 4)
            ));
            world.AddComponent(projectile, new SweptCollisionComponent()); // Use swept for fast projectiles!

        }
    }
}
