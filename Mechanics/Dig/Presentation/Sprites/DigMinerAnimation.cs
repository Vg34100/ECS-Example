using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;

namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    public enum DigMinerPose { Idle, Run, Jump, Fall, Land, Swing, Drill, Grapple, Hurt, Dead, WallSlide }

    /// <summary>Everything the miner animation needs, read from the game components by <see cref="DigMinerStateAdapter"/>.</summary>
    public struct DigMinerAnimInput
    {
        public Vector2 Velocity;
        public bool Grounded;
        public int Facing;
        public Vector2 Aim;
        public DigToolType Tool;
        /// <summary>Pickaxe swing progress 0..1, or negative when not swinging.</summary>
        public float SwingProgress;
        public bool Drilling;
        public bool GrappleAttached;
        /// <summary>Sliding down a wall (airborne, pressed into it).</summary>
        public bool WallSliding;
        public Vector2 GrappleAnchor;
        /// <summary>Seconds left of the landing squash (0 = none).</summary>
        public float LandTimer;
        /// <summary>Seconds left of the hurt recoil (0 = none).</summary>
        public float HurtTimer;
        public bool Dead;
        /// <summary>Seconds since death (death frames).</summary>
        public float DeadTime;
        /// <summary>Animation clock (seconds).</summary>
        public float Time;
    }

    public readonly struct DigMinerFrame
    {
        public readonly DigMinerPose Pose;
        public readonly int Index;

        public DigMinerFrame(DigMinerPose pose, int index)
        {
            Pose = pose;
            Index = index;
        }

        public override string ToString() => $"{Pose}#{Index}";
    }

    /// <summary>Picks the miner's pose and frame (pure; tests drive it directly).</summary>
    public static class DigMinerAnimator
    {
        public const float RunThreshold = 3f;
        public const float JumpThreshold = -8f;

        public static DigMinerFrame Select(in DigMinerAnimInput s)
        {
            if (s.Dead)
                return new DigMinerFrame(DigMinerPose.Dead, s.DeadTime < 0.14f ? 0 : s.DeadTime < 0.32f ? 1 : 2);
            if (s.HurtTimer > 0f)
                return new DigMinerFrame(DigMinerPose.Hurt, 0);
            if (s.GrappleAttached)
                return new DigMinerFrame(DigMinerPose.Grapple, 0);
            if (s.Tool == DigToolType.Pickaxe && s.SwingProgress >= 0f)
                return new DigMinerFrame(DigMinerPose.Swing, s.SwingProgress < 0.35f ? 0 : 1);
            if (s.Tool == DigToolType.Drill && s.Drilling)
                return new DigMinerFrame(DigMinerPose.Drill, ((int)(s.Time * 24f)) & 1);
            if (!s.Grounded && s.WallSliding)
                return new DigMinerFrame(DigMinerPose.WallSlide, 0);
            if (!s.Grounded)
                return s.Velocity.Y < JumpThreshold ? new DigMinerFrame(DigMinerPose.Jump, 0) : new DigMinerFrame(DigMinerPose.Fall, 0);
            if (s.LandTimer > 0f)
                return new DigMinerFrame(DigMinerPose.Land, 0);
            if (MathF.Abs(s.Velocity.X) > RunThreshold)
                return new DigMinerFrame(DigMinerPose.Run, ((int)(s.Time * 11f)) & 3);
            return new DigMinerFrame(DigMinerPose.Idle, ((int)(s.Time * 1.6f)) & 1);
        }

        public static string[] Mask(DigMinerFrame frame) => frame.Pose switch
        {
            DigMinerPose.Idle => frame.Index == 0 ? DigSprites.MinerIdle : DigSprites.MinerIdleBreath,
            DigMinerPose.Run => frame.Index switch { 0 => DigSprites.MinerRun0, 1 => DigSprites.MinerRun1, 2 => DigSprites.MinerRun2, _ => DigSprites.MinerRun3 },
            DigMinerPose.Jump => DigSprites.MinerJump,
            DigMinerPose.Fall or DigMinerPose.WallSlide => DigSprites.MinerFall,
            DigMinerPose.Land => DigSprites.MinerLand,
            DigMinerPose.Swing => frame.Index == 0 ? DigSprites.MinerSwingWindup : DigSprites.MinerSwingStrike,
            DigMinerPose.Drill => DigSprites.MinerDrill,
            DigMinerPose.Grapple => DigSprites.MinerGrapple,
            DigMinerPose.Hurt => DigSprites.MinerHurt,
            DigMinerPose.Dead => frame.Index switch { 0 => DigSprites.MinerDead0, 1 => DigSprites.MinerDead1, _ => DigSprites.MinerDead2 },
            _ => DigSprites.MinerIdle,
        };

        public static string MaskKey(DigMinerFrame frame) => "miner-" + frame.Pose + "-" + frame.Index;

        /// <summary>Which way the sprite faces: the aim while a tool is working, else the walk facing.</summary>
        public static bool FacesLeft(in DigMinerAnimInput s, DigMinerFrame frame)
        {
            bool working = frame.Pose == DigMinerPose.Swing || frame.Pose == DigMinerPose.Drill;
            if (working && MathF.Abs(s.Aim.X) > 0.2f) return s.Aim.X < 0f;
            return s.Facing < 0;
        }

        /// <summary>Hand position in mask pixels (facing right) for the held tool.</summary>
        public static Point Hand(DigMinerFrame frame) => frame.Pose switch
        {
            DigMinerPose.Swing => frame.Index == 0 ? new Point(2, 0) : new Point(8, 5),
            DigMinerPose.Drill => new Point(8, 5),
            DigMinerPose.Grapple => new Point(6, 0),
            DigMinerPose.Jump => new Point(8, 0),
            DigMinerPose.Fall or DigMinerPose.WallSlide => new Point(8, 0),
            DigMinerPose.Run => new Point(7, 5),
            DigMinerPose.Land => new Point(8, 5),
            DigMinerPose.Hurt => new Point(8, 3),
            _ => new Point(7, 6),
        };
    }

    /// <summary>Presentation-only miner animation memory (landing squash, hurt recoil, death clock), kept on the player.</summary>
    public struct DigMinerAnimStateComponent
    {
        public bool WasGrounded;
        public float LastAirVelocityY;
        public float LandTimer;
        public float HurtTimer;
        public float LastHealth;
        public bool HealthKnown;
        public float DeadTime;
        public float Clock;
        public DigMinerAnimInput Input;
    }

    /// <summary>
    /// The single place the miner animation reads game state (DigPlayerComponent, velocity, stats). When the movement
    /// rework lands (LandImpact / IsDigging / Facing fields) only this adapter needs rewiring.
    /// </summary>
    public static class DigMinerStateAdapter
    {
        public const float LandSquashSpeed = 70f;
        public const float LandSeconds = 0.12f;
        public const float HurtSeconds = 0.28f;

        public static DigMinerAnimInput Update(World world, Entity player, ref DigMinerAnimStateComponent state, float deltaTime)
        {
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var velocity = world.TryGetComponent<VelocityComponent>(player, out var v) ? v.Value : Vector2.Zero;
            bool hasStats = world.TryGetComponent<StatsComponent>(player, out var stats);
            bool dead = hasStats && (stats.IsDead || stats.Health <= 0f);
            if (Systems.DigWorldUtils.TryGetRun(world, out _, out var run) && run.Ended && run.Outcome == Data.DigRunOutcome.Died) dead = true;

            state.Clock += deltaTime;
            state.LandTimer = Math.Max(0f, state.LandTimer - deltaTime);
            state.HurtTimer = Math.Max(0f, state.HurtTimer - deltaTime);

            if (!dig.IsGrounded) state.LastAirVelocityY = Math.Max(state.LastAirVelocityY, velocity.Y);
            if (dig.IsGrounded && !state.WasGrounded)
            {
                float impact = Math.Max(Math.Max(state.LastAirVelocityY, dig.PreviousVelocityY), dig.LandImpact * 140f); // LandImpact: 0..1 from DigPlayerMotion
                if (impact >= LandSquashSpeed) state.LandTimer = LandSeconds * MathHelper.Clamp(impact / 120f, 1f, 1.6f);
                state.LastAirVelocityY = 0f;
            }
            if (dig.IsGrounded) state.LastAirVelocityY = 0f;
            state.WasGrounded = dig.IsGrounded;

            if (hasStats)
            {
                if (state.HealthKnown && stats.Health < state.LastHealth - 0.01f && !dead) state.HurtTimer = HurtSeconds;
                state.LastHealth = stats.Health;
                state.HealthKnown = true;
            }
            state.DeadTime = dead ? state.DeadTime + deltaTime : 0f;

            float swing = -1f;
            if (dig.SelectedTool == DigToolType.Pickaxe && dig.SwingCooldown > 0f)
                swing = 1f - MathHelper.Clamp(dig.SwingCooldown / Math.Max(0.01f, dig.SwingInterval), 0f, 1f);

            state.Input = new DigMinerAnimInput
            {
                Velocity = velocity,
                Grounded = dig.IsGrounded,
                Facing = dig.Facing == 0 ? 1 : dig.Facing,
                Aim = dig.AimDirection,
                Tool = dig.SelectedTool,
                SwingProgress = swing,
                Drilling = dig.SelectedTool == DigToolType.Drill && (dig.DrillTimer > 0f || dig.IsDigging),
                GrappleAttached = dig.GrappleAttached,
                WallSliding = dig.IsWallSliding && !dig.IsGrounded,
                GrappleAnchor = dig.GrappleAnchor,
                LandTimer = state.LandTimer,
                HurtTimer = state.HurtTimer,
                Dead = dead,
                DeadTime = state.DeadTime,
                Time = state.Clock,
            };
            return state.Input;
        }
    }
}
