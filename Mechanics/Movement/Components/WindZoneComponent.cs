using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Components
{
    public struct WindZoneComponent
    {
        public Vector2 ForceVector;
        public Rectangle ZoneArea;
        public bool GlidingOnly;

        public WindZoneComponent(Vector2 forceVector, Rectangle zoneArea, bool glidingOnly = false)
        {
            ForceVector = forceVector;
            ZoneArea = zoneArea;
            GlidingOnly = glidingOnly;
        }

        public static WindZoneComponent CreateUpdraft(Rectangle area, float upwardForce = 580f)
        {
            return new WindZoneComponent(new Vector2(0f, -upwardForce), area, glidingOnly: false);
        }
    }
}
