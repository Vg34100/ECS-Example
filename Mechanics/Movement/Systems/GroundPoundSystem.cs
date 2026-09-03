using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Platformer.Components;
using ECS_Base.Mechanics.Camera.Systems;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class GroundPoundSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            bool downPressed = (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down)) &&
                               !(_previousKeyboard.IsKeyDown(Keys.S) || _previousKeyboard.IsKeyDown(Keys.Down));

            foreach (var entity in world.Query<GroundPoundComponent, PositionComponent, VelocityComponent, GroundedComponent>())
            {
                if (!world.TryGetComponent<GroundPoundComponent>(entity, out var pound) ||
                    !world.TryGetComponent<PositionComponent>(entity, out var pos) ||
                    !world.TryGetComponent<VelocityComponent>(entity, out var velocity) ||
                    !world.TryGetComponent<GroundedComponent>(entity, out var grounded))
                    continue;

                // Initiate Ground Pound in Mid-Air when pressing S / DOWN
                if (!grounded.IsGrounded && downPressed && !pound.IsGroundPounding)
                {
                    pound.IsGroundPounding = true;
                    velocity.Value.X = 0f;
                    velocity.Value.Y = pound.SlamSpeed; // Rapid downward meteor slam!

                    world.AddComponent(entity, pound);
                    world.AddComponent(entity, velocity);
                    continue;
                }

                // Execute Ground Pound Slam Impact on Landing
                if (pound.IsGroundPounding)
                {
                    if (grounded.IsGrounded)
                    {
                        pound.IsGroundPounding = false;

                        // Trigger micro camera screen shake & impact pause
                        CameraShakeSystem.TriggerShake(world, 0.45f);
                        HitStopSystem.TriggerHitStop(0.06f);

                        world.AddComponent(entity, pound);
                    }
                    else
                    {
                        velocity.Value.Y = pound.SlamSpeed;
                        world.AddComponent(entity, velocity);
                    }
                }
            }

            _previousKeyboard = keyboard;
        }
    }
}
