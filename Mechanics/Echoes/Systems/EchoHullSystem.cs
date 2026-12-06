using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Echoes.Components;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Echoes.Systems
{
    /// <summary>
    /// Damaging bodies (<see cref="EchoHullComponent"/>, e.g. on a replaying echo): every step, each candidate the game
    /// lists that overlaps a hull is touched through the game's callback with the hull's damage, at most once per
    /// <see cref="EchoHullComponent.TickInterval"/> per target. The game decides what a touch does (damage, scaled for
    /// bosses; erase a shot...). Candidates are measured with <see cref="EntityBounds"/>.
    /// </summary>
    public class EchoHullSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, IEnumerable<Entity>> _candidates;
        private readonly Action<World, Entity, Entity, float> _onTouch;

        /// <param name="isSuspended">True while gameplay is paused: nothing is touched and the tick clocks stop.</param>
        /// <param name="candidates">What hulls can touch this step.</param>
        /// <param name="onTouch">(world, hull, target, damage): a target was touched.</param>
        public EchoHullSystem(Func<World, bool> isSuspended, Func<World, IEnumerable<Entity>> candidates, Action<World, Entity, Entity, float> onTouch)
        {
            _isSuspended = isSuspended ?? (_ => false);
            _candidates = candidates ?? (_ => Enumerable.Empty<Entity>());
            _onTouch = onTouch;
        }

        public void Update(World world, float deltaTime)
        {
            if (_isSuspended(world) || deltaTime <= 0f) return;
            var hulls = world.Query<EchoHullComponent, PositionComponent>().ToList();
            if (hulls.Count == 0) return;
            var targets = _candidates(world).ToList();
            foreach (var entity in hulls)
            {
                if (!world.TryGetComponent<EchoHullComponent>(entity, out var hull)) continue;
                hull.Clock += deltaTime;
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value + hull.Offset;
                foreach (var target in targets)
                {
                    if (target == entity || !EntityBounds.TryGetCenter(world, target, out var targetCenter)) continue;
                    float reach = hull.Radius + EntityBounds.Radius(world, target, 4f);
                    if (Vector2.DistanceSquared(center, targetCenter) > reach * reach) continue;
                    if (!TryTouch(ref hull, target.Id)) continue;
                    world.AddComponent(entity, hull); // the callback may read the hull
                    _onTouch?.Invoke(world, entity, target, hull.Damage);
                }
                if (world.HasComponent<EchoHullComponent>(entity)) world.AddComponent(entity, hull);
            }
        }

        /// <summary>
        /// The per-target tick limit (pure; tests drive it): true if <paramref name="targetId"/> may be touched at the hull's
        /// current clock, and if so it cannot be touched again for <see cref="EchoHullComponent.TickInterval"/> seconds.
        /// </summary>
        public static bool TryTouch(ref EchoHullComponent hull, int targetId)
        {
            hull.NextTouch ??= new Dictionary<int, float>();
            if (hull.NextTouch.TryGetValue(targetId, out float next) && hull.Clock < next - 1e-4f) return false;
            hull.NextTouch[targetId] = hull.Clock + Math.Max(0f, hull.TickInterval);
            hull.Touches++;
            if (hull.NextTouch.Count > 64)
            {
                float clock = hull.Clock;
                foreach (var stale in hull.NextTouch.Where(p => p.Value <= clock).Select(p => p.Key).ToList()) hull.NextTouch.Remove(stale);
            }
            return true;
        }
    }
}
