using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BulletPatterns.Data
{
    /// <summary>Direction sets for classic bullet patterns (pure math; the game spawns and draws the shots).</summary>
    public static class BulletPatterns
    {
        /// <summary>
        /// <paramref name="count"/> directions evenly around a circle starting at <paramref name="startAngle"/>, minus the ones
        /// within <paramref name="gapWidth"/>/2 radians of <paramref name="gapAngle"/> (a ring with a safe gap; gapWidth 0 = none).
        /// </summary>
        public static List<Vector2> Ring(int count, float startAngle = 0f, float gapAngle = 0f, float gapWidth = 0f)
        {
            var directions = new List<Vector2>(Math.Max(0, count));
            for (int i = 0; i < count; i++)
            {
                float angle = startAngle + i * MathF.Tau / count;
                if (gapWidth > 0f && MathF.Abs(AngleDelta(angle, gapAngle)) < gapWidth * .5f) continue;
                directions.Add(new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            }
            return directions;
        }

        /// <summary><paramref name="count"/> directions spread over <paramref name="spread"/> radians around <paramref name="aim"/>.</summary>
        public static List<Vector2> Fan(Vector2 aim, int count, float spread)
        {
            var directions = new List<Vector2>(Math.Max(0, count));
            if (aim.LengthSquared() < 1e-6f) aim = Vector2.UnitX;
            float baseAngle = MathF.Atan2(aim.Y, aim.X);
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : i / (float)(count - 1) - .5f;
                float angle = baseAngle + t * spread;
                directions.Add(new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            }
            return directions;
        }

        /// <summary>
        /// Points on a circle of <paramref name="radius"/> around <paramref name="center"/> (lance origins): each one aims back at
        /// the center, so lines from them converge.
        /// </summary>
        public static List<(Vector2 Origin, Vector2 Direction)> Converging(Vector2 center, int count, float radius, float startAngle = 0f)
        {
            var lines = new List<(Vector2, Vector2)>(Math.Max(0, count));
            for (int i = 0; i < count; i++)
            {
                float angle = startAngle + i * MathF.Tau / count;
                var outward = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                lines.Add((center + outward * radius, -outward));
            }
            return lines;
        }

        /// <summary>Signed smallest difference a - b in (-pi, pi].</summary>
        public static float AngleDelta(float a, float b)
        {
            float d = (a - b) % MathF.Tau;
            if (d > MathF.PI) d -= MathF.Tau;
            if (d <= -MathF.PI) d += MathF.Tau;
            return d;
        }
    }
}
