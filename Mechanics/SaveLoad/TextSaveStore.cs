using System;

namespace ECS_Base.Mechanics.SaveLoad
{
    /// <summary>Where one save file's text lives: a real file for the game, memory for tests (so tests never touch real saves).</summary>
    public interface ITextSaveStore
    {
        /// <summary>False when there is nothing saved yet or it cannot be parsed. <paramref name="parse"/> throws on bad data.</summary>
        bool TryRead<T>(Func<string, T> parse, out T value);
        void Write(string text);
    }

    /// <summary>Keeps the text in memory (tests, tools). Round trips still go through the real format.</summary>
    public sealed class MemoryTextSaveStore : ITextSaveStore
    {
        public string Text { get; set; }
        public int WriteCount { get; private set; }

        public bool TryRead<T>(Func<string, T> parse, out T value)
        {
            value = default;
            if (string.IsNullOrEmpty(Text)) return false;
            try { value = parse(Text); return value != null; }
            catch { value = default; return false; }
        }

        public void Write(string text) { Text = text; WriteCount++; }
    }

    /// <summary>A file written through <see cref="SafeSaveFile"/> (tmp + swap, .bak, damaged files set aside).</summary>
    public sealed class FileTextSaveStore : ITextSaveStore
    {
        private readonly Func<string> _path;
        /// <param name="path">Resolved on every call, so a save folder chosen later (autoplay sandbox) is honoured.</param>
        public FileTextSaveStore(Func<string> path) { _path = path; }

        public string Path => _path();

        public bool TryRead<T>(Func<string, T> parse, out T value) => SafeSaveFile.TryRead(_path(), parse, out value) && value != null;

        public void Write(string text)
        {
            try { SafeSaveFile.Write(_path(), text); }
            catch (Exception ex) { Console.WriteLine($"[save] {System.IO.Path.GetFileName(_path())} save failed: {ex.Message}"); }
        }
    }
}
