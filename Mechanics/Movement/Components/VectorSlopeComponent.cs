using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    public struct VectorSlopeComponent
    {
        public Vector2 PointA;
        public Vector2 PointB;
        public Color SlopeColor;

        public VectorSlopeComponent(Vector2 pointA, Vector2 pointB, Color slopeColor)
        {
            PointA = pointA;
            PointB = pointB;
            SlopeColor = slopeColor;
        }

        public float GetHeightAtX(float x)
        {
            float t = MathHelper.Clamp((x - PointA.X) / (PointB.X - PointA.X), 0f, 1f);
            return MathHelper.Lerp(PointA.Y, PointB.Y, t);
        }

        public bool IsWithinX(float x)
        {
            return x >= PointA.X && x <= PointB.X;
        }
    }
}
