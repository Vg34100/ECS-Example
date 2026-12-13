using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigBatSystem
    {
        private readonly StatsSystem _statsSystem;

        public DigBatSystem(StatsSystem statsSystem)
        {
            _statsSystem = statsSystem;
        }

        public void Update(World world, float deltaTime)
        {
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (DigFlowSystem.BlocksGameplay(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out var _, out var digWorld))
                return;

            Entity playerEntity = null;
            Vector2 playerCenter = Vector2.Zero;
            Rectangle playerBounds = Rectangle.Empty;
            foreach (var entity in world.Query<DigPlayerComponent, PositionComponent, ColliderComponent>())
            {
                playerEntity = entity;
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                playerBounds = DigWorldUtils.GetBounds(position, collider);
                playerCenter = new Vector2(playerBounds.Center.X, playerBounds.Center.Y);
                break;
            }

            foreach (var entity in world.Query<DigBatComponent, PositionComponent, VelocityComponent, ColliderComponent>().ToList())
            {
                var bat = world.GetComponent<DigBatComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var velocity = world.GetComponent<VelocityComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);

                Vector2 boundsCenter = GetCenter(position, collider);
                Vector2 desired = bat.Home - boundsCenter;
                float speed = bat.Speed * 0.45f;

                if (playerEntity != null)
                {
                    Vector2 toPlayer = playerCenter - boundsCenter;
                    float distance = toPlayer.Length();
                    if (distance <= bat.AggroRange)
                    {
                        desired = toPlayer;
                        speed = bat.Speed;
                    }
                }

                Vector2 direction = Vector2.Zero;
                if (desired.LengthSquared() > 1f)
                {
                    desired.Normalize();
                    direction = FindNavigableDirection(desired, position, collider, digWorld);
                    velocity.Value = direction * speed;
                }
                else
                {
                    velocity.Value = Vector2.Zero;
                }

                MoveAxisX(ref position, ref velocity, ref bat, collider, digWorld, deltaTime);
                MoveAxisY(ref position, ref velocity, ref bat, collider, digWorld, deltaTime);

                if (playerEntity != null)
                {
                    var batBounds = DigWorldUtils.GetBounds(position, collider);
                    if (batBounds.Intersects(playerBounds))
                    {
                        float damage = DigCombat.HurtPlayer(world, _statsSystem, playerEntity, 1f, "a cave bat", entity);
                        if (damage > 0f)
                        {
                            Vector2 away = playerCenter - new Vector2(batBounds.Center.X, batBounds.Center.Y);
                            if (away.LengthSquared() > 0.001f)
                            {
                                away.Normalize();
                                world.AddComponent(playerEntity, new KnockbackComponent(away * 7f, 10f));
                                world.AddComponent(entity, new KnockbackComponent(-away * 4f, 8f));
                            }
                        }
                    }
                }

                world.AddComponent(entity, bat);
                world.AddComponent(entity, position);
                world.AddComponent(entity, velocity);
            }
        }

        private static Vector2 FindNavigableDirection(Vector2 desired, PositionComponent position, ColliderComponent collider, DigWorldComponent digWorld)
        {
            Span<float> offsets = stackalloc float[] { 0f, 0.35f, -0.35f, 0.7f, -0.7f, 1.05f, -1.05f, 1.4f, -1.4f, 1.75f, -1.75f };

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector2 candidate = Rotate(desired, offsets[i]);
                if (!WouldCollide(position, collider, digWorld, candidate))
                    return candidate;
            }

            return Vector2.Zero;
        }

        private static bool WouldCollide(PositionComponent position, ColliderComponent collider, DigWorldComponent digWorld, Vector2 direction)
        {
            if (direction.LengthSquared() < 0.0001f)
                return false;

            Vector2 probe = direction * 5f;
            var bounds = DigWorldUtils.GetBounds(position, collider);
            bounds.Offset((int)MathF.Round(probe.X), (int)MathF.Round(probe.Y));
            var padded = new Rectangle(bounds.X - 2, bounds.Y - 2, bounds.Width + 4, bounds.Height + 4);
            return DigWorldUtils.CollidesWithTerrain(digWorld, padded);
        }

        private static Vector2 Rotate(Vector2 value, float radians)
        {
            float cos = MathF.Cos(radians);
            float sin = MathF.Sin(radians);
            return new Vector2(value.X * cos - value.Y * sin, value.X * sin + value.Y * cos);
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
