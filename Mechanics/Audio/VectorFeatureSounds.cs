using System;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Synth sounds for the GRAZE / WRECKAGE prototypes, built on first use (never while <see cref="AudioOutput.Silent"/>).
    /// Graze ticks rise in pitch as the meter fills; ticks and wreck hits are rate-limited so streams of shots stay a texture.
    /// </summary>
    public static class VectorFeatureSounds
    {
        private const int SampleRate = 44100;
        private static SoundEffect _tick, _pulse, _overdrive, _block, _shatter;
        private static bool _built, _failed;
        private static double _lastTick = -1, _lastBlock = -1;

        /// <summary>Graze: a short bright tick; <paramref name="fill"/> 0-1 raises the pitch.</summary>
        public static void GrazeTick(float fill, bool counted)
        {
            if (!Ready() || !Gap(ref _lastTick, .035)) return;
            VectorAudioService.PlayEffect(_tick, counted ? .42f : .2f, -.35f + .85f * Math.Clamp(fill, 0f, 1f));
        }

        public static void Pulse() { if (Ready()) VectorAudioService.PlayEffect(_pulse, .8f); }
        public static void Overdrive() { if (Ready()) VectorAudioService.PlayEffect(_overdrive, .7f); }

        /// <summary>An enemy shot stopping on wreckage.</summary>
        public static void WreckBlock() { if (Ready() && Gap(ref _lastBlock, .06)) VectorAudioService.PlayEffect(_block, .35f, (float)(Random.Shared.NextDouble() * .2 - .1)); }
        public static void WreckShatter() { if (Ready()) VectorAudioService.PlayEffect(_shatter, .45f); }

        private static bool Gap(ref double last, double seconds)
        {
            double now = Environment.TickCount64 / 1000.0;
            if (last >= 0 && now - last < seconds) return false;
            last = now;
            return true;
        }

        private static bool Ready()
        {
            if (AudioOutput.Silent || _failed) return false;
            if (_built) return true;
            try
            {
                // Tick: a glassy 2.6 kHz ping with a 2 ms attack, gone in 40 ms.
                _tick = Make(.045f, t => Sine(t, 2600f, 2900f) * .7f + Sine(t, 5200f, 5800f) * .18f, decay: 5f);
                // Pulse: a falling sweep with a noise shell (a "whump" with air on top).
                _pulse = Make(.42f, t => Sine(t, 520f, 70f) * .8f + Noise() * .25f * (1f - t), decay: 2.2f);
                // Overdrive: a rising two-note charge.
                _overdrive = Make(.3f, t => Square(t, t < .45f ? 330f : 495f) * .35f + Sine(t, 660f, 990f) * .35f, decay: 1.4f);
                // Wreck block: a dull metallic tink.
                _block = Make(.06f, t => Sine(t, 1250f, 900f) * .6f + Noise() * .2f * (1f - t), decay: 4f);
                // Shatter: bright noise burst over a short high sweep.
                _shatter = Make(.16f, t => Noise() * .45f + Sine(t, 1800f, 600f) * .35f, decay: 3f);
                _built = true;
            }
            catch (Exception) { _failed = true; }
            return _built;
        }

        // ---- tiny synth ----
        private static readonly Random Rng = new Random(5150);
        private static int _sample;

        private static float Noise() => (float)(Rng.NextDouble() * 2.0 - 1.0);

        /// <summary>Sine sweeping from <paramref name="from"/> to <paramref name="to"/> Hz across the sound (t is 0-1).</summary>
        private static float Sine(float t, float from, float to) => MathF.Sin(Phase(from + (to - from) * t));
        private static float Square(float t, float hz) => MathF.Sin(Phase(hz)) >= 0f ? 1f : -1f;

        // One oscillator phase per generator call keeps the sweeps continuous enough for these short blips.
        private static float Phase(float hz) => (float)(2.0 * Math.PI * hz * _sample / SampleRate);

        private static SoundEffect Make(float duration, Func<float, float> wave, float decay)
        {
            int total = (int)(SampleRate * duration);
            byte[] buffer = new byte[total * 2];
            int attack = Math.Max(1, (int)(SampleRate * .002f));
            for (int i = 0; i < total; i++)
            {
                _sample = i;
                float t = (float)i / total;
                float envelope = MathF.Exp(-decay * t * 2f) * Math.Min(1f, i / (float)attack) * (1f - t);
                short value = (short)(Math.Clamp(wave(t) * envelope, -1f, 1f) * 26000);
                buffer[i * 2] = (byte)(value & 0xFF);
                buffer[i * 2 + 1] = (byte)((value >> 8) & 0xFF);
            }
            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }
    }
}
