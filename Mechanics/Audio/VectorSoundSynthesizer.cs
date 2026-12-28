using System;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Pure in-code 16-bit 44.1kHz PCM sound synthesizer for retro-arcade vector SFX.
    /// Eliminates dependency on external audio content compilation.
    /// </summary>
    public static class VectorSoundSynthesizer
    {
        public const int SampleRate = 44100;

        /// <summary>
        /// Player shot. Softened 2026-12-04 (the old one was a raw sawtooth from 950 Hz at near full scale, harsh at
        /// high fire rates): mostly triangle with a little saw for bite, a gentle low-pass, a 3 ms attack (no click),
        /// an exponential tail and lower, shorter sweep.
        /// </summary>
        public static byte[] GenerateLaserPcm(float duration = 0.085f, float startFreq = 720f, float endFreq = 260f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;
            float filtered = 0f;
            int attack = Math.Max(1, (int)(SampleRate * 0.003f));

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float currentFreq = Lerp(startFreq, endFreq, 1f - (1f - t) * (1f - t));
                phase += 2.0 * Math.PI * currentFreq / SampleRate;
                double cycle = phase / (2.0 * Math.PI);
                float saw = (float)(2.0 * (cycle - Math.Floor(cycle + 0.5)));
                float triangle = 2f * MathF.Abs(saw) - 1f;
                float raw = triangle * 0.8f + saw * 0.2f;
                filtered = Lerp(filtered, raw, 0.35f); // one-pole low-pass: takes the fizz off the top
                float envelope = MathF.Min(1f, i / (float)attack) * MathF.Exp(-4.2f * t) * (1f - t);

                short sample = (short)(filtered * envelope * 15000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return buffer;
        }

        public static SoundEffect CreateLaser(float duration = 0.085f, float startFreq = 720f, float endFreq = 260f)
        {
            return new SoundEffect(GenerateLaserPcm(duration, startFreq, endFreq), SampleRate, AudioChannels.Mono);
        }

        public static byte[] GenerateExplosionPcm(float duration = 0.32f, float lowpass = 450f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            var random = new Random(1337);
            float lastVal = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float rawNoise = (float)(random.NextDouble() * 2.0 - 1.0);
                // Low-pass filter for bass thump
                lastVal = Lerp(lastVal, rawNoise, 0.22f);
                float envelope = MathF.Pow(1.0f - t, 2.2f);

                short sample = (short)(lastVal * envelope * 28000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return buffer;
        }

        public static SoundEffect CreateExplosion(float duration = 0.32f, float lowpass = 450f)
        {
            return new SoundEffect(GenerateExplosionPcm(duration, lowpass), SampleRate, AudioChannels.Mono);
        }

        public static SoundEffect CreateHit(float duration = 0.05f) => new SoundEffect(GenerateHitPcm(duration), SampleRate, AudioChannels.Mono);

        /// <summary>
        /// Wall bounce (vr2, 2026-12-27): a short, soft, low tick (sine with a quick pitch drop, 30 ms). It replaced the
        /// enemy-hit square chirp, which was harsh and stacked into a buzz with many bouncing shots.
        /// </summary>
        public static byte[] GenerateBounceTickPcm(float duration = 0.03f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = Lerp(900f, 520f, t);
                phase += 2.0 * Math.PI * freq / SampleRate;
                float attack = Math.Min(1f, i / (SampleRate * .002f)); // 2 ms fade-in: no click
                float envelope = attack * (1f - t) * (1f - t);
                short sample = (short)(MathF.Sin((float)phase) * envelope * 14000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }
            return buffer;
        }

        public static byte[] GenerateHitPcm(float duration = 0.05f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = Lerp(1400f, 320f, t);
                phase += 2.0 * Math.PI * freq / SampleRate;
                float val = MathF.Sin((float)phase) > 0f ? 0.7f : -0.7f;
                float envelope = 1f - t;

                short sample = (short)(val * envelope * 22000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return buffer;
        }

        /// <summary>
        /// Critical-hit ping: a bright two-partial bell (fundamental plus a detuned fifth-ish overtone) with a hard click
        /// attack and fast decay. Higher and cleaner than <see cref="CreateHit"/>'s square chirp.
        /// </summary>
        public static byte[] GenerateCritPingPcm(float duration = 0.11f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phaseA = 0.0, phaseB = 0.0;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                // Slight upward glide on the attack makes it read as "sharp" rather than a plain beep.
                float freq = Lerp(2350f, 2650f, MathF.Min(1f, t * 6f));
                phaseA += 2.0 * Math.PI * freq / SampleRate;
                phaseB += 2.0 * Math.PI * freq * 1.51 / SampleRate;
                float attack = MathF.Min(1f, i / (SampleRate * 0.0015f));
                float body = (MathF.Sin((float)phaseA) * .65f + MathF.Sin((float)phaseB) * .3f) * MathF.Pow(1f - t, 2.4f);
                float click = i < SampleRate * 0.003f ? (MathF.Sin((float)phaseA * 2f) * .4f) : 0f;
                short sample = (short)(Math.Clamp((body + click) * attack, -1f, 1f) * 24000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }
            return buffer;
        }

        public static SoundEffect CreateCritPing(float duration = 0.11f) =>
            new SoundEffect(GenerateCritPingPcm(duration), SampleRate, AudioChannels.Mono);

        /// <summary>Low body thump with a short click on top: the weight under a heavy hit.</summary>
        public static SoundEffect CreateThunk(float duration = 0.13f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            var random = new Random(77);
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = Lerp(140f, 48f, MathF.Sqrt(t));
                phase += 2.0 * Math.PI * freq / SampleRate;
                float body = MathF.Sin((float)phase) * MathF.Pow(1f - t, 1.6f);
                float click = i < SampleRate * 0.006f ? (float)(random.NextDouble() * 2.0 - 1.0) * (1f - i / (SampleRate * 0.006f)) * 0.55f : 0f;

                short sample = (short)(Math.Clamp(body + click, -1f, 1f) * 30000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        public static SoundEffect CreateDash(float duration = 0.16f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            var random = new Random(42);
            float lastVal = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float rawNoise = (float)(random.NextDouble() * 2.0 - 1.0);
                // Frequency sweep filter
                float filter = Lerp(0.35f, 0.08f, t);
                lastVal = Lerp(lastVal, rawNoise, filter);
                float envelope = MathF.Sin(t * MathF.PI); // Bell curve envelope

                short sample = (short)(lastVal * envelope * 25000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        public static byte[] GenerateRadioChirpPcm(float duration = 0.07f)
        {
            // Star Fox Arwing style transmission chirp
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = t < 0.5f ? 1480f : 1760f;
                phase += 2.0 * Math.PI * freq / SampleRate;
                float val = MathF.Sin((float)phase);
                float envelope = MathF.Sin(t * MathF.PI);

                short sample = (short)(val * envelope * 18000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return buffer;
        }

        public static SoundEffect CreateRadioChirp(float duration = 0.07f)
        {
            return new SoundEffect(GenerateRadioChirpPcm(duration), SampleRate, AudioChannels.Mono);
        }

        public static SoundEffect CreateUiBeep(bool confirm = false)
        {
            float duration = confirm ? 0.09f : 0.04f;
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = confirm ? Lerp(580f, 960f, t) : 880f;
                phase += 2.0 * Math.PI * freq / SampleRate;
                float val = MathF.Sin((float)phase);
                float envelope = 1f - t;

                short sample = (short)(val * envelope * 16000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        public static SoundEffect CreateUplinkPulse(float duration = 0.15f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = Lerp(660f, 990f, t);
                phase += 2.0 * Math.PI * freq / SampleRate;
                float val = MathF.Sin((float)phase);
                float envelope = MathF.Sin(t * MathF.PI);

                short sample = (short)(val * envelope * 20000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        public static SoundEffect CreateUplinkComplete(float duration = 0.45f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase1 = 0.0, phase2 = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq1 = t < 0.5f ? 659.25f : 1046.50f; // E5 -> C6
                float freq2 = t < 0.5f ? 783.99f : 1318.51f; // G5 -> E6
                phase1 += 2.0 * Math.PI * freq1 / SampleRate;
                phase2 += 2.0 * Math.PI * freq2 / SampleRate;
                float val = (MathF.Sin((float)phase1) + MathF.Sin((float)phase2)) * 0.5f;
                float envelope = 1f - t;

                short sample = (short)(val * envelope * 22000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        public static byte[] GenerateWarningPcm(float duration = 0.28f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float freq = (t < 0.5f) ? 440f : 880f;
                phase += 2.0 * Math.PI * freq / SampleRate;
                float val = MathF.Sin((float)phase) > 0f ? 0.7f : -0.7f; // Square wave alarm
                float envelope = MathF.Sin(t * MathF.PI);

                short sample = (short)(val * envelope * 18000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return buffer;
        }

        /// <summary>
        /// Objective alarm (vr3): two short, soft square-ish beeps, high then low (about 0.2 s). Says "something you defend
        /// is being hit" without the weight of the full warning sound.
        /// </summary>
        public static SoundEffect CreateObjectiveAlarm() => new SoundEffect(GenerateObjectiveAlarmPcm(), SampleRate, AudioChannels.Mono);

        public static byte[] GenerateObjectiveAlarmPcm()
        {
            const float beep = 0.075f, gap = 0.045f;
            int beepSamples = (int)(SampleRate * beep), gapSamples = (int)(SampleRate * gap);
            int total = beepSamples * 2 + gapSamples;
            byte[] buffer = new byte[total * 2];
            double phase = 0.0;
            for (int i = 0; i < total; i++)
            {
                int local = i < beepSamples ? i : i - beepSamples - gapSamples;
                bool inBeep = i < beepSamples || (i >= beepSamples + gapSamples);
                float val = 0f;
                if (inBeep)
                {
                    float freq = i < beepSamples ? 1180f : 880f;
                    phase += 2.0 * Math.PI * freq / SampleRate;
                    float t = (float)local / beepSamples;
                    float envelope = MathF.Min(1f, t * 12f) * (1f - t);
                    // Soft square: a sine pushed through tanh.
                    val = MathF.Tanh(MathF.Sin((float)phase) * 2.2f) * envelope;
                }
                short sample = (short)(val * 9000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }
            return buffer;
        }

        public static SoundEffect CreateWarning(float duration = 0.28f)
        {
            return new SoundEffect(GenerateWarningPcm(duration), SampleRate, AudioChannels.Mono);
        }

        public static SoundEffect CreateSpeechBlip(float baseFreq = 440f, float duration = 0.038f)
        {
            int totalSamples = (int)(SampleRate * duration);
            byte[] buffer = new byte[totalSamples * 2];
            double phase = 0.0;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                phase += 2.0 * Math.PI * baseFreq / SampleRate;
                // Soft sine + second harmonic for pleasant vocaloid tone
                float val = (MathF.Sin((float)phase) * 0.72f) + (MathF.Sin((float)phase * 2f) * 0.28f);
                float envelope = MathF.Sin(t * MathF.PI); // Smooth attack and release

                short sample = (short)(val * envelope * 14000);
                buffer[i * 2] = (byte)(sample & 0xFF);
                buffer[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
            }

            return new SoundEffect(buffer, SampleRate, AudioChannels.Mono);
        }

        private static float Lerp(float value1, float value2, float amount) => value1 + (value2 - value1) * amount;
    }
}
