using System;
using System.Collections.Generic;
using System.Linq;
using ECS_Base.Mechanics.Camera3D.Components;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Pikmin3D.Components;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.Rendering3D.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Pikmin3D.Systems
{
    /// <summary>
    /// (22) 3D Spatial Harmonic Audio System
    /// Synthesizes procedural 3D spatial audio for Whistle Sweeps, Pikmin Throw Chirps,
    /// Landing Thuds, and Enemy Hit Feedback with 3D distance attenuation and panning.
    /// </summary>
    public class Audio3DSystem
    {
        private const int SampleRate = 22050;
        private readonly List<SoundEffectInstance> _activeInstances = new List<SoundEffectInstance>();

        public void PlaySoundCue(Vector3 emitterPos, Vector3 listenerPos, SoundCueType cueType)
        {
            if (ECS_Base.Mechanics.Audio.AudioOutput.Silent) return; // autoplay: never open a voice
            try
            {
                // Calculate 3D Spatial Distance Attenuation & Panning
                Vector3 delta = emitterPos - listenerPos;
                float distance = delta.Length();
                if (distance > 30.0f) return;

                float volume = MathHelper.Clamp(1.0f - (distance / 25.0f), 0.05f, 1.0f);
                float pan = MathHelper.Clamp(delta.X / 15.0f, -1.0f, 1.0f);

                byte[] pcmBuffer = GeneratePcmData(cueType);
                if (pcmBuffer == null || pcmBuffer.Length == 0) return;

                var sfx = new SoundEffect(pcmBuffer, SampleRate, AudioChannels.Mono);
                var instance = sfx.CreateInstance();
                instance.Volume = volume;
                instance.Pan = pan;
                instance.Play();

                _activeInstances.Add(instance);
            }
            catch
            {
                // Audio device unavailable fallback
            }
        }

        public void Update(World world)
        {
            // Clean up stopped audio instances
            _activeInstances.RemoveAll(inst => inst.State == SoundState.Stopped);
        }

        private byte[] GeneratePcmData(SoundCueType type)
        {
            int numSamples = type switch
            {
                SoundCueType.WhistleBlow => (int)(SampleRate * 0.15f),
                SoundCueType.PikminThrow => (int)(SampleRate * 0.08f),
                SoundCueType.LandingImpact => (int)(SampleRate * 0.12f),
                SoundCueType.EnemyHit => (int)(SampleRate * 0.06f),
                SoundCueType.TreasureDelivered => (int)(SampleRate * 0.25f),
                _ => (int)(SampleRate * 0.1f)
            };

            byte[] buffer = new byte[numSamples * 2];
            Random rnd = new Random();

            for (int i = 0; i < numSamples; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;

                switch (type)
                {
                    case SoundCueType.WhistleBlow:
                        // Ascending Sine Sweep (520Hz -> 880Hz)
                        float whistleFreq = 520f + (t * 2400f);
                        sample = MathF.Sin(MathHelper.TwoPi * whistleFreq * t) * 0.35f;
                        break;

                    case SoundCueType.PikminThrow:
                        // High-pitched Chirp (1200Hz -> 1800Hz)
                        float chirpFreq = 1200f + (t * 7500f);
                        sample = MathF.Sin(MathHelper.TwoPi * chirpFreq * t) * (1.0f - (i / (float)numSamples)) * 0.4f;
                        break;

                    case SoundCueType.LandingImpact:
                        // Low-frequency Bass Thud (90Hz -> 40Hz)
                        float thudFreq = MathF.Max(40f, 90f - (t * 400f));
                        sample = MathF.Sin(MathHelper.TwoPi * thudFreq * t) * (1.0f - (i / (float)numSamples)) * 0.6f;
                        break;

                    case SoundCueType.EnemyHit:
                        // Sharp Noise Burst & Square Wave Chime
                        sample = ((float)rnd.NextDouble() * 2f - 1f) * 0.25f + MathF.Sign(MathF.Sin(MathHelper.TwoPi * 650f * t)) * 0.15f;
                        sample *= (1.0f - (i / (float)numSamples));
                        break;

                    case SoundCueType.TreasureDelivered:
                        // Major Arpeggio Chime (523Hz, 659Hz, 784Hz)
                        float chimeFreq = i < numSamples / 3 ? 523.25f : (i < numSamples * 2 / 3 ? 659.25f : 784.00f);
                        sample = MathF.Sin(MathHelper.TwoPi * chimeFreq * t) * 0.45f;
                        break;
                }

                short pcmSample = (short)(MathHelper.Clamp(sample, -1f, 1f) * short.MaxValue);
                buffer[i * 2] = (byte)(pcmSample & 0xFF);
                buffer[i * 2 + 1] = (byte)((pcmSample >> 8) & 0xFF);
            }

            return buffer;
        }
    }

    public enum SoundCueType
    {
        WhistleBlow,
        PikminThrow,
        LandingImpact,
        EnemyHit,
        TreasureDelivered
    }
}
