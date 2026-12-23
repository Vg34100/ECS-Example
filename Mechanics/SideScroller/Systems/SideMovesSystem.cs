using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Steps every body that has an intent and a tuning, with whatever move add-ons it owns (<see cref="SideMoves.Step"/>).
    /// Use it INSTEAD of <see cref="SideScrollerMotionSystem"/> (bodies without add-ons move exactly as they do there).
    /// The game fills the intents before it and reads <see cref="SideScrollerBodyComponent.Events"/> and
    /// <see cref="SideMoveStateComponent.Events"/> after it.
    /// </summary>
    public sealed class SideMovesSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public SideMovesSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            var env = Environment(world);
            foreach (var entity in world.Query<SideScrollerBodyComponent, SideScrollerIntentComponent, SideScrollerTuningComponent>().ToList())
                StepEntity(world, entity, map, env, deltaTime);
        }

        public static ISideScrollerEnvironment Environment(World world)
        {
            foreach (var e in world.Query<SideScrollerEnvironmentComponent>())
                return world.GetComponent<SideScrollerEnvironmentComponent>(e).Environment;
            return null;
        }

        public static SideMoveSet MovesOf(World world, Entity entity)
        {
            var set = new SideMoveSet();
            if (world.TryGetComponent<SideClimbComponent>(entity, out var climb)) set.Climb = climb;
            if (world.TryGetComponent<SideGlideComponent>(entity, out var glide)) set.Glide = glide;
            if (world.TryGetComponent<SideDashComponent>(entity, out var dash)) set.Dash = dash;
            if (world.TryGetComponent<SideSlamComponent>(entity, out var slam)) set.Slam = slam;
            if (world.TryGetComponent<SideSwimComponent>(entity, out var swim)) set.Swim = swim;
            if (world.TryGetComponent<SideSlideComponent>(entity, out var slide)) set.Slide = slide;
            return set;
        }

        public static void StepEntity(World world, Entity entity, TileCollisionMap map, ISideScrollerEnvironment env, float dt)
        {
            var body = world.GetComponent<SideScrollerBodyComponent>(entity);
            var intent = world.GetComponent<SideScrollerIntentComponent>(entity);
            var tuning = world.GetComponent<SideScrollerTuningComponent>(entity).Tuning;
            var moves = world.TryGetComponent<SideMoveIntentComponent>(entity, out var m) ? m : default;
            var state = world.TryGetComponent<SideMoveStateComponent>(entity, out var s) ? s : default;
            bool hasStamina = world.TryGetComponent<StaminaComponent>(entity, out var stamina);
            if (!hasStamina) stamina = new StaminaComponent(1, float.MaxValue / 4f, 0f);

            SideMoves.Step(ref body, intent, moves, tuning, ref state, MovesOf(world, entity), ref stamina, map, env, dt);

            intent.JumpPressed = false;
            moves.DashPressed = false;
            moves.SlamPressed = false;
            world.AddComponent(entity, intent);
            world.AddComponent(entity, body);
            world.AddComponent(entity, state);
            if (world.HasComponent<SideMoveIntentComponent>(entity)) world.AddComponent(entity, moves);
            if (hasStamina) world.AddComponent(entity, stamina);
            if (world.TryGetComponent<SideSafeGroundComponent>(entity, out var safe))
            {
                SideSafeGround.Track(ref safe, body, state, map, env, dt);
                world.AddComponent(entity, safe);
            }
            SideScrollerWorld.SyncPosition(world, entity, body);
        }
    }
}
