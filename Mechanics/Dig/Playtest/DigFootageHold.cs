using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Playtest
{
    /// <summary>Footage only (scenario key <c>lineup</c>): while one exists, the creatures hold still so a still can show them side by side.</summary>
    public struct DigFootageHoldComponent
    {
    }

    public static class DigFootageHold
    {
        public static bool IsHeld(World world)
        {
            foreach (var _ in world.Query<DigFootageHoldComponent>()) return true;
            return false;
        }

        /// <summary>Puts a lineup creature in the pose it should be filmed in (awake, above ground).</summary>
        public static void PrepareForLineup(World world, Entity e, DigEnemyKind kind)
        {
            if (kind == DigEnemyKind.Grub && world.TryGetComponent<DigGrubComponent>(e, out var g)) { g.Awake = true; world.AddComponent(e, g); }
        }
    }
}
