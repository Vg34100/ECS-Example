using System;
using ECS_Base.Mechanics.Companion.Components;
using ECS_Base.Mechanics.PipMote.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Data;
using ECS_Base.Mechanics.SideScroller.Systems;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    /// <summary>
    /// PIP &amp; MOTE's rules on top of the shared moves (pure, so the level solver uses the same code). DIVE CATCH: a
    /// diving Pip that reaches a thrown Mote catches it, gets the dive back and pops up; throw again, dive again, and a
    /// chain crosses gaps no single jump can.
    /// </summary>
    public static class PipMoves
    {
        public static bool CanCatch(in SideScrollerBodyComponent body, in SideScrollerMovesComponent moves, in CompanionComponent mote)
        {
            if (moves.State != SideScrollerMoveState.Dive || !mote.IsThrown) return false;
            if (moves.AirRefreshes >= PipTuning.CatchesPerAir) return false;
            if (mote.State == CompanionState.Outbound && mote.Travelled < PipTuning.CatchMinTravel) return false;
            return Vector2.Distance(body.Center, mote.Position) <= PipTuning.CatchRadius;
        }

        /// <summary>Catches Mote if <see cref="CanCatch"/>: Mote is back in Pip's paws, the dive is refreshed with a pop.</summary>
        public static bool TryCatch(ref SideScrollerBodyComponent body, ref SideScrollerMovesComponent moves, ref CompanionComponent mote, in SideScrollerMoveTuning m)
        {
            if (!CanCatch(body, moves, mote)) return false;
            mote.State = CompanionState.Following;
            mote.Position = mote.OwnerAnchor;
            mote.Velocity = Vector2.Zero;
            mote.Cooldown = 0.08f;
            SideScrollerMoves.RefreshDive(ref body, ref moves, m);
            return true;
        }

        /// <summary>
        /// The tile a thrown Mote bounced off: marches from its last free position along the throw until the first solid
        /// pixel (up to 12 px). Used by the game and the level solver, so a throw at cracked rock always hits it.
        /// </summary>
        public static Point HitTile(Vector2 position, Vector2 direction, Func<int, int, bool> isSolid)
        {
            for (float d = 1f; d <= 12f; d += 1f)
            {
                var p = position + direction * d;
                if (isSolid((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y))) return new Point((int)MathF.Floor(p.X / 16f), (int)MathF.Floor(p.Y / 16f));
            }
            var q = position + direction * 7f;
            return new Point((int)MathF.Floor(q.X / 16f), (int)MathF.Floor(q.Y / 16f));
        }
    }
}
