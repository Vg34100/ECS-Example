using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Components
{
    /// <summary>
    /// Idle random walk: a new heading (or a pause) every <see cref="MinInterval"/>-<see cref="MaxInterval"/> seconds.
    /// While <see cref="EngageRange"/> &gt; 0 and the target is closer than that, wandering stops and the other
    /// movement components take over (see <see cref="Systems.WanderSystem"/>).
    /// </summary>
    public struct WanderComponent
    {
        public float Speed;
        public float MinInterval;
        public float MaxInterval;
        /// <summary>Chance (0..1) that a new leg is a pause instead of a walk.</summary>
        public float PauseChance;
        /// <summary>0 = always wander; otherwise wander only while the target is farther than this.</summary>
        public float EngageRange;
        public Vector2 Heading;
        public float Timer;
        /// <summary>Set by the system: the target is within <see cref="EngageRange"/> this frame.</summary>
        public bool Engaged;

        public WanderComponent(float speed, float minInterval = 0.8f, float maxInterval = 2f, float pauseChance = 0.25f, float engageRange = 0f)
        {
            Speed = speed; MinInterval = minInterval; MaxInterval = maxInterval; PauseChance = pauseChance; EngageRange = engageRange;
            Heading = Vector2.Zero; Timer = 0f; Engaged = false;
        }

        /// <summary>Reverse the heading (bumped into a wall).</summary>
        public void Bounce() => Heading = -Heading;
    }
}
