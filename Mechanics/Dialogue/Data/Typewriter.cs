using System;

namespace ECS_Base.Mechanics.Dialogue.Data
{
    /// <summary>
    /// Reveals a <see cref="RichText"/> a few characters at a time: characters per second, short pauses after commas and
    /// longer ones after sentence ends, {p} pauses, {slow} glyphs at half speed, and a "blip" every few letters for a voice
    /// sound. <see cref="Skip"/> shows everything at once. Pure data: the owner calls <see cref="Advance"/> each frame.
    /// </summary>
    public sealed class Typewriter
    {
        public float CharsPerSecond = 42f;
        public float CommaPause = 0.08f;
        public float StopPause = 0.22f;
        /// <summary>A blip on every Nth letter shown (spaces and erased letters do not count).</summary>
        public int BlipEvery = 2;

        private RichText _text = new RichText();
        private float _budget;
        private float _wait;
        private int _letters;

        public int Shown { get; private set; }
        public int Length => _text.Length;
        public bool Done => Shown >= _text.Length;
        public RichText Text => _text;

        public void Start(RichText text)
        {
            _text = text ?? new RichText();
            Shown = 0;
            _budget = 0f;
            _wait = 0f;
            _letters = 0;
        }

        public void Skip() { Shown = _text.Length; _wait = 0f; }

        /// <summary>Moves time on; returns true when a voice blip should sound this frame.</summary>
        public bool Advance(float dt)
        {
            if (Done || dt <= 0f) return false;
            bool blip = false;
            float time = dt;
            if (_wait > 0f)
            {
                float used = Math.Min(_wait, time);
                _wait -= used;
                time -= used;
                if (_wait > 0f) return false;
            }
            _budget += time * CharsPerSecond;
            while (!Done && _wait <= 0f)
            {
                var g = _text.Glyphs[Shown];
                float cost = (g.Effect & GlyphEffect.Slow) != 0 ? 2f : 1f;
                if (_budget < cost) break;
                _budget -= cost;
                Shown++;
                if (!g.IsSpace && (g.Effect & GlyphEffect.Erased) == 0 && char.IsLetterOrDigit(g.Char))
                {
                    if (_letters % Math.Max(1, BlipEvery) == 0) blip = true;
                    _letters++;
                }
                _wait = g.Pause + PunctuationPause(g.Char, Shown < _text.Length ? _text.Glyphs[Shown].Char : ' ');
                if (_wait > 0f) _budget = 0f;
            }
            return blip;
        }

        private float PunctuationPause(char c, char next)
        {
            if (next != ' ' && next != '\n') return 0f; // "3.5" or "..." mid-run: no pause until the run ends
            return c switch
            {
                ',' or ';' or ':' => CommaPause,
                '.' or '!' or '?' => StopPause,
                _ => 0f,
            };
        }
    }
}
