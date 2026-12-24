namespace ECS_Base.Mechanics.SideScroller.Components
{
    public enum CurlState : byte { Walk, Curl, Roll, Uncurl }

    /// <summary>
    /// A walker that curls into a ball when the target comes close (spooked), then rolls: downhill if it stands on a
    /// slope, else away from the target; faster going downhill; bounces back once off a wall; then uncurls and walks on.
    /// Needs a <see cref="PatrolWalkerComponent"/> and a tuning; run <see cref="Systems.CurlRollerSystem"/> after
    /// <see cref="Systems.SideScrollerAiSystem"/> (it overrides the walker's intent while curled).
    /// </summary>
    public struct CurlRollerComponent
    {
        public float SpookRange, SpookHeight;
        public float CurlTime, RollTime, UncurlTime;
        public float WalkSpeed, RollSpeed;
        /// <summary>Roll speed multiplier while the floor ahead goes down.</summary>
        public float DownhillBoost;
        /// <summary>Seconds after uncurling before it can be spooked again.</summary>
        public float Calm;

        public CurlState State;
        public float Timer;
        public int RollDirection;
        public bool Bounced;

        public CurlRollerComponent(float walkSpeed, float rollSpeed, float spookRange = 64f)
        {
            this = default;
            WalkSpeed = walkSpeed;
            RollSpeed = rollSpeed;
            SpookRange = spookRange;
            SpookHeight = 40f;
            CurlTime = 0.3f;
            RollTime = 2.2f;
            UncurlTime = 0.5f;
            DownhillBoost = 1.6f;
            Calm = 1.5f;
        }

        /// <summary>Curled up (a ball): games make it bonk-proof then.</summary>
        public readonly bool Balled => State != CurlState.Walk;
    }
}
