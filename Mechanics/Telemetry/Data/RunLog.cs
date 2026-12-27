using System;
using System.Globalization;
using System.Text;

namespace ECS_Base.Mechanics.Telemetry.Data
{
    /// <summary>
    /// One run's event log, written as JSON lines (<c>{"e":"wave_start","t":12.5,...}</c>). Events are rare (waves, hits,
    /// level-ups), and the builder reuses one buffer and formats numbers in place, so logging costs no per-frame garbage.
    /// Usage: <c>log.Event("wave_start", t).Int("wave", 3).End();</c> Nested maps: <c>.Obj("kills") ... .EndObj()</c>.
    /// Past <see cref="MaxChars"/> only forced events (the run's end) are kept, after one "truncated" marker.
    /// </summary>
    public sealed class RunLog
    {
        public const int DefaultMaxChars = 2_000_000;

        private readonly IRunLogSink _sink;
        private readonly StringBuilder _line = new StringBuilder(256);
        private readonly bool[] _needsComma = new bool[8];
        private int _depth;
        private bool _open, _dirty, _truncated, _force;
        private long _written;

        public readonly int MaxChars;
        public string Name => _sink.Name;
        public bool IsClosed { get; private set; }
        public int EventCount { get; private set; }

        public RunLog(IRunLogSink sink, int maxChars = DefaultMaxChars)
        {
            _sink = sink ?? NullSink.Instance;
            MaxChars = maxChars;
        }

        /// <summary>Starts an event line. <paramref name="force"/> writes it even past the size cap (use for the run's end).</summary>
        public RunLog Event(string type, float time, bool force = false)
        {
            if (_open) End();
            _line.Clear();
            _depth = 0;
            _needsComma[0] = false;
            _open = true;
            _force = force;
            _line.Append('{');
            Str("e", type);
            return Num("t", time);
        }

        public RunLog Str(string key, string value)
        {
            Key(key);
            if (value == null) { _line.Append("null"); return this; }
            _line.Append('"');
            Escape(value);
            _line.Append('"');
            return this;
        }

        public RunLog Int(string key, long value)
        {
            Key(key);
            Span<char> buffer = stackalloc char[24];
            if (value.TryFormat(buffer, out int written, default, CultureInfo.InvariantCulture)) _line.Append(buffer[..written]);
            return this;
        }

        /// <summary>A number with up to 3 decimals (NaN and infinities become 0: JSON has no spelling for them).</summary>
        public RunLog Num(string key, float value)
        {
            Key(key);
            if (float.IsNaN(value) || float.IsInfinity(value)) value = 0f;
            Span<char> buffer = stackalloc char[32];
            if (value.TryFormat(buffer, out int written, "0.###", CultureInfo.InvariantCulture)) _line.Append(buffer[..written]);
            return this;
        }

        public RunLog Bool(string key, bool value) { Key(key); _line.Append(value ? "true" : "false"); return this; }

        /// <summary>Opens a nested object; close it with <see cref="EndObj"/>.</summary>
        public RunLog Obj(string key)
        {
            Key(key);
            _line.Append('{');
            if (_depth < _needsComma.Length - 1) _depth++;
            _needsComma[_depth] = false;
            return this;
        }

        public RunLog EndObj()
        {
            _line.Append('}');
            if (_depth > 0) _depth--;
            return this;
        }

        /// <summary>Opens an array of strings; add items with <see cref="Item"/> and close with <see cref="EndArr"/>.</summary>
        public RunLog Arr(string key)
        {
            Key(key);
            _line.Append('[');
            if (_depth < _needsComma.Length - 1) _depth++;
            _needsComma[_depth] = false;
            return this;
        }

        public RunLog Item(string value)
        {
            if (_needsComma[_depth]) _line.Append(',');
            _needsComma[_depth] = true;
            _line.Append('"');
            Escape(value ?? "");
            _line.Append('"');
            return this;
        }

        public RunLog EndArr()
        {
            _line.Append(']');
            if (_depth > 0) _depth--;
            return this;
        }

        /// <summary>Finishes the event line and hands it to the sink (not flushed yet).</summary>
        public void End()
        {
            if (!_open) return;
            while (_depth > 0) EndObj();
            _line.Append('}');
            _open = false;
            if (IsClosed) return;
            if (_written + _line.Length > MaxChars && !_force)
            {
                if (_truncated) return;
                _truncated = true;
                _line.Clear();
                _line.Append("{\"e\":\"truncated\"}");
            }
            _sink.WriteLine(_line);
            _written += _line.Length + 1;
            EventCount++;
            _dirty = true;
        }

        /// <summary>Pushes written lines out (cheap when nothing was written since the last flush).</summary>
        public void Flush()
        {
            if (_open) End();
            if (!_dirty || IsClosed) return;
            _sink.Flush();
            _dirty = false;
        }

        public void Close()
        {
            if (IsClosed) return;
            Flush();
            _sink.Close();
            IsClosed = true;
        }

        private void Key(string key)
        {
            if (_needsComma[_depth]) _line.Append(',');
            _needsComma[_depth] = true;
            _line.Append('"');
            Escape(key);
            _line.Append("\":");
        }

        private void Escape(string value)
        {
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': _line.Append("\\\""); break;
                    case '\\': _line.Append("\\\\"); break;
                    case '\n': _line.Append("\\n"); break;
                    case '\r': _line.Append("\\r"); break;
                    case '\t': _line.Append("\\t"); break;
                    default:
                        if (c < ' ') { _line.Append("\\u"); _line.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)); }
                        else _line.Append(c);
                        break;
                }
            }
        }
    }
}
