namespace ECS_Base.Mechanics.Difficulty.Components
{
    /// <summary>
    /// The difficulty tier a run is played at (on the run entity). Set once when the run starts; the prototype reads its
    /// <see cref="Data.DifficultyLadder"/> with it. <see cref="Cleared"/> is set when the run meets the prototype's clear
    /// rule; <see cref="UnlockedTier"/> is the tier that clear unlocked (0 when it unlocked nothing new).
    /// </summary>
    public struct DifficultyTierComponent
    {
        public int Tier;
        public bool Cleared;
        public int UnlockedTier;

        public DifficultyTierComponent(int tier) { Tier = tier; Cleared = false; UnlockedTier = 0; }
    }
}
