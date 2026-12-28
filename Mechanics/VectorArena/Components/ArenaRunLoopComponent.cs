namespace ECS_Base.Mechanics.VectorArena.Components
{
    /// <summary>
    /// Optional: which LOOP an Arcade run is on (0 = the first pass). Whoever owns the run's finish line (vr2-finale:
    /// final boss, then CASH OUT or LOOP) adds this to any entity and raises <see cref="Loop"/> when the player loops.
    /// While no entity has it, the loop comes from the boss rotation (<c>ArenaBossSystem.LoopForWave</c>, every <c>ArenaBossRotation.FinalWave</c> waves).
    /// Read it only through <c>ArenaRunLoops.LoopFor</c>.
    /// </summary>
    public struct ArenaRunLoopComponent
    {
        public int Loop;
        public ArenaRunLoopComponent(int loop) { Loop = loop; }
    }
}
