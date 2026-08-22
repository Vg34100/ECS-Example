using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class AirDashSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            bool dashTriggered = (keyboard.IsKeyDown(Keys.LeftShift) && !_previousKeyboard.IsKeyDown(Keys.LeftShift)) ||
                                 (keyboard.IsKeyDown(Keys.J) && !_previousKeyboard.IsKeyDown(Keys.J));

            foreach (var entity in world.Query<AirDashComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<AirDashComponent>(entity, out var dash) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity))
                    continue;

                // Check grounded state
                bool isGrounded = false;
                if (world.TryGetComponent<PlatformerPhysicsComponent>(entity, out var physics)) isGrounded = physics.IsGrounded;
                else if (world.TryGetComponent<GroundedComponent>(entity, out var grounded)) isGrounded = grounded.IsGrounded;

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
                else if (!isGrounded && dash.CanDash && dashTriggered)
                {
                    Vector2 dir = Vector2.Zero;
                    if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left)) dir.X -= 1f;
                    if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right)) dir.X += 1f;
                    if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up)) dir.Y -= 1f;
                    if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) dir.Y += 1f;

                    if (dir == Vector2.Zero) dir = new Vector2(1f, 0f); // Default forward dash
                    dir.Normalize();

                    dash.IsDashing = true;
                    dash.CanDash = false;
                    dash.DashTimer = dash.DashDuration;
                    dash.DashDirection = dir;

                    velocity.Value = dir * dash.DashSpeed;
                    world.AddComponent(entity, velocity);
                }

                world.AddComponent(entity, dash);
            }

            _previousKeyboard = keyboard;
        }
    }
}
