using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Dialogue.Data
{
    /// <summary>How often a bark may be said.</summary>
    public enum BarkRepeat : byte
    {
        /// <summary>Every time it is asked for (still subject to the cooldown).</summary>
        Always,
        /// <summary>Once per <see cref="BarkQueue"/> (a level, a visit to a screen).</summary>
        OncePerRun,
        /// <summary>Once ever (the game stores the key through the callbacks).</summary>
        OncePerSave,
    }

    /// <summary>One short line a character says without stopping play.</summary>
    public sealed class Bark
    {
        public string Key = "";
        public string Speaker = "";
        public string Text = "";
        /// <summary>Higher interrupts lower; equal waits its turn.</summary>
        public int Priority;
        public BarkRepeat Repeat = BarkRepeat.OncePerRun;
        public Bark() { }
        public Bark(string key, string speaker, string text, int priority = 1, BarkRepeat repeat = BarkRepeat.OncePerRun)
        { Key = key; Speaker = speaker; Text = text; Priority = priority; Repeat = repeat; }
    }

    /// <summary>
    /// Non-blocking speech-bubble queue: one bark shows at a time for a time that grows with its length, letters appear
    /// over <see cref="RevealPerChar"/>, a quiet gap of <see cref="Cooldown"/> follows so the speaker does not chatter, a
    /// higher priority bark interrupts, lower ones wait in a short queue (older ones drop off). Once-keys per run and per
    /// save (the save callbacks belong to the game). Pure: tick it with <see cref="Update"/>; draw <see cref="Current"/>.
    /// </summary>
    public sealed class BarkQueue
    {
        public float Cooldown = 2.5f;
        public float BaseTime = 1.8f, PerChar = 0.045f, RevealPerChar = 0.025f;
        public int MaxPending = 2;

        private readonly Func<string, bool> _seenEver;
        private readonly Action<string> _markEver;
        private readonly HashSet<string> _seenRun = new HashSet<string>();
        private readonly List<Bark> _pending = new List<Bark>();
        private float _gap;

        public Bark Current { get; private set; }
        /// <summary>Seconds the current bark has been showing.</summary>
        public float Time { get; private set; }
        public float Duration => Current == null ? 0f : BaseTime + Current.Text.Length * PerChar;
        /// <summary>Letters of the current bark revealed so far.</summary>
        public int Revealed => Current == null ? 0 : Math.Min(Current.Text.Length, (int)(Time / Math.Max(0.001f, RevealPerChar)));
        /// <summary>0..1 fade for drawing (in over 0.12 s, out over the last 0.25 s).</summary>
        public float Alpha => Current == null ? 0f : Math.Clamp(Math.Min(Time / 0.12f, (Duration - Time) / 0.25f), 0f, 1f);
        public int SaidCount { get; private set; }

        public BarkQueue(Func<string, bool> seenEver = null, Action<string> markEver = null)
        {
            _seenEver = seenEver ?? (_ => false);
            _markEver = markEver ?? (_ => { });
        }

        /// <summary>True if <paramref name="bark"/> would still be said (its once-key is unused).</summary>
        public bool CanSay(Bark bark) => bark != null && bark.Repeat switch
        {
            BarkRepeat.OncePerRun => !_seenRun.Contains(bark.Key),
            BarkRepeat.OncePerSave => !_seenRun.Contains(bark.Key) && !_seenEver(bark.Key),
            _ => true,
        };

        /// <summary>Asks for a bark. False when its once-key is used or it was dropped (lower priority than what is showing and the queue is full).</summary>
        public bool Say(Bark bark)
        {
            if (!CanSay(bark)) return false;
            if (Current != null && bark.Priority > Current.Priority) { Start(bark); return true; }
            if (Current == null && _gap <= 0f) { Start(bark); return true; }
            if (bark.Repeat == BarkRepeat.Always && Current != null && Current.Key == bark.Key) return false;
            foreach (var p in _pending) if (p.Key == bark.Key) return false;
            _pending.Add(bark);
            _pending.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            while (_pending.Count > MaxPending) _pending.RemoveAt(_pending.Count - 1);
            return true;
        }

        public void Update(float dt)
        {
            if (Current != null)
            {
                Time += dt;
                if (Time >= Duration) { Current = null; _gap = Cooldown; }
                return;
            }
            if (_gap > 0f) { _gap -= dt; if (_gap > 0f) return; }
            while (_pending.Count > 0)
            {
                var next = _pending[0];
                _pending.RemoveAt(0);
                if (CanSay(next)) { Start(next); return; }
            }
        }

        /// <summary>Stops the current bark and forgets the queue (screen change).</summary>
        public void Clear() { Current = null; _pending.Clear(); _gap = 0f; }

        private void Start(Bark bark)
        {
            Current = bark;
            Time = 0f;
            SaidCount++;
            if (bark.Repeat != BarkRepeat.Always) _seenRun.Add(bark.Key);
            if (bark.Repeat == BarkRepeat.OncePerSave) _markEver(bark.Key);
        }
    }
}
