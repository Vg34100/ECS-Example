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
        private static SoundEffect _bounce;
        private static SoundEffect _objectiveAlarm;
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
                _objectiveAlarm = VectorSoundSynthesizer.CreateObjectiveAlarm();
                _bounce = new SoundEffect(VectorSoundSynthesizer.GenerateBounceTickPcm(), VectorSoundSynthesizer.SampleRate, AudioChannels.Mono);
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

        /// <summary>
        /// Player shot. Quieter than before and rate-limited: shots closer than 45 ms share one sound (rapid fire and
        /// multi-shot weapons used to stack into a buzz), and fast sustained fire is ducked a little more.
        /// </summary>
        public static void PlayLaser(float pitch = 0f, float pan = 0f)
        {
            SoundEventRecorder.Note("laser");
            double now = Now;
            double gap = Math.Min(1.0, VectorSfxRules.Laser.SinceLast(now));
            if (!VectorSfxRules.Laser.TryPlay(now, out _)) return;
            float duck = gap < VectorSfxRules.LaserDuckGap ? VectorSfxRules.LaserDuck : 1f;
            float randomizedPitch = pitch != 0f ? pitch : ((float)Random.Shared.NextDouble() * 0.12f - 0.06f);
            Play(_laser, EffectiveSfxVolume * VectorSfxRules.LaserVolume * duck, randomizedPitch, pan);
        }

        /// <summary>An enemy dying (or a blast): many deaths at once share voices (see <see cref="VectorSfxRules"/>).</summary>
        public static void PlayExplosion(float volumeMod = 1f, float pitch = 0f)
        {
            SoundEventRecorder.Note("explosion");
            if (!VectorSfxRules.Explosion.TryPlay(Now, out float duck)) return;
            Play(_explosion, EffectiveSfxVolume * volumeMod * VectorSfxRules.ExplosionVolume * duck, pitch, 0f);
        }

        /// <summary>Critical hit: a higher, sharper ping than <see cref="PlayHit"/>, grouped like the other impact sounds.</summary>
        public static void PlayCrit()
        {
            SoundEventRecorder.Note("crit");
            if (!VectorSfxRules.Crit.TryPlay(Now, out float duck)) return;
            Play(_crit, EffectiveSfxVolume * VectorSfxRules.CritVolume * duck, (float)Random.Shared.NextDouble() * 0.08f, 0f);
        }

        /// <summary>The PLAYER is hurt (rare, important): never grouped or capped.</summary>
        public static void PlayHit() { SoundEventRecorder.Note("hurt"); Play(_hit, EffectiveSfxVolume * 0.75f, 0f, 0f); }

        /// <summary>A beam or blast hitting an enemy: the hit chirp, quieter and grouped (many targets at once).</summary>
        public static void PlayEnemyHit()
        {
            SoundEventRecorder.Note("enemyhit");
            if (!VectorSfxRules.EnemyHit.TryPlay(Now, out float duck)) return;
            Play(_hit, EffectiveSfxVolume * VectorSfxRules.EnemyHitVolume * duck, 0f, 0f);
        }

        /// <summary>A shot that damaged a boss (vr3-bossfeel): a quiet, grouped hit chirp, a touch higher than the beam hit.</summary>
        public static void PlayBossHit()
        {
            SoundEventRecorder.Note("bosshit");
            if (!VectorSfxRules.BossHit.TryPlay(Now, out float duck)) return;
            Play(_hit, EffectiveSfxVolume * VectorSfxRules.BossHitVolume * duck, .15f, 0f);
        }

        /// <summary>A shot that did no damage (vr3-bossfeel): the wall tick pitched down, so "blocked" sounds dull.</summary>
        public static void PlayBlocked()
        {
            SoundEventRecorder.Note("blocked");
            if (!VectorSfxRules.Blocked.TryPlay(Now, out float duck)) return;
            Play(_bounce, EffectiveSfxVolume * VectorSfxRules.BlockedVolume * duck, -.45f, 0f);
        }

        /// <summary>A player shot bouncing off a wall: a soft tick, grouped, capped and ducked (was the 0.75 hit chirp per bounce).</summary>
        public static void PlayBounce()
        {
            SoundEventRecorder.Note("bounce");
            if (!VectorSfxRules.Bounce.TryPlay(Now, out float duck)) return;
            Play(_bounce, EffectiveSfxVolume * VectorSfxRules.BounceVolume * duck, (float)Random.Shared.NextDouble() * .1f - .05f, 0f);
        }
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
        /// <summary>Story: something the player defends is losing integrity (callers rate-limit it; critical = a little higher and louder).</summary>
        public static void PlayObjectiveAlarm(bool critical = false)
        {
            SoundEventRecorder.Note(critical ? "objective-alarm-critical" : "objective-alarm");
            Play(_objectiveAlarm, EffectiveSfxVolume * (critical ? 0.7f : 0.55f), critical ? 0.15f : 0f, 0f);
        }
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
            if (AudioOutput.Silent || volume <= 0.001f) return; // never open a device when silent (sim, autoplay, tests)
            if (!_initialized) Initialize();
            if (sfx == null) return;
            try
            {
                sfx.Play(Math.Clamp(volume, 0f, 1f), Math.Clamp(pitch, -1f, 1f), Math.Clamp(pan, -1f, 1f));
            }
            catch { }
        }
    }
}
