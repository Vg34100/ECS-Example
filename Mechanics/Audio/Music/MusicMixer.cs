using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// Pure, device-free music mixer. Plays rendered loops on "decks": switching track crossfades the old deck out
    /// and the new one in; each deck's stems follow <see cref="Intensity"/> through <see cref="MusicStem.GainAt"/>,
    /// ramped per sample so nothing clicks. Not thread safe: the owner locks around calls.
    /// <para>
    /// Reactive layer: stems with a <see cref="MusicStem.PresenceKey"/> follow <see cref="SetPresence"/> levels,
    /// latched on the deck's beat grid (rising levels on <see cref="PresenceEnterBeats"/> boundaries, falling ones on
    /// <see cref="PresenceExitBeats"/> boundaries) and faded over <see cref="PresenceEnterFadeBeats"/> /
    /// <see cref="PresenceExitFadeBeats"/>, so nothing enters mid-phrase. <see cref="Trigger"/> schedules quantized
    /// <see cref="MusicOneShot"/> notes on the current track's grid and harmony. Mixing allocates nothing.
    /// </para>
    /// </summary>
    public sealed class MusicMixer
    {
        public const int SampleRate = MusicTrack.SampleRate;
        public const int MaxDecks = 3;
        public const int MaxOneShotVoices = 24;

        private static readonly int[] Triad = { 0, 4, 7 };

        private sealed class Deck
        {
            public RenderedTrack Track;
            public long Position;
            public float Gain;
            public float Target;
            public float RatePerFrame;
            public float[] StemGains;
            // Presence: index into the mixer's presence table per stem (-1 = intensity stem), latched target, fade rate.
            public int[] PresenceIndex;
            public float[] Latched;
            public float[] LatchRate;
            public bool HasPresence;
            public int NextBeat;
            public int NextBeatFrame;
        }

        private struct Voice
        {
            public bool Active;
            public int Bank;
            public float[] Samples;
            public long Start;
            public int Read;
            public float Gain;
        }

        private readonly Dictionary<string, RenderedTrack> _tracks = new Dictionary<string, RenderedTrack>();
        private readonly List<Deck> _decks = new List<Deck>();
        private string _requested;
        private float _requestedFade;

        private readonly List<string> _presenceKeys = new List<string>();
        private float[] _presenceLevels = new float[8];
        private bool _presenceEnabled = true;

        private readonly List<RenderedOneShot> _oneShots = new List<RenderedOneShot>();
        private long[] _lastOneShotStart = new long[4];
        private readonly Voice[] _voices = new Voice[MaxOneShotVoices];
        private long _clock;

        /// <summary>Default crossfade between tracks, seconds.</summary>
        public float CrossfadeSeconds { get; set; } = 2.5f;
        /// <summary>Time for a stem to go fully in or out when intensity changes, seconds.</summary>
        public float StemFadeSeconds { get; set; } = 2f;
        /// <summary>0..1, drives stem gains of every playing deck.</summary>
        public float Intensity { get; set; }

        /// <summary>A rising presence level is latched on the next multiple of this many beats (1 = next beat).</summary>
        public int PresenceEnterBeats { get; set; } = 1;
        /// <summary>A falling presence level is latched on the next multiple of this many beats (4 = bar).</summary>
        public int PresenceExitBeats { get; set; } = 4;
        public float PresenceEnterFadeBeats { get; set; } = 1f;
        public float PresenceExitFadeBeats { get; set; } = 4f;
        /// <summary>Scales every one-shot (e.g. ducked under a boss track).</summary>
        public float OneShotGain { get; set; } = 1f;

        /// <summary>
        /// Off: presence stems behave as plain intensity stems (their fallback thresholds) and one-shots are ignored,
        /// so the music is exactly the non-reactive arrangement.
        /// </summary>
        public bool PresenceEnabled
        {
            get => _presenceEnabled;
            set
            {
                if (_presenceEnabled == value) return;
                _presenceEnabled = value;
                // Continue from what is audible now; the next grid boundary latches the new targets.
                foreach (var deck in _decks)
                    for (int s = 0; s < deck.StemGains.Length; s++) { deck.Latched[s] = deck.StemGains[s]; deck.LatchRate[s] = 0f; }
            }
        }

        /// <summary>Absolute frames mixed since the mixer was created.</summary>
        public long Clock => _clock;

        /// <summary>The track that is playing or fading in (null when stopped). Set before its render is ready too.</summary>
        public string CurrentTrack => _requested;
        public int DeckCount => _decks.Count;
        public bool HasTrack(string name) => name != null && _tracks.ContainsKey(name);

        public void Register(RenderedTrack track)
        {
            _tracks[track.Name] = track;
            if (_requested == track.Name && !IsDeckActive(track.Name)) StartDeck(track, _requestedFade);
        }

        /// <summary>
        /// Forgets a rendered track to free its memory (added 2026-12-27 for lazily rendered tracks). Refused (false) while
        /// any deck still plays it or it is the requested track.
        /// </summary>
        public bool Unregister(string name)
        {
            if (name == null || name == _requested || IsDeckActive(name)) return false;
            return _tracks.Remove(name);
        }

        /// <summary>True while a deck plays (or fades) the named track.</summary>
        public bool IsOnDeck(string name) => name != null && IsDeckActive(name);

        /// <summary>Names of the registered (rendered) tracks.</summary>
        public IEnumerable<string> TrackNames => _tracks.Keys;

        public void RegisterOneShot(RenderedOneShot oneShot)
        {
            int existing = OneShotIndex(oneShot.Name);
            if (existing >= 0) { _oneShots[existing] = oneShot; return; }
            _oneShots.Add(oneShot);
            if (_lastOneShotStart.Length < _oneShots.Count) Array.Resize(ref _lastOneShotStart, _oneShots.Count * 2);
            _lastOneShotStart[_oneShots.Count - 1] = long.MinValue;
        }

        public bool HasOneShot(string name) => OneShotIndex(name) >= 0;

        private int OneShotIndex(string name)
        {
            for (int i = 0; i < _oneShots.Count; i++) if (_oneShots[i].Name == name) return i;
            return -1;
        }

        // ------------------------------------------------------------------ presence

        /// <summary>Index of a presence key in the level table (registers it on first use).</summary>
        public int PresenceIndex(string key)
        {
            int i = _presenceKeys.IndexOf(key);
            if (i >= 0) return i;
            _presenceKeys.Add(key);
            if (_presenceLevels.Length < _presenceKeys.Count) Array.Resize(ref _presenceLevels, _presenceKeys.Count * 2);
            return _presenceKeys.Count - 1;
        }

        /// <summary>Sets how present the named layer should be (0..1). Takes effect on the next grid boundary.</summary>
        public void SetPresence(string key, float level)
        {
            if (key == null) return;
            _presenceLevels[PresenceIndex(key)] = Math.Clamp(level, 0f, 1f);
        }

        public float Presence(string key)
        {
            int i = _presenceKeys.IndexOf(key);
            return i >= 0 ? _presenceLevels[i] : 0f;
        }

        // ------------------------------------------------------------------ decks

        /// <summary>Switch to <paramref name="name"/> (no-op when it is already the current track). Null fades to silence.</summary>
        public void Play(string name, float fadeSeconds = -1f)
        {
            if (name == _requested) return;
            float fade = fadeSeconds >= 0f ? fadeSeconds : CrossfadeSeconds;
            _requested = name;
            _requestedFade = fade;
            foreach (var deck in _decks)
                if (deck.Track.Name != name) FadeDeck(deck, 0f, fade);
            if (name == null) return;
            // Coming back to a track that is still fading out: bring that deck back instead of restarting it.
            foreach (var deck in _decks)
                if (deck.Track.Name == name) { FadeDeck(deck, 1f, fade); return; }
            if (_tracks.TryGetValue(name, out var track)) StartDeck(track, fade);
        }

        public void Stop(float fadeSeconds = -1f) => Play(null, fadeSeconds);

        /// <summary>Current gain of a playing track's deck (0 if none), for tests and diagnostics.</summary>
        public float DeckGain(string name)
        {
            foreach (var deck in _decks) if (deck.Track.Name == name) return deck.Gain;
            return 0f;
        }

        /// <summary>Current gain of a stem on the deck playing <paramref name="name"/>.</summary>
        public float StemGain(string name, int stem)
        {
            foreach (var deck in _decks) if (deck.Track.Name == name) return deck.StemGains[stem];
            return 0f;
        }

        public long DeckPosition(string name)
        {
            foreach (var deck in _decks) if (deck.Track.Name == name) return deck.Position;
            return -1;
        }

        /// <summary>The current track's playhead at the write position, minus <paramref name="rewindFrames"/> (audio still queued).</summary>
        public MusicClock GetClock(long rewindFrames = 0)
        {
            var deck = FrontDeck();
            if (deck == null) return default;
            var t = deck.Track;
            double frame = deck.Position - rewindFrames;
            frame -= Math.Floor(frame / t.LoopFrames) * t.LoopFrames;
            return new MusicClock(t.Name, frame, t.FramesPerStep, t.StepsPerBeat, t.BeatsPerBar);
        }

        private Deck FrontDeck()
        {
            if (_requested == null) return null;
            foreach (var deck in _decks) if (deck.Track.Name == _requested) return deck;
            return null;
        }

        private bool IsDeckActive(string name)
        {
            foreach (var deck in _decks) if (deck.Track.Name == name) return true;
            return false;
        }

        private void StartDeck(RenderedTrack track, float fade)
        {
            // Nothing audible yet: start quickly instead of a long fade from silence.
            bool silent = true;
            foreach (var d in _decks) if (d.Gain > .01f) silent = false;
            int stems = track.Stems.Length;
            var deck = new Deck
            {
                Track = track, Position = 0, Gain = 0f, StemGains = new float[stems],
                PresenceIndex = new int[stems], Latched = new float[stems], LatchRate = new float[stems]
            };
            for (int s = 0; s < stems; s++)
            {
                string key = track.Stems[s].PresenceKey;
                deck.PresenceIndex[s] = key != null ? PresenceIndex(key) : -1;
                deck.HasPresence |= key != null;
                float start = key != null && _presenceEnabled ? _presenceLevels[deck.PresenceIndex[s]] * track.Stems[s].PresenceGain : track.Stems[s].GainAt(Intensity);
                deck.StemGains[s] = start;
                deck.Latched[s] = start;
            }
            FadeDeck(deck, 1f, silent ? Math.Min(fade, .6f) : fade);
            _decks.Add(deck);
            while (_decks.Count > MaxDecks) _decks.RemoveAt(0);
        }

        private static void FadeDeck(Deck deck, float target, float seconds)
        {
            deck.Target = target;
            deck.RatePerFrame = seconds <= 0f ? 1f : 1f / (seconds * SampleRate);
        }

        private static float Approach(float value, float target, float step)
        {
            if (value < target) return Math.Min(target, value + step);
            if (value > target) return Math.Max(target, value - step);
            return value;
        }

        /// <summary>Beat boundary on a deck: latch the presence targets allowed to move on this beat.</summary>
        private void OnBeat(Deck deck, int beat)
        {
            if (!_presenceEnabled) return;
            double framesPerBeat = deck.Track.FramesPerBeat;
            bool enter = PresenceEnterBeats <= 1 || beat % PresenceEnterBeats == 0;
            bool exit = PresenceExitBeats <= 1 || beat % PresenceExitBeats == 0;
            for (int s = 0; s < deck.PresenceIndex.Length; s++)
            {
                int index = deck.PresenceIndex[s];
                if (index < 0) continue;
                float desired = _presenceLevels[index] * deck.Track.Stems[s].PresenceGain;
                float now = deck.StemGains[s];
                if (enter && desired > deck.Latched[s] + .001f)
                {
                    deck.Latched[s] = desired;
                    deck.LatchRate[s] = Math.Max(1e-7f, (desired - now) / (float)(Math.Max(.05f, PresenceEnterFadeBeats) * framesPerBeat));
                }
                else if (exit && desired < deck.Latched[s] - .001f)
                {
                    deck.Latched[s] = desired;
                    deck.LatchRate[s] = Math.Max(1e-7f, (now - desired) / (float)(Math.Max(.05f, PresenceExitFadeBeats) * framesPerBeat));
                }
            }
        }

        // ------------------------------------------------------------------ one-shots

        /// <summary>
        /// Schedules a one-shot note on the current track's grid: on the next grid line (or now, when within the
        /// one-shot's tolerance after one), at the chord/scale pitch sounding then. Returns false when it is dropped
        /// (presence off, no track, unknown one-shot, voice cap, rate limit or no free voice).
        /// </summary>
        public bool Trigger(MusicOneShotRequest request)
        {
            if (!_presenceEnabled) return false;
            int bank = OneShotIndex(request.OneShot);
            var deck = FrontDeck();
            if (bank < 0 || deck == null || deck.Target <= 0f) return false;
            var shot = _oneShots[bank];
            var def = shot.Definition;
            var track = deck.Track;
            double grid = track.FramesPerStep * Math.Max(1, def.GridSteps);
            long loop = track.LoopFrames;
            double position = deck.Position;
            int offset = MusicQuantizer.FramesToNextGrid(position, grid, def.ToleranceSeconds * SampleRate);
            // The next grid line is too far away (slow tempo / coarse grid): play at once rather than late.
            if (offset > def.MaxWaitSeconds * SampleRate) offset = 0;
            long start = _clock + offset;

            // Rate limit: too close to the previous note -> the first grid line far enough after it, unless too late.
            long last = _lastOneShotStart[bank];
            long minInterval = (long)(def.MinIntervalSeconds * SampleRate);
            if (last != long.MinValue && start < last + minInterval)
            {
                long earliest = last + minInterval;
                start = earliest + MusicQuantizer.FramesToNextGrid(position + (earliest - _clock), grid, 0);
                if (start - (_clock + offset) > def.MaxDelayGrids * grid + 1) return false;
            }

            int sounding = 0, free = -1;
            for (int v = 0; v < _voices.Length; v++)
            {
                if (_voices[v].Active) { if (_voices[v].Bank == bank) sounding++; }
                else if (free < 0) free = v;
            }
            if (sounding >= Math.Max(1, def.MaxVoices) || free < 0) return false;

            // Harmony at the moment the note will sound.
            long loopFrame = (long)(position + (start - _clock)) % loop;
            int bar = (int)(loopFrame / track.FramesPerBar);
            int pitch;
            var harmony = track.Harmony;
            if (harmony != null)
                pitch = request.Mode == MusicPitchMode.ScaleDegree ? harmony.ScaleDegree(request.Index, def.Octave) : harmony.ChordTone(bar, request.Index, def.Octave);
            else
            {
                int i = Math.Max(0, request.Index);
                pitch = 12 * (def.Octave + 1) + Triad[i % 3] + 12 * (i / 3);
            }
            pitch = MusicHarmony.FoldIntoRange(pitch, def.LowestPitch, def.HighestPitch);

            _voices[free] = new Voice
            {
                Active = true, Bank = bank, Samples = shot.Note(pitch), Start = start, Read = 0,
                Gain = Math.Clamp(request.Velocity, 0f, 1f) * def.Gain * Math.Max(0f, OneShotGain)
            };
            _lastOneShotStart[bank] = start;
            LastTriggeredPitch = pitch;
            return true;
        }

        /// <summary>MIDI pitch of the last scheduled one-shot note (tests, diagnostics).</summary>
        public int LastTriggeredPitch { get; private set; } = -1;

        /// <summary>Voices of a one-shot sounding or scheduled (all one-shots when the name is unknown).</summary>
        public int ActiveVoices(string oneShot)
        {
            int bank = OneShotIndex(oneShot), count = 0;
            foreach (var v in _voices) if (v.Active && (bank < 0 || v.Bank == bank)) count++;
            return count;
        }

        /// <summary>Absolute start frames (see <see cref="Clock"/>) of a one-shot's scheduled/sounding voices, for tests.</summary>
        public List<long> VoiceStarts(string oneShot)
        {
            int bank = OneShotIndex(oneShot);
            var starts = new List<long>();
            foreach (var v in _voices) if (v.Active && v.Bank == bank) starts.Add(v.Start);
            starts.Sort();
            return starts;
        }

        // ------------------------------------------------------------------ mixing

        /// <summary>Mixes <paramref name="frames"/> stereo frames into <paramref name="interleaved"/> (overwritten), in [-1, 1].</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        public void Mix(float[] interleaved, int frames)
        {
            Array.Clear(interleaved, 0, frames * 2);
            float stemStep = StemFadeSeconds <= 0f ? 1f : 1f / (StemFadeSeconds * SampleRate);
            const float scale = 1f / 32767f;
            bool presenceOn = _presenceEnabled;
            foreach (var deck in _decks)
            {
                var track = deck.Track;
                int stems = track.Stems.Length;
                Span<float> targets = stackalloc float[stems];
                for (int s = 0; s < stems; s++) targets[s] = track.Stems[s].GainAt(Intensity);
                long loop = track.LoopFrames;
                int pos = (int)(deck.Position % loop);
                bool tracking = deck.HasPresence;
                int beats = track.BeatCount;
                for (int f = 0; f < frames; f++)
                {
                    if (tracking && pos == deck.NextBeatFrame)
                    {
                        OnBeat(deck, deck.NextBeat);
                        deck.NextBeat++;
                        deck.NextBeatFrame = deck.NextBeat >= beats ? int.MaxValue : track.BeatFrame(deck.NextBeat);
                    }
                    deck.Gain = Approach(deck.Gain, deck.Target, deck.RatePerFrame);
                    float l = 0f, r = 0f;
                    for (int s = 0; s < stems; s++)
                    {
                        float g;
                        if (presenceOn && deck.PresenceIndex[s] >= 0)
                            g = deck.StemGains[s] = Approach(deck.StemGains[s], deck.Latched[s], deck.LatchRate[s]);
                        else
                            g = deck.StemGains[s] = Approach(deck.StemGains[s], targets[s], stemStep);
                        if (g <= 0f) continue;
                        var pcm = track.StemSamples[s];
                        l += pcm[pos * 2] * g;
                        r += pcm[pos * 2 + 1] * g;
                    }
                    interleaved[f * 2] += l * scale * deck.Gain;
                    interleaved[f * 2 + 1] += r * scale * deck.Gain;
                    if (++pos >= loop)
                    {
                        pos = 0;
                        deck.NextBeat = 0;
                        deck.NextBeatFrame = 0;
                    }
                }
                deck.Position = (deck.Position + frames) % loop;
            }
            _decks.RemoveAll(d => d.Target <= 0f && d.Gain <= 0f);

            MixVoices(interleaved, frames);
            _clock += frames;
            for (int i = 0; i < frames * 2; i++) interleaved[i] = SoftClip(interleaved[i]);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        private void MixVoices(float[] interleaved, int frames)
        {
            for (int v = 0; v < _voices.Length; v++)
            {
                ref var voice = ref _voices[v];
                if (!voice.Active) continue;
                long first = voice.Start - _clock;
                if (first >= frames) continue;
                int from = (int)Math.Max(0, first);
                var samples = voice.Samples;
                int length = samples.Length / 2;
                float gain = voice.Gain;
                int read = voice.Read;
                for (int f = from; f < frames && read < length; f++, read++)
                {
                    interleaved[f * 2] += samples[read * 2] * gain;
                    interleaved[f * 2 + 1] += samples[read * 2 + 1] * gain;
                }
                voice.Read = read;
                if (read >= length) voice.Active = false;
            }
        }

        /// <summary>Identity below 0.9, then a smooth knee that never exceeds 1.</summary>
        public static float SoftClip(float x)
        {
            float a = Math.Abs(x);
            if (a <= .9f) return x;
            float y = .9f + .1f * MathF.Tanh((a - .9f) / .1f);
            return x < 0f ? -y : y;
        }
    }
}
