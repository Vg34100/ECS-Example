using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Interactive.Components;
using ECS_Base.Mechanics.Stats.Components;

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

                // Get grounded state and wall touching
                bool isGrounded = false;
                bool touchingLeft = false;
                bool touchingRight = false;
                if (world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                {
                    isGrounded = grounded.IsGrounded;
                    touchingLeft = grounded.TouchingLeft;
                    touchingRight = grounded.TouchingRight;
                }

                // Update coyote time
                bool canJumpCoyote = isGrounded;
                if (world.TryGetComponent<CoyoteTimeComponent>(entity, out var coyoteTime))
                {
                    UpdateCoyoteTime(ref coyoteTime, isGrounded, deltaTime);
                    canJumpCoyote = isGrounded || coyoteTime.TimeLeftGround < coyoteTime.TimeWindow;
                    world.AddComponent(entity, coyoteTime);
                }

                // Update jump buffer
                if (world.TryGetComponent<JumpBufferComponent>(entity, out var jumpBuffer))
                {
                    UpdateJumpBuffer(ref jumpBuffer, input.Jump, deltaTime);
                    world.AddComponent(entity, jumpBuffer);
                }

                // Check if standing on slippery Ice Platform
                bool isOnIce = false;
                if (isGrounded && world.TryGetComponent<PositionComponent>(entity, out var pPos))
                {
                    Rectangle feetRect = new Rectangle((int)pPos.Value.X - 4, (int)pPos.Value.Y + 28, 34, 12);
                    foreach (var iceEntity in world.Query<IcePlatformComponent, PositionComponent, PlatformComponent>())
                    {
                        if (world.TryGetComponent<PositionComponent>(iceEntity, out var iPos) &&
                            world.TryGetComponent<PlatformComponent>(iceEntity, out var iPlat))
                        {
                            Rectangle iceRect = new Rectangle((int)iPos.Value.X, (int)iPos.Value.Y, (int)iPlat.Width, (int)iPlat.Height);
                            if (feetRect.Intersects(iceRect))
                            {
                                isOnIce = true;
                                break;
                            }
                        }
                    }
                }

                // Horizontal Movement Logic
                float moveSpeed = player.MoveSpeed;
                float inputDir = input.Movement.X;

                bool isSlopeSurfing = world.TryGetComponent<SlopeSurfingComponent>(entity, out var sComp) && sComp.IsSurfing;

                if (isSlopeSurfing)
                {
                    // Preserve downhill surf momentum!
                }
                else if ((touchingLeft && inputDir < 0) || (touchingRight && inputDir > 0))
                {
                    velocity.Value.X = 0;
                }
                else if (MathF.Abs(velocity.Value.X) > moveSpeed)
                {
                    // High-speed impulse momentum (slingshots): apply natural air drag
                    velocity.Value.X *= 0.975f;

                    if (inputDir != 0f && MathF.Sign(inputDir) == MathF.Sign(velocity.Value.X))
                    {
                        velocity.Value.X += inputDir * 180f * deltaTime;
                    }
                }
                else if (isOnIce)
                {
                    // Slippery Ice Platform Friction Physics!
                    float targetVelX = inputDir * moveSpeed * 1.25f;
                    if (inputDir != 0f)
                    {
                        velocity.Value.X = Lerp(velocity.Value.X, targetVelX, 0.05f);
                    }
                    else
                    {
                        velocity.Value.X *= 0.991f; // High slide momentum retention
                    }
                }
                else
                {
                    // Standard ground/air movement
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

                // Vertical Movement & Feather Double Jump Logic
                bool wantsToJump = input.Jump;
                if (world.TryGetComponent<JumpBufferComponent>(entity, out var buffer) && buffer.IsBuffered)
                {
                    wantsToJump = true;
                }

                if (wantsToJump)
                {
                    // 1. Ground / Coyote Jump
                    if (canJumpCoyote)
                    {
                        velocity.Value.Y = -player.JumpForce;

                        if (world.TryGetComponent<CoyoteTimeComponent>(entity, out var cTime))
                        {
                            cTime.TimeLeftGround = 999f;
                            world.AddComponent(entity, cTime);
                        }

                        if (world.TryGetComponent<JumpBufferComponent>(entity, out var jBuf))
                        {
                            jBuf.Consume();
                            world.AddComponent(entity, jBuf);
                        }
                    }
                    // 2. Mid-Air Feather Double Jump (uses AirJumpsRemaining or Stamina Feathers)
                    else if (!isGrounded)
                    {
                        bool doubleJumped = false;

                        if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var phys) && phys.AirJumpsRemaining > 0)
                        {
                            phys.AirJumpsRemaining--;
                            velocity.Value.Y = -player.JumpForce * 0.92f;
                            world.AddComponent(entity, phys);
                            doubleJumped = true;
                        }
                        else if (world.TryGetComponent<StaminaComponent>(entity, out var stamina) && stamina.CurrentStamina >= 1.0f)
                        {
                            stamina.CurrentStamina -= 1.0f;
                            velocity.Value.Y = -player.JumpForce * 0.92f;
                            world.AddComponent(entity, stamina);
                            doubleJumped = true;
                        }

                        if (doubleJumped && world.TryGetComponent<JumpBufferComponent>(entity, out var jBuf))
                        {
                            jBuf.Consume();
                            world.AddComponent(entity, jBuf);
                        }
                    }
                }

                world.AddComponent(entity, velocity);
            }
        }

        private void UpdateCoyoteTime(ref CoyoteTimeComponent coyoteTime, bool isGrounded, float deltaTime)
        {
            if (isGrounded)
            {
                coyoteTime.TimeLeftGround = 0f;
                coyoteTime.WasGroundedLastFrame = true;
            }
            else
            {
                if (coyoteTime.WasGroundedLastFrame)
                {
                    coyoteTime.TimeLeftGround = 0f;
                    coyoteTime.WasGroundedLastFrame = false;
                }
                else
                {
                    coyoteTime.TimeLeftGround += deltaTime;
                }
            }
        }

        private void UpdateJumpBuffer(ref JumpBufferComponent jumpBuffer, bool jumpPressed, float deltaTime)
        {
            if (jumpPressed)
            {
                jumpBuffer.JumpBuffered = true;
                jumpBuffer.TimeSinceJumpPressed = 0f;
            }
            else if (jumpBuffer.JumpBuffered)
            {
                jumpBuffer.TimeSinceJumpPressed += deltaTime;
                if (jumpBuffer.TimeSinceJumpPressed >= jumpBuffer.JumpBufferWindow)
                {
                    jumpBuffer.JumpBuffered = false;
                }
            }
        }

        private float Lerp(float start, float end, float amount)
        {
            return start + (end - start) * amount;
        }
    }
}
