using System.Collections.Generic;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Generic one-shot area and line attack resolution. Visual systems may retain their own effect entities.</summary>
    public class AreaAttackSystem
    {
        private readonly StatsSystem _stats;
        public AreaAttackSystem(StatsSystem stats) { _stats = stats; }

        public void Update(World world, float deltaTime)
        {
            var remove = new List<Entity>();
            foreach (var attack in world.Query<AreaDamageComponent, PositionComponent>())
            {
                var area = world.GetComponent<AreaDamageComponent>(attack);
                if (!area.HasApplied) area.Delay -= deltaTime;
                if (!area.HasApplied && area.Delay <= 0f)
                {
                    Vector2 center = world.GetComponent<PositionComponent>(attack).Value;
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != area.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                        if (Vector2.DistanceSquared(center, world.GetComponent<PositionComponent>(target).Value) <= area.Radius * area.Radius)
                            _stats.ApplyDamage(world, target, area.Damage, attack);
                    }
                    area.HasApplied = true;
                    if (area.VisualRemaining <= 0f) remove.Add(attack);
                    else world.AddComponent(attack, area);
                }
                else if (area.HasApplied)
                {
                    area.VisualRemaining -= deltaTime;
                    if (area.VisualRemaining <= 0f) remove.Add(attack);
                    else world.AddComponent(attack, area);
                }
                else world.AddComponent(attack, area);
            }
            foreach (var attack in world.Query<LineDamageComponent, PositionComponent>())
            {
                var line = world.GetComponent<LineDamageComponent>(attack);
                if (!line.HasApplied)
                {
                    Vector2 start = world.GetComponent<PositionComponent>(attack).Value;
                    foreach (var target in world.Query<FactionComponent, StatsComponent, PositionComponent>())
                    {
                        if (world.GetComponent<FactionComponent>(target).Value != line.TargetFaction || world.GetComponent<StatsComponent>(target).IsDead) continue;
                        Vector2 offset = world.GetComponent<PositionComponent>(target).Value - start;
                        float along = Vector2.Dot(offset, line.Direction);
                        if (along >= 0f && along <= line.Range && (offset - line.Direction * along).LengthSquared() <= line.HalfWidth * line.HalfWidth)
                            _stats.ApplyDamage(world, target, line.Damage, attack);
                    }
                    line.HasApplied = true;
                }
                world.AddComponent(attack, line);
            }
            foreach (var entity in remove) world.RemoveEntity(entity);
        }
    }
}
