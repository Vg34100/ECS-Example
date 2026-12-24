using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    public enum DropHazardState : byte { Hanging, Shaking, Falling, Shattered, Regrowing }

    /// <summary>
    /// Something hanging from a ceiling (an icicle, a loose stone): when the target passes under it (in sight, within
    /// <see cref="TriggerHalfWidth"/> sideways and <see cref="TriggerDepth"/> below) it shakes for <see cref="ShakeTime"/>,
    /// falls, shatters on the first floor or water, waits <see cref="RegrowDelay"/>, then grows back over
    /// <see cref="RegrowTime"/>. Moved whole pixels by <see cref="Systems.DropHazardSystem"/> (give the body no tuning).
    /// Games make it harmful only while <see cref="Falling"/>.
    /// </summary>
    public struct DropHazardComponent
    {
        /// <summary>Hanging position (body top-left).</summary>
        public Point Home;
        public float TriggerHalfWidth, TriggerDepth;
        public float ShakeTime, Gravity, MaxFallSpeed, RegrowDelay, RegrowTime;

        public DropHazardState State;
        public float Timer;
        public float FallSpeed, FallRemainder;
        /// <summary>Set for the one frame it shattered (games burst particles, play a sound).</summary>
        public bool JustShattered;
        /// <summary>Where it shattered (body center).</summary>
        public Vector2 ShatterAt;

        public DropHazardComponent(Point home, float triggerHalfWidth = 20f, float triggerDepth = 220f)
        {
            this = default;
            Home = home;
            TriggerHalfWidth = triggerHalfWidth;
            TriggerDepth = triggerDepth;
            ShakeTime = 0.6f;
            Gravity = 900f;
            MaxFallSpeed = 420f;
            RegrowDelay = 3f;
            RegrowTime = 1.5f;
        }

        public readonly bool Falling => State == DropHazardState.Falling;
        /// <summary>0..1 grown (1 while hanging, shaking or falling).</summary>
        public readonly float Growth => State == DropHazardState.Shattered ? 0f
            : State == DropHazardState.Regrowing ? 1f - System.Math.Clamp(Timer / System.Math.Max(0.01f, RegrowTime), 0f, 1f) : 1f;
    }
}
