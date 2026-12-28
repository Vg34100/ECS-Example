using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Keeps one repeated sound from stacking into noise when many sources ask for it at once (dozens of bullets bouncing,
    /// hitting or exploding in the same moment). Three rules, all optional:
    /// <list type="bullet">
    /// <item>Grouping: requests closer than <see cref="Window"/> seconds to the last voice share it (no new voice).</item>
    /// <item>Voice cap: at most <see cref="MaxVoices"/> voices started within <see cref="VoiceLength"/> seconds.</item>
    /// <item>Density duck: each voice still ringing takes <see cref="DuckPerVoice"/> off the gain, down to <see cref="DuckFloor"/>.</item>
    /// </list>
    /// The caller passes the clock, so the same rules run live (a monotonic clock) and offline (recorded game time).
    /// </summary>
    public sealed class SoundThrottle
    {
        public double Window;
        public int MaxVoices;
        public double VoiceLength;
        public float DuckPerVoice;
        public float DuckFloor;

        private readonly Queue<double> _voices = new Queue<double>();
        private double _last = double.NegativeInfinity;

        public SoundThrottle(double window, int maxVoices = int.MaxValue, double voiceLength = .1, float duckPerVoice = 0f, float duckFloor = 1f)
        { Window = window; MaxVoices = maxVoices; VoiceLength = voiceLength; DuckPerVoice = duckPerVoice; DuckFloor = duckFloor; }

        /// <summary>Seconds since the last voice started (infinity before the first).</summary>
        public double SinceLast(double now) => now - _last;

        /// <summary>True when a new voice may start at <paramref name="now"/>; <paramref name="gain"/> is its duck (0..1).</summary>
        public bool TryPlay(double now, out float gain)
        {
            gain = 0f;
            if (now < _last) Reset(); // clock went backwards (a new offline render)
            if (now - _last < Window) return false;
            while (_voices.Count > 0 && now - _voices.Peek() >= VoiceLength) _voices.Dequeue();
            if (_voices.Count >= MaxVoices) return false;
            gain = Math.Max(DuckFloor, 1f - DuckPerVoice * _voices.Count);
            _voices.Enqueue(now);
            _last = now;
            return true;
        }

        public void Reset() { _voices.Clear(); _last = double.NegativeInfinity; }
    }
}
