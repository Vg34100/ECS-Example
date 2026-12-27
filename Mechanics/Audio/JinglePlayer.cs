using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ECS_Base.Mechanics.Audio.Music;
using Microsoft.Xna.Framework.Audio;

namespace ECS_Base.Mechanics.Audio
{
    /// <summary>Common game jingles (a game supplies the phrases; the names below are their keys in a <see cref="JinglePlayer"/>).</summary>
    public enum JingleKind { WaveClear, LevelUp, BossIntro, BossDefeated, RunOver, NewBest, MissionComplete, MissionFailed, Unlock, ActComplete }

    /// <summary>
    /// Plays <see cref="MusicJingle"/>s in the key of the music (2026-12-27). Every jingle is pre-rendered in a base key
    /// on worker threads; <see cref="SetKey"/> renders the set in the playing track's key in the background, and until it
    /// lands the base render is pitch-shifted (at most half an octave). While a jingle plays, <see cref="MusicDuck"/>
    /// tells the music how far to dip. Time is passed in by the caller (seconds), so the logic is testable without audio.
    /// Nothing is sent to the audio device while <see cref="AudioOutput.Silent"/>.
    /// </summary>
    public sealed class JinglePlayer
    {
        /// <summary>Seconds for the music to come back after a jingle ends.</summary>
        public const float DuckReleaseSeconds = .8f;
        /// <summary>Keys kept in memory besides the base key.</summary>
        public const int MaxExtraKeys = 3;

        private readonly object _sync = new object();
        private readonly Dictionary<string, MusicJingle> _jingles = new Dictionary<string, MusicJingle>();
        private readonly Dictionary<(string, MusicKey), RenderedJingle> _rendered = new Dictionary<(string, MusicKey), RenderedJingle>();
        private readonly Dictionary<(string, MusicKey), SoundEffect> _effects = new Dictionary<(string, MusicKey), SoundEffect>();
        private readonly List<MusicKey> _keyOrder = new List<MusicKey>();
        private readonly HashSet<MusicKey> _keysRendering = new HashSet<MusicKey>();
        private SoundEffectInstance _instance;
        private bool _failed;

        public MusicKey BaseKey { get; }
        public MusicKey Key { get; private set; }
        /// <summary>Effective jingle volume 0..1, read at every play.</summary>
        public Func<float> Volume { get; set; } = () => 1f;

        /// <summary>The last jingle accepted by <see cref="Play"/> (tests, diagnostics).</summary>
        public string LastPlayed { get; private set; }
        public int PlayCount { get; private set; }
        private double _endsAt = double.NegativeInfinity;
        private float _duck = 1f;
        private int _priority;

        public JinglePlayer(IEnumerable<MusicJingle> jingles, MusicKey baseKey)
        {
            foreach (var j in jingles) _jingles[j.Name] = j;
            BaseKey = baseKey;
            Key = baseKey;
        }

        public IEnumerable<string> Names => _jingles.Keys;
        public bool Has(string name) => name != null && _jingles.ContainsKey(name);
        public MusicJingle Definition(string name) => _jingles.TryGetValue(name, out var j) ? j : null;

        /// <summary>Renders the base key set on the thread pool (call once at startup).</summary>
        public Task PrepareAsync() => RenderKeyAsync(BaseKey);

        /// <summary>Renders everything synchronously in the base key (tests, offline renders).</summary>
        public void PrepareNow()
        {
            foreach (var j in _jingles.Values) Store(MusicJingleRenderer.Render(j, BaseKey));
        }

        /// <summary>The music changed key: future jingles play in <paramref name="key"/> (rendered in the background).</summary>
        public void SetKey(MusicKey key)
        {
            lock (_sync)
            {
                if (Key.Equals(key)) return;
                Key = key;
            }
            if (!key.Equals(BaseKey)) _ = RenderKeyAsync(key);
        }

        public bool IsReady(string name, MusicKey key) { lock (_sync) return _rendered.ContainsKey((name, key)); }

        private Task RenderKeyAsync(MusicKey key)
        {
            lock (_sync)
            {
                if (_keysRendering.Contains(key)) return Task.CompletedTask;
                bool all = true;
                foreach (var name in _jingles.Keys) all &= _rendered.ContainsKey((name, key));
                if (all) return Task.CompletedTask;
                _keysRendering.Add(key);
            }
            var list = new List<MusicJingle>(_jingles.Values);
            return Task.Run(() =>
            {
                try
                {
                    foreach (var j in list) Store(MusicJingleRenderer.Render(j, key));
                }
                catch (Exception ex) { Console.WriteLine($"[jingle] render in {key} failed: {ex.Message}"); }
                finally { lock (_sync) _keysRendering.Remove(key); }
            });
        }

        private void Store(RenderedJingle r)
        {
            lock (_sync)
            {
                _rendered[(r.Name, r.Key)] = r;
                if (r.Key.Equals(BaseKey) || _keyOrder.Contains(r.Key)) return;
                _keyOrder.Add(r.Key);
                while (_keyOrder.Count > MaxExtraKeys)
                {
                    var drop = _keyOrder[0];
                    if (drop.Equals(Key)) { _keyOrder.RemoveAt(0); _keyOrder.Add(drop); continue; }
                    _keyOrder.RemoveAt(0);
                    foreach (var name in _jingles.Keys) { _rendered.Remove((name, drop)); _effects.Remove((name, drop)); }
                }
            }
        }

        /// <summary>
        /// Plays a jingle at time <paramref name="now"/> (seconds). Dropped (false) while a higher-priority jingle is still
        /// playing; otherwise it cuts the current one off. Returns true when accepted, even if no render is ready yet
        /// or the output is silent.
        /// </summary>
        public bool Play(string name, double now)
        {
            if (!_jingles.TryGetValue(name ?? string.Empty, out var def)) return false;
            if (now < _endsAt && def.Priority < _priority) return false;
            RenderedJingle render; MusicKey key; int shift;
            lock (_sync)
            {
                key = Key;
                shift = 0;
                if (!_rendered.TryGetValue((name, key), out render) && _rendered.TryGetValue((name, BaseKey), out render))
                    shift = key.ShiftFrom(BaseKey);
            }
            double seconds = render != null ? render.Seconds / Math.Pow(2, shift / 12.0) : 1.5;
            // The duck covers the phrase, not the whole tail.
            _endsAt = now + Math.Max(.3, seconds - Math.Min(def.TailSeconds, seconds * .5));
            _duck = Math.Clamp(def.Duck, 0f, 1f);
            _priority = def.Priority;
            LastPlayed = name;
            PlayCount++;
            if (render != null) Output(render, def, shift);
            return true;
        }

        /// <summary>Music gain multiplier at <paramref name="now"/>: the jingle's duck while it plays, back to 1 over <see cref="DuckReleaseSeconds"/>.</summary>
        public float MusicDuck(double now)
        {
            if (now < _endsAt) return _duck;
            double t = (now - _endsAt) / DuckReleaseSeconds;
            if (t >= 1) return 1f;
            return (float)(_duck + (1 - _duck) * t);
        }

        /// <summary>True while a jingle's phrase is playing.</summary>
        public bool IsPlaying(double now) => now < _endsAt;

        private void Output(RenderedJingle render, MusicJingle def, int shift)
        {
            if (AudioOutput.Silent || _failed) return;
            float volume = Math.Clamp((Volume?.Invoke() ?? 1f) * def.Gain, 0f, 1f);
            if (volume <= .001f) return;
            try
            {
                SoundEffect effect;
                var id = (render.Name, render.Key);
                lock (_sync)
                {
                    if (!_effects.TryGetValue(id, out effect))
                        _effects[id] = effect = new SoundEffect(ToPcm16(render.Samples), MusicTrack.SampleRate, AudioChannels.Stereo);
                }
                try { _instance?.Stop(); _instance?.Dispose(); } catch { }
                _instance = effect.CreateInstance();
                _instance.Volume = volume;
                _instance.Pitch = Math.Clamp(shift / 12f, -1f, 1f);
                _instance.Play();
            }
            catch (Exception ex)
            {
                _failed = true;
                Console.WriteLine($"[jingle] disabled: {ex.Message}");
            }
        }

        public static byte[] ToPcm16(float[] samples)
        {
            var bytes = new byte[samples.Length * 2];
            ProceduralMusicPlayer.ToPcm16(samples, bytes, samples.Length);
            return bytes;
        }
    }
}
