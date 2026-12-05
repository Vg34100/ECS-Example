using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Codex.Data
{
    /// <summary>A page of a codex (e.g. "enemies"). The game supplies the title and look.</summary>
    public sealed class CodexCategory
    {
        public string Id { get; init; }
        public string Title { get; init; }
        public string Summary { get; init; } = string.Empty;
    }

    /// <summary>One codex entry: a stable id (the save key), the page it sits on and its display name.</summary>
    public sealed class CodexEntry
    {
        /// <summary>Stable save key. Never rename an id once shipped: discovery and counters are stored under it.</summary>
        public string Id { get; init; }
        public string Category { get; init; }
        public string Name { get; init; }
    }

    /// <summary>The codex contents: categories in page order and entries in display order. Game content builds one.</summary>
    public sealed class CodexBook
    {
        private readonly List<CodexCategory> _categories = new();
        private readonly List<CodexEntry> _entries = new();

        public IReadOnlyList<CodexCategory> Categories => _categories;
        public IReadOnlyList<CodexEntry> Entries => _entries;

        public CodexBook AddCategory(CodexCategory category) { _categories.Add(category); return this; }

        public CodexBook Add(CodexEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Id)) throw new ArgumentException("A codex entry needs an id.");
            if (_entries.Any(existing => existing.Id == entry.Id)) throw new ArgumentException($"Duplicate codex entry id '{entry.Id}'.");
            _entries.Add(entry);
            return this;
        }

        public IReadOnlyList<CodexEntry> InCategory(string categoryId) => _entries.Where(entry => entry.Category == categoryId).ToList();

        public CodexEntry Find(string id) => _entries.FirstOrDefault(entry => entry.Id == id);

        public int CategoryIndex(string categoryId) => _categories.FindIndex(category => category.Id == categoryId);
    }

    /// <summary>How much of a set of entries has been discovered.</summary>
    public readonly struct CodexCompletion
    {
        public readonly int Found, Total;
        public CodexCompletion(int found, int total) { Found = found; Total = total; }

        /// <summary>Whole percent, rounded down, so 100% only shows when every entry is found (an empty set counts as complete).</summary>
        public int Percent => Total <= 0 ? 100 : Math.Clamp(Found * 100 / Total, 0, 100);

        public bool IsComplete => Found >= Total;

        public static CodexCompletion Of(CodexLog log, IEnumerable<CodexEntry> entries)
        {
            int found = 0, total = 0;
            foreach (var entry in entries)
            {
                total++;
                if (log != null && log.IsDiscovered(entry.Id)) found++;
            }
            return new CodexCompletion(found, total);
        }
    }
}
