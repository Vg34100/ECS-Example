using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Camera.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigPlayerSystem
    {
        private KeyboardState _previousKeyboard;
        private MouseState _previousMouse;
        private GamePadState _previousGamePad;

        public void Update(World world, float deltaTime)
        {
            if (!DigWorldUtils.TryGetWorld(world, out var worldEntity, out var digWorld))
                return;

            var keyboard = Keyboard.GetState();
            var mouse = Mouse.GetState();
            var gamePad = GamePad.GetState(PlayerIndex.One);
            bool terrainChanged = false;
            var batsToRemove = new List<Entity>();

            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, VelocityComponent, ColliderComponent>())
            {
                var player = world.GetComponent<DigPlayerComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);

                player.SwingCooldown = Math.Max(0f, player.SwingCooldown - deltaTime);

                float inputX = 0f;
                if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
                    inputX -= 1f;
                if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
                    inputX += 1f;

                if (gamePad.IsConnected && MathF.Abs(gamePad.ThumbSticks.Left.X) > 0.18f)
                    inputX = gamePad.ThumbSticks.Left.X;

                velocity.Value.X = inputX * player.MoveSpeed;
                if (inputX < -0.05f)
                    player.Facing = -1;
                else if (inputX > 0.05f)
                    player.Facing = 1;

                player.IsGrounded = DigWorldUtils.CollidesWithTerrain(digWorld, OffsetBounds(position, collider, 0, 1));
                bool jumpPressed = Pressed(keyboard, _previousKeyboard, Keys.Space) || Pressed(keyboard, _previousKeyboard, Keys.W) || Pressed(keyboard, _previousKeyboard, Keys.Up);
                jumpPressed |= gamePad.IsConnected && gamePad.Buttons.A == ButtonState.Pressed && _previousGamePad.Buttons.A == ButtonState.Released;
                if (player.IsGrounded && jumpPressed)
                {
                    velocity.Value.Y = -player.JumpSpeed;
                    player.IsGrounded = false;
                }

                velocity.Value.Y = Math.Min(velocity.Value.Y + (player.Gravity * deltaTime), player.MaxFallSpeed);

                bool attackPressed = mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released;
                attackPressed |= gamePad.IsConnected && gamePad.Triggers.Right > 0.45f && _previousGamePad.Triggers.Right <= 0.45f;
                attackPressed |= gamePad.IsConnected && gamePad.Buttons.RightShoulder == ButtonState.Pressed && _previousGamePad.Buttons.RightShoulder == ButtonState.Released;
                if (attackPressed && player.SwingCooldown <= 0f)
                {
                    Vector2 playerCenter = GetPlayerCenter(position, collider);
                    Vector2 aimDirection = GetAimDirection(world, playerCenter, player, mouse, gamePad);
                    Vector2 target = playerCenter + (aimDirection * player.MiningReach);
                    MineCircle(ref digWorld, target, player.MiningRadius, ref player, world, batsToRemove);
                    terrainChanged = true;
                    player.SwingCooldown = 0.16f;
                }

                MoveAxisX(ref position, ref velocity, ref player, collider, digWorld, deltaTime);
                MoveAxisY(ref position, ref velocity, ref player, collider, digWorld, deltaTime);
                player.IsGrounded = DigWorldUtils.CollidesWithTerrain(digWorld, OffsetBounds(position, collider, 0, 1));

                if (position.Value.Y > digWorld.Height + 24)
                {
                    position.Value = player.Spawn;
                    velocity.Value = Vector2.Zero;
                    player.Remainder = Vector2.Zero;
                }

                world.AddComponent(entity, player);
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
            }

            foreach (var bat in batsToRemove)
            {
                world.RemoveEntity(bat);
            }

            if (terrainChanged)
                world.AddComponent(worldEntity, digWorld);

            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _previousGamePad = gamePad;
        }

        private static Rectangle OffsetBounds(PositionComponent position, ColliderComponent collider, int offsetX, int offsetY)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            bounds.Offset(offsetX, offsetY);
            return bounds;
        }

        private static Vector2 GetPlayerCenter(PositionComponent position, ColliderComponent collider)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            return new Vector2(bounds.Center.X, bounds.Center.Y);
        }

        private static bool Pressed(KeyboardState current, KeyboardState previous, Keys key)
        {
            return current.IsKeyDown(key) && previous.IsKeyUp(key);
        }

        private static Vector2 GetAimDirection(World world, Vector2 playerCenter, DigPlayerComponent player, MouseState mouse, GamePadState gamePad)
        {
            if (gamePad.IsConnected)
            {
                Vector2 stick = new Vector2(gamePad.ThumbSticks.Right.X, -gamePad.ThumbSticks.Right.Y);
                if (stick.LengthSquared() >= 0.12f)
                {
                    stick.Normalize();
                    return stick;
                }
            }

            Vector2 worldMouse = new Vector2(mouse.X, mouse.Y);
            foreach (var entity in world.Query<CameraComponent>())
            {
                var camera = world.GetComponent<CameraComponent>(entity);
                if (!camera.IsActive)
                    continue;

                worldMouse = (new Vector2(mouse.X, mouse.Y) / camera.Zoom) + camera.Position;
                break;
            }

            Vector2 delta = worldMouse - playerCenter;
            if (delta.LengthSquared() < 2f)
                return new Vector2(player.Facing * 0.55f, 0.83f);

            delta.Normalize();
            return delta;
        }

        private static void MineCircle(ref DigWorldComponent digWorld, Vector2 center, int radius, ref DigPlayerComponent player, World world, List<Entity> batsToRemove)
        {
            int cx = (int)MathF.Round(center.X);
            int cy = (int)MathF.Round(center.Y);
            int radiusSq = radius * radius;

            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx;
                    int dy = y - cy;
                    if ((dx * dx) + (dy * dy) > radiusSq)
                        continue;

                    DigCellType cell = DigWorldUtils.GetCell(digWorld, x, y);
                    if (cell == DigCellType.Empty)
                        continue;

                    if (cell == DigCellType.Gold)
                        player.Gold += 1;

                    DigWorldUtils.SetCell(ref digWorld, x, y, DigCellType.Empty);
                }
            }

            foreach (var bat in world.Query<DigBatComponent, PositionComponent, ColliderComponent>())
            {
                var batPos = world.GetComponent<PositionComponent>(bat);
                var batCollider = world.GetComponent<ColliderComponent>(bat);
                var batBounds = DigWorldUtils.GetBounds(batPos, batCollider);
                Vector2 batCenter = new Vector2(batBounds.Center.X, batBounds.Center.Y);
                if (Vector2.DistanceSquared(batCenter, center) <= (radius + 5) * (radius + 5))
                    batsToRemove.Add(bat);
            }
        }

        private static void MoveAxisX(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            player.Remainder.X += velocity.Value.X * deltaTime;
            int move = (int)MathF.Round(player.Remainder.X);
            if (move == 0)
                return;

            player.Remainder.X -= move;
            int step = Math.Sign(move);
            while (move != 0)
            {
                position.Value.X += step;
                if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    position.Value.X -= step;
                    velocity.Value.X = 0f;
                    player.Remainder.X = 0f;
                    break;
                }
                move -= step;
            }
        }

        private static void MoveAxisY(ref PositionComponent position, ref VelocityComponent velocity, ref DigPlayerComponent player, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            player.Remainder.Y += velocity.Value.Y * deltaTime;
            int move = (int)MathF.Round(player.Remainder.Y);
            if (move == 0)
                return;

            player.Remainder.Y -= move;
            int step = Math.Sign(move);
            while (move != 0)
            {
                position.Value.Y += step;
                if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    position.Value.Y -= step;
                    velocity.Value.Y = 0f;
                    player.Remainder.Y = 0f;
                    break;
                }
                move -= step;
            }
        }
    }
}
