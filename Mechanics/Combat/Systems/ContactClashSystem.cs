using System;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>
    /// Body-to-body fights for <see cref="ContactClashComponent"/> entities: on overlap with a living target of the
    /// clasher's TargetFaction, both sides take damage (the clasher's Damage one way, the target's body damage, from the
    /// game's callback, the other), then the clasher waits its Interval. One clash per interval. Bounds are
    /// position + collider. Damage goes through StatsSystem (modifiers and i-frames apply); deaths are left to their owners.
    /// </summary>
    public class ContactClashSystem
    {
        private readonly StatsSystem _stats;
        private readonly Func<World, bool> _isSuspended;
        private readonly Func<World, Entity, float> _bodyDamageOf;
        private readonly Action<World, Entity, Entity> _onClash;

        /// <param name="bodyDamageOf">(world, target): damage the target's body deals back to the clasher (0 when null).</param>
        /// <param name="onClash">(world, clasher, target): feedback after a clash.</param>
        public ContactClashSystem(StatsSystem stats, Func<World, bool> isSuspended = null, Func<World, Entity, float> bodyDamageOf = null,
            Action<World, Entity, Entity> onClash = null)
        {
            _stats = stats;
            _isSuspended = isSuspended;
            _bodyDamageOf = bodyDamageOf;
            _onClash = onClash;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            // Damage can kill (and a callback may spawn effects): snapshot the clashers.
            foreach (var clasher in world.Query<ContactClashComponent, PositionComponent, ColliderComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(clasher, out var selfStats) && selfStats.IsDead) continue;
                var clash = world.GetComponent<ContactClashComponent>(clasher);
                clash.Cooldown = Math.Max(0f, clash.Cooldown - deltaTime);
                if (clash.Cooldown <= 0f)
                {
                    Rectangle bounds = Bounds(world, clasher);
                    Entity hit = null;
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent, ColliderComponent>())
                    {
                        if (target.Id == clasher.Id || world.GetComponent<FactionComponent>(target).Value != clash.TargetFaction) continue;
                        if (world.GetComponent<StatsComponent>(target).IsDead) continue;
                        if (!bounds.Intersects(Bounds(world, target))) continue;
                        hit = target;
                        break;
                    }
                    if (hit != null)
                    {
                        float back = _bodyDamageOf?.Invoke(world, hit) ?? 0f;
                        Apply(world, hit, clash.Damage, clasher);
                        if (back > 0f) Apply(world, clasher, back, hit);
                        clash.Cooldown = clash.Interval;
                        clash.Clashes++;
                        _onClash?.Invoke(world, clasher, hit);
                    }
                }
                if (world.HasComponent<ContactClashComponent>(clasher)) world.AddComponent(clasher, clash);
            }
        }

        private void Apply(World world, Entity target, float damage, Entity source)
        {
            if (_stats != null) { _stats.ApplyDamage(world, target, damage, source); return; }
            if (!world.TryGetComponent<StatsComponent>(target, out var stats)) return;
            if (world.TryGetComponent<TimedDamageModifierComponent>(target, out var modifier)) damage *= modifier.Multiplier;
            stats.TakeDamage(damage);
            world.AddComponent(target, stats);
        }

        private static Rectangle Bounds(World world, Entity entity)
        {
            var position = world.GetComponent<PositionComponent>(entity).Value;
            var collider = world.GetComponent<ColliderComponent>(entity).Bounds;
            return new Rectangle((int)position.X + collider.X, (int)position.Y + collider.Y, collider.Width, collider.Height);
        }
    }
}
