using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Story;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Arcade Hard Mode: toggled on the Arcade loadout screen, saved in the meta save. Never applies to Story.
    /// Effects: HARD MODE boss variants (ArenaBossSystem / ArenaBossRecipes), waves 50% larger, score x1.5.
    /// </summary>
    public static class ArenaHardMode
    {
        /// <summary>Normal waves spawn this many times as many enemies.</summary>
        public const float WaveSizeMultiplier = 1.5f;
        /// <summary>Run score multiplier (stacks with Score Relay).</summary>
        public const float ScoreMultiplier = 1.5f;

        public static bool IsEnabled(World world)
        {
            foreach (var entity in world.Query<ArenaMetaProgressionComponent>())
                return world.GetComponent<ArenaMetaProgressionComponent>(entity).HardMode;
            return false;
        }

        /// <summary>Hard Mode is on and the current run is Arcade (or the sandbox), not Story.</summary>
        public static bool IsActive(World world) => IsEnabled(world) && !ArenaStorySystem.IsInStoryRun(world);
    }
}
