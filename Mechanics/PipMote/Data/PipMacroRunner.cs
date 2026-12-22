using System;
using ECS_Base.Mechanics.SideScroller.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Data
{
    public enum PipMacroKind : byte { Walk, Jump, Drop, Wall, Dive, Slide, WalkDive, WallDive, Pound, Catch }

    /// <summary>One input pattern from a standing start (the level solver tries these; the route bot replays them).</summary>
    public readonly struct PipMacro
    {
        public readonly PipMacroKind Kind;
        public readonly int Dir;
        public readonly bool RunStart;
        public readonly int Hold, Mode, A, B;
        public PipMacro(PipMacroKind kind, int dir, bool runStart, int hold = 0, int mode = 0, int a = 0, int b = 0)
        { Kind = kind; Dir = dir; RunStart = runStart; Hold = hold; Mode = mode; A = a; B = b; }
        public override string ToString() => $"{Kind} dir {Dir} run {RunStart} hold {Hold} mode {Mode} a {A} b {B}";
    }

    /// <summary>
    /// Plays a <see cref="PipMacro"/> one frame at a time: <see cref="Input"/> before the motion step gives the intent,
    /// <see cref="NoteCatch"/> after a dive catch, <see cref="After"/> after the step says when the macro is done. Shared by
    /// <see cref="PipLevelSolver"/> (simulation) and the route bot (the real game), so both press the same buttons.
    /// </summary>
    public sealed class PipMacroRunner
    {
        public readonly PipMacro M;
        public int Frame { get; private set; }
        public readonly int MaxFrames;
        private readonly int _startTileX;
        private int _dir, _kicks, _eventFrame = -1, _phaseStart, _lastThrow = -100;
        private bool _left, _pounded, _slideSeen;
        public int Catches { get; private set; }

        public PipMacroRunner(PipMacro m, in SideScrollerBodyComponent start)
        {
            M = m;
            _dir = m.Dir;
            _startTileX = (int)(start.Center.X / 16);
            MaxFrames = m.Kind == PipMacroKind.Walk ? 50 : m.Kind == PipMacroKind.Wall ? 480 : 200;
        }

        public bool Pounded => _pounded;

        /// <summary>Inputs for this frame. Sets the one-frame dive / pound presses on <paramref name="moves"/>.</summary>
        public void Input(in SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, out SideScrollerIntentComponent intent, out bool throwHeld, out Vector2 aim)
        {
            intent = new SideScrollerIntentComponent();
            throwHeld = false;
            aim = Vector2.Zero;
            int f = Frame;
            var m = M;
            moves.DivePressed = false;
            moves.PoundPressed = false;
            switch (m.Kind)
            {
                case PipMacroKind.Walk:
                    intent.MoveX = (int)(body.Center.X / 16) == _startTileX && !_left ? _dir : 0f;
                    break;
                case PipMacroKind.Drop:
                    intent.DownHeld = f < 3;
                    intent.JumpPressed = f == 0;
                    intent.JumpHeld = f < 3;
                    intent.MoveX = m.Mode == 1 && f > 4 ? _dir : 0f;
                    break;
                case PipMacroKind.Jump:
                    intent.JumpPressed = f == 0;
                    intent.JumpHeld = f < m.Hold;
                    intent.MoveX = m.Mode switch { 0 => _dir, 1 => f < 10 ? _dir : 0, 2 => f < 12 ? 0 : _dir, _ => 0 };
                    break;
                case PipMacroKind.Wall:
                    intent.JumpHeld = true;
                    intent.JumpPressed = f == 0;
                    if (!body.Grounded && body.WallSide != 0 && body.Velocity.Y > -40f && _kicks < 30 && f - _eventFrame > 4)
                    {
                        intent.JumpPressed = true;
                        _kicks++;
                        _eventFrame = f;
                        if (m.Mode == 0) _dir = -body.WallSide;
                    }
                    intent.MoveX = body.WallJumpLock > 0f ? 0f : (m.Mode == 0 ? _dir : m.Dir);
                    if (!body.Grounded && body.WallSide != 0 && f - _eventFrame > 4) intent.MoveX = body.WallSide;
                    break;
                case PipMacroKind.Dive:
                    intent.JumpPressed = f == 0;
                    intent.JumpHeld = f < m.Hold;
                    intent.MoveX = _dir;
                    moves.DivePressed = f == m.A;
                    if (moves.State == SideScrollerMoveState.Slide)
                    {
                        if (!_slideSeen) { _slideSeen = true; _phaseStart = f; }
                        if (m.Mode == 1 && f - _phaseStart == 0) { intent.JumpPressed = true; intent.JumpHeld = true; }
                        if (m.Mode == 2 && f - _phaseStart == 10) { intent.JumpPressed = true; intent.JumpHeld = true; }
                    }
                    if (moves.Events.HasFlag(SideScrollerMoveEvents.SlideHopped) || (_slideSeen && moves.State == SideScrollerMoveState.None && !body.Grounded)) intent.JumpHeld = true;
                    if (m.Mode > 0 && _slideSeen) intent.JumpHeld = true;
                    break;
                case PipMacroKind.Slide:
                    intent.MoveX = _dir;
                    moves.DivePressed = f == 0;
                    if (m.A > 0 && f == m.A) intent.JumpPressed = true;
                    intent.JumpHeld = m.A > 0 && f >= m.A;
                    break;
                case PipMacroKind.WalkDive:
                    intent.MoveX = _dir;
                    if (!body.Grounded && _eventFrame < 0) _eventFrame = f;
                    moves.DivePressed = _eventFrame >= 0 && f == _eventFrame + 2;
                    break;
                case PipMacroKind.WallDive:
                    intent.JumpHeld = true;
                    intent.JumpPressed = f == 0;
                    intent.MoveX = _dir;
                    if (!body.Grounded && body.WallSide != 0 && body.Velocity.Y > -40f && _kicks == 0) { intent.JumpPressed = true; _kicks = 1; _eventFrame = f; _dir = -body.WallSide; }
                    if (_kicks == 1 && f == _eventFrame + 6) moves.DivePressed = true;
                    if (_kicks == 1) intent.MoveX = _dir;
                    break;
                case PipMacroKind.Pound:
                    intent.JumpPressed = f == 0;
                    intent.JumpHeld = f < m.Hold;
                    intent.MoveX = m.Mode == 0 ? _dir : 0f;
                    moves.PoundPressed = f == m.A;
                    if (moves.State == SideScrollerMoveState.PoundLand && !_pounded) { _pounded = true; _phaseStart = f; }
                    if (_pounded)
                    {
                        int after = f - _phaseStart;
                        if (m.B > 0 && after == 1) intent.JumpPressed = true;
                        intent.JumpHeld = m.B > 0;
                        intent.MoveX = m.B switch { 1 => _dir, 2 => after > 12 ? _dir : 0, 3 => after > 12 ? -_dir : 0, _ => 0 };
                    }
                    break;
                case PipMacroKind.Catch:
                    intent.JumpPressed = f == 0;
                    intent.JumpHeld = true;
                    // B: after the catch 0 = throw and dive again, 1 = glide on holding forward, 2 = let go of forward.
                    intent.MoveX = m.B == 2 && _eventFrame >= 0 ? 0f : _dir;
                    aim = m.Mode == 0 ? new Vector2(_dir, 0) : new Vector2(_dir, -1);
                    // throw right after the jump / each catch, dive m.A frames later
                    if (f == 1 || (m.B == 0 && _lastThrow >= 0 && f == _lastThrow)) throwHeld = true;
                    if (f == 3 + m.A || (m.B == 0 && _eventFrame >= 0 && f == _eventFrame + 8 + m.A)) moves.DivePressed = true;
                    break;
            }
        }

        /// <summary>A dive catch happened this frame (Mote's catch cooldown delays the next throw).</summary>
        public void NoteCatch()
        {
            if (Catches >= 3) return;
            Catches++;
            _eventFrame = Frame;
            _lastThrow = Frame + 6;
        }

        /// <summary>After the motion step: advances the frame; true when the macro has finished (standing again).</summary>
        public bool After(in SideScrollerBodyComponent body, in SideScrollerMovesComponent moves)
        {
            int f = Frame;
            if (!body.Grounded) _left = true;
            bool settled = body.Grounded && moves.State == SideScrollerMoveState.None && f >= 2;
            bool done = M.Kind switch
            {
                PipMacroKind.Walk => settled && (_left || (int)(body.Center.X / 16) != _startTileX) && Math.Abs(body.Velocity.X) < 1f,
                PipMacroKind.Slide => settled && (_left || f > M.A + 2),
                PipMacroKind.Pound => settled && _left && (M.B == 0 ? _pounded : (_pounded && f - _phaseStart > 3)),
                _ => settled && _left,
            };
            Frame++;
            return done;
        }

        public bool TimedOut => Frame >= MaxFrames;
    }
}
