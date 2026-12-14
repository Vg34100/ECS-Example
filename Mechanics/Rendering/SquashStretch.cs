using System;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Rendering
{
    /// <summary>
    /// Area-preserving squash and stretch along any direction, for shapes that are not axis-aligned rectangles.
    /// Scaling a rotated sprite's own width/height warps it along the sprite's axes, not the motion's; this instead
    /// rotates the motion axis onto X, scales (1 + s) along it and 1 / (1 + s) across it, and rotates back, so the
    /// silhouette keeps its area and only lengthens the way it moves. A negative s squashes along the axis (the springy
    /// overshoot after a stop). Generic: no game types; a game owns the amounts and when to apply them.
    /// </summary>
    public static class SquashStretch
    {
        /// <summary>Lowest stretch accepted (a squash to 70% along the axis).</summary>
        public const float MinStretch = -.3f;

        /// <summary>(along, across) scale factors for a stretch of <paramref name="stretch"/> (their product is 1).</summary>
        public static Vector2 Factors(float stretch)
        {
            float along = 1f + Math.Max(MinStretch, stretch);
            return new Vector2(along, 1f / along);
        }

        /// <summary>The 2D transform (about the origin) that stretches along the direction at <paramref name="axisAngle"/> radians.</summary>
        public static Matrix Transform(float axisAngle, float stretch)
        {
            Vector2 f = Factors(stretch);
            // Row vectors (MonoGame): v * R(-a) puts the axis on X, S scales, R(a) turns it back.
            return Matrix.CreateRotationZ(-axisAngle) * Matrix.CreateScale(f.X, f.Y, 1f) * Matrix.CreateRotationZ(axisAngle);
        }

        /// <summary>Same transform about <paramref name="pivot"/> (a sprite's centre in world space).</summary>
        public static Matrix TransformAbout(Vector2 pivot, float axisAngle, float stretch) =>
            Matrix.CreateTranslation(-pivot.X, -pivot.Y, 0f) * Transform(axisAngle, stretch) * Matrix.CreateTranslation(pivot.X, pivot.Y, 0f);

        /// <summary>A point (relative to the pivot) after the stretch.</summary>
        public static Vector2 Apply(Vector2 point, float axisAngle, float stretch) => Vector2.Transform(point, Transform(axisAngle, stretch));

        /// <summary>
        /// Turns <paramref name="current"/> toward <paramref name="target"/> as an axis (a line, not an arrow: reversing
        /// direction never spins the stretch through 180 degrees). <paramref name="rate"/> is per second.
        /// </summary>
        public static float TurnAxis(float current, float target, float rate, float deltaTime)
        {
            float difference = MathHelper.WrapAngle(2f * (target - current)) * .5f;
            return MathHelper.WrapAngle(current + difference * MathHelper.Clamp(rate * deltaTime, 0f, 1f));
        }

        /// <summary>
        /// One step of a damped spring toward <paramref name="target"/> (semi-implicit Euler). Stiffness / damping set the
        /// feel: damping below 2 * sqrt(stiffness) overshoots once or twice before settling.
        /// </summary>
        public static void Spring(ref float value, ref float velocity, float target, float stiffness, float damping, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            velocity += ((target - value) * stiffness - velocity * damping) * deltaTime;
            value += velocity * deltaTime;
            if (value < MinStretch) { value = MinStretch; if (velocity < 0f) velocity = 0f; }
        }
    }
}
