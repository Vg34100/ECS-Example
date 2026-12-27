using ECS_Base.Mechanics.Release.Data;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// VECTOR's demo scope (free itch.io demo): the Arcade up to VOLTAGE 3 and Story Act I. Off unless
    /// <see cref="DemoMode.Enabled"/> (launch flag --demo or demo.txt beside the exe). Modes, ships and challenges keep their
    /// own unlock rules. The limits only cap what a demo player can reach; saves are never trimmed.
    /// </summary>
    public static class VectorDemo
    {
        public static bool On => DemoMode.Enabled;
        /// <summary>Highest VOLTAGE tier the demo plays (clearing it shows the end-of-demo card instead of unlocking the next).</summary>
        public const int MaxVoltageTier = 3;
        /// <summary>Last Story act the demo plays.</summary>
        public const int LastStoryAct = 1;

        public const string EndTitle = "END OF THE DEMO";
        public const string StoryEndLine = "Thanks for playing. Acts II and III continue the story in the full game.";
        public const string ArcadeEndLine = "VOLTAGE 4 to 10 are in the full game.";
        public const string LockedLine = "In the full game.";

        /// <summary>The highest tier a player may select or unlock now (the saved one, capped in the demo).</summary>
        public static int CapTier(int unlockedTier) => On && unlockedTier > MaxVoltageTier ? MaxVoltageTier : unlockedTier;

        public static bool AllowsTier(int tier) => !On || tier <= MaxVoltageTier;
        public static bool AllowsAct(int act) => !On || act <= LastStoryAct;
    }
}
