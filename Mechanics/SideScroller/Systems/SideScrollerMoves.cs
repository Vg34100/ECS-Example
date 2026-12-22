using System;
using System.Linq;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// Extra moves on top of <see cref="SideScrollerMotion"/> (pure, no world): each move is the standard motion step run
    /// with a changed copy of the tuning and intent, so walls, one-ways, slopes of the pixel mover and landing rules stay
    /// the same. Moves:
    /// <list type="bullet">
    /// <item>AIR DIVE (dive pressed in the air, once per air time): a forward lunge with a small hop, floaty gravity and
    /// little drag. Holding against it brakes. Into a wall: the dive ends (wall slide / wall jump take over).</item>
    /// <item>BELLY SLIDE: a dive that lands keeps sliding with friction; the dive button on the ground starts one too.</item>
    /// <item>SLIDE HOP: jump during a slide (or just before a dive lands) keeps and boosts the speed.</item>
    /// <item>GROUND POUND (pound pressed in the air): short hang, fast straight drop; can cancel a dive.</item>
    /// <item>POUND JUMP: jump right after a pound lands: a much higher jump.</item>
    /// </list>
    /// Landing, a wall jump or <see cref="RefreshDive"/> give the dive back.
    /// </summary>
    public static class SideScrollerMoves
    {
        public static void Step(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerIntentComponent intent,
            in SideScrollerTuning t, in SideScrollerMoveTuning m, TileCollisionMap map, float dt)
        {
            moves.Events = SideScrollerMoveEvents.None;
            if (dt <= 0f) { body.Events = SideScrollerEvents.None; return; }
            moves.Time += dt;
            moves.HopBufferTimer = Math.Max(0f, moves.HopBufferTimer - dt);
            moves.PoundJumpTimer = Math.Max(0f, moves.PoundJumpTimer - dt);

            float input = Math.Clamp(intent.MoveX, -1f, 1f);
            if (Math.Abs(input) < 0.2f) input = 0f;
            int inputDir = Math.Sign(input);

            // Starting a move.
            if (moves.PoundPressed && m.Pound && !body.Grounded && body.AirTime >= m.PoundMinAirTime && !body.WallSliding &&
                (moves.State == SideScrollerMoveState.None || moves.State == SideScrollerMoveState.Dive))
            {
                Enter(ref moves, SideScrollerMoveState.PoundHang);
                moves.Events |= SideScrollerMoveEvents.PoundStarted;
                body.Velocity = Microsoft.Xna.Framework.Vector2.Zero;
                body.Rising = false;
            }
            else if (moves.DivePressed && moves.State == SideScrollerMoveState.None)
            {
                int dir = inputDir != 0 ? inputDir : (body.Facing >= 0 ? 1 : -1);
                if (!body.Grounded && m.Dive && !moves.DiveUsed && !body.WallSliding)
                {
                    Enter(ref moves, SideScrollerMoveState.Dive);
                    moves.DiveUsed = true;
                    moves.Direction = dir;
                    body.Facing = dir;
                    body.Velocity.X = dir * Math.Max(dir * body.Velocity.X, m.DiveSpeedX);
                    body.Velocity.Y = m.DiveSpeedY;
                    body.Rising = false;
                    moves.Events |= SideScrollerMoveEvents.Dived;
                }
                else if (body.Grounded && m.Slide)
                {
                    Enter(ref moves, SideScrollerMoveState.Slide);
                    moves.Direction = dir;
                    body.Facing = dir;
                    body.Velocity.X = dir * Math.Max(dir * body.Velocity.X, m.GroundSlideSpeed);
                    moves.Events |= SideScrollerMoveEvents.SlideStarted;
                }
            }

            switch (moves.State)
            {
                case SideScrollerMoveState.Dive: StepDive(ref body, ref moves, intent, t, m, map, dt, input); break;
                case SideScrollerMoveState.Slide: StepSlide(ref body, ref moves, intent, t, m, map, dt, input, inputDir); break;
                case SideScrollerMoveState.PoundHang:
                    body.Events = SideScrollerEvents.None;
                    body.Velocity = Microsoft.Xna.Framework.Vector2.Zero;
                    body.ExternalAcceleration = Microsoft.Xna.Framework.Vector2.Zero;
                    body.AirTime += dt;
                    if (intent.JumpPressed) moves.HopBufferTimer = 0f; // no buffered jump out of the hang
                    if (moves.Time >= m.PoundHangTime)
                    {
                        Enter(ref moves, SideScrollerMoveState.PoundFall);
                        body.Velocity.Y = m.PoundSpeed;
                    }
                    break;
                case SideScrollerMoveState.PoundFall: StepPoundFall(ref body, ref moves, intent, t, m, map, dt); break;
                case SideScrollerMoveState.PoundLand: StepPoundLand(ref body, ref moves, intent, t, m, map, dt, input); break;
                default:
                    SideScrollerMotion.Step(ref body, intent, t, map, dt);
                    if (body.Has(SideScrollerEvents.WallJumped) || body.Grounded) moves.DiveUsed = false;
                    break;
            }
            moves.DivePressed = false;
            moves.PoundPressed = false;
            if (body.Grounded) moves.AirRefreshes = 0;
        }

        /// <summary>Gives the dive back in mid-air with a small pop up (a game calls it when the body catches its thrown partner, bounces...).</summary>
        public static void RefreshDive(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerMoveTuning m)
        {
            moves.DiveUsed = false;
            moves.AirRefreshes++;
            if (moves.State == SideScrollerMoveState.Dive) Enter(ref moves, SideScrollerMoveState.None);
            body.Velocity.Y = Math.Min(body.Velocity.Y, -m.RefreshPopSpeed);
            body.Rising = false;
            body.Grounded = false;
            moves.Events |= SideScrollerMoveEvents.DiveRefreshed;
        }

        /// <summary>Ends whatever move is running (hurt, respawn, cutscene).</summary>
        public static void Cancel(ref SideScrollerMovesComponent moves)
        {
            Enter(ref moves, SideScrollerMoveState.None);
            moves.HopBufferTimer = 0f;
            moves.PoundJumpTimer = 0f;
        }

        private static void Enter(ref SideScrollerMovesComponent moves, SideScrollerMoveState state)
        {
            moves.State = state;
            moves.Time = 0f;
        }

        private static void StepDive(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerIntentComponent intent,
            in SideScrollerTuning t, in SideScrollerMoveTuning m, TileCollisionMap map, float dt, float input)
        {
            var t2 = t;
            t2.AirDeceleration = m.DiveDrag;
            t2.AirAcceleration = m.DiveBrake;
            t2.Gravity = t.Gravity * m.DiveGravityScale;
            t2.FallGravityMultiplier = 1f;
            t2.ApexGravityMultiplier = 1f;
            t2.MaxFallSpeed = m.DiveMaxFall;
            t2.HeldJumpMaxFall = 0f;
            t2.AirJumps = 0;
            t2.WallJump = false;
            t2.WallSlide = false;
            t2.CoyoteTime = 0f;
            if (intent.JumpPressed) moves.HopBufferTimer = m.HopBuffer;
            var i2 = new SideScrollerIntentComponent { MoveX = input == -moves.Direction ? input : moves.Direction * Math.Abs(input), JumpHeld = intent.JumpHeld };
            body.BufferTimer = 0f;
            body.CoyoteTimer = 0f;
            SideScrollerMotion.Step(ref body, i2, t2, map, dt);
            body.Facing = moves.Direction;
            if (body.Grounded)
            {
                if (m.Slide)
                {
                    Enter(ref moves, SideScrollerMoveState.Slide);
                    moves.Events |= SideScrollerMoveEvents.SlideStarted;
                    if (moves.HopBufferTimer > 0f) SlideHop(ref body, ref moves, t, m);
                }
                else Enter(ref moves, SideScrollerMoveState.None);
                if (moves.State != SideScrollerMoveState.Dive) moves.DiveUsed = false;
            }
            else if (body.Has(SideScrollerEvents.HitWall))
            {
                Enter(ref moves, SideScrollerMoveState.None);
                moves.Events |= SideScrollerMoveEvents.DiveHitWall;
            }
        }

        private static void StepSlide(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerIntentComponent intent,
            in SideScrollerTuning t, in SideScrollerMoveTuning m, TileCollisionMap map, float dt, float input, int inputDir)
        {
            if (!body.Grounded)
            {
                // Slid off a ledge: a normal fall that keeps the speed (and the dive is back).
                Enter(ref moves, SideScrollerMoveState.None);
                moves.DiveUsed = false;
                moves.Events |= SideScrollerMoveEvents.SlideEnded;
                SideScrollerMotion.Step(ref body, intent, t, map, dt);
                return;
            }
            if (intent.JumpPressed || moves.HopBufferTimer > 0f)
            {
                SlideHop(ref body, ref moves, t, m);
                var air = intent;
                air.JumpPressed = false;
                SideScrollerMotion.Step(ref body, air, t, map, dt);
                return;
            }
            var t2 = t;
            t2.GroundDeceleration = m.SlideFriction;
            t2.GroundAcceleration = m.SlideFriction;
            t2.TurnAcceleration = m.SlideFriction * 3f;
            var i2 = new SideScrollerIntentComponent { MoveX = inputDir == -moves.Direction ? input : 0f, JumpHeld = intent.JumpHeld };
            body.BufferTimer = 0f;
            SideScrollerMotion.Step(ref body, i2, t2, map, dt);
            body.Facing = moves.Direction;
            bool slow = Math.Abs(body.Velocity.X) < m.SlideMinSpeed || Math.Sign(body.Velocity.X) != moves.Direction;
            if (!body.Grounded)
            {
                Enter(ref moves, SideScrollerMoveState.None);
                moves.DiveUsed = false;
                moves.Events |= SideScrollerMoveEvents.SlideEnded;
            }
            else if (slow || body.Has(SideScrollerEvents.HitWall))
            {
                Enter(ref moves, SideScrollerMoveState.None);
                moves.Events |= SideScrollerMoveEvents.SlideEnded;
            }
        }

        private static void SlideHop(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerTuning t, in SideScrollerMoveTuning m)
        {
            float speed = Math.Clamp(Math.Abs(body.Velocity.X) * m.SlideHopBoost, t.RunSpeed, m.SlideHopMaxX);
            body.Velocity.X = moves.Direction * speed;
            body.Velocity.Y = -m.SlideHopSpeedY;
            Launch(ref body);
            moves.HopBufferTimer = 0f;
            moves.DiveUsed = false;
            Enter(ref moves, SideScrollerMoveState.None);
            moves.Events |= SideScrollerMoveEvents.SlideHopped;
        }

        private static void StepPoundFall(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerIntentComponent intent,
            in SideScrollerTuning t, in SideScrollerMoveTuning m, TileCollisionMap map, float dt)
        {
            var t2 = t;
            t2.Gravity = t.Gravity * 3f;
            t2.FallGravityMultiplier = 1f;
            t2.MaxFallSpeed = m.PoundSpeed;
            t2.AirAcceleration = 0f;
            t2.AirDeceleration = 4000f;
            t2.WallSlide = false;
            t2.WallJump = false;
            t2.AirJumps = 0;
            t2.CoyoteTime = 0f;
            t2.HeldJumpMaxFall = 0f;
            if (intent.JumpPressed) moves.HopBufferTimer = m.HopBuffer;
            body.BufferTimer = 0f;
            body.Velocity.Y = Math.Max(body.Velocity.Y, m.PoundSpeed);
            body.ExternalAcceleration = Microsoft.Xna.Framework.Vector2.Zero;
            SideScrollerMotion.Step(ref body, default, t2, map, dt);
            if (body.Grounded)
            {
                Enter(ref moves, SideScrollerMoveState.PoundLand);
                moves.PoundJumpTimer = m.PoundJumpWindow;
                moves.DiveUsed = false;
                body.LandingSpeed = Math.Max(body.LandingSpeed, m.PoundSpeed);
                moves.Events |= SideScrollerMoveEvents.PoundLanded;
            }
        }

        private static void StepPoundLand(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, in SideScrollerIntentComponent intent,
            in SideScrollerTuning t, in SideScrollerMoveTuning m, TileCollisionMap map, float dt, float input)
        {
            if ((intent.JumpPressed || moves.HopBufferTimer > 0f) && moves.PoundJumpTimer > 0f && body.Grounded)
            {
                body.Velocity.Y = -m.PoundJumpSpeed;
                Launch(ref body);
                moves.HopBufferTimer = 0f;
                moves.PoundJumpTimer = 0f;
                Enter(ref moves, SideScrollerMoveState.None);
                moves.Events |= SideScrollerMoveEvents.PoundJumped;
                var air = intent;
                air.JumpPressed = false;
                SideScrollerMotion.Step(ref body, air, t, map, dt);
                return;
            }
            var i2 = new SideScrollerIntentComponent { MoveX = moves.Time >= m.PoundRecover ? input : 0f, JumpHeld = intent.JumpHeld };
            body.BufferTimer = 0f;
            SideScrollerMotion.Step(ref body, i2, t, map, dt);
            if (!body.Grounded || moves.Time >= Math.Max(m.PoundJumpWindow, m.PoundRecover)) Enter(ref moves, SideScrollerMoveState.None);
        }

        private static void Launch(ref SideScrollerBodyComponent body)
        {
            body.Grounded = false;
            body.Rising = true;
            body.CoyoteTimer = 0f;
            body.BufferTimer = 0f;
            body.Remainder.Y = 0f;
        }
    }

    /// <summary>
    /// Steps every body with an intent and a tuning, like <see cref="SideScrollerMotionSystem"/> (use one or the other),
    /// but bodies that also have <see cref="SideScrollerMovesComponent"/> + <see cref="SideScrollerMoveTuningComponent"/>
    /// go through <see cref="SideScrollerMoves.Step"/>.
    /// </summary>
    public sealed class SideScrollerMovesMotionSystem
    {
        private readonly Func<World, bool> _isSuspended;
        public SideScrollerMovesMotionSystem(Func<World, bool> isSuspended = null) { _isSuspended = isSuspended; }

        public void Update(World world, float deltaTime)
        {
            var map = SideScrollerWorld.Map(world);
            if (map == null || (_isSuspended?.Invoke(world) ?? false) || deltaTime <= 0f) return;
            foreach (var entity in world.Query<SideScrollerBodyComponent, SideScrollerIntentComponent, SideScrollerTuningComponent>().ToList())
            {
                var body = world.GetComponent<SideScrollerBodyComponent>(entity);
                var intent = world.GetComponent<SideScrollerIntentComponent>(entity);
                var tuning = world.GetComponent<SideScrollerTuningComponent>(entity).Tuning;
                if (world.TryGetComponent<SideScrollerMovesComponent>(entity, out var moves) &&
                    world.TryGetComponent<SideScrollerMoveTuningComponent>(entity, out var moveTuning))
                {
                    SideScrollerMoves.Step(ref body, ref moves, intent, tuning, moveTuning.Tuning, map, deltaTime);
                    world.AddComponent(entity, moves);
                }
                else SideScrollerMotion.Step(ref body, intent, tuning, map, deltaTime);
                intent.JumpPressed = false;
                world.AddComponent(entity, intent);
                world.AddComponent(entity, body);
                SideScrollerWorld.SyncPosition(world, entity, body);
            }
        }
    }
}
