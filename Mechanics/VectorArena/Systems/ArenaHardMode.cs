using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Arcade Hard Mode is the second boss loop, not a setting: once the last boss of the rotation (the wave-25 Insect)
    /// is defeated, every boss returns as its HARD MODE version (ArenaBossSystem / ArenaBossRecipes). VOLTAGE tier 5
    /// (HARD BOSSES) brings the hard versions forward to the first loop. Never applies to Story. In the sandbox, its own
    /// HARD MODE BOSSES toggle (off by default) decides.
    /// The meta save still has a <c>HardMode</c> field from the old loadout toggle: it is kept for the save format and ignored.
    /// </summary>
    public static class ArenaHardMode
    {
        /// <summary>A boss scheduled on <paramref name="wave"/> spawns as its HARD MODE version.</summary>
        public static bool BossesHardAtWave(World world, int wave)
        {
            if (ArenaSandboxTools.TryGetHardMode(world, out bool sandboxHard)) return sandboxHard;
            if (ArenaStorySystem.IsInStoryRun(world)) return false;
            return ArenaBossSystem.LoopForWave(wave) >= 1 || ArenaVoltageRun.HardBosses(world);
        }

        /// <summary>Bosses spawned now (at the run's current wave) use their HARD MODE version.</summary>
        public static bool BossesHard(World world) => BossesHardAtWave(world, ArenaVoltageRun.TryGetRun(world, out _, out var run) ? run.Wave : 0);

        /// <summary>The Arcade run is in Hard Mode: the first loop's last boss is down (or the run is already on loop 2).
        /// Drives the HUD tag and the game-over header. Never in Story or the sandbox.</summary>
        public static bool InHardLoop(World world)
        {
            if (ArenaStorySystem.IsInStoryRun(world) || ArenaSandboxTools.IsActive(world)) return false;
            return ArenaVoltageRun.TryGetRun(world, out _, out var run) && InHardLoop(run);
        }

        public static bool InHardLoop(in ArenaRunComponent run) => run.HardLoopReached || ArenaBossSystem.LoopForWave(run.Wave) >= 1;

        /// <summary>A HARD MODE boss killed here counts as a hard kill in the Codex (Arcade and sandbox; Story bosses built
        /// with hard numbers do not).</summary>
        public static bool CreditsHardKills(World world) => !ArenaStorySystem.IsInStoryRun(world);
    }
}
