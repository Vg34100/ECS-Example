namespace ECS_Base.Mechanics.Campaign.Data
{
    /// <summary>What changed in a <see cref="HiddenObjective"/> this step (each happens once per attempt).</summary>
    public enum HiddenObjectiveEvent { None, FirstNear, Earned, Failed }

    /// <summary>
    /// A secret objective inside a level: the player gets near it, then earns it (or breaks it). Pure state, no game
    /// references; the game decides what "near", "earned" and "failed" mean and reacts to the returned events.
    /// Earned and failed are final for the attempt (failing first means it can no longer be earned).
    /// </summary>
    public struct HiddenObjective
    {
        public bool Near, Earned, Failed;
        /// <summary>Progress for a counter (cores destroyed, allies alive), and its target (0 = no counter).</summary>
        public int Progress, Target;

        public bool Open => !Earned && !Failed;

        /// <summary>Marks the player as near. Returns FirstNear the first time.</summary>
        public HiddenObjectiveEvent NoteNear()
        {
            if (Near) return HiddenObjectiveEvent.None;
            Near = true;
            return HiddenObjectiveEvent.FirstNear;
        }

        /// <summary>Earns it (implies near). Returns Earned once; nothing after a failure.</summary>
        public HiddenObjectiveEvent Earn()
        {
            if (!Open) return HiddenObjectiveEvent.None;
            Near = true;
            Earned = true;
            return HiddenObjectiveEvent.Earned;
        }

        /// <summary>Breaks it for this attempt. Returns Failed once; nothing after it was earned.</summary>
        public HiddenObjectiveEvent Fail()
        {
            if (!Open) return HiddenObjectiveEvent.None;
            Failed = true;
            return HiddenObjectiveEvent.Failed;
        }

        /// <summary>Sets the counter and earns it when it reaches the target.</summary>
        public HiddenObjectiveEvent Count(int progress, int target)
        {
            Progress = progress;
            Target = target;
            return target > 0 && progress >= target ? Earn() : HiddenObjectiveEvent.None;
        }
    }
}
