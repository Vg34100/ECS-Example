using System;
using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.SideScroller.Components
{
    /// <summary>Which extra move a body is in (<see cref="Systems.SideScrollerMoves"/>).</summary>
    public enum SideScrollerMoveState : byte { None, Dive, Slide, PoundHang, PoundFall, PoundLand }

    /// <summary>What the extra moves did during the last step (one frame).</summary>
    [Flags]
    public enum SideScrollerMoveEvents
    {
        None = 0,
        Dived = 1,
        SlideStarted = 2,
        SlideHopped = 4,
        SlideEnded = 8,
        PoundStarted = 16,
        PoundLanded = 32,
        PoundJumped = 64,
        DiveRefreshed = 128,
        DiveHitWall = 256,
    }

    /// <summary>
    /// Optional extra moves for a side-view body (air dive, belly slide, slide hop, ground pound, pound jump). The game
    /// sets the one-frame <see cref="DivePressed"/> / <see cref="PoundPressed"/> intents; the body also needs a
    /// <see cref="SideScrollerMoveTuningComponent"/>. Bodies with this component are stepped by
    /// <see cref="Systems.SideScrollerMovesMotionSystem"/> through <see cref="Systems.SideScrollerMoves.Step"/>.
    /// </summary>
    public struct SideScrollerMovesComponent
    {
        public SideScrollerMoveState State;
        /// <summary>Seconds in the current state.</summary>
        public float Time;
        /// <summary>True once the dive was used in this air time (reset on landing, wall jump or a refresh).</summary>
        public bool DiveUsed;
        /// <summary>Dive refreshes in this air time (reset on landing); games can cap them.</summary>
        public int AirRefreshes;
        /// <summary>Direction of the current dive / slide (-1 / +1).</summary>
        public int Direction;
        public float HopBufferTimer;
        public float PoundJumpTimer;
        public SideScrollerMoveEvents Events;

        // One-frame intents (cleared by the motion system after each step).
        public bool DivePressed;
        public bool PoundPressed;

        public readonly bool Has(SideScrollerMoveEvents e) => (Events & e) != 0;
        public readonly bool IsPounding => State == SideScrollerMoveState.PoundHang || State == SideScrollerMoveState.PoundFall;
        public readonly bool IsLunging => State == SideScrollerMoveState.Dive || State == SideScrollerMoveState.Slide;
    }

    /// <summary>The move numbers a body uses (copy of <see cref="SideScrollerMoveTuning"/>; games change it per body).</summary>
    public struct SideScrollerMoveTuningComponent
    {
        public SideScrollerMoveTuning Tuning;
        public SideScrollerMoveTuningComponent(SideScrollerMoveTuning tuning) { Tuning = tuning; }
    }
}
