using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.PlayerController.Systems
{
    public class PlayerControllerSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<PlayerComponent, InputComponent, VelocityComponent>())
            {
                var player = world.GetComponent<PlayerComponent>(entity);
                var input = world.GetComponent<InputComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);

                // Get grounded state and wall touching (if it exists)
                bool isGrounded = false;
                bool touchingLeft = false;
                bool touchingRight = false;
                if (world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                {
                    isGrounded = grounded.IsGrounded;
                    touchingLeft = grounded.TouchingLeft;
                    touchingRight = grounded.TouchingRight;
                }

                // Update coyote time if the component exists
                bool canJumpCoyote = isGrounded;
                if (world.TryGetComponent<CoyoteTimeComponent>(entity, out var coyoteTime))
                {
                    UpdateCoyoteTime(ref coyoteTime, isGrounded, deltaTime);
                    canJumpCoyote = isGrounded || coyoteTime.TimeLeftGround < coyoteTime.TimeWindow;
                    world.AddComponent(entity, coyoteTime);
                }

                // Update jump buffer if the component exists
                bool shouldJump = input.Jump;
                if (world.TryGetComponent<JumpBufferComponent>(entity, out var jumpBuffer))
                {
                    UpdateJumpBuffer(ref jumpBuffer, input.Jump, deltaTime);
                    shouldJump = jumpBuffer.JumpBuffered;
                    world.AddComponent(entity, jumpBuffer);
                }

                // Handle horizontal movement with true inertial momentum physics
                float moveSpeed = player.MoveSpeed;
                float inputDir = input.Movement.X;

                bool isSlopeSurfing = world.TryGetComponent<SlopeSurfingComponent>(entity, out var sComp) && sComp.IsSurfing;

                if (isSlopeSurfing)
                {
                    // Slope surfing active: preserve downhill surf acceleration!
                }
                // Stop movement into walls
                else if ((touchingLeft && inputDir < 0) || (touchingRight && inputDir > 0))
                {
                    velocity.Value.X = 0;
                }
                else if (MathF.Abs(velocity.Value.X) > moveSpeed)
                {
                    // High-speed impulse momentum active (from slingshot launch): apply natural air drag deceleration!
                    velocity.Value.X *= 0.968f;

                    // Allow subtle steer control while carrying impulse momentum
                    if (inputDir != 0f && MathF.Sign(inputDir) == MathF.Sign(velocity.Value.X))
                    {
                        velocity.Value.X += inputDir * 180f * deltaTime;
                    }
                }
                else
                {
                    // Standard ground/air movement with acceleration & friction
                    float targetVelocityX = inputDir * moveSpeed;

                    if (world.TryGetComponent<AirControlComponent>(entity, out var airControl) && !isGrounded)
                    {
                        targetVelocityX = inputDir * (moveSpeed * airControl.AirControlFactor);
                        velocity.Value.X = Lerp(velocity.Value.X, targetVelocityX, airControl.AirAcceleration);
                    }
                    else
                    {
                        velocity.Value.X = Lerp(velocity.Value.X, targetVelocityX, 0.35f);
                    }
                }

                // Handle jumping & mid-air feather flap
                if (shouldJump)
                {
                    if (canJumpCoyote)
                    {
                        velocity.Value.Y = -player.JumpForce;

                        if (world.TryGetComponent<CoyoteTimeComponent>(entity, out coyoteTime))
                        {
                            coyoteTime.TimeLeftGround = 999f;
                            world.AddComponent(entity, coyoteTime);
                        }

                        if (world.TryGetComponent<JumpBufferComponent>(entity, out jumpBuffer))
                        {
                            jumpBuffer.JumpBuffered = false;
                            jumpBuffer.TimeSinceJumpPressed = 999f;
                            world.AddComponent(entity, jumpBuffer);
                        }

                        if (world.TryGetComponent<VariableJumpComponent>(entity, out var variableJump))
                        {
                            variableJump.IsJumping = true;
                            variableJump.CurrentJumpTime = 0f;
                            world.AddComponent(entity, variableJump);
                        }
                    }
                    else if (world.TryGetComponent<Stats.Components.StaminaComponent>(entity, out var stamina) && stamina.CurrentStamina >= stamina.StaminaPerSegment)
                    {
                        // Mid-Air Feather Flap / Double Jump
                        stamina.CurrentStamina -= stamina.StaminaPerSegment;
                        world.AddComponent(entity, stamina);

                        velocity.Value.Y = -player.JumpForce * 0.95f;

                        if (world.TryGetComponent<JumpBufferComponent>(entity, out jumpBuffer))
                        {
                            jumpBuffer.JumpBuffered = false;
                            jumpBuffer.TimeSinceJumpPressed = 999f;
                            world.AddComponent(entity, jumpBuffer);
                        }
                    }
                }

                // Handle variable jump height
                if (world.TryGetComponent<VariableJumpComponent>(entity, out var varJump))
                {
                    UpdateVariableJump(ref varJump, ref velocity, input.JumpHeld, isGrounded, deltaTime);
                    world.AddComponent(entity, varJump);
                }

                world.AddComponent(entity, velocity);
            }
        }

        private void UpdateCoyoteTime(ref CoyoteTimeComponent coyoteTime, bool isGrounded, float deltaTime)
        {
            if (isGrounded)
            {
                coyoteTime.TimeLeftGround = 0f;
            }
            else if (coyoteTime.WasGroundedLastFrame)
            {
                // Just left the ground - start the coyote time window
                coyoteTime.TimeLeftGround = 0f;
            }
            else
            {
                coyoteTime.TimeLeftGround += deltaTime;
            }

            coyoteTime.WasGroundedLastFrame = isGrounded;
        }

        private void UpdateJumpBuffer(ref JumpBufferComponent jumpBuffer, bool jumpPressed, float deltaTime)
        {
            if (jumpPressed)
            {
                jumpBuffer.JumpBuffered = true;
                jumpBuffer.TimeSinceJumpPressed = 0f;
            }
            else
            {
                jumpBuffer.TimeSinceJumpPressed += deltaTime;

                // Clear buffer if too much time has passed
                if (jumpBuffer.TimeSinceJumpPressed > jumpBuffer.BufferWindow)
                {
                    jumpBuffer.JumpBuffered = false;
                }
            }
        }

        private void UpdateVariableJump(ref VariableJumpComponent varJump, ref VelocityComponent velocity,
                                       bool jumpHeld, bool isGrounded, float deltaTime)
        {
            if (varJump.IsJumping)
            {
                varJump.CurrentJumpTime += deltaTime;

                // If jump is released early and we're still moving upward, cut the jump short
                if (!jumpHeld && varJump.CurrentJumpTime > varJump.MinJumpTime && velocity.Value.Y < 0)
                {
                    velocity.Value.Y *= varJump.JumpCutMultiplier;
                    varJump.IsJumping = false;
                }

                // If we've held jump for max time or hit the ground, end the jump
                if (varJump.CurrentJumpTime > varJump.MaxJumpTime || isGrounded)
                {
                    varJump.IsJumping = false;
                }
            }
            else if (isGrounded)
            {
                // Reset jump state when grounded
                varJump.CurrentJumpTime = 0f;
            }
        }

        private float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }
    }
}
