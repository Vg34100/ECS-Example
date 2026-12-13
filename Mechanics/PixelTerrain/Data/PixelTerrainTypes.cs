using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.PixelTerrain.Data
{
    /// <summary>
    /// A grid of solid / empty pixels (1 cell = 1 px). Implement it on a struct over your own cell storage and pass
    /// the struct to <see cref="Systems.PixelMover"/> (generic, so no boxing per query).
    /// </summary>
    public interface IPixelSolidGrid
    {
        bool IsSolid(int x, int y);
    }

    /// <summary>
    /// A pixel hitbox: a <see cref="Width"/> x <see cref="Height"/> rectangle with its corners rounded off. A cut of
    /// n drops the n(n+1)/2 pixels nearest each corner (1 = the corner pixel, 2 = a 3-pixel triangle), so one-pixel
    /// specks on organic terrain do not snag a head or a foot.
    /// </summary>
    public struct PixelHitbox
    {
        public int Width;
        public int Height;
        public int TopCornerCut;
        public int BottomCornerCut;

        public PixelHitbox(int width, int height, int topCornerCut = 0, int bottomCornerCut = 0)
        {
            Width = width;
            Height = height;
            TopCornerCut = topCornerCut;
            BottomCornerCut = bottomCornerCut;
        }

        /// <summary>Is local pixel (x, y), 0..Width-1 / 0..Height-1, part of the shape?</summary>
        public readonly bool Contains(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return false;
            int fromLeft = x, fromRight = Width - 1 - x;
            int edge = fromLeft < fromRight ? fromLeft : fromRight;
            if (TopCornerCut > 0 && edge + y < TopCornerCut) return false;
            if (BottomCornerCut > 0 && edge + (Height - 1 - y) < BottomCornerCut) return false;
            return true;
        }
    }

    /// <summary>How a <see cref="Systems.PixelMover"/> treats terrain while moving.</summary>
    public struct PixelMoveSettings
    {
        /// <summary>Bumps up to this many pixels are walked over while grounded.</summary>
        public int StepUp;
        /// <summary>Bumps up to this many pixels are hopped while airborne and not falling faster than <see cref="AirStepMaxFallSpeed"/> (catching a ledge lip).</summary>
        public int AirStepUp;
        public float AirStepMaxFallSpeed;
        /// <summary>Walking off a slope or step of up to this many pixels keeps you on the ground (no airtime on descents).</summary>
        public int SnapDown;
        /// <summary>A head bump that a sideways nudge of up to this many pixels clears slides off instead of stopping the jump.</summary>
        public int CornerCorrection;

        public static PixelMoveSettings Default => new PixelMoveSettings
        {
            StepUp = 3,
            AirStepUp = 2,
            AirStepMaxFallSpeed = 40f,
            SnapDown = 4,
            CornerCorrection = 3,
        };
    }

    /// <summary>What happened during one <see cref="Systems.PixelMover.Move{TGrid}"/> call.</summary>
    public struct PixelMoveResult
    {
        public bool HitWall;
        public bool HitCeiling;
        /// <summary>Moving down was stopped by the floor this call (also while standing: compare with the previous ground state for a real landing).</summary>
        public bool Landed;
        public bool Grounded;
        public int SteppedUp;
        public int SnappedDown;
        public int CornerCorrected;
        public Point Moved;
    }
}
