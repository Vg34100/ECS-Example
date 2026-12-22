using System;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Collision;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.AI.Systems
{
    /// <summary>
    /// Runs <see cref="WanderComponent"/>s. Run it after TargetMovementSystem: while not engaged it overwrites the
    /// velocity with the wander heading; while engaged it leaves the velocity alone. 4-way headings when
    /// <see cref="FourWay"/> (classic grid-walker look).
    /// </summary>
    public class WanderSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public bool FourWay { get; set; } = true;

        public WanderSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if (GameplayPause.IsActive(world) || (_isSuspended?.Invoke(world) ?? false)) return;
            var random = WorldRandom.Get(world);
            foreach (var entity in world.Query<WanderComponent, PositionComponent, VelocityComponent>())
            {
                if (world.TryGetComponent<StatsComponent>(entity, out var stats) && stats.IsDead) continue;
                if (world.HasComponent<ActionLockComponent>(entity)) continue;
                var wander = world.GetComponent<WanderComponent>(entity);
                wander.Engaged = false;
                if (wander.EngageRange > 0f && TargetPoint.TryResolve(world, entity, out var target))
                {
                    Vector2 self = EntityBounds.Center(world, entity, world.GetComponent<PositionComponent>(entity).Value);
                    wander.Engaged = Vector2.DistanceSquared(self, target) < wander.EngageRange * wander.EngageRange;
                }
                if (!wander.Engaged)
                {
                    wander.Timer -= deltaTime;
                    if (wander.Timer <= 0f)
                    {
                        wander.Timer = MathHelper.Lerp(wander.MinInterval, wander.MaxInterval, (float)random.NextDouble());
                        wander.Heading = random.NextDouble() < wander.PauseChance ? Vector2.Zero : RandomHeading(random, FourWay);
                    }
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    velocity.Value = wander.Heading * wander.Speed;
                    world.AddComponent(entity, velocity);
                }
                world.AddComponent(entity, wander);
            }
        }

        public static Vector2 RandomHeading(Random random, bool fourWay)
        {
            if (fourWay)
                return random.Next(4) switch { 0 => Vector2.UnitX, 1 => -Vector2.UnitX, 2 => Vector2.UnitY, _ => -Vector2.UnitY };
            float a = (float)(random.NextDouble() * MathHelper.TwoPi);
            return new Vector2(MathF.Cos(a), MathF.Sin(a));
        }
    }
}
