namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>Which game loop a Dig world runs: the main debt loop or one of the variant prototypes.</summary>
    public enum DigMode
    {
        /// <summary>Main loop: a shift of room-template levels; at every lift CLOCK OUT (bank) or GO DEEPER; iron buys upgrades in the hub; pay the debt.</summary>
        Main,
        /// <summary>Variant DIVE: oxygen drains, score = depth, a perk pick every 25 m. No hub.</summary>
        Dive,
        /// <summary>Variant CONTRACT: days on a dig site, haul banked at the lift toward a quota due after the last day. Contracts chain (DigContractRules).</summary>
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
        /// <summary>Main loop: the shift so far (null = a fresh shift starting at level 1).</summary>
        public DigShiftState Shift;
        /// <summary>DIVE: the dive so far (null = a fresh dive from the first segment).</summary>
        public DigDiveState Dive;
        /// <summary>CONTRACT: the contract so far (null = a fresh contract <see cref="Level"/>).</summary>
        public DigContractState Contract;

        public DigScreenRequest(DigScreen screen, DigMode mode, int seed = 0, int level = 1) { Screen = screen; Mode = mode; Seed = seed; Level = level; Shift = null; Dive = null; Contract = null; }
    }

    /// <summary>What the Dig flow asks of the game (Game1 in the real game, a fake in tests).</summary>
    public interface IDigHost
    {
        void Request(DigScreenRequest request);
        void Quit();
    }
}
