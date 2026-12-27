using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ECS_Base.Mechanics.Audio.Music;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio.UiSounds
{
    /// <summary>One UI sound: a tiny phrase written as a <see cref="MusicTrack"/> (so the whole family shares the music synth).</summary>
    public sealed class UiSoundDefinition
    {
        public Func<MusicTrack> Build;
        public float Gain = 1f;
        /// <summary>Pitch range (fraction of an octave, SoundEffect units) a request's 0..1 value moves the sound over.</summary>
        public float ValuePitch;
        /// <summary>Random pitch jitter per play (keeps repeated sounds from feeling mechanical).</summary>
        public float Jitter;
        public float TailSeconds = .15f;
    }

    /// <summary>
    /// A game's UI sound family (2026-12-27): renders each <see cref="UiSoundDefinition"/> once (worker thread) and
    /// plays the sound <see cref="UiSoundBus"/> picked each frame. Silent under <see cref="AudioOutput.Silent"/>; a failing
    /// audio device disables it.
    /// </summary>
    public sealed class UiSoundSet
    {
        private readonly Dictionary<UiSound, UiSoundDefinition> _defs;
        private readonly Dictionary<UiSound, float[]> _pcm = new Dictionary<UiSound, float[]>();
        private readonly Dictionary<UiSound, SoundEffect> _effects = new Dictionary<UiSound, SoundEffect>();
        private readonly object _sync = new object();
        private readonly Random _random = new Random(7);
        private Task _preparing;
        private bool _failed;

        /// <summary>Effective UI volume 0..1 (master x sfx), read at every play.</summary>
        public Func<float> Volume { get; set; } = () => 1f;

        public UiSoundSet(IEnumerable<KeyValuePair<UiSound, UiSoundDefinition>> definitions) { _defs = new Dictionary<UiSound, UiSoundDefinition>(definitions); }

        public bool Has(UiSound sound) => _defs.ContainsKey(sound);
        public UiSoundDefinition Definition(UiSound sound) => _defs.TryGetValue(sound, out var d) ? d : null;

        /// <summary>Renders one sound now (offline renders, tests).</summary>
        public float[] Render(UiSound sound) =>
            _defs.TryGetValue(sound, out var d) ? MusicJingleRenderer.RenderOnce(d.Build(), d.TailSeconds) : Array.Empty<float>();

        public Task PrepareAsync()
        {
            if (_preparing != null) return _preparing;
            return _preparing = Task.Run(() =>
            {
                foreach (var pair in _defs)
                {
                    try { var pcm = Render(pair.Key); lock (_sync) _pcm[pair.Key] = pcm; }
                    catch (Exception ex) { Console.WriteLine($"[ui-sound] {pair.Key} failed: {ex.Message}"); }
                }
            });
        }

        /// <summary>Plays the frame's choice (see <see cref="UiSoundBus.Flush"/>).</summary>
        public void Play(UiSoundBus.Request request)
        {
            if (AudioOutput.Silent || _failed || !_defs.TryGetValue(request.Sound, out var def)) return;
            float volume = Math.Clamp((Volume?.Invoke() ?? 1f) * def.Gain, 0f, 1f);
            if (volume <= .001f) return;
            if (_preparing == null) PrepareAsync();
            try
            {
                SoundEffect effect;
                lock (_sync)
                {
                    if (!_effects.TryGetValue(request.Sound, out effect))
                    {
                        if (!_pcm.TryGetValue(request.Sound, out var pcm)) return; // still rendering (first second of the game)
                        _effects[request.Sound] = effect = new SoundEffect(JinglePlayer.ToPcm16(pcm), MusicTrack.SampleRate, AudioChannels.Stereo);
                    }
                }
                float pitch = request.Value >= 0f ? (Math.Clamp(request.Value, 0f, 1f) * 2f - 1f) * def.ValuePitch : 0f;
                if (def.Jitter > 0f) pitch += ((float)_random.NextDouble() * 2f - 1f) * def.Jitter;
                effect.Play(volume, Math.Clamp(pitch, -1f, 1f), 0f);
            }
            catch (Exception ex)
            {
                _failed = true;
                Console.WriteLine($"[ui-sound] disabled: {ex.Message}");
            }
        }
    }
}
