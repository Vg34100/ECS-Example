using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Dig.Presentation.Sprites
{
    /// <summary>
    /// Layout of the hand-drawn miner sheet (Content/Dig/Art/miner.aseprite): one row of 23 frames, 24x20 each, feet on the bottom row, body centred on
    /// x 12, drawn facing right. The pick is part of the art (slung on the back, or in the hands while swinging), so the
    /// painter only adds the drill, grapple and bomb at <see cref="Hand"/>.
    /// </summary>
    public static class DigMinerSheet
    {
        public const int FrameWidth = 24, FrameHeight = 20, FrameCount = 23, CenterX = 12;

        public const int Idle0 = 0, Idle1 = 1, Run0 = 2, Jump = 6, Fall = 7, Land = 8, WallSlide = 9,
            SwingSideWindup = 10, SwingSideOver = 11, SwingSideStrike = 12, SwingUpRaise = 13, SwingUpStrike = 14,
            SwingDownRaise = 15, SwingDownStrike = 16, Drill = 17, Grapple = 18, Hurt = 19, Dead0 = 20;

        /// <summary>Sheet frame for an animator frame (swing frames pick a side/up/down arc from the aim).</summary>
        public static int Frame(DigMinerFrame frame, in DigMinerAnimInput input) => frame.Pose switch
        {
            DigMinerPose.Idle => frame.Index == 0 ? Idle0 : Idle1,
            DigMinerPose.Run => Run0 + (frame.Index & 3),
            DigMinerPose.Jump => Jump,
            DigMinerPose.Fall => Fall,
            DigMinerPose.Land => Land,
            DigMinerPose.WallSlide => WallSlide,
            DigMinerPose.Swing => SwingFrame(input.Aim, input.SwingProgress),
            DigMinerPose.Drill => Drill,
            DigMinerPose.Grapple => Grapple,
            DigMinerPose.Hurt => Hurt,
            DigMinerPose.Dead => Dead0 + Math.Clamp(frame.Index, 0, 2),
            _ => Idle0,
        };

        /// <summary>Swing arc frames: aim mostly up / down uses the overhead / floor arc, else the side arc.
        /// Progress 0..1 runs windup -> strike (the strike frame holds for the rest of the swing).</summary>
        public static int SwingFrame(Vector2 aim, float progress)
        {
            float p = Math.Max(0f, progress);
            if (aim.Y < -0.6f) return p < 0.4f ? SwingUpRaise : SwingUpStrike;
            if (aim.Y > 0.6f) return p < 0.4f ? SwingDownRaise : SwingDownStrike;
            return p < 0.3f ? SwingSideWindup : p < 0.5f ? SwingSideOver : SwingSideStrike;
        }

        /// <summary>Glove pixel (frame coords, facing right) for the held drill / grapple / bomb.</summary>
        public static Point Hand(int sheetFrame) => sheetFrame switch
        {
            Idle0 or Idle1 => new Point(14, 15),
            >= Run0 and < Jump => new Point(15, 14),
            Jump or Fall or Grapple => new Point(16, 11),
            Land => new Point(15, 15),
            WallSlide => new Point(17, 11),
            Drill => new Point(16, 13),
            Hurt => new Point(15, 11),
            _ => new Point(15, 14),
        };
    }
}
