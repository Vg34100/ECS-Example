using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Named synthesized sound effects for a game: register a builder per name, play by name. Sounds are built on first
    /// use and never while <see cref="AudioOutput.Silent"/> (autoplay / tests), and a failing audio device just
    /// disables the bank. Volume comes from the game's settings through <see cref="Volume"/>.
    /// </summary>
    public sealed class SynthSfxBank
    {
        private readonly Dictionary<string, Func<SoundEffect>> _builders = new Dictionary<string, Func<SoundEffect>>();
        private readonly Dictionary<string, SoundEffect> _built = new Dictionary<string, SoundEffect>();
        private readonly Dictionary<string, double> _lastPlayed = new Dictionary<string, double>();
        private bool _failed;

        /// <summary>Effective sfx volume 0..1 (master x sfx); read on every play.</summary>
        public Func<float> Volume { get; set; } = () => 1f;
        /// <summary>Same-name plays closer than this share one sound (stops buzzing stacks).</summary>
        public double MinGapSeconds { get; set; } = 0.03;

        public SynthSfxBank Register(string name, Func<SoundEffect> builder)
        {
            _builders[name] = builder;
            return this;
        }

        public bool Has(string name) => _builders.ContainsKey(name);

        public void Play(string name, float volume = 1f, float pitch = 0f, float pan = 0f)
        {
            if (AudioOutput.Silent || _failed || !_builders.TryGetValue(name, out var builder)) return;
            float v = Math.Clamp(volume * (Volume?.Invoke() ?? 1f), 0f, 1f);
            if (v <= 0.001f) return;
            double now = Environment.TickCount64 / 1000.0;
            if (_lastPlayed.TryGetValue(name, out double last) && now - last < MinGapSeconds) return;
            _lastPlayed[name] = now;
            try
            {
                if (!_built.TryGetValue(name, out var sound)) _built[name] = sound = builder();
                sound?.Play(v, Math.Clamp(pitch, -1f, 1f), Math.Clamp(pan, -1f, 1f));
            }
            catch (Exception ex)
            {
                _failed = true;
                Console.WriteLine($"[sfx] disabled: {ex.Message}");
            }
        }

        // ---- small synth helpers for builders (16-bit mono PCM) ----

        public const int SampleRate = 22050;

        /// <summary>A tone sweeping from <paramref name="startHz"/> to <paramref name="endHz"/> with a fast attack and an
        /// exponential decay. <paramref name="wave"/>: 0 sine, 1 square, 2 triangle, 3 saw. <paramref name="noise"/> mixes in noise (0..1).</summary>
        public static SoundEffect Tone(float startHz, float endHz, float seconds, int wave = 0, float noise = 0f, float volume = 0.6f, float decay = 6f)
        {
            int samples = Math.Max(1, (int)(SampleRate * seconds));
            var buffer = new byte[samples * 2];
            var random = new Random(1234);
            double phase = 0;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float hz = startHz + (endHz - startHz) * t;
                phase += hz / SampleRate;
                double p = phase - Math.Floor(phase);
                float s = wave switch
                {
                    1 => p < 0.5 ? 1f : -1f,
                    2 => (float)(p < 0.5 ? p * 4 - 1 : 3 - p * 4),
                    3 => (float)(p * 2 - 1),
                    _ => (float)Math.Sin(p * Math.PI * 2),
                };
                if (noise > 0f) s = s * (1f - noise) + (float)(random.NextDouble() * 2 - 1) * noise;
                float attack = Math.Min(1f, i / (SampleRate * 0.004f));
                float env = attack * (float)Math.Exp(-decay * t);
                short value = (short)(Math.Clamp(s * env * volume, -1f, 1f) * short.MaxValue);
                buffer[i * 2] = (byte)(value & 0xff);
                buffer[i * 2 + 1] = (byte)((value >> 8) & 0xff);
            }
            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        /// <summary>Several <see cref="Tone"/>-style notes in a row (a jingle). Each entry is (hz, seconds).</summary>
        public static SoundEffect Jingle((float hz, float seconds)[] notes, int wave = 2, float volume = 0.5f)
        {
            int total = 0;
            foreach (var n in notes) total += Math.Max(1, (int)(SampleRate * n.seconds));
            var buffer = new byte[total * 2];
            int offset = 0;
            foreach (var n in notes)
            {
                int samples = Math.Max(1, (int)(SampleRate * n.seconds));
                double phase = 0;
                for (int i = 0; i < samples; i++)
                {
                    phase += n.hz / SampleRate;
                    double p = phase - Math.Floor(phase);
                    float s = wave switch
                    {
                        1 => p < 0.5 ? 1f : -1f,
                        2 => (float)(p < 0.5 ? p * 4 - 1 : 3 - p * 4),
                        _ => (float)Math.Sin(p * Math.PI * 2),
                    };
                    float t = i / (float)samples;
                    float env = Math.Min(1f, i / (SampleRate * 0.005f)) * (1f - t * 0.7f);
                    short value = n.hz <= 0f ? (short)0 : (short)(Math.Clamp(s * env * volume, -1f, 1f) * short.MaxValue);
                    int k = (offset + i) * 2;
                    buffer[k] = (byte)(value & 0xff);
                    buffer[k + 1] = (byte)((value >> 8) & 0xff);
                }
                offset += samples;
            }
            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }
    }
}
