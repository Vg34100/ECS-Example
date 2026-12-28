using System;
using System.Collections.Generic;
using System.IO;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Mixes mono 16-bit PCM one-shots into a WAV at given times and gains (offline; no audio device). The caller decides
    /// which events become voices and how loud (e.g. through <see cref="SoundThrottle"/>). A soft limiter keeps the sum
    /// from wrapping, so a "too loud" scene still sounds like what a player hears: crowded and harsh, not broken.
    /// </summary>
    public static class SfxSceneRenderer
    {
        public readonly struct Voice
        {
            public readonly double Time; public readonly byte[] Pcm; public readonly float Gain; public readonly float Pitch;
            public Voice(double time, byte[] pcm, float gain, float pitch = 0f) { Time = time; Pcm = pcm; Gain = gain; Pitch = pitch; }
        }

        public static float[] Mix(IEnumerable<Voice> voices, double seconds, int sampleRate)
        {
            var mix = new float[(int)(seconds * sampleRate) + 1];
            foreach (var v in voices)
            {
                if (v.Pcm == null || v.Gain <= 0f) continue;
                int start = (int)(v.Time * sampleRate);
                int samples = v.Pcm.Length / 2;
                float step = MathF.Pow(2f, v.Pitch); // MonoGame pitch: +-1 = +-1 octave
                for (int i = 0; ; i++)
                {
                    float src = i * step;
                    int s0 = (int)src;
                    if (s0 >= samples - 1 || start + i >= mix.Length) break;
                    if (start + i < 0) continue;
                    float a = BitConverter.ToInt16(v.Pcm, s0 * 2) / 32768f, b = BitConverter.ToInt16(v.Pcm, (s0 + 1) * 2) / 32768f;
                    mix[start + i] += (a + (b - a) * (src - s0)) * v.Gain;
                }
            }
            return mix;
        }

        public static void WriteWav(string path, float[] mix, int sampleRate, float master = 1f)
        {
            using var file = new BinaryWriter(File.Create(path));
            int bytes = mix.Length * 2;
            file.Write("RIFF"u8.ToArray()); file.Write(36 + bytes); file.Write("WAVE"u8.ToArray());
            file.Write("fmt "u8.ToArray()); file.Write(16); file.Write((short)1); file.Write((short)1); file.Write(sampleRate); file.Write(sampleRate * 2); file.Write((short)2); file.Write((short)16);
            file.Write("data"u8.ToArray()); file.Write(bytes);
            foreach (float sample in mix) file.Write((short)(MathF.Tanh(sample * master) * 32000f));
        }

        /// <summary>Root-mean-square level of a mix (0..1 scale before the limiter), for tests and reports.</summary>
        public static float Rms(float[] mix, int from = 0, int to = -1)
        {
            if (to < 0 || to > mix.Length) to = mix.Length;
            double sum = 0; int n = 0;
            for (int i = from; i < to; i++) { sum += mix[i] * mix[i]; n++; }
            return n == 0 ? 0f : (float)Math.Sqrt(sum / n);
        }
    }
}
