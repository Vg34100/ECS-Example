using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>
    /// Angry Birds Style Slingshot Tether System:
    /// Latches player to star nodes, allows pulling back in any direction to stretch an elastic vector band,
    /// renders trajectory prediction dots, and launches player upon release!
    /// </summary>
    public class TetherSystem
    {
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private readonly CameraSystem _cameraSystem;
        private KeyboardState _previousKeyboard;

        public TetherSystem(GraphicsDevice graphicsDevice = null, CameraSystem cameraSystem = null)
        {
            _cameraSystem = cameraSystem;
            if (graphicsDevice != null)
            {
                _spriteBatch = new SpriteBatch(graphicsDevice);
                _pixel = new Texture2D(graphicsDevice, 1, 1);
                _pixel.SetData(new[] { Color.White });
            }
        }

        public void Update(World world, float deltaTime)
        {
            var keyboard = Keyboard.GetState();
            bool interactPressed = keyboard.IsKeyDown(Keys.E);
            bool interactJustReleased = !keyboard.IsKeyDown(Keys.E) && _previousKeyboard.IsKeyDown(Keys.E);
            bool interactJustPressed = keyboard.IsKeyDown(Keys.E) && !_previousKeyboard.IsKeyDown(Keys.E);

            foreach (var playerEntity in world.Query<PlayerController.Components.PlayerComponent, PositionComponent, VelocityComponent, InputComponent>())
            {
                if (!world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos) ||
                    !world.TryGetComponent<VelocityComponent>(playerEntity, out var velocity) ||
                    !world.TryGetComponent<InputComponent>(playerEntity, out var input))
                    continue;

                bool isLatched = world.TryGetComponent<TetherStateComponent>(playerEntity, out var tetherState);

                if (isLatched)
                {
                    // Find latched tether node position
                    Vector2 nodePos = playerPos.Value;
                    float launchForce = 850f;
                    foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
                    {
                        if (nodeEntity.Id == tetherState.TetherNodeEntityId &&
                            world.TryGetComponent<PositionComponent>(nodeEntity, out var nPos) &&
                            world.TryGetComponent<TetherNodeComponent>(nodeEntity, out var nodeComp))
                        {
                            nodePos = nPos.Value;
                            launchForce = nodeComp.LaunchForce;
                            break;
                        }
                    }

                    if (interactPressed)
                    {
                        // 1. Pull back slingshot using movement inputs
                        Vector2 pullDir = input.Movement;
                        if (pullDir != Vector2.Zero)
                        {
                            pullDir.Normalize();
                            tetherState.PullOffset += pullDir * 320f * deltaTime;
                            if (tetherState.PullOffset.Length() > tetherState.MaxStretch)
                            {
                                tetherState.PullOffset = Vector2.Normalize(tetherState.PullOffset) * tetherState.MaxStretch;
                            }
                        }
                        else
                        {
                            // If no input, gradually center back to node
                            tetherState.PullOffset = Vector2.Lerp(tetherState.PullOffset, Vector2.Zero, deltaTime * 4f);
                        }

                        // Set player position to stretched slingshot position
                        playerPos.Value = nodePos + tetherState.PullOffset;
                        velocity.Value = Vector2.Zero;

                        world.AddComponent(playerEntity, tetherState);
                        world.AddComponent(playerEntity, playerPos);
                        world.AddComponent(playerEntity, velocity);
                    }
                    else if (interactJustReleased || !interactPressed)
                    {
                        // 2. Launch slingshot in opposite direction of pull!
                        Vector2 launchDirection = -tetherState.PullOffset;
                        if (launchDirection.Length() < 5f)
                        {
                            // Default upward launch if released without pulling back
                            launchDirection = new Vector2(0f, -1f);
                        }
                        else
                        {
                            launchDirection.Normalize();
                        }

                        float tensionRatio = MathHelper.Clamp(tetherState.PullOffset.Length() / tetherState.MaxStretch, 0.35f, 1f);
                        velocity.Value = launchDirection * (launchForce * tensionRatio);

                        // Unlatch slingshot
                        world.RemoveComponent<TetherStateComponent>(playerEntity);
                        world.AddComponent(playerEntity, velocity);
                    }
                }
                else if (interactJustPressed)
                {
                    // Latch to nearest tether node in radius
                    foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
                    {
                        if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos) ||
                            !world.TryGetComponent<TetherNodeComponent>(nodeEntity, out var node))
                            continue;

                        float dist = Vector2.Distance(playerPos.Value, nodePos.Value);
                        if (dist <= node.Radius)
                        {
                            tetherState = new TetherStateComponent(nodeEntity.Id);
                            playerPos.Value = nodePos.Value;
                            velocity.Value = Vector2.Zero;

                            world.AddComponent(playerEntity, tetherState);
                            world.AddComponent(playerEntity, playerPos);
                            world.AddComponent(playerEntity, velocity);
                            break;
                        }
                    }
                }
            }

            _previousKeyboard = keyboard;
        }

        public void Draw(World world)
        {
            if (_spriteBatch == null || _pixel == null) return;

            Matrix transform = _cameraSystem != null ? _cameraSystem.GetViewMatrix(world) : Matrix.Identity;
            _spriteBatch.Begin(transformMatrix: transform, samplerState: SamplerState.PointClamp);

            foreach (var playerEntity in world.Query<TetherStateComponent, PositionComponent>())
            {
                if (!world.TryGetComponent<TetherStateComponent>(playerEntity, out var tetherState) ||
                    !world.TryGetComponent<PositionComponent>(playerEntity, out var playerPos))
                    continue;

                Vector2 nodePos = playerPos.Value;
                foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
                {
                    if (nodeEntity.Id == tetherState.TetherNodeEntityId &&
                        world.TryGetComponent<PositionComponent>(nodeEntity, out var nPos))
                    {
                        nodePos = nPos.Value;
                        break;
                    }
                }

                float tension = tetherState.TensionRatio;
                Color bandColor = Color.Lerp(new Color(80, 240, 255), new Color(255, 130, 40), tension);

                // 1. Draw Angry Birds elastic slingshot band line
                DrawLine(nodePos, playerPos.Value, bandColor, thickness: (int)MathHelper.Lerp(4f, 7f, tension));

                // 2. Draw Trajectory Prediction Dots
                Vector2 launchDirection = -tetherState.PullOffset;
                if (launchDirection != Vector2.Zero)
                {
                    launchDirection.Normalize();
                    Vector2 trajPos = playerPos.Value;
                    Vector2 trajVel = launchDirection * (850f * MathHelper.Clamp(tension, 0.35f, 1f));

                    for (int i = 1; i <= 10; i++)
                    {
                        float stepTime = i * 0.05f;
                        Vector2 dotPos = trajPos + trajVel * stepTime + new Vector2(0f, 600f * 0.5f * stepTime * stepTime);
                        _spriteBatch.Draw(_pixel, new Rectangle((int)dotPos.X - 2, (int)dotPos.Y - 2, 5, 5), bandColor * 0.85f);
                    }
                }
            }

            _spriteBatch.End();
        }

        private void DrawLine(Vector2 point1, Vector2 point2, Color color, float thickness)
        {
            float distance = Vector2.Distance(point1, point2);
            float angle = MathF.Atan2(point2.Y - point1.Y, point2.X - point1.X);

            _spriteBatch.Draw(
                _pixel,
                point1,
                null,
                color,
                angle,
                Vector2.Zero,
                new Vector2(distance, thickness),
                SpriteEffects.None,
                0f
            );
        }
    }
}
