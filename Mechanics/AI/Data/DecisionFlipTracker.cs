using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.AI.Data
{
    /// <summary>
    /// Counts how often agents change their mind (generic, no game types): facing flips, reversals of horizontal motion
    /// (a reversal needs at least <see cref="MoveThreshold"/> px each way, so a 1 px wobble back counts) and decision
    /// (state) changes. A turn (flip and/or reversal) within <see cref="QuickWindow"/> s of the previous one is also counted as
    /// "quick" (that is jitter, not a choice). Feed it once per frame per agent; read or drain the counts.
    /// </summary>
    public sealed class DecisionFlipTracker
    {
        public struct Counts
        {
            public int FacingFlips;
            public int Reversals;
            public int DecisionChanges;
            public int Quick;
            public int Frames;
            public int Total => FacingFlips + Reversals;
        }

        private struct Track
        {
            public int Facing;
            public int Decision;
            public int MoveSign;
            public float AnchorX;
            public float LastTurnAt;
            public int LastTurnTo;
            public Counts Counts;
        }

        private readonly Dictionary<int, Track> _tracks = new Dictionary<int, Track>();

        public float QuickWindow = 0.3f;
        /// <summary>Optional: called with (agent id, time) for every quick turn back.</summary>
        public Action<int, float> OnQuick;
        public float MoveThreshold = 1f;

        public void Observe(int id, float time, int facing, int decision, float x)
        {
            if (!_tracks.TryGetValue(id, out var t))
            {
                _tracks[id] = new Track { Facing = Math.Sign(facing), Decision = decision, AnchorX = x, LastTurnAt = float.MinValue / 2f, Counts = new Counts { Frames = 1 } };
                return;
            }
            t.Counts.Frames++;
            int turnedTo = 0;
            int f = Math.Sign(facing);
            if (f != 0 && t.Facing != 0 && f != t.Facing) { t.Counts.FacingFlips++; turnedTo = f; }
            if (f != 0) t.Facing = f;
            if (decision != t.Decision) { t.Counts.DecisionChanges++; t.Decision = decision; }
            float moved = x - t.AnchorX;
            if (MathF.Abs(moved) >= MoveThreshold)
            {
                int s = Math.Sign(moved);
                if (t.MoveSign != 0 && s != t.MoveSign) { t.Counts.Reversals++; if (turnedTo == 0) turnedTo = s; }
                t.MoveSign = s;
                t.AnchorX = x;
            }
            // A facing flip and the reversal that follows it (same way, soon after) are one turn; a turn back the other
            // way within the window is "quick".
            if (turnedTo != 0)
            {
                bool soon = time - t.LastTurnAt < QuickWindow;
                if (soon && turnedTo == t.LastTurnTo) { }
                else
                {
                    if (soon) { t.Counts.Quick++; OnQuick?.Invoke(id, time); }
                    t.LastTurnAt = time;
                    t.LastTurnTo = turnedTo;
                }
            }
            _tracks[id] = t;
        }

        public Counts Get(int id) => _tracks.TryGetValue(id, out var t) ? t.Counts : default;

        /// <summary>Hands every agent's counts to <paramref name="report"/> and starts the next window (agents not seen since are dropped).</summary>
        public void Drain(Action<int, Counts> report)
        {
            var ids = new List<int>(_tracks.Keys);
            foreach (var id in ids)
            {
                var t = _tracks[id];
                report?.Invoke(id, t.Counts);
                if (t.Counts.Frames == 0) { _tracks.Remove(id); continue; }
                t.Counts = default;
                _tracks[id] = t;
            }
        }
    }
}
