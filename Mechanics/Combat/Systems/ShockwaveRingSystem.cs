using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Grows <see cref="ShockwaveRingComponent"/>s, damages targets the rim crosses, removes finished rings.</summary>
    public class ShockwaveRingSystem
    {
        private readonly StatsSystem _stats;
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, Entity, Vector2> _onTargetDamaged;

        /// <param name="onTargetDamaged">Optional prototype reaction (target, outward direction), e.g. hurt feedback.</param>
        public ShockwaveRingSystem(StatsSystem stats, Func<World, bool> isSuspended = null, Action<World, Entity, Vector2> onTargetDamaged = null)
        {
            _stats = stats;
            _isSuspended = isSuspended;
            _onTargetDamaged = onTargetDamaged;
        }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            var remove = new List<Entity>();
            foreach (var entity in world.Query<ShockwaveRingComponent, PositionComponent>().ToList())
            {
                var ring = world.GetComponent<ShockwaveRingComponent>(entity);
                if (ring.Delay > 0f) { ring.Delay -= deltaTime; world.AddComponent(entity, ring); continue; }
                ring.Radius += ring.Speed * deltaTime;
                Vector2 center = world.GetComponent<PositionComponent>(entity).Value;
                if (!ring.HasHit)
                {
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>().ToList())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != ring.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                        Vector2 point = EntityBounds.Center(world, target, world.GetComponent<PositionComponent>(target).Value);
                        if (!Touches(ring, center, point)) continue;
                        Vector2 outward = point - center;
                        if (_stats.ApplyDamage(world, target, ring.Damage, entity) > 0f)
                        {
                            ring.HasHit = true;
                            _onTargetDamaged?.Invoke(world, target, outward.LengthSquared() > .001f ? Vector2.Normalize(outward) : Vector2.UnitX);
                        }
                    }
                }
                if (ring.Radius >= ring.MaxRadius) remove.Add(entity); else world.AddComponent(entity, ring);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }

        /// <summary>Is <paramref name="point"/> on the rim (and not in the gap)? Pure, for tests.</summary>
        public static bool Touches(ShockwaveRingComponent ring, Vector2 center, Vector2 point)
        {
            if (!ring.IsExpanding) return false;
            Vector2 offset = point - center;
            float distance = offset.Length();
            if (MathF.Abs(distance - ring.Radius) > ring.Thickness * .5f) return false;
            return !InGap(ring, MathF.Atan2(offset.Y, offset.X));
        }

        public static bool InGap(ShockwaveRingComponent ring, float angle)
        {
            if (ring.GapWidth <= 0f) return false;
            float delta = MathHelper.WrapAngle(angle - ring.GapAngle);
            return MathF.Abs(delta) <= ring.GapWidth * .5f;
        }
    }
}
