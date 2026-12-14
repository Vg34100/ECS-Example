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
            var chained = new List<(Vector2 Center, AreaDamageComponent Area)>();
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
                        Vector2 targetPosition = world.GetComponent<PositionComponent>(target).Value;
                        if (Vector2.DistanceSquared(center, targetPosition) > area.Radius * area.Radius) continue;
                        _stats.ApplyDamage(world, target, area.Damage, attack);
                        if (area.ChainLinks > 0 && world.TryGetComponent<StatsComponent>(target, out var after) && (after.IsDead || after.Health <= 0f))
                        {
                            var link = new AreaDamageComponent(area.Radius, area.Damage, area.TargetFaction, .08f, area.VisualLifetime) { ChainLinks = area.ChainLinks - 1 };
                            chained.Add((targetPosition, link));
                        }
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
            // Chain links are created after the loops (never inside a live query); they keep the parent's look.
            foreach (var (center, link) in chained)
            {
                var blast = world.CreateEntity();
                world.AddComponent(blast, new PositionComponent(center.X, center.Y));
                world.AddComponent(blast, new AreaEffectVisualComponent());
                world.AddComponent(blast, link);
            }
        }
    }
}
