using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ECS_Base.Mechanics.Telemetry.Data
{
    /// <summary>Where run logs go: one stream of JSON lines per run. Local only; nothing here ever touches the network.</summary>
    public interface IRunLogStore
    {
        /// <summary>Opens a new run file and returns its sink.</summary>
        IRunLogSink Open();
    }

    /// <summary>One run's output: whole lines go in, <see cref="Flush"/> pushes them out, <see cref="Close"/> ends the file.</summary>
    public interface IRunLogSink
    {
        string Name { get; }
        void WriteLine(StringBuilder line);
        void Flush();
        void Close();
    }

    /// <summary>
    /// Run logs on disk: <c>&lt;dir&gt;/&lt;yyyy-MM-dd&gt;-&lt;n&gt;.jsonl</c>, keeping the newest <see cref="Keep"/> files (older ones are deleted
    /// when a new run opens). IO problems never reach the game: a store that can't write just drops the run.
    /// </summary>
    public sealed class FileRunLogStore : IRunLogStore
    {
        public readonly string Directory;
        public readonly int Keep;
        private readonly Func<DateTime> _clock;

        public FileRunLogStore(string directory, int keep = 200, Func<DateTime> clock = null)
        {
            Directory = directory;
            Keep = Math.Max(1, keep);
            _clock = clock ?? (() => DateTime.Now);
        }

        public IRunLogSink Open()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                Rotate();
                string date = _clock().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                // Next number after the highest of the day (numbers are never reused after rotation deletes old files).
                int n = 1;
                foreach (var file in System.IO.Directory.GetFiles(Directory, date + "-*.jsonl"))
                {
                    string stem = Path.GetFileNameWithoutExtension(file);
                    if (int.TryParse(stem.AsSpan(date.Length + 1), out int used) && used >= n) n = used + 1;
                }
                string path;
                do { path = Path.Combine(Directory, $"{date}-{n}.jsonl"); n++; } while (File.Exists(path));
                var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false), 8192);
                return new FileSink(Path.GetFileName(path), writer);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Console.WriteLine($"[telemetry] run log disabled: {ex.Message}");
                return NullSink.Instance;
            }
        }

        /// <summary>Deletes the oldest run files so that, with the one about to open, at most <see cref="Keep"/> remain.</summary>
        internal void Rotate()
        {
            var files = new DirectoryInfo(Directory).GetFiles("*.jsonl").OrderBy(f => f.LastWriteTimeUtc).ThenBy(f => f.Name).ToList();
            for (int i = 0; i <= files.Count - Keep; i++)
            {
                try { files[i].Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private sealed class FileSink : IRunLogSink
        {
            private StreamWriter _writer;
            public string Name { get; }
            public FileSink(string name, StreamWriter writer) { Name = name; _writer = writer; }

            public void WriteLine(StringBuilder line)
            {
                if (_writer == null) return;
                try
                {
                    foreach (var chunk in line.GetChunks()) _writer.Write(chunk.Span);
                    _writer.Write('\n');
                }
                catch (IOException) { Close(); }
            }

            public void Flush() { try { _writer?.Flush(); } catch (IOException) { Close(); } }

            public void Close()
            {
                try { _writer?.Dispose(); } catch (IOException) { }
                _writer = null;
            }
        }
    }

    /// <summary>Keeps runs in memory (tests, and the default before a game opts into its save folder).</summary>
    public sealed class MemoryRunLogStore : IRunLogStore
    {
        private readonly object _gate = new object();
        public readonly List<MemoryRunLog> Runs = new List<MemoryRunLog>();
        public int Keep = 200;

        public IRunLogSink Open()
        {
            lock (_gate)
            {
                var run = new MemoryRunLog($"run-{Runs.Count + 1}");
                Runs.Add(run);
                while (Runs.Count > Keep) Runs.RemoveAt(0);
                return run;
            }
        }

        public MemoryRunLog Last { get { lock (_gate) return Runs.Count > 0 ? Runs[^1] : null; } }
    }

    public sealed class MemoryRunLog : IRunLogSink
    {
        public string Name { get; }
        public readonly List<string> Lines = new List<string>();
        public bool Closed { get; private set; }
        public MemoryRunLog(string name) { Name = name; }
        public void WriteLine(StringBuilder line) { if (!Closed) Lines.Add(line.ToString()); }
        public void Flush() { }
        public void Close() => Closed = true;
    }

    internal sealed class NullSink : IRunLogSink
    {
        public static readonly NullSink Instance = new NullSink();
        public string Name => "";
        public void WriteLine(StringBuilder line) { }
        public void Flush() { }
        public void Close() { }
    }
}
