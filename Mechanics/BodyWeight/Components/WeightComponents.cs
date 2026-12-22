using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BodyWeight.Components
{
    /// <summary>A body that switches between a light and a heavy state (see <see cref="Data.WeightProfile"/>).</summary>
    public struct WeightStateComponent
    {
        public bool Heavy;
        /// <summary>Seconds until the state can be switched again.</summary>
        public float Cooldown;
        /// <summary>Seconds since the last switch (for presentation).</summary>
        public float SinceSwitch;
    }

    /// <summary>A rectangle of moving air (an air current) that pushes light bodies (world pixels, force in px/s).</summary>
    public struct AirCurrentComponent
    {
        public Rectangle Area;
        public Vector2 Force;
        public AirCurrentComponent(Rectangle area, Vector2 force) { Area = area; Force = force; }
    }
}
