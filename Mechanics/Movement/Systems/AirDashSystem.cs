using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Input;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Platformer.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class AirDashSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = InputDevices.Keyboard();
            bool dashTriggered = (keyboard.IsKeyDown(Keys.LeftShift) && !_previousKeyboard.IsKeyDown(Keys.LeftShift)) ||
                                 (keyboard.IsKeyDown(Keys.J) && !_previousKeyboard.IsKeyDown(Keys.J));

            foreach (var entity in world.Query<AirDashComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<AirDashComponent>(entity, out var dash) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics)) isGrounded = physics.IsGrounded;
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded)) isGrounded = grounded.IsGrounded;

                bool hasStamina = true;
                bool hasStaminaComp = world.TryGetComponent<StaminaComponent>(entity, out var stamina);
                if (hasStaminaComp && stamina.CurrentStamina < 0.40f)
                {
                    hasStamina = false;
                }

                if (isGrounded)
                {
                    dash.CanDash = true;
                    dash.IsDashing = false;
                }

                if (dash.IsDashing)
                {
                    dash.DashTimer -= deltaTime;
                    velocity.Value = dash.DashDirection * dash.DashSpeed;

                    if (dash.DashTimer <= 0f)
                    {
                        dash.IsDashing = false;
                    }

                    world.AddComponent(entity, velocity);
                }
                else if (!isGrounded && dash.CanDash && dashTriggered && hasStamina)
                {
                    Vector2 dir = Vector2.Zero;
                    if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) dir.X -= 1f;
                    if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) dir.X += 1f;
                    if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) dir.Y -= 1f;
                    if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) dir.Y += 1f;

                    if (dir == Vector2.Zero) dir = new Vector2(1f, 0f);
                    dir.Normalize();

                    dash.IsDashing = true;
                    dash.CanDash = false;
                    dash.DashTimer = dash.DashDuration;
                    dash.DashDirection = dir;

                    // Consume stamina for Air Dash & set recharge delay
                    if (hasStaminaComp)
                    {
                        stamina.CurrentStamina = System.MathF.Max(0f, stamina.CurrentStamina - 0.40f);
                        stamina.RechargeDelayTimer = 0.40f;
                        world.AddComponent(entity, stamina);
                    }

                    velocity.Value = dir * dash.DashSpeed;
                    world.AddComponent(entity, velocity);
                }

                world.AddComponent(entity, dash);
            }

            _previousKeyboard = keyboard;
        }
    }
}
