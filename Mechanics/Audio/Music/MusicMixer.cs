using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Audio.Music
{
    /// <summary>
    /// Pure, device-free music mixer. Plays rendered loops on "decks": switching track crossfades the old deck out
    /// and the new one in; each deck's stems follow <see cref="Intensity"/> through <see cref="MusicStem.GainAt"/>,
    /// ramped per sample so nothing clicks. Not thread safe: the owner locks around calls.
    /// </summary>
    public sealed class MusicMixer
    {
        public const int SampleRate = MusicTrack.SampleRate;
        public const int MaxDecks = 3;

        private sealed class Deck
        {
            public RenderedTrack Track;
            public long Position;
            public float Gain;
            public float Target;
            public float RatePerFrame;
            public float[] StemGains;
        }

        private readonly Dictionary<string, RenderedTrack> _tracks = new Dictionary<string, RenderedTrack>();
        private readonly List<Deck> _decks = new List<Deck>();
        private string _requested;
        private float _requestedFade;

        /// <summary>Default crossfade between tracks, seconds.</summary>
        public float CrossfadeSeconds { get; set; } = 2.5f;
        /// <summary>Time for a stem to go fully in or out when intensity changes, seconds.</summary>
        public float StemFadeSeconds { get; set; } = 2f;
        /// <summary>0..1, drives stem gains of every playing deck.</summary>
        public float Intensity { get; set; }

        /// <summary>The track that is playing or fading in (null when stopped). Set before its render is ready too.</summary>
        public string CurrentTrack => _requested;
        public int DeckCount => _decks.Count;
        public bool HasTrack(string name) => name != null && _tracks.ContainsKey(name);

        public void Register(RenderedTrack track)
        {
            _tracks[track.Name] = track;
            if (_requested == track.Name && !IsDeckActive(track.Name)) StartDeck(track, _requestedFade);
        }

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
            var deck = new Deck { Track = track, Position = 0, Gain = 0f, StemGains = new float[track.Stems.Length] };
            for (int s = 0; s < track.Stems.Length; s++) deck.StemGains[s] = track.Stems[s].GainAt(Intensity);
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

        /// <summary>Mixes <paramref name="frames"/> stereo frames into <paramref name="interleaved"/> (overwritten), in [-1, 1].</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
        public void Mix(float[] interleaved, int frames)
        {
            Array.Clear(interleaved, 0, frames * 2);
            float stemStep = StemFadeSeconds <= 0f ? 1f : 1f / (StemFadeSeconds * SampleRate);
            const float scale = 1f / 32767f;
            foreach (var deck in _decks)
            {
                var track = deck.Track;
                int stems = track.Stems.Length;
                Span<float> targets = stackalloc float[stems];
                for (int s = 0; s < stems; s++) targets[s] = track.Stems[s].GainAt(Intensity);
                long loop = track.LoopFrames;
                int pos = (int)(deck.Position % loop);
                for (int f = 0; f < frames; f++)
                {
                    deck.Gain = Approach(deck.Gain, deck.Target, deck.RatePerFrame);
                    float l = 0f, r = 0f;
                    for (int s = 0; s < stems; s++)
                    {
                        float g = deck.StemGains[s] = Approach(deck.StemGains[s], targets[s], stemStep);
                        if (g <= 0f) continue;
                        var pcm = track.StemSamples[s];
                        l += pcm[pos * 2] * g;
                        r += pcm[pos * 2 + 1] * g;
                    }
                    interleaved[f * 2] += l * scale * deck.Gain;
                    interleaved[f * 2 + 1] += r * scale * deck.Gain;
                    if (++pos >= loop) pos = 0;
                }
                deck.Position = (deck.Position + frames) % loop;
            }
            _decks.RemoveAll(d => d.Target <= 0f && d.Gain <= 0f);
            for (int i = 0; i < frames * 2; i++) interleaved[i] = SoftClip(interleaved[i]);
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
