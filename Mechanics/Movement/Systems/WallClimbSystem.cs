using System;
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
            var keyboard = Keyboard.GetState();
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

                    // Drain stamina: minimal rate (0.15/s) when stationary wall latching, higher (0.65/s) when climbing
                    if (containsStaminaComp)
                    {
                        float drainRate = verticalInput != 0f ? climb.StaminaCostPerSecond : 0.15f;
                        stamina.CurrentStamina = MathF.Max(0f, stamina.CurrentStamina - drainRate * deltaTime);
                        world.AddComponent(entity, stamina);
                    }

                    // Wall Jump
                    if (jumpJustPressed)
                    {
                        climb.IsClimbing = false;
                        velocity.Value.X = -adjacentWall * 290f;
                        velocity.Value.Y = -360f;
                    }

                    world.AddComponent(entity, velocity);
                }
                else if (!isGrounded && adjacentWall != 0 && velocity.Value.Y > 0f)
                {
                    // Wall Sliding (slow slide down wall when not holding climb)
                    climb.IsClimbing = false;
                    velocity.Value.Y = MathHelper.Min(velocity.Value.Y, 85f);

                    if (jumpJustPressed)
                    {
                        velocity.Value.X = -adjacentWall * 270f;
                        velocity.Value.Y = -340f;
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

        private int CheckAdjacentWalls(World world, Entity actor, Vector2 actorPos, Rectangle actorBounds)
        {
            Rectangle leftSensor = new Rectangle((int)actorPos.X - 5, (int)actorPos.Y + 4, 6, actorBounds.Height - 8);
            Rectangle rightSensor = new Rectangle((int)actorPos.X + actorBounds.Width - 1, (int)actorPos.Y + 4, 6, actorBounds.Height - 8);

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
