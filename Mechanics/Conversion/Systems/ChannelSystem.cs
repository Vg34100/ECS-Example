using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Conversion.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Conversion.Systems
{
    /// <summary>
    /// Runs <see cref="ChannelComponent"/>s: hold to lock the nearest valid target in range and fill the channel; release,
    /// an invalid target or leaving the break range cancels; a full channel calls the game's completion callback. The
    /// caster is slowed (<see cref="MoveSpeedMultiplierComponent"/>) only while a target is locked. Distances are centre
    /// to centre (<see cref="EntityBounds"/>). The game supplies which entities can be channelled, how long each takes,
    /// and what completing does.
    /// </summary>
    public class ChannelSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, Entity, IEnumerable<Entity>> _candidates;
        private readonly Func<World, Entity, Entity, bool> _isValid;
        private readonly Func<World, Entity, Entity, float> _durationFor;
        private readonly Action<World, Entity, Entity> _onComplete;
        private readonly Action<World, Entity, Entity> _onRejected;

        /// <param name="isSuspended">True while gameplay is paused: progress holds (nothing cancels or completes).</param>
        /// <param name="candidates">(world, caster): entities a channel may start on.</param>
        /// <param name="isValid">(world, caster, target): may this target still be channelled (checked every frame).</param>
        /// <param name="durationFor">(world, caster, target): seconds the channel takes, fixed when it locks on.</param>
        /// <param name="onComplete">(world, caster, target): the channel finished.</param>
        /// <param name="onRejected">(world, caster, target): the target refused it (<see cref="RewriteRejectComponent"/>).</param>
        public ChannelSystem(Func<World, bool> isSuspended, Func<World, Entity, IEnumerable<Entity>> candidates,
            Func<World, Entity, Entity, bool> isValid, Func<World, Entity, Entity, float> durationFor, Action<World, Entity, Entity> onComplete,
            Action<World, Entity, Entity> onRejected = null)
        {
            _onRejected = onRejected;
            _isSuspended = isSuspended ?? (_ => false);
            _candidates = candidates ?? ((_, _) => Enumerable.Empty<Entity>());
            _isValid = isValid ?? ((_, _, _) => true);
            _durationFor = durationFor ?? ((_, _, _) => 1f);
            _onComplete = onComplete;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || _isSuspended(world)) return;
            // Completing may create or remove entities: snapshot.
            foreach (var caster in world.Query<ChannelComponent, PositionComponent>().ToList())
            {
                var channel = world.GetComponent<ChannelComponent>(caster);
                Step(world, caster, ref channel, deltaTime);
                if (!world.GetEntities().Contains(caster)) continue;
                world.AddComponent(caster, channel);
                if (channel.IsChanneling && channel.MoveMultiplier < 1f) world.AddComponent(caster, new MoveSpeedMultiplierComponent(channel.MoveMultiplier));
                else world.RemoveComponent<MoveSpeedMultiplierComponent>(caster);
            }
        }

        private void Step(World world, Entity caster, ref ChannelComponent channel, float deltaTime)
        {
            if (!channel.Held)
            {
                if (channel.IsChanneling) channel.Cancels++;
                Reset(ref channel);
                channel.AwaitRelease = false;
                return;
            }
            if (channel.AwaitRelease) return;

            Vector2 self = Center(world, caster);
            Entity target = channel.IsChanneling ? EntityLookup.Find(world, channel.TargetId) : null;
            if (channel.IsChanneling && (target == null || !_isValid(world, caster, target) ||
                                         Vector2.Distance(self, Center(world, target)) > channel.BreakRange))
            {
                channel.Cancels++;
                Reset(ref channel);
                target = null;
            }
            if (target == null)
            {
                target = Nearest(world, caster, self, channel.Range);
                if (target == null) return;
                channel.TargetId = target.Id;
                channel.Progress = 0f;
                channel.Duration = Math.Max(.01f, _durationFor(world, caster, target));
            }

            channel.Progress += deltaTime;
            // A target that refuses (RewriteRejectComponent): the channel breaks partway, visibly, and waits for a release.
            if (world.TryGetComponent<RewriteRejectComponent>(target, out var reject) && channel.Progress + 1e-5f >= reject.BreakAfter)
            {
                channel.Rejections++;
                Reset(ref channel);
                channel.AwaitRelease = true;
                _onRejected?.Invoke(world, caster, target);
                return;
            }
            if (channel.Progress + 1e-5f < channel.Duration) return;
            channel.Completions++;
            Reset(ref channel);
            channel.AwaitRelease = true;
            _onComplete?.Invoke(world, caster, target);
        }

        private Entity Nearest(World world, Entity caster, Vector2 self, float range)
        {
            Entity best = null;
            float bestDistance = range * range;
            foreach (var candidate in _candidates(world, caster).ToList())
            {
                if (candidate == null || candidate.Id == caster.Id || !world.HasComponent<PositionComponent>(candidate)) continue;
                if (!_isValid(world, caster, candidate)) continue;
                float distance = Vector2.DistanceSquared(self, Center(world, candidate));
                if (distance <= bestDistance) { bestDistance = distance; best = candidate; }
            }
            return best;
        }

        private static void Reset(ref ChannelComponent channel)
        {
            channel.TargetId = -1;
            channel.Progress = 0f;
            channel.Duration = 0f;
        }

        public static Vector2 Center(World world, Entity entity) =>
            EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
    }
}
