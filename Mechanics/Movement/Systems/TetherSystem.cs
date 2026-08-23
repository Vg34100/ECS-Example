using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering;

namespace ECS_Base.Mechanics.Movement.Systems
{
    public struct TetherCooldownComponent
    {
        public int NodeEntityId;
        public float TimeLeft;

        public TetherCooldownComponent(int nodeEntityId, float duration = 0.60f)
        {
            NodeEntityId = nodeEntityId;
            TimeLeft = duration;
        }
    }

    /// <summary>
    /// Angry Birds Style Slingshot Tether System:
    /// Smooth analog 360-degree pull-back aiming, elastic band rendering, dotted trajectory prediction,
    /// re-latch cooldown prevention, and explosive 360-degree launch physics!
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

            // Update slingshot boost timers
            foreach (var bEntity in world.Query<SlingshotLaunchBoostComponent>())
            {
                if (world.TryGetComponent<SlingshotLaunchBoostComponent>(bEntity, out var boost))
                {
                    boost.TimeRemaining -= deltaTime;
                    if (boost.TimeRemaining <= 0f)
                    {
                        world.RemoveComponent<SlingshotLaunchBoostComponent>(bEntity);
                    }
                    else
                    {
                        world.AddComponent(bEntity, boost);
                    }
                }
            }

            // Update tether re-latch cooldowns
            foreach (var cEntity in world.Query<TetherCooldownComponent>())
            {
                if (world.TryGetComponent<TetherCooldownComponent>(cEntity, out var cd))
                {
                    cd.TimeLeft -= deltaTime;
                    if (cd.TimeLeft <= 0f)
                    {
                        world.RemoveComponent<TetherCooldownComponent>(cEntity);
                    }
                    else
                    {
                        world.AddComponent(cEntity, cd);
                    }
                }
            }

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
                        // 1. Smooth, continuous 360-degree analog pull-back aiming
                        if (input.Movement != Vector2.Zero)
                        {
                            Vector2 pullStep = input.Movement * 380f * deltaTime;
                            tetherState.PullOffset += pullStep;

                            if (tetherState.PullOffset.Length() > tetherState.MaxStretch)
                            {
                                tetherState.PullOffset = Vector2.Normalize(tetherState.PullOffset) * tetherState.MaxStretch;
                            }
                        }
                        else if (tetherState.PullOffset == Vector2.Zero)
                        {
                            tetherState.PullOffset = new Vector2(0f, 35f);
                        }

                        // Lock velocity & snap player to stretched pull position
                        velocity.Value = Vector2.Zero;
                        playerPos.Value = nodePos + tetherState.PullOffset;

                        world.AddComponent(playerEntity, tetherState);
                        world.AddComponent(playerEntity, playerPos);
                        world.AddComponent(playerEntity, velocity);
                    }
                    else if (interactJustReleased || !interactPressed)
                    {
                        // 2. Launch slingshot in exact opposite vector direction of pull offset!
                        Vector2 pullVector = tetherState.PullOffset;
                        Vector2 launchDirection;

                        if (pullVector.Length() < 5f)
                        {
                            launchDirection = new Vector2(0f, -1f);
                        }
                        else
                        {
                            launchDirection = -Vector2.Normalize(pullVector);
                        }

                        float tensionRatio = MathHelper.Clamp(pullVector.Length() / tetherState.MaxStretch, 0.40f, 1.0f);
                        Vector2 finalLaunchVelocity = launchDirection * (launchForce * tensionRatio);

                        velocity.Value = finalLaunchVelocity;

                        // Add boost immunity component and node re-latch cooldown
                        world.AddComponent(playerEntity, new SlingshotLaunchBoostComponent(0.35f));
                        world.AddComponent(playerEntity, new TetherCooldownComponent(tetherState.TetherNodeEntityId, 0.60f));
                        world.RemoveComponent<TetherStateComponent>(playerEntity);
                        world.AddComponent(playerEntity, velocity);
                    }
                }
                else if (interactJustPressed)
                {
                    int lastNodeId = -1;
                    if (world.TryGetComponent<TetherCooldownComponent>(playerEntity, out var cdComp))
                    {
                        lastNodeId = cdComp.NodeEntityId;
                    }

                    // Latch to nearest tether node in radius (ignoring recently launched node)
                    foreach (var nodeEntity in world.Query<TetherNodeComponent, PositionComponent>())
                    {
                        if (nodeEntity.Id == lastNodeId) continue;

                        if (!world.TryGetComponent<PositionComponent>(nodeEntity, out var nodePos) ||
                            !world.TryGetComponent<TetherNodeComponent>(nodeEntity, out var node))
                            continue;

                        float dist = Vector2.Distance(playerPos.Value, nodePos.Value);
                        if (dist <= node.Radius)
                        {
                            tetherState = new TetherStateComponent(nodeEntity.Id);
                            tetherState.PullOffset = new Vector2(0f, 35f);
                            playerPos.Value = nodePos.Value + tetherState.PullOffset;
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

                // 2. Draw Trajectory Prediction Dots in exact launch direction!
                Vector2 launchDirection = -tetherState.PullOffset;
                if (launchDirection != Vector2.Zero)
                {
                    launchDirection.Normalize();
                    Vector2 trajPos = playerPos.Value;
                    Vector2 trajVel = launchDirection * (850f * MathHelper.Clamp(tension, 0.40f, 1f));

                    for (int i = 1; i <= 10; i++)
                    {
                        float stepTime = i * 0.05f;
                        Vector2 dotPos = trajPos + trajVel * stepTime + new Vector2(0f, 600f * 0.5f * stepTime * stepTime);
                        _spriteBatch.Draw(_pixel, new Rectangle((int)dotPos.X - 3, (int)dotPos.Y - 3, 6, 6), bandColor * 0.9f);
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
