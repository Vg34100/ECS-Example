using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Combat.Systems
{
    /// <summary>Advances boss phase data and emits content-neutral action requests.</summary>
    public class BossPhaseSequenceSystem
    {
        public void Update(World world, float deltaTime)
        {
            foreach (var entity in world.Query<BossPhaseComponent, BossPhaseSequenceComponent, PositionComponent>().ToList())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                var phase = world.GetComponent<BossPhaseComponent>(entity);
                var sequence = world.GetComponent<BossPhaseSequenceComponent>(entity);
                if (sequence.ActionIds == null || sequence.ActionIds.Length == 0) continue;
                phase.Timer -= deltaTime;
                if (phase.Timer > 0f) { world.AddComponent(entity, phase); continue; }
                int index = sequence.NextIndex % sequence.ActionIds.Length;
                Vector2 direction = Vector2.UnitX;
                if (world.TryGetComponent<SeekTargetComponent>(entity, out var seek))
                {
                    var target = EntityLookup.Find(world, seek.TargetId);
                    if (target != null && world.TryGetComponent<PositionComponent>(target, out var targetPosition))
                    {
                        direction = targetPosition.Value - world.GetComponent<PositionComponent>(entity).Value;
                        if (direction.LengthSquared() > .001f) direction.Normalize(); else direction = Vector2.UnitX;
                    }
                }
                var request = world.CreateEntity();
                world.AddComponent(request, new BossActionRequestComponent(entity.Id, sequence.ActionIds[index], world.GetComponent<PositionComponent>(entity).Value, direction));
                phase.Phase = index;
                phase.Timer = sequence.Durations != null && index < sequence.Durations.Length ? sequence.Durations[index] : 1f;
                sequence.NextIndex = (index + 1) % sequence.ActionIds.Length;
                world.AddComponent(entity, phase);
                world.AddComponent(entity, sequence);
            }
        }
    }
}
