using ECS_Base.Mechanics.Navigation.Data;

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
}
