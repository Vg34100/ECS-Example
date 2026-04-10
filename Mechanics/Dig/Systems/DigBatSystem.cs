using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigBatSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (DigWorldUtils.TryGetWorld(world, out var _, out var digWorld) == false)
                return;

            Vector2 playerCenter = Vector2.Zero;
            bool hasPlayer = false;
            foreach (var playerEntity in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                var position = world.GetComponent<PositionComponent>(playerEntity);
                var collider = world.GetComponent<ColliderComponent>(playerEntity);
                var bounds = DigWorldUtils.GetBounds(position, collider);
                playerCenter = new Vector2(bounds.Center.X, bounds.Center.Y);
                hasPlayer = true;
                break;
            }

            foreach (var entity in world.Query<DigBatComponent, PositionComponent, VelocityComponent, ColliderComponent>())
            {
                var bat = world.GetComponent<DigBatComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);

                Vector2 boundsCenter = GetCenter(position, collider);
                Vector2 desired = bat.Home - boundsCenter;
                float speed = bat.Speed * 0.45f;

                if (hasPlayer)
                {
                    Vector2 toPlayer = playerCenter - boundsCenter;
                    float distance = toPlayer.Length();
                    if (distance <= bat.AggroRange)
                    {
                        desired = toPlayer;
                        speed = bat.Speed;
                    }
                }

                if (desired.LengthSquared() > 1f)
                {
                    desired.Normalize();
                    velocity.Value = desired * speed;
                }
                else
                {
                    velocity.Value = Vector2.Zero;
                }

                MoveAxisX(ref position, ref velocity, ref bat, collider, digWorld, deltaTime);
                MoveAxisY(ref position, ref velocity, ref bat, collider, digWorld, deltaTime);

                world.AddComponent(entity, bat);
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
            }
        }

        private static Vector2 GetCenter(PositionComponent position, ColliderComponent collider)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            return new Vector2(bounds.Center.X, bounds.Center.Y);
        }

        private static void MoveAxisX(ref PositionComponent position, ref VelocityComponent velocity, ref DigBatComponent bat, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            bat.Remainder.X += velocity.Value.X * deltaTime;
            int move = (int)MathF.Round(bat.Remainder.X);
            if (move == 0)
                return;

            bat.Remainder.X -= move;
            int step = Math.Sign(move);
            while (move != 0)
            {
                position.Value.X += step;
                if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    position.Value.X -= step;
                    velocity.Value.X = 0f;
                    bat.Remainder.X = 0f;
                    break;
                }
                move -= step;
            }
        }

        private static void MoveAxisY(ref PositionComponent position, ref VelocityComponent velocity, ref DigBatComponent bat, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            bat.Remainder.Y += velocity.Value.Y * deltaTime;
            int move = (int)MathF.Round(bat.Remainder.Y);
            if (move == 0)
                return;

            bat.Remainder.Y -= move;
            int step = Math.Sign(move);
            while (move != 0)
            {
                position.Value.Y += step;
                if (DigWorldUtils.CollidesWithTerrain(digWorld, DigWorldUtils.GetBounds(position, collider)))
                {
                    position.Value.Y -= step;
                    velocity.Value.Y = 0f;
                    bat.Remainder.Y = 0f;
                    break;
                }
                move -= step;
            }
        }
    }
}
