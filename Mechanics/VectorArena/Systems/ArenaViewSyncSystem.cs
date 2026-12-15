using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Last update system: re-syncs the front-end and level-up menus when a later system opened a screen this frame
    /// (game over, Story FAILED / debrief, level-up). The menu systems run early in the pipeline, but the backdrop
    /// (ArenaMenuScreenSystem) and the hidden HUD read the raw state in the same frame's Draw, so the menu used to
    /// appear one frame late: a dark, empty frame on every game over and level-up (findings.md "Dark flash").
    /// Only re-syncs when the screen state changed since the early pass.
    /// </summary>
    public class ArenaViewSyncSystem
    {
        private readonly ArenaMetaSystem _meta;
        private readonly ArenaProgressionSystem _progression;

        public ArenaViewSyncSystem(ArenaMetaSystem meta, ArenaProgressionSystem progression)
        {
            _meta = meta;
            _progression = progression;
        }

        public void Update(World world)
        {
            _meta?.SyncViewsIfChanged(world);
            _progression?.SyncViewsIfChanged(world);
        }
    }
}
