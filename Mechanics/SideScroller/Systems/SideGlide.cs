using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using System;

namespace ECS_Base.Mechanics.SideScroller.Systems
{
    /// <summary>
    /// GLIDE rules: airborne, jump held and not rising fast = gliding. A glider falls at
    /// <see cref="SideGlideComponent.FallSpeed"/>, steers at <see cref="SideGlideComponent.Speed"/>, and rising air lifts
    /// it. Gliding is the plain motion with a changed tuning, so jumps, coyote time and landing stay identical.
    /// </summary>
    public static class SideGlide
    {
        /// <summary>Decides glide on/off for this frame and adjusts the tuning copy. Returns true while gliding.</summary>
        public static bool Update(ref SideScrollerBodyComponent body, in SideScrollerIntentComponent intent, ref SideMoveStateComponent state,
            in SideGlideComponent glide, ISideScrollerEnvironment env, ref SideScrollerTuning tuning)
        {
            bool gliding = state.Move == SideMove.Glide;
            bool updraft = SideMoves.UpdraftAtCenter(env, body);
            bool canGlide = !body.Grounded && intent.JumpHeld && (body.Velocity.Y >= -10f || (gliding && updraft));
            if (canGlide && !gliding) { SideMoves.SetMove(ref state, SideMove.Glide); state.Events |= SideMoveEvents.GlideStart; gliding = true; }
            else if (!canGlide && gliding) { SideMoves.SetMove(ref state, SideMove.None); gliding = false; }
            if (!gliding) return false;

            tuning.RunSpeed = glide.Speed;
            tuning.MaxFallSpeed = glide.FallSpeed;
            if (updraft)
            {
                tuning.Gravity = 0f;
                tuning.ForceToSpeed = 0f;
                body.ExternalAcceleration.Y -= glide.UpdraftAcceleration;
                state.Events |= SideMoveEvents.Updraft;
            }
            return true;
        }

        /// <summary>Caps the rise in rising air.</summary>
        public static void AfterStep(ref SideScrollerBodyComponent body, ref SideMoveStateComponent state, in SideGlideComponent glide, ISideScrollerEnvironment env)
        {
            if (state.Move != SideMove.Glide) return;
            if (body.Velocity.Y < -glide.UpdraftMaxRise) body.Velocity.Y = -glide.UpdraftMaxRise;
            if (body.Grounded) SideMoves.SetMove(ref state, SideMove.None);
        }
    }
}
