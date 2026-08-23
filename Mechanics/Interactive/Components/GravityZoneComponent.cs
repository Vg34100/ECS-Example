using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Interactive.Components
{
    public struct GravityZoneComponent
    {
        public Rectangle ZoneArea;
        public Vector2 GravityVector;

        public GravityZoneComponent(Rectangle zoneArea, Vector2 gravityVector)
        {
            ZoneArea = zoneArea;
            GravityVector = gravityVector;
        }

        public static GravityZoneComponent CreateInvertedCave(Rectangle zoneArea)
        {
            return new GravityZoneComponent(zoneArea, new Vector2(0f, -2200f));
        }
    }

    public struct InvertedGravityStateComponent
    {
        public bool IsInverted;

        public InvertedGravityStateComponent(bool isInverted = true)
        {
            IsInverted = isInverted;
        }
    }
}
