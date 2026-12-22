using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.PipMote.Systems
{
    public enum PipSound : byte
    {
        Jump, DoubleJump, WallJump, Land, Stomp, Seed, Sunstone, Heart, Coat, Hurt, Throw, MoteHit, Break, Prize, Switch,
        Flag, Clear, MenuMove, MenuConfirm, MenuBack, Talk, BossHit, BossRoar, Shot, Gust, Lantern, Buy, Defeat,
        Dive, PoundStart, Pound, Catch, Rumble,
    }

    /// <summary>
    /// PIP &amp; MOTE's sound effects: little square / triangle / noise blips synthesized in code on first use. Nothing is
    /// built or played while <see cref="AudioOutput.Silent"/> (autoplay, tests).
    /// </summary>
    public sealed class PipAudio
    {
        private const int Rate = 22050;
        private static readonly Dictionary<PipSound, SoundEffect> Cache = new Dictionary<PipSound, SoundEffect>();
        private static bool _failed;
        public float Volume = 0.8f;
        /// <summary>Sounds requested this frame (tests and logs can read them even when silent).</summary>
        public readonly List<PipSound> Played = new List<PipSound>();

        public void Play(PipSound sound, float volume = 1f, float pitch = 0f)
        {
            if (Played.Count < 64) Played.Add(sound);
            if (AudioOutput.Silent || _failed || Volume <= 0.001f) return;
            try
            {
                if (!Cache.TryGetValue(sound, out var effect))
                {
                    effect = Build(sound);
                    Cache[sound] = effect;
                }
                effect?.Play(Math.Clamp(volume * Volume, 0f, 1f), Math.Clamp(pitch, -1f, 1f), 0f);
            }
            catch (Exception ex)
            {
                _failed = true;
                Console.WriteLine($"[pip] sound off: {ex.Message}");
            }
        }

        private enum Wave { Square, Triangle, Noise }

        private static SoundEffect Build(PipSound sound)
        {
            var b = new List<short>();
            switch (sound)
            {
                case PipSound.Jump: Sweep(b, Wave.Square, 300, 620, 0.11f, 0.35f); break;
                case PipSound.DoubleJump: Sweep(b, Wave.Square, 420, 900, 0.12f, 0.33f); break;
                case PipSound.WallJump: Sweep(b, Wave.Square, 380, 760, 0.09f, 0.33f); Sweep(b, Wave.Noise, 0, 0, 0.04f, 0.15f); break;
                case PipSound.Land: Sweep(b, Wave.Noise, 0, 0, 0.05f, 0.18f); break;
                case PipSound.Stomp: Sweep(b, Wave.Square, 180, 90, 0.06f, 0.4f); Sweep(b, Wave.Square, 660, 990, 0.07f, 0.3f); break;
                case PipSound.Seed: Sweep(b, Wave.Square, 990, 990, 0.04f, 0.25f); Sweep(b, Wave.Square, 1320, 1320, 0.09f, 0.25f); break;
                case PipSound.Sunstone: foreach (var f in new[] { 523, 659, 784, 1047, 1319 }) Sweep(b, Wave.Triangle, f, f, 0.07f, 0.5f); break;
                case PipSound.Heart: foreach (var f in new[] { 659, 880, 1175 }) Sweep(b, Wave.Triangle, f, f, 0.06f, 0.45f); break;
                case PipSound.Coat: Sweep(b, Wave.Square, 300, 1200, 0.25f, 0.3f); break;
                case PipSound.Hurt: Sweep(b, Wave.Square, 520, 140, 0.22f, 0.38f); break;
                case PipSound.Throw: Sweep(b, Wave.Noise, 0, 0, 0.09f, 0.2f); Sweep(b, Wave.Triangle, 600, 900, 0.06f, 0.25f); break;
                case PipSound.MoteHit: Sweep(b, Wave.Triangle, 1200, 700, 0.07f, 0.4f); break;
                case PipSound.Break: Sweep(b, Wave.Noise, 0, 0, 0.16f, 0.45f); break;
                case PipSound.Prize: Sweep(b, Wave.Square, 520, 520, 0.04f, 0.3f); Sweep(b, Wave.Square, 780, 780, 0.06f, 0.3f); break;
                case PipSound.Switch: Sweep(b, Wave.Square, 220, 220, 0.03f, 0.35f); Sweep(b, Wave.Square, 440, 440, 0.06f, 0.3f); break;
                case PipSound.Flag: foreach (var f in new[] { 392, 523, 659, 784 }) Sweep(b, Wave.Square, f, f, 0.06f, 0.28f); break;
                case PipSound.Clear: foreach (var f in new[] { 523, 659, 784, 659, 784, 1047 }) Sweep(b, Wave.Square, f, f, 0.1f, 0.3f); break;
                case PipSound.MenuMove: Sweep(b, Wave.Square, 660, 660, 0.03f, 0.2f); break;
                case PipSound.MenuConfirm: Sweep(b, Wave.Square, 660, 990, 0.07f, 0.25f); break;
                case PipSound.MenuBack: Sweep(b, Wave.Square, 660, 440, 0.06f, 0.22f); break;
                case PipSound.Talk: Sweep(b, Wave.Triangle, 700, 720, 0.025f, 0.25f); break;
                case PipSound.BossHit: Sweep(b, Wave.Square, 200, 60, 0.18f, 0.45f); Sweep(b, Wave.Noise, 0, 0, 0.1f, 0.3f); break;
                case PipSound.BossRoar: Sweep(b, Wave.Square, 90, 60, 0.4f, 0.4f); break;
                case PipSound.Shot: Sweep(b, Wave.Triangle, 500, 300, 0.06f, 0.3f); break;
                case PipSound.Gust: Sweep(b, Wave.Noise, 0, 0, 0.35f, 0.12f); break;
                case PipSound.Lantern: Sweep(b, Wave.Triangle, 440, 880, 0.18f, 0.4f); break;
                case PipSound.Buy: foreach (var f in new[] { 784, 1047, 1319 }) Sweep(b, Wave.Square, f, f, 0.06f, 0.25f); break;
                case PipSound.Defeat: Sweep(b, Wave.Square, 700, 200, 0.14f, 0.3f); break;
                case PipSound.Dive: Sweep(b, Wave.Noise, 0, 0, 0.06f, 0.18f); Sweep(b, Wave.Triangle, 520, 820, 0.08f, 0.3f); break;
                case PipSound.PoundStart: Sweep(b, Wave.Triangle, 900, 1100, 0.06f, 0.25f); break;
                case PipSound.Pound: Sweep(b, Wave.Square, 160, 50, 0.12f, 0.45f); Sweep(b, Wave.Noise, 0, 0, 0.1f, 0.35f); break;
                case PipSound.Catch: foreach (var f in new[] { 880, 1175 }) Sweep(b, Wave.Triangle, f, f, 0.05f, 0.4f); break;
                case PipSound.Rumble: Sweep(b, Wave.Noise, 0, 0, 0.3f, 0.3f); break;
            }
            var bytes = new byte[b.Count * 2];
            for (int i = 0; i < b.Count; i++) { bytes[i * 2] = (byte)(b[i] & 0xFF); bytes[i * 2 + 1] = (byte)((b[i] >> 8) & 0xFF); }
            return new SoundEffect(bytes, Rate, AudioChannels.Mono);
        }

        private static readonly Random Noise = new Random(7);

        private static void Sweep(List<short> buffer, Wave wave, float from, float to, float seconds, float level)
        {
            int n = (int)(Rate * seconds);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float freq = from + (to - from) * t;
                phase += freq / Rate;
                float frac = (float)(phase - Math.Floor(phase));
                float v = wave switch
                {
                    Wave.Square => frac < 0.5f ? 1f : -1f,
                    Wave.Triangle => 4f * Math.Abs(frac - 0.5f) - 1f,
                    _ => (float)(Noise.NextDouble() * 2 - 1),
                };
                float env = Math.Min(1f, i / (Rate * 0.004f)) * (1f - t) * (1f - t * 0.3f);
                buffer.Add((short)(v * env * level * 20000));
            }
        }
    }
}
