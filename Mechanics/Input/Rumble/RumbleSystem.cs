using System;
using ECS_Base.Mechanics.Core;

namespace ECS_Base.Mechanics.Input.Rumble
{
    /// <summary>
    /// Mixes this world's rumble requests once per frame (real time, so a hit stop or slow motion doesn't stretch them) and
    /// sends the result to the pad when it changed. The game supplies the strength scale (its RUMBLE setting) and whether
    /// the window has focus. Output goes through <see cref="RumbleOutput.CanVibrate"/>: never under autoplay or tests, never
    /// unfocused; when the gate closes the motors are stopped once. Disposing (world restart, exit) stops them too.
    /// </summary>
    public sealed class RumbleSystem : IRealtimeSystem, IDisposable
    {
        /// <summary>Changes smaller than this are not re-sent.</summary>
        public const float SendThreshold = .02f;

        private readonly IRumbleSink _sink;
        private readonly Func<float> _scale;
        private readonly Func<bool> _focused;
        private readonly Func<bool, bool> _gate;
        private float _sentLow, _sentHigh;
        private bool _motorsOn;

        /// <param name="gate">Whether output may reach the pad given focus; defaults to <see cref="RumbleOutput.CanVibrate(bool)"/>
        /// (tests pass their own, so they never touch the process-wide gate).</param>
        public RumbleSystem(Func<float> scale, Func<bool> focused, IRumbleSink sink = null, Func<bool, bool> gate = null)
        {
            _gate = gate ?? (focused => RumbleOutput.CanVibrate(focused));
            _scale = scale ?? (() => 1f);
            _focused = focused ?? (() => true);
            _sink = sink ?? new GamePadRumbleSink();
        }

        public void Update(World world, float deltaTime)
        {
            var (holder, state) = Rumble.GetOrCreate(world);
            float scale = Math.Clamp(_scale(), 0f, 1f);
            var (low, high) = state.Mixer.Mix(scale);
            state.Mixer.Advance(deltaTime);
            state.LastLow = low;
            state.LastHigh = high;
            world.AddComponent(holder, state);

            if (!_gate(_focused()))
            {
                Stop();
                return;
            }
            bool changed = MathF.Abs(low - _sentLow) >= SendThreshold || MathF.Abs(high - _sentHigh) >= SendThreshold;
            bool toZero = low <= 0f && high <= 0f && _motorsOn;
            if (!changed && !toZero) return;
            Send(low, high);
        }

        private void Send(float low, float high)
        {
            _sink.Send(low, high);
            _sentLow = low;
            _sentHigh = high;
            _motorsOn = low > 0f || high > 0f;
        }

        /// <summary>Stops the motors if this system started them.</summary>
        public void Stop()
        {
            if (!_motorsOn) return;
            Send(0f, 0f);
        }

        public void Dispose() => Stop();
    }
}
