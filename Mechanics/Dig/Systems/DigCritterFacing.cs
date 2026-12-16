using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The way each creature is drawn facing (-1 left, 1 right, 0 = its art never flips) and a number for its current
    /// decision (state). The painter flips sprites with <see cref="Of"/>; DigAiMonitor and the tests count changes of both.
    /// </summary>
    public static class DigCritterFacing
    {
        public static int Of(World world, Entity e, DigEnemyKind kind)
        {
            switch (kind)
            {
                case DigEnemyKind.Grub: return world.TryGetComponent<DigGrubComponent>(e, out var g) && g.Facing < 0 ? -1 : 1;
                case DigEnemyKind.Thief: return world.TryGetComponent<DigThiefComponent>(e, out var t) && t.Walk.Direction < 0 ? -1 : 1;
                case DigEnemyKind.Tick: return world.TryGetComponent<DigTickComponent>(e, out var k) && k.Dropped && k.Facing < 0 ? -1 : 1;
                case DigEnemyKind.Spitter: return world.TryGetComponent<DigSpitterComponent>(e, out var s) && s.Walk.Direction < 0 ? -1 : 1;
                case DigEnemyKind.Mole: return world.TryGetComponent<DigMoleComponent>(e, out var m) && m.Facing < 0 ? -1 : 1;
                case DigEnemyKind.Slug: return world.TryGetComponent<DigSlugComponent>(e, out var sl) && sl.Walk.Direction < 0 ? -1 : 1;
                case DigEnemyKind.Crawler: return world.TryGetComponent<DigCrawlerComponent>(e, out var c) && c.Direction < 0 ? -1 : 1;
                default: return 0;
            }
        }

        public static int Decision(World world, Entity e, DigEnemyKind kind)
        {
            int hunt = world.TryGetComponent<DigHunterComponent>(e, out var h) ? (int)h.State * 10 : 0;
            switch (kind)
            {
                case DigEnemyKind.Grub: return hunt + (world.TryGetComponent<DigGrubComponent>(e, out var g) && g.Awake ? 1 : 0);
                case DigEnemyKind.Thief: return world.TryGetComponent<DigThiefComponent>(e, out var t) ? (int)t.State : 0;
                case DigEnemyKind.Tick: return world.TryGetComponent<DigTickComponent>(e, out var k) && k.Dropped ? 1 : 0;
                case DigEnemyKind.Mimic: return hunt + (world.TryGetComponent<DigMimicComponent>(e, out var mi) && mi.Awake ? 1 : 0);
                case DigEnemyKind.Spitter: return world.TryGetComponent<DigSpitterComponent>(e, out var s) ? (s.Windup > 0f ? 10 : 0) + s.Mode + 1 : 0;
                case DigEnemyKind.Mole: return world.TryGetComponent<DigMoleComponent>(e, out var m) ? (int)m.State : 0;
                case DigEnemyKind.FireBat: return world.TryGetComponent<DigFireBatComponent>(e, out var b) ? (int)b.State : 0;
                case DigEnemyKind.Worm: return world.TryGetComponent<DigWormComponent>(e, out var w) && w.Interest > 0f ? 1 : 0;
                default: return 0;
            }
        }
    }
}
