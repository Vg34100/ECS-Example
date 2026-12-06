using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Runs <see cref="LinkedBeamComponent"/>: warm-up, damage along the segment, and teardown when an end dies.</summary>
    public class LinkedBeamSystem
    {
        private readonly StatsSystem _stats;
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Vector2> _onTargetDamaged;

        /// <param name="onTargetDamaged">(world, target, push direction away from the beam): prototype hurt feedback.</param>
        public LinkedBeamSystem(StatsSystem stats, Func<World, bool> isSuspended = null, Action<World, Entity, Vector2> onTargetDamaged = null)
        {
            _stats = stats;
            _isSuspended = isSuspended;
            _onTargetDamaged = onTargetDamaged;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            var broken = new List<Entity>();
            foreach (var emitter in world.Query<LinkedBeamComponent, PositionComponent>())
            {
                if (!TryGetEnds(world, emitter, out Vector2 a, out Vector2 b)) { broken.Add(emitter); continue; }
                var beam = world.GetComponent<LinkedBeamComponent>(emitter);
                beam.Elapsed += deltaTime;
                world.AddComponent(emitter, beam);
                if (!beam.IsLive) continue;

                foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                {
                    if (world.GetComponent<FactionComponent>(target).Value != beam.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                    Vector2 center = EntityBounds.Center(world, target, world.GetComponent<PositionComponent>(target).Value);
                    float reach = beam.HalfWidth + EntityBounds.Radius(world, target) * .8f; // a little forgiving on box corners
                    Vector2 closest = ClosestPoint(a, b, center);
                    if (Vector2.DistanceSquared(center, closest) > reach * reach) continue;
                    float damage = world.TryGetComponent<BeamDamageTakenComponent>(target, out var taken) ? beam.Damage * taken.Multiplier : beam.Damage;
                    if (_stats.ApplyDamage(world, target, damage, emitter) > 0f)
                    {
                        Vector2 push = center - closest;
                        if (push.LengthSquared() < .01f) { Vector2 along = b - a; push = new Vector2(-along.Y, along.X); }
                        _onTargetDamaged?.Invoke(world, target, push.LengthSquared() > .0001f ? Vector2.Normalize(push) : Vector2.UnitY);
                    }
                }
            }
            foreach (var emitter in broken) world.RemoveComponent<LinkedBeamComponent>(emitter);
        }

        /// <summary>Beam endpoints (centres of both ends), or false when either end is dead or gone.</summary>
        public static bool TryGetEnds(World world, Entity emitter, out Vector2 a, out Vector2 b)
        {
            a = b = Vector2.Zero;
            if (!world.TryGetComponent<LinkedBeamComponent>(emitter, out var beam) || !IsAlive(world, emitter)) return false;
            Entity partner = EntityLookup.Find(world, beam.PartnerId);
            if (partner == null || !IsAlive(world, partner) || !world.TryGetComponent<PositionComponent>(partner, out var partnerPosition)) return false;
            a = EntityBounds.Center(world, emitter, world.GetComponent<PositionComponent>(emitter).Value);
            b = EntityBounds.Center(world, partner, partnerPosition.Value);
            return true;
        }

        private static bool IsAlive(World world, Entity entity) =>
            !(world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead);

        private static Vector2 ClosestPoint(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.LengthSquared();
            if (lengthSq < .0001f) return a;
            float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / lengthSq, 0f, 1f);
            return a + ab * t;
        }
    }
}
