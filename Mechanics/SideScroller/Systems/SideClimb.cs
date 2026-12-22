using System;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// CLIMB rules: grab a wall by pushing into it in the air (or into it + up on the ground); up climbs and costs
    /// stamina, still hangs for a fraction of it, empty slides down. Jump kicks off the wall (optional stamina cost),
    /// pulling away lets go. Reaching the top vaults over it through the mover (no teleport); the wall ending below
    /// the body lets go.
    /// </summary>
    public static class SideClimb
    {
        /// <summary>Starts a climb if the body pushes into a holdable wall. Call after the plain motion step.</summary>
        public static bool TryGrab(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideMoveIntentComponent moves,
            ref SideMoveStateComponent state, in SideClimbComponent climb, in StaminaComponent stamina, TileCollisionMap map)
        {
            if (state.RegrabTimer > 0f || stamina.CurrentStamina <= .02f) return false;
            int dir = intent.MoveX > .3f ? 1 : intent.MoveX < -.3f ? -1 : 0;
            bool wants = dir != 0 && (!body.Grounded || moves.MoveY < -.5f);
            if (!wants || !CanHoldWall(map, body, dir)) return false;
            SideMoves.SetMove(ref state, SideMove.Climb);
            state.Direction = dir;
            body.Facing = dir;
            body.Velocity = new Vector2(0f, Math.Min(0f, body.Velocity.Y * .3f));
            body.Rising = false;
            state.Events |= SideMoveEvents.ClimbStart;
            return true;
        }

        /// <summary>The upper body must touch the wall (else it is a step or a ledge to vault).</summary>
        public static bool CanHoldWall(TileCollisionMap map, in SideScrollerBodyComponent body, int dir)
        {
            SideMoves.ColumnBeside(map, body, dir, out int upper, out int lower);
            return upper >= body.Box.Height / 4 && upper + lower >= body.Box.Height / 2;
        }

        public static void Step(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, in SideMoveIntentComponent moves,
            in SideScrollerTuning tuning, ref SideMoveStateComponent state, in SideClimbComponent climb, ref StaminaComponent stamina,
            TileCollisionMap map, float dt)
        {
            int dir = state.Direction;
            if (intent.JumpPressed && stamina.CurrentStamina >= climb.JumpStaminaCost)
            {
                SideMoves.SetMove(ref state, SideMove.None);
                state.RegrabTimer = climb.RegrabDelay;
                if (climb.JumpStaminaCost > 0f) SideMoves.Spend(ref stamina, climb.JumpStaminaCost, climb.StaminaRechargeDelay);
                body.Facing = -dir;
                body.BufferTimer = 0f;
                body.CoyoteTimer = 0f;
                body.Rising = true;
                body.Velocity = new Vector2(-dir * climb.JumpX, -climb.JumpY);
                state.Events |= SideMoveEvents.ClimbJump;
                SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
                body.Events |= SideScrollerEvents.WallJumped;
                return;
            }
            if (intent.MoveX * dir < -.3f || (body.Grounded && moves.MoveY > .3f))
            {
                SideMoves.SetMove(ref state, SideMove.None);
                state.RegrabTimer = climb.RegrabDelay;
                body.Velocity = new Vector2(-dir * 30f, 0f);
                SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
                return;
            }

            float vy;
            if (stamina.CurrentStamina <= 0f)
            {
                vy = climb.SlideSpeed;
                if (!state.StaminaEmptyNoted) { state.StaminaEmptyNoted = true; state.Events |= SideMoveEvents.StaminaEmpty; }
            }
            else if (moves.MoveY < -.3f)
            {
                vy = -climb.ClimbSpeed;
                SideMoves.Spend(ref stamina, climb.StaminaPerSecond * dt, climb.StaminaRechargeDelay);
            }
            else if (moves.MoveY > .3f) vy = climb.DownSpeed;
            else
            {
                vy = 0f;
                SideMoves.Spend(ref stamina, climb.StaminaPerSecond * climb.HangStaminaScale * dt, climb.StaminaRechargeDelay);
            }

            body.Velocity = new Vector2(dir * 40f, vy);
            SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: false);
            body.Velocity.X = 0f;
            body.Facing = dir;

            SideMoves.ColumnBeside(map, body, dir, out int upper, out int lower);
            if (upper == 0 && lower > 0 && vy < 0f)
            {
                SideMoves.SetMove(ref state, SideMove.Vault);
                state.Phase = 0;
                state.Events |= SideMoveEvents.Vaulted;
            }
            else if (upper == 0 && lower == 0)
            {
                SideMoves.SetMove(ref state, SideMove.None);
                state.RegrabTimer = .08f;
            }
            else if (body.Grounded && vy > 0f) SideMoves.SetMove(ref state, SideMove.None);
        }

        /// <summary>Over the top: rise until the feet clear the wall, then step onto it.</summary>
        public static void Vault(ref SideScrollerBodyComponent body, in SideScrollerTuning tuning, ref SideMoveStateComponent state, in SideClimbComponent climb,
            TileCollisionMap map, float dt)
        {
            int dir = state.Direction;
            SideMoves.ColumnBeside(map, body, dir, out _, out int lower);
            var walls = new SideScrollerGrid(map, int.MaxValue, true);
            bool feetClear = lower == 0 && !walls.IsSolid(dir > 0 ? body.Pixel.X + body.Box.Width : body.Pixel.X - 1, body.Pixel.Y + body.Box.Height - 1);
            if (state.Phase == 0 && (feetClear || state.MoveTime > .35f)) { state.Phase = 1; state.MoveTime = 0f; }
            body.Velocity = state.Phase == 0 ? new Vector2(0f, -climb.VaultSpeed) : new Vector2(dir * climb.VaultSpeed * .8f, 0f);
            SideMoves.MoveBody(ref body, map, dt, allowGroundSnap: state.Phase == 1);
            if (state.Phase == 1 && (state.MoveTime > .14f || body.Has(SideScrollerEvents.HitHead)))
            {
                SideMoves.SetMove(ref state, SideMove.None);
                body.Velocity = new Vector2(dir * tuning.RunSpeed * .4f, 0f);
            }
        }
    }
}
