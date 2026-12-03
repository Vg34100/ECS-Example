using System;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Platformer.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class WallClimbSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            float verticalInput = 0f;
            if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) verticalInput -= 1f;
            if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) verticalInput += 1f;

            bool jumpJustPressed = (keyboard.IsKeyDown(Keys.Space) && !_previousKeyboard.IsKeyDown(Keys.Space));

            foreach (var entity in world.Query<WallClimbComponent, PositionComponent, VelocityComponent, ColliderComponent>())
            {
                if (!world.TryGetComponent<WallClimbComponent>(entity, out var climb) ||
                    !world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity) ||
                    !world.TryGetComponent<ColliderComponent>(entity, out var collider))
                    continue;

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics)) isGrounded = physics.IsGrounded;
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded)) isGrounded = grounded.IsGrounded;

                bool hasStamina = true;
                bool containsStaminaComp = world.TryGetComponent<StaminaComponent>(entity, out var stamina);
                if (containsStaminaComp && stamina.CurrentStamina <= 0.05f)
                {
                    hasStamina = false;
                }

                int adjacentWall = CheckAdjacentWalls(world, entity, pos.Value, collider.Bounds);
                climb.WallDirection = adjacentWall;

                bool isHoldingClimbKey = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up) || (adjacentWall < 0 && keyboard.IsKeyDown(Keys.A)) || (adjacentWall > 0 && keyboard.IsKeyDown(Keys.D));
                bool canClimb = !isGrounded && adjacentWall != 0 && hasStamina && isHoldingClimbKey;

                if (canClimb)
                {
                    climb.IsClimbing = true;

                    // Stick to wall & vertical movement
                    velocity.Value.X = 0f;
                    velocity.Value.Y = verticalInput * climb.ClimbSpeed;

                    // Ledge Corner Auto-Vaulting check
                    if (verticalInput < 0f && !IsWallAtHeadLevel(world, entity, pos.Value, collider.Bounds, adjacentWall))
                    {
                        pos.Value.Y -= 28f;
                        pos.Value.X += adjacentWall * 20f;
                        velocity.Value.Y = -120f;
                        velocity.Value.X = adjacentWall * 100f;
                        climb.IsClimbing = false;

                        world.AddComponent(entity, pos);
                        world.AddComponent(entity, velocity);
                        world.AddComponent(entity, climb);
                        continue;
                    }

                    // Drain stamina while climbing or latching
                    if (containsStaminaComp)
                    {
                        float drainRate = verticalInput != 0f ? climb.StaminaCostPerSecond : 0.15f;
                        stamina.CurrentStamina = MathF.Max(0f, stamina.CurrentStamina - drainRate * deltaTime);
                        stamina.RechargeDelayTimer = 0.40f;
                        world.AddComponent(entity, stamina);
                    }

                    // Wall Jump with Stamina Dependency!
                    if (jumpJustPressed)
                    {
                        climb.IsClimbing = false;
                        if (containsStaminaComp && stamina.CurrentStamina >= 0.35f)
                        {
                            // Full Power Wall Jump
                            velocity.Value.X = -adjacentWall * 290f;
                            velocity.Value.Y = -360f;

                            stamina.CurrentStamina = MathF.Max(0f, stamina.CurrentStamina - 0.35f);
                            stamina.RechargeDelayTimer = 0.40f;
                            world.AddComponent(entity, stamina);
                        }
                        else
                        {
                            // Stamina Exhausted Weak Hop (prevents infinite wall scaling!)
                            velocity.Value.X = -adjacentWall * 90f;
                            velocity.Value.Y = -110f;
                        }
                    }

                    world.AddComponent(entity, velocity);
                }
                else if (!isGrounded && adjacentWall != 0 && velocity.Value.Y > 0f)
                {
                    // Wall Sliding
                    climb.IsClimbing = false;
                    velocity.Value.Y = MathHelper.Min(velocity.Value.Y, 85f);

                    if (jumpJustPressed)
                    {
                        if (containsStaminaComp && stamina.CurrentStamina >= 0.35f)
                        {
                            velocity.Value.X = -adjacentWall * 270f;
                            velocity.Value.Y = -340f;

                            stamina.CurrentStamina = MathF.Max(0f, stamina.CurrentStamina - 0.35f);
                            stamina.RechargeDelayTimer = 0.40f;
                            world.AddComponent(entity, stamina);
                        }
                        else
                        {
                            velocity.Value.X = -adjacentWall * 80f;
                            velocity.Value.Y = -100f;
                        }
                    }

                    world.AddComponent(entity, velocity);
                }
                else
                {
                    climb.IsClimbing = false;
                }

                world.AddComponent(entity, climb);
            }

            _previousKeyboard = keyboard;
        }

        private bool IsWallAtHeadLevel(World world, Entity actor, Vector2 actorPos, Rectangle actorBounds, int wallDir)
        {
            int sensorX = wallDir < 0 ? (int)actorPos.X - 5 : (int)actorPos.X + actorBounds.Width - 1;
            Rectangle headSensor = new Rectangle(sensorX, (int)actorPos.Y - 6, 6, 8);

            foreach (var wallEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                if (wallEntity.Id == actor.Id) continue;
                if (!world.TryGetComponent<ColliderComponent>(wallEntity, out var wallCollider) ||
                    !world.TryGetComponent<PositionComponent>(wallEntity, out var wallPos))
                    continue;

                if (wallCollider.Type != ColliderComponent.ColliderType.Static) continue;

                Rectangle wallBounds = new Rectangle(
                    (int)wallPos.Value.X + wallCollider.Bounds.X,
                    (int)wallPos.Value.Y + wallCollider.Bounds.Y,
                    wallCollider.Bounds.Width,
                    wallCollider.Bounds.Height
                );

                if (headSensor.Intersects(wallBounds)) return true;
            }

            return false;
        }

        private int CheckAdjacentWalls(World world, Entity actor, Vector2 actorPos, Rectangle actorBounds)
        {
            Rectangle leftSensor = new Rectangle((int)actorPos.X - 5, (int)actorPos.Y + 6, 6, actorBounds.Height - 12);
            Rectangle rightSensor = new Rectangle((int)actorPos.X + actorBounds.Width - 1, (int)actorPos.Y + 6, 6, actorBounds.Height - 12);

            foreach (var wallEntity in world.Query<ColliderComponent, PositionComponent>())
            {
                if (wallEntity.Id == actor.Id) continue;
                if (!world.TryGetComponent<ColliderComponent>(wallEntity, out var wallCollider) ||
                    !world.TryGetComponent<PositionComponent>(wallEntity, out var wallPos))
                    continue;

                if (wallCollider.Type != ColliderComponent.ColliderType.Static) continue;

                Rectangle wallBounds = new Rectangle(
                    (int)wallPos.Value.X + wallCollider.Bounds.X,
                    (int)wallPos.Value.Y + wallCollider.Bounds.Y,
                    wallCollider.Bounds.Width,
                    wallCollider.Bounds.Height
                );

                if (leftSensor.Intersects(wallBounds)) return -1;
                if (rightSensor.Intersects(wallBounds)) return 1;
            }

            return 0;
        }
    }
}
