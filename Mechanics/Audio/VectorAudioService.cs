using System;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>
    /// Global audio service for Vector Arena & Story mode.
    /// Supports volume controls (Master, SFX, Music) and pre-synthesizes retro effects.
    /// </summary>
    public static class VectorAudioService
    {
        public static float MasterVolume { get; set; } = 0.85f;
        public static float SfxVolume { get; set; } = 0.90f;
        public static float MusicVolume { get; set; } = 0.70f;
        public static bool Muted { get; set; } = false;
        /// <summary>Settings > Audio > Reactive Music: enemies bring in music layers, kills play notes on the beat.</summary>
        public static bool ReactiveMusic { get; set; } = true;
        /// <summary>Music sits under the effects: the music bus is scaled by this before Master x Music.</summary>
        public const float MusicBus = .6f;

        private static SoundEffect _laser;
        private static SoundEffect _explosion;
        private static SoundEffect _hit;
        private static SoundEffect _dash;
        private static SoundEffect _radioChirp;
        private static SoundEffect _uiBeep;
        private static SoundEffect _uiConfirm;
        private static SoundEffect _uplinkPulse;
        private static SoundEffect _uplinkComplete;
        private static SoundEffect _speechBlip;
        private static SoundEffect _warning;
        private static SoundEffect _thunk;
        private static SoundEffect _crit;
        private static bool _initialized = false;
        private static double _lastUiPlayTime = 0.0;

        public static void Initialize()
        {
            if (_initialized) return;
            try
            {
                _laser = VectorSoundSynthesizer.CreateLaser();
                _explosion = VectorSoundSynthesizer.CreateExplosion();
                _hit = VectorSoundSynthesizer.CreateHit();
                _dash = VectorSoundSynthesizer.CreateDash();
                _radioChirp = VectorSoundSynthesizer.CreateRadioChirp();
                _uiBeep = VectorSoundSynthesizer.CreateUiBeep(false);
                _uiConfirm = VectorSoundSynthesizer.CreateUiBeep(true);
                _uplinkPulse = VectorSoundSynthesizer.CreateUplinkPulse();
                _uplinkComplete = VectorSoundSynthesizer.CreateUplinkComplete();
                _speechBlip = VectorSoundSynthesizer.CreateSpeechBlip();
                _warning = VectorSoundSynthesizer.CreateWarning();
                _thunk = VectorSoundSynthesizer.CreateThunk();
                _crit = VectorSoundSynthesizer.CreateCritPing();
                _initialized = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VectorAudioService] Init failed: {ex.Message}");
            }
        }

        /// <summary>Volume for the music stream: Master x Music x <see cref="MusicBus"/>, 0 when muted.</summary>
        public static float EffectiveMusicVolume => Muted ? 0f : Math.Clamp(MasterVolume * MusicVolume * MusicBus, 0f, 1f);

        private static float EffectiveSfxVolume => Muted ? 0f : Math.Clamp(MasterVolume * SfxVolume, 0f, 1f);

        private static double _lastLaserTime = -1.0;

        /// <summary>
        /// Player shot. Quieter than before and rate-limited: shots closer than 45 ms share one sound (rapid fire and
        /// multi-shot weapons used to stack into a buzz), and fast sustained fire is ducked a little more.
        /// </summary>
        public static void PlayLaser(float pitch = 0f, float pan = 0f)
        {
            double now = Environment.TickCount64 / 1000.0;
            double gap = _lastLaserTime < 0 ? 1.0 : now - _lastLaserTime;
            if (gap < 0.045) return;
            _lastLaserTime = now;
            float duck = gap < 0.12 ? 0.75f : 1f;
            float randomizedPitch = pitch != 0f ? pitch : ((float)Random.Shared.NextDouble() * 0.12f - 0.06f);
            Play(_laser, EffectiveSfxVolume * 0.30f * duck, randomizedPitch, pan);
        }

        public static void PlayExplosion(float volumeMod = 1f, float pitch = 0f) => Play(_explosion, EffectiveSfxVolume * volumeMod * 0.85f, pitch, 0f);
        /// <summary>Critical hit: a higher, sharper ping than <see cref="PlayHit"/>.</summary>
        public static void PlayCrit() => Play(_crit, EffectiveSfxVolume * 0.6f, (float)Random.Shared.NextDouble() * 0.08f, 0f);
        public static void PlayHit() => Play(_hit, EffectiveSfxVolume * 0.75f, 0f, 0f);
        public static void PlayDash() => Play(_dash, EffectiveSfxVolume * 0.85f, 0f, 0f);
        public static void PlayRadioChirp() => Play(_radioChirp, EffectiveSfxVolume * 0.75f, 0f, 0f);

        public static void PlayDialogueChirp(char c)
        {
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c)) return;
            char lower = char.ToLowerInvariant(c);
            float pitch = lower switch
            {
                'a' => -0.15f,
                'e' => 0.05f,
                'i' => 0.28f,
                'o' => -0.32f,
                'u' => -0.45f,
                _ => ((lower % 9) - 4) * 0.08f
            };
            Play(_speechBlip, EffectiveSfxVolume * 0.40f, Math.Clamp(pitch, -0.9f, 0.9f), 0f);
        }

        public static void PlayUi(bool confirm = false)
        {
            Play(confirm ? _uiConfirm : _uiBeep, EffectiveSfxVolume * 0.45f, 0f, 0f);
        }

        public static void PlayConfirm() => Play(_uiConfirm, EffectiveSfxVolume * 0.75f, 0f, 0f);

        public static void PlayUplinkPulse() => Play(_uplinkPulse, EffectiveSfxVolume * 0.35f, 0f, 0f);
        public static void PlayUplinkComplete() => Play(_uplinkComplete, EffectiveSfxVolume * 0.85f, 0f, 0f);
        /// <summary>REWRITE landed: the uplink chime, smaller and brighter.</summary>
        public static void PlayRewrite() => Play(_uplinkComplete, EffectiveSfxVolume * 0.5f, 0.25f, 0f);
        /// <summary>A REWRITE ally breaking down: a quiet, low crit tick.</summary>
        public static void PlayRewriteShatter() => Play(_crit, EffectiveSfxVolume * 0.3f, -0.35f, 0f);
        public static void PlayUpgrade() => Play(_uiConfirm, EffectiveSfxVolume * 0.55f, 0.2f, 0f);
        public static void PlayThunk(float volumeMod = 1f) => Play(_thunk, EffectiveSfxVolume * 0.9f * volumeMod, 0f, 0f);
        public static void PlayWarning() => Play(_warning, EffectiveSfxVolume * 0.75f, 0f, 0f);
        /// <summary>A sound made elsewhere (feature prototypes, <see cref="VectorFeatureSounds"/>) at the SFX volume x <paramref name="volume"/>.</summary>
        public static void PlayEffect(SoundEffect sfx, float volume, float pitch = 0f) => Play(sfx, EffectiveSfxVolume * volume, pitch, 0f);

        // ------------------------------------------------------------------ round 1 (2026-12-27): jingles and UI sounds

        private static JinglePlayer _jingles;
        private static UiSounds.UiSoundSet _uiSounds;

        /// <summary>Seconds on a monotonic clock (jingle timing).</summary>
        public static double Now => Environment.TickCount64 / 1000.0;

        /// <summary>Jingle volume: Master x Music (jingles are music; they sit a little over the music bus).</summary>
        public static float EffectiveJingleVolume => Muted ? 0f : Math.Clamp(MasterVolume * MusicVolume * .85f, 0f, 1f);

        /// <summary>UI sound volume: Master x SFX.</summary>
        public static float EffectiveUiVolume => EffectiveSfxVolume;

        /// <summary>The game's jingle set (VECTOR registers it at startup). Null = jingles are silent no-ops.</summary>
        public static JinglePlayer Jingles => _jingles;

        public static void UseJingles(JinglePlayer jingles)
        {
            _jingles = jingles;
            if (jingles != null) jingles.Volume = () => EffectiveJingleVolume;
        }

        /// <summary>The game's UI sound family (VECTOR registers it at startup).</summary>
        public static UiSounds.UiSoundSet UiSoundFamily => _uiSounds;

        public static void UseUiSounds(UiSounds.UiSoundSet set)
        {
            _uiSounds = set;
            if (set != null) set.Volume = () => EffectiveUiVolume;
        }

        /// <summary>
        /// Plays a jingle in the key of the music (wave clear, level up, unlock...). Safe to call from anywhere, any time;
        /// a higher-priority jingle that is still playing wins. Hook for achievements: <c>PlayJingle(JingleKind.Unlock)</c>.
        /// </summary>
        public static bool PlayJingle(JingleKind kind) => _jingles != null && _jingles.Play(kind.ToString(), Now);

        /// <summary>The music's key changed (the music system calls this every frame; cheap when unchanged).</summary>
        public static void SetJingleKey(Music.MusicKey key) => _jingles?.SetKey(key);

        /// <summary>Music gain multiplier while a jingle plays (1 otherwise).</summary>
        public static float JingleMusicDuck() => _jingles?.MusicDuck(Now) ?? 1f;

        /// <summary>Asks for a menu sound this frame (the frame's most important one plays; see <see cref="UiSounds.UiSoundBus"/>).</summary>
        public static void PlayUiSound(UiSounds.UiSound sound, float value = -1f) => UiSounds.UiSoundBus.Ask(sound, value);

        /// <summary>Plays the frame's UI sound (once per frame, from the game's UI sound system).</summary>
        public static void FlushUiSounds()
        {
            if (UiSounds.UiSoundBus.Flush(Now, out var chosen)) _uiSounds?.Play(chosen);
        }

        private static void Play(SoundEffect sfx, float volume, float pitch, float pan)
        {
            if (!_initialized) Initialize();
            if (sfx == null || volume <= 0.001f || AudioOutput.Silent) return;
            try
            {
                sfx.Play(Math.Clamp(volume, 0f, 1f), Math.Clamp(pitch, -1f, 1f), Math.Clamp(pan, -1f, 1f));
            }
            catch { }
        }
    }
}
