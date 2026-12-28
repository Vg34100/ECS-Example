using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.BulletPatterns.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.BulletPatterns.Systems
{
    /// <summary>
    /// Runs <see cref="SpiralEmitterComponent"/>s: follows the owner, turns, fires a volley of evenly spaced arms each
    /// interval through the game's <c>spawn</c> delegate, and removes emitters that ran out or lost their owner.
    /// </summary>
    public class SpiralEmitterSystem
    {
        private readonly Func<World, bool> _isSuspended;
        private readonly Action<World, PatternShot> _spawn;

        public SpiralEmitterSystem(Action<World, PatternShot> spawn, Func<World, bool> isSuspended = null) { _spawn = spawn; _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            Step(world, deltaTime, _spawn);
        }

        /// <summary>One step of every emitter. Exposed for tests.</summary>
        public static void Step(World world, float deltaTime, Action<World, PatternShot> spawn)
        {
            var finished = new List<Entity>();
            var shots = new List<PatternShot>();
            foreach (var entity in world.Query<SpiralEmitterComponent, PositionComponent>().ToList())
            {
                var emitter = world.GetComponent<SpiralEmitterComponent>(entity);
                var position = world.GetComponent<PositionComponent>(entity);
                if (emitter.OwnerId >= 0) // entity ids start at 0: -1 = no owner
                {
                    Entity owner = EntityLookup.Find(world, emitter.OwnerId);
                    if (owner == null || !world.TryGetComponent<PositionComponent>(owner, out var ownerPosition) ||
                        (world.TryGetComponent<StatsComponent>(owner, out var ownerStats) && ownerStats.IsDead))
                    { finished.Add(entity); continue; }
                    position.Value = EntityBounds.Center(world, owner, ownerPosition.Value) + emitter.Offset;
                    world.AddComponent(entity, position);
                }
                emitter.Angle += emitter.TurnRate * deltaTime;
                emitter.Timer -= deltaTime;
                while (emitter.Timer <= 0f)
                {
                    emitter.Timer += emitter.Interval;
                    for (int arm = 0; arm < emitter.Arms; arm++)
                    {
                        float angle = emitter.Angle + arm * MathF.Tau / emitter.Arms;
                        shots.Add(new PatternShot(position.Value, new Vector2(MathF.Cos(angle), MathF.Sin(angle)), emitter.Speed, emitter.Damage,
                            emitter.Lifetime, arm, emitter.Volleys, emitter.Tag));
                    }
                    emitter.Volleys++;
                }
                if (!emitter.Forever)
                {
                    emitter.Remaining -= deltaTime;
                    if (emitter.Remaining <= 0f) { finished.Add(entity); continue; }
                }
                world.AddComponent(entity, emitter);
            }
            foreach (var entity in finished) world.RemoveEntity(entity);
            if (spawn != null) foreach (var shot in shots) spawn(world, shot);
        }

        /// <summary>Starts an emitter riding on <paramref name="owner"/> (or fixed at <paramref name="at"/> without one).</summary>
        public static Entity Start(World world, SpiralEmitterComponent emitter, Vector2 at)
        {
            var entity = world.CreateEntity();
            world.AddComponent(entity, new PositionComponent(at.X, at.Y));
            world.AddComponent(entity, emitter);
            return entity;
        }

        /// <summary>Stops every emitter riding on <paramref name="ownerId"/>.</summary>
        public static int StopFor(World world, int ownerId)
        {
            var stop = world.Query<SpiralEmitterComponent>().Where(e => world.GetComponent<SpiralEmitterComponent>(e).OwnerId == ownerId).ToList();
            foreach (var entity in stop) world.RemoveEntity(entity);
            return stop.Count;
        }
    }
}
