using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Audio.UiSounds
{
    /// <summary>
    /// Menu sounds, one family (2026-12-27). Order = priority: when several are asked for in one frame only the highest
    /// plays (a confirm on a locked card plays LOCKED, a confirm that toggles a setting plays TOGGLE). Append only.
    /// </summary>
    public enum UiSound { Move, Confirm, Back, Open, Close, Tab, Toggle, Equip, Purchase, Locked, Error }

    /// <summary>
    /// Collects the frame's UI sound requests and decides what plays (generic: any menu code calls <see cref="Request"/>,
    /// the game calls <see cref="Flush"/> once per frame). Per thread, so parallel tests never see each other's requests;
    /// the game runs on one thread. Move sounds are rate-limited so a held key or a fast mouse sweep never buzzes.
    /// </summary>
    public static class UiSoundBus
    {
        /// <summary>Two move sounds closer than this share one.</summary>
        public const double MoveMinGapSeconds = .06;

        public readonly struct Request
        {
            public readonly UiSound Sound;
            /// <summary>Optional 0..1 value (toggle/slider: the side or level; pitch follows it). Negative = none.</summary>
            public readonly float Value;
            public Request(UiSound sound, float value = -1f) { Sound = sound; Value = value; }
        }

        [ThreadStatic] private static List<Request> _pending;
        [ThreadStatic] private static double _lastMove;
        [ThreadStatic] private static List<UiSound> _log;

        private static List<Request> Pending => _pending ??= new List<Request>();

        /// <summary>Asks for a UI sound this frame.</summary>
        public static void Ask(UiSound sound, float value = -1f) => Pending.Add(new Request(sound, value));

        public static int PendingCount => _pending?.Count ?? 0;

        /// <summary>
        /// Picks the frame's sound (highest priority; for equal priority the last asked) and clears the queue.
        /// Returns false when nothing plays (empty, or a move inside the rate limit). Records it in the test log.
        /// </summary>
        public static bool Flush(double now, out Request chosen)
        {
            chosen = default;
            var pending = _pending;
            if (pending == null || pending.Count == 0) return false;
            int best = 0;
            for (int i = 1; i < pending.Count; i++) if (pending[i].Sound >= pending[best].Sound) best = i;
            chosen = pending[best];
            pending.Clear();
            if (chosen.Sound == UiSound.Move)
            {
                if (now - _lastMove < MoveMinGapSeconds && now >= _lastMove) return false;
                _lastMove = now;
            }
            _log?.Add(chosen.Sound);
            return true;
        }

        /// <summary>Drops pending requests (world reset).</summary>
        public static void Clear() => _pending?.Clear();

        /// <summary>Tests: start recording the sounds <see cref="Flush"/> picks on this thread (and reset the queue).</summary>
        public static List<UiSound> BeginLog()
        {
            _pending?.Clear();
            _lastMove = double.NegativeInfinity;
            return _log = new List<UiSound>();
        }

        public static void EndLog() => _log = null;
    }
}
