using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.GardenCrew.Presentation
{
    public enum GardenSfx { Pull, Throw, Land, Whistle, Lift, Deliver, Treasure, Chomp, Hurt, CreatureHit, CreatureDie, WallHit, WallBreak, Gate, Lantern, UiMove, UiConfirm, UiBack, Dusk, Swap, Splash, Charge }

    /// <summary>
    /// Procedural sound effects (soft, woody, small): built on first use, never under autoplay / tests
    /// (<see cref="AudioOutput.Silent"/>). Each sound has a minimum gap so swarms do not machine-gun.
    /// </summary>
    public static class GardenSounds
    {
        private const int Rate = 22050;
        private static readonly Dictionary<GardenSfx, SoundEffect> Cache = new Dictionary<GardenSfx, SoundEffect>();
        private static readonly Dictionary<GardenSfx, double> LastPlayed = new Dictionary<GardenSfx, double>();
        private static readonly Random Random = new Random();
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Effects volume 0..1 (settings).</summary>
        public static float Volume = .8f;

        public static void Play(GardenSfx sfx, float volume = 1f, float pitch = 0f, float pan = 0f)
        {
            if (AudioOutput.Silent || Volume <= 0f) return;
            double now = Clock.Elapsed.TotalSeconds;
            if (LastPlayed.TryGetValue(sfx, out double last) && now - last < MinGap(sfx)) return;
            LastPlayed[sfx] = now;
            try
            {
                var effect = Get(sfx);
                float jitter = ((float)Random.NextDouble() - .5f) * .12f;
                effect?.Play(Math.Clamp(volume * Volume, 0f, 1f), Math.Clamp(pitch + jitter, -1f, 1f), Math.Clamp(pan, -1f, 1f));
            }
            catch (Exception) { /* no audio device */ }
        }

        private static double MinGap(GardenSfx sfx) => sfx switch
        {
            GardenSfx.Land => .05,
            GardenSfx.CreatureHit => .09,
            GardenSfx.Whistle => .5,
            GardenSfx.Throw => .05,
            GardenSfx.UiMove => .03,
            _ => .07,
        };

        private static SoundEffect Get(GardenSfx sfx)
        {
            if (Cache.TryGetValue(sfx, out var s)) return s;
            s = sfx switch
            {
                GardenSfx.Pull => Sweep(320, 880, .14f, .35f, Wave.Triangle),
                GardenSfx.Throw => Noise(2600, .09f, .22f, fadeIn: true),
                GardenSfx.Land => Sweep(220, 160, .04f, .18f, Wave.Sine),
                GardenSfx.Whistle => Whistle(),
                GardenSfx.Lift => Chord(new[] { 392f, 523f }, .16f, .22f),
                GardenSfx.Deliver => Chord(new[] { 523f, 659f, 784f }, .35f, .3f),
                GardenSfx.Treasure => Chord(new[] { 523f, 659f, 784f, 1046f }, .7f, .35f),
                GardenSfx.Chomp => Mix(NoiseSamples(420, .12f, .4f), SweepSamples(180, 60, .14f, .35f, Wave.Square)),
                GardenSfx.Hurt => Sweep(440, 140, .22f, .35f, Wave.Square),
                GardenSfx.CreatureHit => Noise(900, .035f, .15f),
                GardenSfx.CreatureDie => Mix(SweepSamples(500, 90, .3f, .35f, Wave.Triangle), NoiseSamples(600, .2f, .25f)),
                GardenSfx.WallHit => Noise(300, .06f, .25f),
                GardenSfx.WallBreak => Mix(NoiseSamples(220, .45f, .5f), SweepSamples(140, 50, .4f, .3f, Wave.Sine)),
                GardenSfx.Gate => Sweep(90, 120, .5f, .3f, Wave.Triangle),
                GardenSfx.Lantern => Chord(new[] { 880f, 1318f, 1760f }, .5f, .22f),
                GardenSfx.UiMove => Sweep(660, 700, .03f, .14f, Wave.Sine),
                GardenSfx.UiConfirm => Chord(new[] { 660f, 990f }, .1f, .2f),
                GardenSfx.UiBack => Sweep(500, 330, .07f, .16f, Wave.Sine),
                GardenSfx.Dusk => Chord(new[] { 330f, 392f, 494f }, 1.2f, .3f),
                GardenSfx.Swap => Sweep(500, 760, .06f, .18f, Wave.Triangle),
                GardenSfx.Splash => Noise(1200, .2f, .3f),
                GardenSfx.Charge => Sweep(80, 160, .9f, .35f, Wave.Square),
                _ => null,
            };
            Cache[sfx] = s;
            return s;
        }

        private enum Wave { Sine, Triangle, Square }

        private static float Osc(Wave w, double phase) => w switch
        {
            Wave.Triangle => (float)(2.0 * Math.Abs(2.0 * (phase - Math.Floor(phase + .5))) - 1.0),
            Wave.Square => phase - Math.Floor(phase) < .5 ? .6f : -.6f,
            _ => (float)Math.Sin(phase * Math.PI * 2.0),
        };

        private static float[] SweepSamples(float f0, float f1, float duration, float volume, Wave wave)
        {
            int n = (int)(Rate * duration);
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                double f = f0 + (f1 - f0) * t;
                phase += f / Rate;
                float env = MathF.Min(1f, i / (Rate * .004f)) * (1f - t) * (1f - t);
                data[i] = Osc(wave, phase) * env * volume;
            }
            return data;
        }

        private static float[] NoiseSamples(float lowpass, float duration, float volume, bool fadeIn = false)
        {
            int n = (int)(Rate * duration);
            var data = new float[n];
            float last = 0f, a = MathF.Min(1f, lowpass / Rate * 6.28f);
            var rng = new Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                last += ((float)rng.NextDouble() * 2f - 1f - last) * a;
                float env = fadeIn ? MathF.Sin(t * MathF.PI) : (1f - t) * (1f - t);
                data[i] = last * env * volume * 2.2f;
            }
            return data;
        }

        private static SoundEffect Sweep(float f0, float f1, float d, float v, Wave w) => Build(SweepSamples(f0, f1, d, v, w));
        private static SoundEffect Noise(float lp, float d, float v, bool fadeIn = false) => Build(NoiseSamples(lp, d, v, fadeIn));

        private static SoundEffect Chord(float[] notes, float duration, float volume)
        {
            int n = (int)(Rate * duration);
            var data = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(k * Rate * .045f);
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)(n - start);
                    float env = MathF.Min(1f, (i - start) / (Rate * .005f)) * MathF.Exp(-t * 4f);
                    data[i] += (float)Math.Sin((i - start) * notes[k] / Rate * Math.PI * 2.0) * env * volume / notes.Length * 1.6f;
                }
            }
            return Build(data);
        }

        private static SoundEffect Whistle()
        {
            int n = (int)(Rate * .45f);
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                double f = 1500 + 260 * Math.Sin(t * Math.PI * 2 * 7) + 300 * t;
                phase += f / Rate;
                float env = MathF.Min(1f, t * 20f) * MathF.Min(1f, (1f - t) * 6f);
                data[i] = (float)Math.Sin(phase * Math.PI * 2) * env * .22f;
            }
            return Build(data);
        }

        private static SoundEffect Mix(float[] a, float[] b)
        {
            var data = new float[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < data.Length; i++) data[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] : 0f);
            return Build(data);
        }

        private static SoundEffect Build(float[] samples)
        {
            var bytes = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                short v = (short)(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                bytes[i * 2] = (byte)(v & 0xff);
                bytes[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            return new SoundEffect(bytes, Rate, AudioChannels.Mono);
        }
    }
}
