using ECS_Base.Mechanics.Challenges.Data;

namespace ECS_Base.Mechanics.Challenges.Components
{
    /// <summary>
    /// The current run's challenge counters, on the game's run entity (per world, so parallel worlds never share run
    /// state). <see cref="Run"/> is a reference: counting through it needs no write-back.
    /// </summary>
    public struct ChallengeRunComponent
    {
        public ChallengeRun Run;
        public ChallengeRunComponent(ChallengeRun run) { Run = run; }
    }
}
