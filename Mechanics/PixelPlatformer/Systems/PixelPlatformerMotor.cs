using System;
using ECS_Base.Mechanics.PixelPlatformer.Components;
using ECS_Base.Mechanics.PixelPlatformer.Data;
using ECS_Base.Mechanics.PixelTerrain.Data;
using ECS_Base.Mechanics.PixelTerrain.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelPlatformer.Systems
{
    /// <summary>
    /// Side-view character motor on a pixel grid, built on <see cref="PixelMover"/>: run with acceleration, coyote
    /// time + buffered variable-height jump with a soft apex, one-way platforms (down + jump drops through), and gear
    /// that the <see cref="PixelPlatformerComponent.Abilities"/> unlock: GLIDE (hold jump while falling; updrafts lift),
    /// CLIMB (press into a wall; costs <see cref="StaminaComponent"/>, recharges on the ground; vault over the top
    /// without snapping), DASH (one per airtime), POUND (slam down), SWIM. Water without SWIM and hazards only raise
    /// events: the game decides what happens. Pure function of its inputs, no devices, no game types.
    /// </summary>
    public static class PixelPlatformerMotor
    {
        public static void Step<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m,
            in PlatformerIntentComponent intent, ref StaminaComponent stamina, float dt) where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            m.Events = PlatformerEvent.None;
            if (dt <= 0f) return;

            bool wasGrounded = body.Grounded;
            float previousVy = body.Velocity.Y;
            var state = m.State;
            m.StateTime += dt;
            m.DropTimer = Math.Max(0f, m.DropTimer - dt);
            m.RegrabTimer = Math.Max(0f, m.RegrabTimer - dt);
            m.DashCooldownTimer = Math.Max(0f, m.DashCooldownTimer - dt);
            m.BufferTimer = intent.JumpPressed ? t.JumpBufferTime : Math.Max(0f, m.BufferTimer - dt);
            m.CoyoteTimer = wasGrounded ? t.CoyoteTime : Math.Max(0f, m.CoyoteTimer - dt);
            if (intent.MoveX > .3f) m.Facing = 1; else if (intent.MoveX < -.3f) m.Facing = -1;

            bool inWater = WaterAtCenter(terrain, body);

            // Water entry (any state but swimming).
            if (inWater && state != PlatformerState.Swimming)
            {
                if (m.Has(MoveAbility.Swim))
                {
                    SetState(ref m, PlatformerState.Swimming);
                    body.Velocity *= .35f;
                    m.Events |= PlatformerEvent.SwimEnter;
                    state = PlatformerState.Swimming;
                }
                else m.Events |= PlatformerEvent.ColdWater;
            }

            switch (state)
            {
                case PlatformerState.Normal: Normal(terrain, ref body, ref m, intent, ref stamina, dt, gliding: false); break;
                case PlatformerState.Gliding: Normal(terrain, ref body, ref m, intent, ref stamina, dt, gliding: true); break;
                case PlatformerState.Climbing: Climb(terrain, ref body, ref m, intent, ref stamina, dt); break;
                case PlatformerState.Vaulting: Vault(terrain, ref body, ref m, dt); break;
                case PlatformerState.Dashing: Dash(terrain, ref body, ref m, dt); break;
                case PlatformerState.Pounding: Pound(terrain, ref body, ref m, dt); break;
                case PlatformerState.Swimming: Swim(terrain, ref body, ref m, intent, dt); break;
            }

            if (body.Grounded)
            {
                body.AirTime = 0f;
                m.AirDashUsed = false;
                if (!wasGrounded && m.State != PlatformerState.Climbing)
                {
                    m.Events |= PlatformerEvent.Landed;
                    m.LandSpeed = Math.Max(previousVy, 0f);
                }
            }
            else body.AirTime += dt;

            // Stamina comes back on the ground and in water, after a short delay.
            if ((body.Grounded || m.State == PlatformerState.Swimming) && m.State != PlatformerState.Climbing)
            {
                if (stamina.RechargeDelayTimer > 0f) stamina.RechargeDelayTimer -= dt;
                else stamina.CurrentStamina = Math.Min(stamina.TotalMaxStamina, stamina.CurrentStamina + stamina.RechargeRatePerSecond * dt);
                m.StaminaEmptyNoted = false;
            }

            if (TouchesHazard(terrain, body)) m.Events |= PlatformerEvent.Hazard;
        }

        // ------------------------------------------------------------------ states

        private static void Normal<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m,
            in PlatformerIntentComponent intent, ref StaminaComponent stamina, float dt, bool gliding) where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            var v = body.Velocity;
            bool grounded = body.Grounded;

            // Gear presses first: they replace this state.
            if (intent.DashPressed && m.Has(MoveAbility.Dash) && m.DashCooldownTimer <= 0f && (grounded || !m.AirDashUsed))
            {
                StartDash(ref body, ref m, intent);
                Dash(terrain, ref body, ref m, dt);
                return;
            }
            if (intent.PoundPressed && m.Has(MoveAbility.Pound) && !grounded)
            {
                SetState(ref m, PlatformerState.Pounding);
                body.Velocity = Vector2.Zero;
                m.Events |= PlatformerEvent.PoundStart;
                return;
            }

            // Drop through a one-way floor: down + jump while standing on one only.
            if (grounded && intent.JumpPressed && intent.MoveY > .5f && StandsOnOneWayOnly(terrain, body))
            {
                m.DropTimer = .22f;
                m.BufferTimer = 0f;
                m.CoyoteTimer = 0f;
                body.Grounded = grounded = false;
                m.Events |= PlatformerEvent.DroppedThrough;
            }

            // Horizontal.
            float maxSpeed = gliding ? t.GlideSpeed : t.RunSpeed;
            float target = Math.Clamp(intent.MoveX, -1f, 1f) * maxSpeed;
            float accel = grounded
                ? (Math.Abs(intent.MoveX) > .1f ? t.GroundAccel : t.GroundDecel)
                : (Math.Abs(intent.MoveX) > .1f ? t.AirAccel : t.AirDecel);
            // Faster than the run speed (dash carry-over): keep momentum in the air.
            if (!grounded && Math.Abs(v.X) > maxSpeed && Math.Sign(v.X) == Math.Sign(target)) accel = t.AirDecel * .5f;
            v.X = Approach(v.X, target, accel * dt);

            // Jump (buffered, coyote).
            if (m.BufferTimer > 0f && m.CoyoteTimer > 0f && m.DropTimer <= 0f)
            {
                v.Y = -t.JumpSpeed;
                m.BufferTimer = 0f;
                m.CoyoteTimer = 0f;
                m.JumpCutReady = true;
                grounded = false;
                gliding = false;
                m.Events |= PlatformerEvent.Jumped;
            }
            if (m.JumpCutReady && v.Y < 0f && !intent.JumpHeld)
            {
                v.Y *= t.JumpCutMultiplier;
                m.JumpCutReady = false;
            }
            if (v.Y >= 0f) m.JumpCutReady = false;

            // Glide in/out.
            bool updraft = UpdraftAtCenter(terrain, body);
            bool canGlide = !grounded && m.Has(MoveAbility.Glide) && intent.JumpHeld && (v.Y >= -10f || (gliding && updraft));
            if (canGlide && !gliding) { SetState(ref m, PlatformerState.Gliding); m.Events |= PlatformerEvent.GlideStart; gliding = true; }
            else if (!canGlide && gliding) { SetState(ref m, PlatformerState.Normal); gliding = false; }

            // Vertical.
            if (gliding)
            {
                if (updraft)
                {
                    v.Y = Math.Max(v.Y - t.UpdraftAccel * dt, -t.UpdraftMaxRise);
                    m.Events |= PlatformerEvent.Updraft;
                }
                else v.Y = v.Y > t.GlideFallSpeed ? Approach(v.Y, t.GlideFallSpeed, 1500f * dt) : Math.Min(t.GlideFallSpeed, v.Y + t.Gravity * .5f * dt);
            }
            else if (!grounded)
            {
                float g = t.Gravity;
                if (v.Y > 0f) g *= t.FallGravityMultiplier;
                else if (Math.Abs(v.Y) < t.ApexThreshold && intent.JumpHeld) g *= t.ApexGravityMultiplier;
                v.Y = Math.Min(v.Y + g * dt, t.MaxFallSpeed);
            }
            else if (v.Y > 0f) v.Y = 0f;

            body.Velocity = v;

            // Grab a wall: push into it in the air, or push into it and hold up on the ground.
            if (m.Has(MoveAbility.Climb) && m.RegrabTimer <= 0f && stamina.CurrentStamina > .02f)
            {
                int dir = intent.MoveX > .3f ? 1 : intent.MoveX < -.3f ? -1 : 0;
                bool wantsGrab = dir != 0 && (!grounded || intent.MoveY < -.5f);
                if (wantsGrab && CanHoldWall(terrain, body, m, dir))
                {
                    SetState(ref m, PlatformerState.Climbing);
                    m.ClimbDirection = dir;
                    m.Facing = dir;
                    body.Velocity = new Vector2(0f, Math.Min(0f, v.Y * .3f));
                    m.Events |= PlatformerEvent.ClimbStart;
                    Climb(terrain, ref body, ref m, intent, ref stamina, dt);
                    return;
                }
            }

            MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: grounded && body.Velocity.Y >= 0f);
        }

        private static void Climb<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m,
            in PlatformerIntentComponent intent, ref StaminaComponent stamina, float dt) where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            int dir = m.ClimbDirection;

            if (intent.JumpPressed)
            {
                SetState(ref m, PlatformerState.Normal);
                m.RegrabTimer = t.ClimbRegrabDelay;
                m.Facing = -dir;
                m.BufferTimer = 0f;
                m.JumpCutReady = true;
                body.Velocity = new Vector2(-dir * t.ClimbJumpX, -t.ClimbJumpY);
                m.Events |= PlatformerEvent.ClimbJump;
                MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
                return;
            }
            if (intent.MoveX * dir < -.3f || (body.Grounded && intent.MoveY > .3f))
            {
                SetState(ref m, PlatformerState.Normal);
                m.RegrabTimer = t.ClimbRegrabDelay;
                body.Velocity = new Vector2(-dir * 30f, 0f);
                MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
                return;
            }

            float vy;
            bool empty = stamina.CurrentStamina <= 0f;
            if (empty)
            {
                vy = t.ClimbSlideSpeed;
                if (!m.StaminaEmptyNoted) { m.StaminaEmptyNoted = true; m.Events |= PlatformerEvent.StaminaEmpty; }
            }
            else if (intent.MoveY < -.3f)
            {
                vy = -t.ClimbSpeed;
                Spend(ref stamina, t.ClimbStaminaPerSecond * dt, m.Tuning.StaminaRechargeDelay);
            }
            else if (intent.MoveY > .3f) vy = t.ClimbDownSpeed;
            else
            {
                vy = 0f;
                Spend(ref stamina, t.ClimbStaminaPerSecond * t.ClimbHangStaminaScale * dt, m.Tuning.StaminaRechargeDelay);
            }

            body.Velocity = new Vector2(dir * 40f, vy);
            MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
            body.Velocity.X = 0f;

            // The wall ends: over the top (vault) or off the bottom (fall).
            ColumnBeside(terrain, body, dir, out int upper, out int lower);
            if (upper == 0 && lower > 0 && vy < 0f)
            {
                SetState(ref m, PlatformerState.Vaulting);
                m.VaultPhase = 0;
                m.Events |= PlatformerEvent.Vaulted;
            }
            else if (upper == 0 && lower == 0)
            {
                SetState(ref m, PlatformerState.Normal);
                m.RegrabTimer = .08f;
            }
            else if (body.Grounded && vy > 0f) SetState(ref m, PlatformerState.Normal);
        }

        /// <summary>Over the top of a wall: rise until the feet clear it, then step onto it. Moves through the mover (no snapping).</summary>
        private static void Vault<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m, float dt)
            where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            int dir = m.ClimbDirection;
            ColumnBeside(terrain, body, dir, out _, out int lower);
            bool feetClear = lower == 0 && !terrain.IsSolid(dir > 0 ? body.Position.X + body.Box.Width : body.Position.X - 1, body.Position.Y + body.Box.Height - 1);
            if (m.VaultPhase == 0 && (feetClear || m.StateTime > .35f)) { m.VaultPhase = 1; m.StateTime = 0f; }
            body.Velocity = m.VaultPhase == 0 ? new Vector2(0f, -t.VaultSpeed) : new Vector2(dir * t.VaultSpeed * .8f, 0f);
            MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: m.VaultPhase == 1);
            if (m.VaultPhase == 1 && (m.StateTime > .14f || (m.Events & PlatformerEvent.HeadBump) != 0))
            {
                SetState(ref m, PlatformerState.Normal);
                body.Velocity = new Vector2(dir * t.RunSpeed * .4f, 0f);
            }
        }

        private static void StartDash(ref PixelBodyComponent body, ref PixelPlatformerComponent m, in PlatformerIntentComponent intent)
        {
            SetState(ref m, PlatformerState.Dashing);
            m.DashDirection = intent.MoveX > .3f ? 1 : intent.MoveX < -.3f ? -1 : m.Facing;
            m.Facing = m.DashDirection;
            if (!body.Grounded) m.AirDashUsed = true;
            m.DashCooldownTimer = m.Tuning.DashCooldown + m.Tuning.DashTime;
            m.Events |= PlatformerEvent.DashStart;
        }

        private static void Dash<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m, float dt)
            where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            body.Velocity = new Vector2(m.DashDirection * t.DashSpeed, 0f);
            var result = MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: body.Grounded);
            if (result.HitWall)
            {
                int x = m.DashDirection > 0 ? body.Position.X + body.Box.Width : body.Position.X - 1;
                m.DashWallPoint = new Point(x, body.Position.Y + body.Box.Height / 2);
                m.Events |= PlatformerEvent.DashHitWall;
                SetState(ref m, PlatformerState.Normal);
                body.Velocity = Vector2.Zero;
                return;
            }
            if (m.StateTime >= t.DashTime)
            {
                SetState(ref m, PlatformerState.Normal);
                body.Velocity = new Vector2(m.DashDirection * t.RunSpeed * 1.1f, 0f);
            }
        }

        private static void Pound<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m, float dt)
            where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            if (m.StateTime < t.PoundWindup) { body.Velocity = Vector2.Zero; return; }
            body.Velocity = new Vector2(0f, t.PoundSpeed);
            MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
            if (body.Grounded)
            {
                m.PoundPoint = new Point(body.Position.X + body.Box.Width / 2, body.Position.Y + body.Box.Height);
                m.Events |= PlatformerEvent.PoundLand;
                m.LandSpeed = t.PoundSpeed;
                SetState(ref m, PlatformerState.Normal);
                body.Velocity = Vector2.Zero;
            }
        }

        private static void Swim<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m,
            in PlatformerIntentComponent intent, float dt) where TTerrain : struct, IPlatformerTerrain
        {
            ref readonly var t = ref m.Tuning;
            bool inWater = WaterAtCenter(terrain, body);
            bool headOut = !terrain.IsWater(body.Position.X + body.Box.Width / 2, body.Position.Y + 2);
            if (!inWater)
            {
                SetState(ref m, PlatformerState.Normal);
                m.Events |= PlatformerEvent.SwimExit;
                if (intent.JumpHeld && body.Velocity.Y < 0f) { body.Velocity.Y = -t.JumpSpeed * t.SwimJumpMultiplier; m.Events |= PlatformerEvent.Jumped; m.JumpCutReady = true; }
                MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
                return;
            }
            if (intent.JumpPressed && headOut)
            {
                SetState(ref m, PlatformerState.Normal);
                m.Events |= PlatformerEvent.SwimExit | PlatformerEvent.Jumped;
                m.JumpCutReady = true;
                body.Velocity = new Vector2(body.Velocity.X, -t.JumpSpeed * t.SwimJumpMultiplier);
                MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
                return;
            }
            var want = new Vector2(Math.Clamp(intent.MoveX, -1f, 1f), Math.Clamp(intent.MoveY, -1f, 1f));
            if (intent.JumpHeld && want.Y > -.1f) want.Y = -1f;
            var target = want * t.SwimSpeed;
            if (Math.Abs(want.Y) < .1f) target.Y = headOut ? 0f : -t.SwimBuoyancy;
            body.Velocity = new Vector2(Approach(body.Velocity.X, target.X, t.SwimAccel * dt), Approach(body.Velocity.Y, target.Y, t.SwimAccel * dt));
            // Don't bob out of the surface by buoyancy alone.
            if (headOut && body.Velocity.Y < 0f && !intent.JumpHeld && want.Y >= -.1f) body.Velocity.Y = 0f;
            MoveBody(terrain, ref body, ref m, dt, allowGroundSnap: false);
        }

        // ------------------------------------------------------------------ helpers

        private static PixelMoveResult MoveBody<TTerrain>(in TTerrain terrain, ref PixelBodyComponent body, ref PixelPlatformerComponent m,
            float dt, bool allowGroundSnap) where TTerrain : struct, IPlatformerTerrain
        {
            var grid = new OneWayGrid<TTerrain>(terrain, body.Position.Y + body.Box.Height - 1, m.DropTimer > 0f);
            var position = body.Position;
            var remainder = body.Remainder;
            var velocity = body.Velocity;
            var result = PixelMover.Move(grid, ref position, ref remainder, ref velocity, body.Box, m.Tuning.Move, allowGroundSnap, dt);
            body.Position = position;
            body.Remainder = remainder;
            body.Velocity = velocity;
            var after = new OneWayGrid<TTerrain>(terrain, body.Position.Y + body.Box.Height - 1, m.DropTimer > 0f);
            body.Grounded = PixelMover.IsGrounded(after, body.Position, body.Box);
            if (result.HitCeiling) m.Events |= PlatformerEvent.HeadBump;
            return result;
        }

        private static void SetState(ref PixelPlatformerComponent m, PlatformerState state)
        {
            m.State = state;
            m.StateTime = 0f;
        }

        private static void Spend(ref StaminaComponent stamina, float amount, float delay)
        {
            stamina.CurrentStamina = Math.Max(0f, stamina.CurrentStamina - amount);
            stamina.RechargeDelayTimer = delay;
        }

        public static float Approach(float value, float target, float step) =>
            value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

        /// <summary>Solid pixels in the column beside the body, split into the upper and lower half.</summary>
        public static void ColumnBeside<TTerrain>(in TTerrain terrain, in PixelBodyComponent body, int dir, out int upper, out int lower)
            where TTerrain : struct, IPlatformerTerrain
        {
            int x = dir < 0 ? body.Position.X - 1 : body.Position.X + body.Box.Width;
            int half = body.Box.Height / 2;
            upper = lower = 0;
            for (int y = 1; y < body.Box.Height - 2; y++)
            {
                if (!terrain.IsSolid(x, body.Position.Y + y)) continue;
                if (y < half) upper++; else lower++;
            }
        }

        private static bool CanHoldWall<TTerrain>(in TTerrain terrain, in PixelBodyComponent body, in PixelPlatformerComponent m, int dir)
            where TTerrain : struct, IPlatformerTerrain
        {
            ColumnBeside(terrain, body, dir, out int upper, out int lower);
            // The upper body must be against the wall (else it is a step or a ledge to vault).
            return upper >= body.Box.Height / 4 && upper + lower >= body.Box.Height / 2;
        }

        private static bool StandsOnOneWayOnly<TTerrain>(in TTerrain terrain, in PixelBodyComponent body) where TTerrain : struct, IPlatformerTerrain
        {
            int y = body.Position.Y + body.Box.Height;
            bool oneWay = false;
            for (int x = 0; x < body.Box.Width; x++)
            {
                int px = body.Position.X + x;
                if (terrain.IsSolid(px, y)) return false;
                if (terrain.IsOneWay(px, y)) oneWay = true;
            }
            return oneWay;
        }

        private static bool WaterAtCenter<TTerrain>(in TTerrain terrain, in PixelBodyComponent body) where TTerrain : struct, IPlatformerTerrain =>
            terrain.IsWater(body.Position.X + body.Box.Width / 2, body.Position.Y + body.Box.Height / 2);

        private static bool UpdraftAtCenter<TTerrain>(in TTerrain terrain, in PixelBodyComponent body) where TTerrain : struct, IPlatformerTerrain =>
            terrain.IsUpdraft(body.Position.X + body.Box.Width / 2, body.Position.Y + body.Box.Height / 2);

        /// <summary>Hazard pixels inside the body (sampled every 2 px; corners excluded).</summary>
        public static bool TouchesHazard<TTerrain>(in TTerrain terrain, in PixelBodyComponent body) where TTerrain : struct, IPlatformerTerrain
        {
            for (int y = 1; y < body.Box.Height; y += 2)
                for (int x = 1; x < body.Box.Width - 1; x += 2)
                    if (terrain.IsHazard(body.Position.X + x, body.Position.Y + y)) return true;
            return false;
        }
    }

    /// <summary>Keeps <see cref="SafeGroundComponent"/> on the last spot the body stood still and safe for a moment.</summary>
    public static class SafeGround
    {
        public const float StableSeconds = .15f;

        public static void Track<TTerrain>(in TTerrain terrain, in PixelBodyComponent body, in PixelPlatformerComponent motor,
            ref SafeGroundComponent safe, float dt) where TTerrain : struct, IPlatformerTerrain
        {
            if (!IsSafeSpot(terrain, body, motor)) { safe.StableTime = 0f; return; }
            safe.StableTime += dt;
            if (safe.StableTime >= StableSeconds) { safe.Position = body.Position; safe.Valid = true; }
        }

        /// <summary>Standing on solid ground with both feet, nothing unsafe under or near, not in water or a hazard.</summary>
        public static bool IsSafeSpot<TTerrain>(in TTerrain terrain, in PixelBodyComponent body, in PixelPlatformerComponent motor)
            where TTerrain : struct, IPlatformerTerrain
        {
            if (!body.Grounded || motor.State != PlatformerState.Normal) return false;
            if (motor.Happened(PlatformerEvent.Hazard) || motor.Happened(PlatformerEvent.ColdWater)) return false;
            int feet = body.Position.Y + body.Box.Height;
            int left = body.Position.X + 1, right = body.Position.X + body.Box.Width - 2;
            if (!SolidBelow(terrain, left, feet) || !SolidBelow(terrain, right, feet)) return false;
            const int margin = 10;
            for (int x = body.Position.X - margin; x < body.Position.X + body.Box.Width + margin; x += 2)
            {
                if (terrain.IsUnsafeGround(x, feet) || terrain.IsUnsafeGround(x, feet + 1)) return false;
                for (int y = body.Position.Y - 4; y <= feet + 2; y += 3)
                    if (terrain.IsHazard(x, y) || terrain.IsWater(x, y)) return false;
            }
            return true;
        }

        private static bool SolidBelow<TTerrain>(in TTerrain terrain, int x, int feet) where TTerrain : struct, IPlatformerTerrain
        {
            for (int k = 0; k < 3; k++) if (terrain.IsSolid(x, feet + k)) return true;
            return false;
        }
    }
}
