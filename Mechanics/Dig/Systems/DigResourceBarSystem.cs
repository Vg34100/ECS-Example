using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    public class DigResourceBarSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (DigFeedbackUtils.IsHitStopActive(world))
                return;

            if (!DigWorldUtils.TryGetWorld(world, out _, out var digWorld))
                return;

            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent, ShapeComponent>())
            {
                var bar = world.GetComponent<DigResourceBarComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                var collider = world.GetComponent<ColliderComponent>(entity);
                var shape = world.GetComponent<ShapeComponent>(entity);

                bar.HitFlashTimer = System.Math.Max(0f, bar.HitFlashTimer - deltaTime);

                MoveBar(world, entity, ref bar, ref position, collider, digWorld, deltaTime);
                UpdateVisual(ref shape, collider, bar, position);

                world.AddComponent(entity, bar);
                world.AddComponent(entity, position);
                world.AddComponent(entity, shape);
            }
        }

        private static void MoveBar(World world, Entity self, ref DigResourceBarComponent bar, ref PositionComponent position, ColliderComponent collider, DigWorldComponent digWorld, float deltaTime)
        {
            var bounds = DigWorldUtils.GetBounds(position, collider);
            var below = bounds;
            below.Offset(0, 1);
            if (DigWorldUtils.CollidesWithTerrain(digWorld, below) || CollidesWithAnotherBar(world, self, below))
            {
                bar.RemainderY = 0f;
                return;
            }

            bar.RemainderY += 38f * deltaTime;
            int move = (int)System.MathF.Floor(bar.RemainderY);
            if (move <= 0)
                return;

            bar.RemainderY -= move;
            while (move-- > 0)
            {
                position.Value.Y += 1f;
                bounds = DigWorldUtils.GetBounds(position, collider);
                if (DigWorldUtils.CollidesWithTerrain(digWorld, bounds) || CollidesWithAnotherBar(world, self, bounds))
                {
                    position.Value.Y -= 1f;
                    bar.RemainderY = 0f;
                    break;
                }
            }
        }

        private static bool CollidesWithAnotherBar(World world, Entity self, Rectangle bounds)
        {
            foreach (var entity in world.Query<DigResourceBarComponent, PositionComponent, ColliderComponent>())
            {
                if (entity.Id == self.Id)
                    continue;
                var other = DigWorldUtils.GetBounds(world.GetComponent<PositionComponent>(entity), world.GetComponent<ColliderComponent>(entity));
                if (other.Intersects(bounds))
                    return true;
            }
            return false;
        }

        private static void UpdateVisual(ref ShapeComponent shape, ColliderComponent collider, DigResourceBarComponent bar, PositionComponent position)
        {
            int noise = Hash((int)position.Value.X, (int)position.Value.Y);
            int shade = (noise & 9) - 4;
            Color baseColor = bar.Type == DigResourceBarType.Gold
                ? new Color(246 + shade, 194 + shade, 68)
                : new Color(156 + shade, 116 + shade, 96 + shade);

            if ((noise % 5) == 0)
                baseColor = Lighten(baseColor, bar.Type == DigResourceBarType.Gold ? 22 : 14);
            else if ((noise % 7) == 0)
                baseColor = Darken(baseColor, 16);

            float healthT = bar.MaxHitPoints <= 0 ? 0f : (float)bar.HitPoints / bar.MaxHitPoints;
            var damaged = Color.Lerp(new Color(90, 70, 60), baseColor, healthT);
            shape.Color = bar.HitFlashTimer > 0f ? Color.White : damaged;
            shape.Size = new Vector2(collider.Bounds.Width, System.Math.Max(1, collider.Bounds.Height - (bar.MaxHitPoints - bar.HitPoints)));
        }

        private static int Hash(int x, int y)
        {
            unchecked
            {
                int h = 1847;
                h = (h * 397) ^ x;
                h = (h * 397) ^ y;
                h ^= h >> 13;
                h *= 1274126177;
                return h & 0x7fffffff;
            }
        }

        private static Color Lighten(Color color, int amount)
        {
            return new Color(
                System.Math.Min(255, color.R + amount),
                System.Math.Min(255, color.G + amount),
                System.Math.Min(255, color.B + amount),
                color.A);
        }

        private static Color Darken(Color color, int amount)
        {
            return new Color(
                System.Math.Max(0, color.R - amount),
                System.Math.Max(0, color.G - amount),
                System.Math.Max(0, color.B - amount),
                color.A);
        }
    }
}
