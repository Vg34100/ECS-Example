using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Pure rules for <see cref="SideMoveStaminaComponent"/>: <see cref="Gate"/> edits the intent before the move step
    /// (no dash without the cost, no glide on an empty bar), <see cref="Drain"/> charges after it (glide time, the dash
    /// that started, time under water) and reports running out of breath.
    /// </summary>
    public static class SideMoveStamina
    {
        public static void Gate(ref SideScrollerIntentComponent intent, ref SideMoveIntentComponent moves, ref SideMoveStaminaComponent cost,
            in SideScrollerBodyComponent body, in SideMoveStateComponent state, in StaminaComponent stamina, bool hasGlide, bool inUpdraft)
        {
            cost.DashRefused = false;
            cost.GlideRefused = false;
            if (moves.DashPressed && cost.DashCost > 0f && stamina.CurrentStamina + 1e-4f < cost.DashCost)
            {
                moves.DashPressed = false;
                cost.DashRefused = true;
            }
            if (hasGlide && cost.GlidePerSecond > 0f && stamina.CurrentStamina <= 0f && !(cost.FreeInUpdraft && inUpdraft)
                && intent.JumpHeld && !body.Grounded && (state.Move == SideMove.Glide || body.Velocity.Y >= 0f))
            {
                // An empty bar can't hold the cape open: let go of the glide (a rising jump keeps its hold).
                intent.JumpHeld = false;
                cost.GlideRefused = state.Move == SideMove.Glide;
            }
        }

        public static void Drain(ref StaminaComponent stamina, ref SideMoveStaminaComponent cost, in SideMoveStateComponent state,
            bool inUpdraft, bool headUnderWater, float dt)
        {
            cost.OutOfBreath = false;
            if (dt <= 0f) return;
            if (state.Happened(SideMoveEvents.DashStart) && cost.DashCost > 0f)
                SideMoves.Spend(ref stamina, cost.DashCost, cost.RechargeDelay);
            if (state.Move == SideMove.Glide && cost.GlidePerSecond > 0f && !(cost.FreeInUpdraft && inUpdraft))
                SideMoves.Spend(ref stamina, cost.GlidePerSecond * dt, cost.RechargeDelay);
            if (state.Move == SideMove.Swim)
            {
                float rate = headUnderWater ? cost.UnderwaterPerSecond : cost.SurfacePerSecond;
                if (rate > 0f) SideMoves.Spend(ref stamina, rate * dt, Math.Max(cost.RechargeDelay, dt * 2f));
                else if (cost.NoRechargeInWater) stamina.RechargeDelayTimer = Math.Max(stamina.RechargeDelayTimer, dt * 2f);
                cost.OutOfBreath = headUnderWater && stamina.CurrentStamina <= 0f;
            }
        }

        /// <summary>Head under water: the top few pixels of the body are in water.</summary>
        public static bool HeadUnderWater(ISideScrollerEnvironment env, in SideScrollerBodyComponent body) =>
            env != null && env.IsWater(body.Pixel.X + body.Box.Width / 2, body.Pixel.Y + 2);
    }

    /// <summary>Before <see cref="SideMovesSystem"/>: refuses moves the body can't pay for (<see cref="SideMoveStamina.Gate"/>).</summary>
    public sealed class SideMoveStaminaGateSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public SideMoveStaminaGateSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if ((_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            var env = SideMovesSystem.Environment(world);
            foreach (var e in world.Query<SideMoveStaminaComponent, StaminaComponent, SideScrollerBodyComponent, SideScrollerIntentComponent>().ToList())
            {
                var cost = world.GetComponent<SideMoveStaminaComponent>(e);
                var stamina = world.GetComponent<StaminaComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                var intent = world.GetComponent<SideScrollerIntentComponent>(e);
                var moves = world.TryGetComponent<SideMoveIntentComponent>(e, out var m) ? m : default;
                var state = world.TryGetComponent<SideMoveStateComponent>(e, out var s) ? s : default;
                SideMoveStamina.Gate(ref intent, ref moves, ref cost, body, state, stamina, world.HasComponent<SideGlideComponent>(e), SideMoves.UpdraftAtCenter(env, body));
                world.AddComponent(e, cost);
                world.AddComponent(e, intent);
                if (world.HasComponent<SideMoveIntentComponent>(e)) world.AddComponent(e, moves);
            }
        }
    }

    /// <summary>After <see cref="SideMovesSystem"/>: charges glide/dash/swim stamina (<see cref="SideMoveStamina.Drain"/>).</summary>
    public sealed class SideMoveStaminaDrainSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public SideMoveStaminaDrainSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            if ((_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            var env = SideMovesSystem.Environment(world);
            foreach (var e in world.Query<SideMoveStaminaComponent, StaminaComponent, SideScrollerBodyComponent>().ToList())
            {
                var cost = world.GetComponent<SideMoveStaminaComponent>(e);
                var stamina = world.GetComponent<StaminaComponent>(e);
                var body = world.GetComponent<SideScrollerBodyComponent>(e);
                var state = world.TryGetComponent<SideMoveStateComponent>(e, out var s) ? s : default;
                SideMoveStamina.Drain(ref stamina, ref cost, state, SideMoves.UpdraftAtCenter(env, body), SideMoveStamina.HeadUnderWater(env, body), deltaTime);
                world.AddComponent(e, cost);
                world.AddComponent(e, stamina);
            }
        }
    }
}
