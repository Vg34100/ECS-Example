using System;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Small one-shot sound generator for game effects (no assets): pitch sweeps with a chosen wave, filtered noise
    /// bursts, and short arpeggios. Returns null under <see cref="AudioOutput.Silent"/> (autoplay, tests), so callers
    /// never open audio there.
    /// </summary>
    public static class ToneSynth
    {
        public enum Wave { Sine, Square, Triangle, Saw }
        private const int SampleRate = 22050;

        public static SoundEffect Sweep(float startHz, float endHz, float seconds, float volume, Wave wave = Wave.Sine, float decay = 2.2f, int seed = 1)
        {
            if (AudioOutput.Silent) return null;
            return Build(seconds, (int i, float t, ref float phase) =>
            {
                float hz = startHz + (endHz - startHz) * t;
                phase += MathF.Tau * hz / SampleRate;
                return Shape(wave, phase) * MathF.Pow(1f - t, decay) * volume * Attack(i);
            });
        }

        public static SoundEffect Noise(float lowpassHz, float seconds, float volume, float decay = 2.6f, int seed = 7)
        {
            if (AudioOutput.Silent) return null;
            var random = new Random(seed);
            float last = 0f;
            float k = MathF.Min(1f, lowpassHz / SampleRate * 4f);
            return Build(seconds, (int i, float t, ref float phase) =>
            {
                float n = (float)random.NextDouble() * 2f - 1f;
                last += (n - last) * k;
                return last * MathF.Pow(1f - t, decay) * volume * Attack(i);
            });
        }

        /// <summary>Notes (Hz) played one after another, each <paramref name="noteSeconds"/> long.</summary>
        public static SoundEffect Arpeggio(float[] notesHz, float noteSeconds, float volume, Wave wave = Wave.Triangle)
        {
            if (AudioOutput.Silent || notesHz == null || notesHz.Length == 0) return null;
            float total = noteSeconds * notesHz.Length;
            return Build(total, (int i, float t, ref float phase) =>
            {
                float time = t * total;
                int n = Math.Min(notesHz.Length - 1, (int)(time / noteSeconds));
                float local = (time - n * noteSeconds) / noteSeconds;
                phase += MathF.Tau * notesHz[n] / SampleRate;
                return Shape(wave, phase) * MathF.Pow(1f - local, 1.6f) * volume * (1f - t * .3f) * Attack(i);
            });
        }

        private delegate float SampleFn(int index, float t, ref float phase);

        private static SoundEffect Build(float seconds, SampleFn sample)
        {
            int count = Math.Max(1, (int)(SampleRate * seconds));
            var buffer = new byte[count * 2];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                short s = (short)Math.Clamp(sample(i, t, ref phase) * short.MaxValue, short.MinValue, short.MaxValue);
                buffer[i * 2] = (byte)(s & 0xff);
                buffer[i * 2 + 1] = (byte)((s >> 8) & 0xff);
            }
            try { return new SoundEffect(buffer, SampleRate, AudioChannels.Mono); }
            catch { return null; }
        }

        private static float Attack(int index) => Math.Min(1f, index / 60f);

        private static float Shape(Wave wave, float phase)
        {
            switch (wave)
            {
                case Wave.Square: return MathF.Sin(phase) >= 0f ? .6f : -.6f;
                case Wave.Triangle: { float p = (phase / MathF.Tau) % 1f; return (p < .5f ? p * 4f - 1f : 3f - p * 4f) * .9f; }
                case Wave.Saw: { float p = (phase / MathF.Tau) % 1f; return (p * 2f - 1f) * .5f; }
                default: return MathF.Sin(phase);
            }
        }
    }
}
