using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Input.Rumble;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>VECTOR rumble cues that are not tied to one gameplay system (strengths in <see cref="ArenaJuiceTuning"/>).</summary>
    public static class ArenaRumbleEvents
    {
        /// <summary>Settings > RUMBLE changed: a short pulse at the new strength.</summary>
        public static void Preview(World world) => Rumble.Request(world, ArenaJuiceTuning.Preview);
    }
}
