namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>Which game loop a Dig world runs: the main debt loop or one of the variant prototypes.</summary>
    public enum DigMode
    {
        /// <summary>Main loop: dive, bank gold at terminals, extract at the surface lift; iron buys upgrades in the hub; pay the debt.</summary>
        Main,
        /// <summary>Variant DIVE: oxygen drains, score = depth, a perk pick every 25 m. No hub.</summary>
        Dive,
        /// <summary>Variant CONTRACT: short runs with a gold quota and an extraction timer. Contracts chain.</summary>
        Contract,
    }

    public enum DigScreen { Title, Hub, Run, Summary, Win }

    public enum DigRunOutcome { None, Extracted, Died, Abandoned, TimeUp }

    public enum DigObjectiveType { None, Relic, NestHeart, Depth }

    /// <summary>What to build after the next world restart.</summary>
    public struct DigScreenRequest
    {
        public DigScreen Screen;
        public DigMode Mode;
        /// <summary>Run seed; 0 = pick a fresh one.</summary>
        public int Seed;
        /// <summary>CONTRACT: contract number in the chain.</summary>
        public int Level;

        public DigScreenRequest(DigScreen screen, DigMode mode, int seed = 0, int level = 1) { Screen = screen; Mode = mode; Seed = seed; Level = level; }
    }

    /// <summary>What the Dig flow asks of the game (Game1 in the real game, a fake in tests).</summary>
    public interface IDigHost
    {
        void Request(DigScreenRequest request);
        void Quit();
    }
}
