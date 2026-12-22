using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Components
{
    public enum SurfacePhase : byte { Hidden, Rising, Exposed, Sinking }

    /// <summary>
    /// Burrowing / hiding cycle: Hidden (moves underground toward a spot near its target, can't be hit) -> Rising
    /// (the tell) -> Exposed (can be hit, may attack) -> Sinking -> Hidden. <see cref="Systems.SurfaceCycleSystem"/>
    /// runs it and keeps <see cref="Stats.Components.StatsComponent.InvulnerableOverride"/> on while hidden.
    /// </summary>
    public struct SurfaceCycleComponent
    {
        public SurfacePhase Phase;
        public float Timer;
        public float HiddenSeconds;
        public float RiseSeconds;
        public float ExposedSeconds;
        public float SinkSeconds;
        /// <summary>Surfaces this far from the target (in a random direction).</summary>
        public float SurfaceDistance;
        /// <summary>Underground travel speed toward the chosen spot.</summary>
        public float TunnelSpeed;
        public Vector2 SurfaceSpot;

        public SurfaceCycleComponent(float hidden, float rise, float exposed, float sink, float surfaceDistance, float tunnelSpeed)
        {
            Phase = SurfacePhase.Hidden;
            Timer = hidden;
            HiddenSeconds = hidden; RiseSeconds = rise; ExposedSeconds = exposed; SinkSeconds = sink;
            SurfaceDistance = surfaceDistance; TunnelSpeed = tunnelSpeed;
            SurfaceSpot = Vector2.Zero;
        }

        /// <summary>0..1 through the current phase (for art: how far out of the ground).</summary>
        public readonly float PhaseProgress
        {
            get
            {
                float length = Phase switch { SurfacePhase.Hidden => HiddenSeconds, SurfacePhase.Rising => RiseSeconds, SurfacePhase.Exposed => ExposedSeconds, _ => SinkSeconds };
                return length <= 0f ? 1f : Microsoft.Xna.Framework.MathHelper.Clamp(1f - Timer / length, 0f, 1f);
            }
        }

        public readonly bool CanBeHit => Phase == SurfacePhase.Exposed || Phase == SurfacePhase.Rising;
    }
}
