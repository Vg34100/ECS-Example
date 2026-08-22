using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public class TetherSystem
    {
        private KeyboardState _previousKeyboard;

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            bool tetherKeyPressed = (keyboard.IsKeyDown(Keys.E) && !_previousKeyboard.IsKeyDown(Keys.E)) ||
                                    (keyboard.IsKeyDown(Keys.F) && !_previousKeyboard.IsKeyDown(Keys.F));

            foreach (var playerEntity in world.Query<PositionComponent, VelocityComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos) ||
                    !world.TryGetComponent<VelocityComponent>(playerEntity, out var playerVel))
                    continue;

                bool hasTetherState = world.TryGetComponent<TetherStateComponent>(playerEntity, out var tetherState);

                if (hasTetherState && tetherState.IsLatched)
                {
                    // Find latched tether node
                    bool foundNode = false;
                    foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
                    {
                        if (nodeEntity.Id != tetherState.TetherNodeEntityId) continue;
                        if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos) ||
                            !world.TryGetComponent<TetherNodeComponent>(nodeEntity, out var node))
                            continue;

                        foundNode = true;
                        tetherState.Angle += tetherState.SwingSpeed * deltaTime;
                        float orbitRadius = node.Radius * 0.75f;

                        playerPos.Value = nodePos.Value + new Vector2(MathF.Cos(tetherState.Angle), MathF.Sin(tetherState.Angle)) * orbitRadius;
                        world.AddComponent(playerEntity, playerPos);

                        // Launch on tether key release or second press
                        if (tetherKeyPressed)
                        {
                            Vector2 launchDir = new Vector2(-MathF.Sin(tetherState.Angle), MathF.Cos(tetherState.Angle));
                            playerVel.Value = launchDir * node.LaunchForce;
                            world.AddComponent(playerEntity, playerVel);

                            tetherState.IsLatched = false;
                            world.AddComponent(playerEntity, tetherState);
                        }
                        break;
                    }

                    if (!foundNode)
                    {
                        tetherState.IsLatched = false;
                        world.AddComponent(playerEntity, tetherState);
                    }
                }
                else if (tetherKeyPressed)
                {
                    // Latch onto nearest tether node in range
                    foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
                    {
                        if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos) ||
                            !world.TryGetComponent<TetherNodeComponent>(nodeEntity, out var node))
                            continue;

                        float dist = Vector2.Distance(playerPos.Value, nodePos.Value);
                        if (dist <= node.Radius)
                        {
                            float startAngle = MathF.Atan2(playerPos.Value.Y - nodePos.Value.Y, playerPos.Value.X - nodePos.Value.X);
                            world.AddComponent(playerEntity, new TetherStateComponent(nodeEntity.Id, startAngle, 5.0f));
                            break;
                        }
                    }
                }
            }

            _previousKeyboard = keyboard;
        }
    }
}
