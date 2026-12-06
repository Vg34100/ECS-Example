using ECS_Base.Mechanics.Navigation.Data;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Navigation.Components
{
    /// <summary>Singleton holding the world's current obstacle layout. Owned by NavigationFieldSystem.</summary>
    public struct NavigationFieldComponent
    {
        public NavigationField Field;
        public NavigationFieldComponent(NavigationField field) { Field = field; }
    }

    /// <summary>
    /// Opt-in: target-driven movement (chase, keep range, orbit) routes around static walls
    /// instead of moving in a straight line.
    /// </summary>
    public struct NavigationAgentComponent { }

    /// <summary>
    /// For entities whose velocity is set by something else (boss phase actions): fast movement
    /// slides along walls, slow movement is replaced by a short routed step toward the target.
    /// </summary>
    public struct NavigationAssistComponent
    {
        public float FastSpeed;
        public float SlowStepSpeed;
        public NavigationAssistComponent(float fastSpeed = 180f, float slowStepSpeed = 35f)
        { FastSpeed = fastSpeed; SlowStepSpeed = slowStepSpeed; }
    }

    /// <summary>
    /// A small box agents steer around without it being a collider (nothing physically stops on it): short-lived debris,
    /// rubble. Local avoidance only: agents slide round it like round a wall, but it does not block line of sight or
    /// add route corners, so obstacles that come and go every second never rebuild the route graph.
    /// </summary>
    public struct NavigationObstacleComponent
    {
        public Rectangle Bounds;
        public NavigationObstacleComponent(Rectangle bounds) { Bounds = bounds; }
    }
}
