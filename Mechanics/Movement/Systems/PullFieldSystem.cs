using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Movement.Systems
{
    /// <summary>
    /// Drags bodies (anything with a position, a velocity and a faction, alive) toward active <see cref="PullFieldComponent"/>s
    /// of the matching faction. Moves positions directly (after movement, before collision resolves walls), so input
    /// still steers but has to fight the pull. Optional gate: <paramref name="isSuspended"/>.
    /// </summary>
    public class PullFieldSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public PullFieldSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime) => Step(world, deltaTime, _isSuspended);

        public static void Step(World world, float deltaTime, Func<World, bool> isSuspended = null)
        {
            if (deltaTime <= 0f || GameplayPause.IsActive(world) || (isSuspended?.Invoke(world) ?? false)) return;
            var fields = new List<(Entity Entity, Vector2 Center, PullFieldComponent Field)>();
            foreach (var e in world.Query<PullFieldComponent, PositionComponent>())
            {
                var field = world.GetComponent<PullFieldComponent>(e);
                if (!field.Active) continue;
                fields.Add((e, EntityBounds.Center(world, e, world.GetComponent<PositionComponent>(e).Value), field));
            }
            if (fields.Count == 0) return;
            foreach (var body in world.Query<PositionComponent, VelocityComponent, FactionComponent>().ToList())
            {
                if (world.HasComponent<PullFieldComponent>(body)) continue;
                if (world.HasComponent<AnchoredComponent>(body)) continue;
                if (world.TryGetComponent<StatsComponent>(body, out var stats) && stats.IsDead) continue;
                var faction = world.GetComponent<FactionComponent>(body).Value;
                var position = world.GetComponent<PositionComponent>(body);
                Vector2 center = EntityBounds.Center(world, body, position.Value);
                Vector2 move = Vector2.Zero;
                foreach (var (_, fieldCenter, field) in fields)
                {
                    if (field.Pulls != faction) continue;
                    Vector2 toward = fieldCenter - center;
                    float distance = toward.Length();
                    float speed = field.SpeedAt(distance);
                    if (speed <= 0f) continue;
                    move += toward / distance * Math.Min(speed * deltaTime, distance - field.CoreRadius);
                }
                if (move == Vector2.Zero) continue;
                position.Value += move;
                world.AddComponent(body, position);
            }
        }

        /// <summary>Bodies of the field's faction inside its core right now.</summary>
        public static List<Entity> InCore(World world, Entity fieldEntity)
        {
            var result = new List<Entity>();
            if (!world.TryGetComponent<PullFieldComponent>(fieldEntity, out var field) || !world.TryGetComponent<PositionComponent>(fieldEntity, out var p)) return result;
            Vector2 c = EntityBounds.Center(world, fieldEntity, p.Value);
            float reach = field.CoreRadius + 16f;
            foreach (var body in world.Query<PositionComponent, FactionComponent>())
            {
                if (body == fieldEntity || world.GetComponent<FactionComponent>(body).Value != field.Pulls) continue;
                if (world.TryGetComponent<StatsComponent>(body, out var stats) && stats.IsDead) continue;
                Vector2 b = EntityBounds.Center(world, body, world.GetComponent<PositionComponent>(body).Value);
                if (Vector2.DistanceSquared(b, c) <= reach * reach) result.Add(body);
            }
            return result;
        }
    }
}
