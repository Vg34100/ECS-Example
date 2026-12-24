using System;
using ECS_Base.Mechanics.Hike.Data;
using ECS_Base.Mechanics.SideScroller.Components;
using ECS_Base.Mechanics.SideScroller.Systems;
using ECS_Base.Mechanics.Stats.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Hike.Playtest
{
    /// <summary>What the summit runner holds this frame (actions, like a player's hands).</summary>
    public struct HikeSummitPad
    {
        public bool Left, Right, Up, Down, Jump, Dash;
    }

    /// <summary>
    /// Round 4: plays the summit trail (see tools/highpine-world.py SUMMIT GATE) stage by stage with plain held inputs:
    /// CLIMB the chimney, GLIDE the bramble pit, DASH the cracked wall, SWIM under the curtain, SLAM the cracked floor,
    /// ride the GUST to the shoulder and walk to the summit. Used by the "summit" footage bot and by the tests (which
    /// prove a player with every gear can get through). Positions are tiles of the generated map.
    /// </summary>
    public sealed class HikeSummitRun
    {
        public enum Stage { Climb, Glide, Dash, Swim, Slam, Gust, Done }

        /// <summary>Where each stage starts (foot tile) and its checkpoint stone (the stone that ends it).</summary>
        public static readonly Point[] Starts = { new(172, 57), new(174, 45), new(154, 41), new(163, 33), new(171, 29), new(158, 27) };
        public static readonly Point[] Stones = { new(174, 45), new(154, 41), new(163, 33), new(171, 29), new(158, 27) };

        public Stage Current;
        private float _t;
        private int _phase;
        private bool _toggle;

        public HikeSummitRun(Stage start = Stage.Climb) { Current = start; }

        private static float Px(int tile) => tile * HikeTerrain.TileSize + HikeTerrain.TileSize / 2f;
        private static float Py(int tileRow) => tileRow * HikeTerrain.TileSize;

        private void Next(Stage s) { Current = s; _t = 0f; _phase = 0; }

        /// <summary>One frame of the runner. <paramref name="summit"/> = the summit was reached.</summary>
        public HikeSummitPad Step(HikeProgress progress, SideScrollerBodyComponent b, SideMoveStateComponent m, StaminaComponent st, float dt, bool summit)
        {
            _t += dt;
            var pad = new HikeSummitPad();
            var feet = b.Feet();
            float x = feet.X, y = feet.Y;
            bool ground = b.Grounded && m.Move == SideMove.None;
            bool rested = st.CurrentStamina >= st.TotalMaxStamina - .05f;

            // A stage is over once its stone is touched.
            if (Current < Stage.Done && (int)Current < Stones.Length)
            {
                var stone = Stones[(int)Current];
                if (progress.Collected.Contains($"Y:{stone.X},{stone.Y}") && Math.Abs(x - Px(stone.X)) < 24f && Math.Abs(y - Py(stone.Y + 1)) < 30f)
                    Next(Current + 1);
            }
            if (summit) Current = Stage.Done;

            switch (Current)
            {
                case Stage.Climb:
                    // Chimney: climb the east wall (x177) to the top, then hop west onto the upper chamber floor.
                    if (b.Grounded && y <= Py(46) + 2f && x < Px(175)) { pad.Left = x > Px(174) + 2f; pad.Right = x < Px(174) - 2f; break; }
                    if (m.Move == SideMove.Climb && y < Py(43)) { pad.Left = true; pad.Jump = _t % .3f < .12f; break; }   // wall-jump onto the chamber floor
                    if (_phase == 1 || (!b.Grounded && m.Move == SideMove.None && y < Py(46) && b.Velocity.Y > -30f)) { _phase = 1; pad.Left = true; break; }
                    if (ground && !rested) break;
                    pad.Right = true; pad.Up = true;
                    pad.Jump = ground && _t % .5f < .12f || (!b.Grounded && m.Move == SideMove.None && b.Velocity.Y < 0f);
                    break;

                case Stage.Glide:
                    // Up the chamber's west wall (x169) to the hall floor (row 41), then run and glide over the pit.
                    bool flying = !b.Grounded && m.Move != SideMove.Climb && x < Px(168);
                    if (y > Py(42) + 2f && !flying)
                    {
                        if (ground && !rested && x < Px(171)) break;
                        pad.Left = true; pad.Up = true;
                        pad.Jump = ground && x < Px(171) && _t % .5f < .12f || (!b.Grounded && m.Move == SideMove.None && b.Velocity.Y < 0f);
                    }
                    else
                    {
                        if (ground && !rested && x > Px(160)) break;                           // catch your breath: an empty bar folds the cape
                        pad.Left = x > Px(154);
                        if (ground && x <= Px(167) + 6f && x > Px(160)) pad.Jump = true;      // take off at the pit's edge
                        if (!b.Grounded) pad.Jump = true;                                       // hold: glide
                    }
                    break;

                case Stage.Dash:
                    // Climb the west shaft (wall x152) to the middle hall, then dash through the cracked wall.
                    if (_phase == 1 && !b.Grounded) { pad.Right = true; pad.Up = m.Move == SideMove.Climb; break; }
                    if (y > Py(34) + 2f)
                    {
                        if (ground && !rested) break;
                        pad.Left = true; pad.Up = true;
                        pad.Jump = ground && _t % .5f < .12f || (!b.Grounded && m.Move == SideMove.None && b.Velocity.Y < 0f);
                        if (m.Move == SideMove.Climb && y < Py(33) + 4f) { _toggle = !_toggle; pad.Left = false; pad.Up = false; pad.Right = true; pad.Jump = _toggle; _phase = 1; }
                    }
                    else if (m.Move == SideMove.Climb && x < Px(154)) { pad.Left = true; pad.Up = true; if (y < Py(33) + 4f) { _toggle = !_toggle; pad.Left = false; pad.Up = false; pad.Right = true; pad.Jump = _toggle; _phase = 1; } }
                    else
                    {
                        if (b.Grounded) _phase = 0;
                        pad.Right = x < Px(163);
                        pad.Left = x > Px(163) + 6f;
                        if (ground && x > Px(156) && x < Px(161) && progress != null)
                        {
                            if (!rested) { pad.Right = false; break; }                      // a dash needs the stamina
                            _toggle = !_toggle; pad.Dash = _toggle;
                        }
                    }
                    break;

                case Stage.Swim:
                    // Into the flooded end, dive under the curtain (x170) along the bottom row, come up on the far side.
                    if (x < Px(169)) { pad.Right = true; if (m.Move == SideMove.Swim) pad.Down = true; }
                    else if (x < Px(172) && y > Py(31) + 8f) { pad.Right = true; pad.Down = y < Py(34) - 4f; }
                    else
                    {
                        // surface at x174-175, hop west onto the shelf (x171-173)
                        pad.Up = x >= Px(174);
                        pad.Right = x < Px(174);
                        if (m.Move == SideMove.Swim && y < Py(31) + 12f && x >= Px(174) - 6f) { _toggle = !_toggle; pad.Jump = _toggle; pad.Left = true; pad.Right = false; }
                        if (!b.Grounded && m.Move != SideMove.Swim) { pad.Left = true; pad.Right = false; pad.Jump = b.Velocity.Y < 0f; }
                        if (b.Grounded && y < Py(30) + 2f) { pad.Left = x > Px(171) + 2f; pad.Right = false; pad.Up = false; }
                    }
                    break;

                case Stage.Slam:
                    // Climb the east wall (x177) to the upper hall, walk west, pound through the cracked floor.
                    if (y > Py(23) + 2f && x > Px(166))
                    {
                        // climb the east wall past the one-way boards, then let go west onto them
                        if (m.Move == SideMove.Climb && y < Py(22)) { pad.Left = true; break; }
                        if (!b.Grounded && m.Move == SideMove.None && y < Py(23)) { pad.Left = true; break; }
                        if (ground && !rested) break;
                        pad.Right = true; pad.Up = true;
                        pad.Jump = ground && _t % .5f < .12f || (!b.Grounded && m.Move == SideMove.None && b.Velocity.Y < 0f);
                    }
                    else if (y <= Py(23) + 2f)
                    {
                        pad.Left = x > Px(163);
                        if (ground && x <= Px(164) + 4f) { _phase = 1; pad.Jump = true; }
                        if (_phase == 1 && !b.Grounded && b.Velocity.Y > -40f) { pad.Down = true; pad.Jump = _t % .2f < .1f; }
                    }
                    else pad.Left = x > Px(158);
                    break;

                case Stage.Gust:
                    // West along the pocket into the updraft, cape open, out on the shoulder, then up to the summit.
                    if (y > Py(11) && x > Px(155) - 20f)
                    {
                        pad.Left = x > Px(155) + 8f;
                        if (ground && x <= Px(157)) pad.Jump = true;
                        if (!b.Grounded) pad.Jump = true;
                    }
                    else
                    {
                        pad.Right = true;
                        if (!b.Grounded) pad.Jump = b.Velocity.Y < 0f || m.Move == SideMove.Glide;
                        else pad.Jump = _t % .6f < .2f;
                    }
                    break;
            }
            return pad;
        }
    }
}
