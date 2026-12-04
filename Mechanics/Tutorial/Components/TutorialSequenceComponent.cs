namespace ECS_Base.Mechanics.Tutorial.Components
{
    /// <summary>A running (or finished) tutorial. Steps live in the <see cref="Systems.TutorialSequenceSystem"/> that owns it.</summary>
    public struct TutorialSequenceComponent
    {
        public int StepIndex;
        /// <summary><see cref="Data.TutorialStep.Id"/> of the current step (empty before the first step starts).</summary>
        public string StepId;
        /// <summary>Seconds spent on the current step (unsuspended time only).</summary>
        public float StepTime;
        public float Progress;
        public bool Entered;
        public bool StepDone;
        public float DoneTimer;
        public bool Finished;
        public bool Skipped;
    }
}
