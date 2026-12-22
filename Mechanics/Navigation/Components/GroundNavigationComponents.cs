using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Components
{
    /// <summary>A wall on the ground plane (meters). Inactive blockers are ignored (opened gates, broken walls).</summary>
    public struct GroundBlockerComponent
    {
        public Vector2 Center;
        public Vector2 Half;
        public bool Active;
        public GroundBlockerComponent(Vector2 center, Vector2 half, bool active = true) { Center = center; Half = half; Active = active; }
    }

    /// <summary>A round body that <see cref="Systems.GroundNavigationSystem"/> keeps out of the walls.</summary>
    public struct GroundBodyComponent
    {
        public float Radius;
        /// <summary>Flying bodies (and bodies being carried / thrown) skip wall push-out.</summary>
        public bool IgnoreWalls;
        public GroundBodyComponent(float radius) { Radius = radius; IgnoreWalls = false; }
    }
}
