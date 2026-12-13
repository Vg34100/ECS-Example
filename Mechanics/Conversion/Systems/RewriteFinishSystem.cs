using System;
using ECS_Base.Mechanics.Conversion.Data;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Conversion.Systems
{
    /// <summary>
    /// Runs <see cref="RewriteFinish.Update"/>: bosses with a rewrite finish are pinned at 0 health instead of dying.
    /// Place it right after the damage systems and before the system that removes the dead.
    /// </summary>
    public class RewriteFinishSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public RewriteFinishSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended ?? (_ => false); }

        public void Update(World world, float deltaTime) =>
            RewriteFinish.Update(world, deltaTime, !_isSuspended(world) && !GameplayPause.IsActive(world));
    }
}
