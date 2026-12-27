using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Input.Rumble
{
    /// <summary>How a rumble request's strength changes over its life.</summary>
    public enum RumbleShape
    {
        /// <summary>Full strength until it ends.</summary>
        Flat,
        /// <summary>Starts at full strength and fades linearly to zero (most impacts).</summary>
        Fade,
    }

    /// <summary>
    /// One vibration request: strength of the low-frequency (heavy, left) and high-frequency (buzz, right) motors, how long,
    /// how important. A request with a <see cref="Key"/> replaces the running request with the same key instead of stacking
    /// (continuous effects such as a channel pulse re-send it every frame).
    /// </summary>
    public struct RumbleRequest
    {
        public float Low;
        public float High;
        public float Duration;
        public float Remaining;
        public int Priority;
        public RumbleShape Shape;
        public string Key;

        public RumbleRequest(float low, float high, float duration, int priority = 0, RumbleShape shape = RumbleShape.Fade, string key = null)
        {
            Low = Math.Clamp(low, 0f, 1f);
            High = Math.Clamp(high, 0f, 1f);
            Duration = Math.Max(0f, duration);
            Remaining = Duration;
            Priority = priority;
            Shape = shape;
            Key = key;
        }

        /// <summary>0..1 envelope at the current point of its life.</summary>
        public readonly float Envelope => Duration <= 0f ? 0f : Shape == RumbleShape.Flat ? 1f : Math.Clamp(Remaining / Duration, 0f, 1f);
    }

    /// <summary>
    /// Mixes rumble requests into one pair of motor values per frame. Pure logic (no devices), so it is testable.
    /// Rules: each motor = the strongest active request plus <see cref="StackShare"/> of the rest, capped at 1. Requests two
    /// or more priority levels below the most important active one are ducked to <see cref="DuckScale"/> (a boss death is not
    /// muddied by kill ticks). At most <see cref="MaxRequests"/> run at once: a new one replaces the least important (then
    /// oldest) if it is at least as important, otherwise it is dropped.
    /// </summary>
    public sealed class RumbleMixer
    {
        public const int MaxRequests = 8;
        public const float StackShare = .25f, DuckScale = .5f;

        private readonly List<RumbleRequest> _requests = new List<RumbleRequest>();

        public int Count => _requests.Count;
        public IReadOnlyList<RumbleRequest> Requests => _requests;

        public void Add(RumbleRequest request)
        {
            if (request.Duration <= 0f || (request.Low <= 0f && request.High <= 0f)) return;
            if (request.Key != null)
                for (int i = 0; i < _requests.Count; i++)
                    if (_requests[i].Key == request.Key) { _requests[i] = request; return; }
            if (_requests.Count >= MaxRequests)
            {
                int weakest = 0;
                for (int i = 1; i < _requests.Count; i++)
                    if (_requests[i].Priority < _requests[weakest].Priority) weakest = i;
                if (_requests[weakest].Priority > request.Priority) return;
                _requests.RemoveAt(weakest);
            }
            _requests.Add(request);
        }

        public void Clear() => _requests.Clear();

        /// <summary>The mixed motor values right now (before <see cref="Advance"/>), scaled by <paramref name="scale"/>.</summary>
        public (float Low, float High) Mix(float scale = 1f)
        {
            if (_requests.Count == 0 || scale <= 0f) return (0f, 0f);
            int top = int.MinValue;
            foreach (var r in _requests) top = Math.Max(top, r.Priority);
            float maxLow = 0f, sumLow = 0f, maxHigh = 0f, sumHigh = 0f;
            foreach (var r in _requests)
            {
                float weight = r.Envelope * (r.Priority <= top - 2 ? DuckScale : 1f);
                float low = r.Low * weight, high = r.High * weight;
                maxLow = Math.Max(maxLow, low); sumLow += low;
                maxHigh = Math.Max(maxHigh, high); sumHigh += high;
            }
            float mixedLow = Math.Min(1f, maxLow + (sumLow - maxLow) * StackShare);
            float mixedHigh = Math.Min(1f, maxHigh + (sumHigh - maxHigh) * StackShare);
            return (Math.Clamp(mixedLow * scale, 0f, 1f), Math.Clamp(mixedHigh * scale, 0f, 1f));
        }

        /// <summary>Ages every request by <paramref name="deltaTime"/> and drops the finished ones.</summary>
        public void Advance(float deltaTime)
        {
            for (int i = _requests.Count - 1; i >= 0; i--)
            {
                var r = _requests[i];
                r.Remaining -= deltaTime;
                if (r.Remaining <= 0f) _requests.RemoveAt(i); else _requests[i] = r;
            }
        }
    }
}
