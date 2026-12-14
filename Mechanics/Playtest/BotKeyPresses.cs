using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;

namespace ECS_Base.Mechanics.Playtest
{
    /// <summary>
    /// Scheduled presses of one key for footage bots: each press holds the key for a while, and back-to-back presses
    /// get a released frame between them so edge-triggered input (jumps, air jumps, menu confirms) sees every one.
    /// Holds survive into Draw, unlike <see cref="BotInput.Tap"/>, so it also works for input read in Draw.
    /// </summary>
    public sealed class BotKeyPresses
    {
        private readonly Keys _key;
        private readonly List<(float Start, float End)> _presses = new List<(float, float)>();

        public BotKeyPresses(Keys key) { _key = key; }

        /// <summary>True while a press is scheduled at or after <paramref name="time"/>.</summary>
        public bool Busy(float time)
        {
            foreach (var p in _presses) if (p.End > time) return true;
            return false;
        }

        /// <summary>Presses the key at <paramref name="time"/> for <paramref name="hold"/> seconds.</summary>
        public void Press(float time, float hold = 0.1f) => _presses.Add((time, time + hold));

        /// <summary><paramref name="count"/> presses, each held <paramref name="hold"/> s with <paramref name="gap"/> s released between.</summary>
        public void Chain(float time, int count, float hold, float gap = 0.05f)
        {
            for (int i = 0; i < count; i++) Press(time + i * (hold + gap), hold);
        }

        public void Clear() => _presses.Clear();

        /// <summary>Holds the key this frame if a press is running (call after <see cref="BotInput.ReleaseAll"/>).</summary>
        public void Apply(float time, BotInput input)
        {
            bool down = false;
            for (int i = _presses.Count - 1; i >= 0; i--)
            {
                var p = _presses[i];
                if (p.End <= time) { _presses.RemoveAt(i); continue; }
                if (time >= p.Start) down = true;
            }
            if (down) input.Hold(_key, true);
        }
    }
}
