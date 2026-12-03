using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    public class TelegraphedHazardSystem
    {
        private readonly StatsSystem _stats;
        private readonly Action<World, Entity, Vector2> _onTargetDamaged;

        /// <param name="onTargetDamaged">Optional prototype reaction when a hazard damages a target
        /// (target, beam direction), e.g. hurt feedback.</param>
        public TelegraphedHazardSystem(StatsSystem stats, Action<World, Entity, Vector2> onTargetDamaged = null)
        {
            _stats = stats;
            _onTargetDamaged = onTargetDamaged;
        }
        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var entity in world.Query<TelegraphedLineHazardComponent, PositionComponent>())
            {
                var hazard = world.GetComponent<TelegraphedLineHazardComponent>(entity);
                if (hazard.ChargeTime > 0f) hazard.ChargeTime -= deltaTime; else hazard.ActiveTime -= deltaTime;
                if (hazard.IsActive && !hazard.HasDamaged)
                {
                    Vector2 start = world.GetComponent<PositionComponent>(entity).Value;
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != hazard.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                        Vector2 offset = world.GetComponent<PositionComponent>(target).Value - start;
                        float along = Vector2.Dot(offset, hazard.Direction);
                        if (along >= 0f && along <= hazard.Range && (offset - hazard.Direction * along).LengthSquared() <= hazard.HalfWidth * hazard.HalfWidth)
                        {
                            if (_stats.ApplyDamage(world, target, hazard.Damage, entity) > 0f)
                                _onTargetDamaged?.Invoke(world, target, hazard.Direction);
                        }
                    }
                    hazard.HasDamaged = true;
                }
                if (hazard.ActiveTime <= 0f) remove.Add(entity); else world.AddComponent(entity, hazard);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
