using System;
using System.Collections.Generic;
using System.Linq;

namespace ECS_Base.Mechanics.Codex.Data
{
    /// <summary>Counter names shared by the generic tracking system. Games may add their own.</summary>
    public static class CodexStats
    {
        /// <summary>Times the player destroyed the subject (self-destructs do not count).</summary>
        public const string Kills = "kills";
        /// <summary>Times the subject showed up near the player.</summary>
        public const string Encounters = "encounters";
        /// <summary>Fastest kill in seconds after the subject appeared (lower is better).</summary>
        public const string BestTime = "best-time";
        /// <summary>Times the player used it (shots fired, abilities triggered).</summary>
        public const string Uses = "uses";
        /// <summary>Times the player picked it (upgrades).</summary>
        public const string Picks = "picks";

        /// <summary>A counter for one variant (e.g. "kills.hard").</summary>
        public static string Variant(string stat, string variant) => string.IsNullOrEmpty(variant) ? stat : stat + "." + variant;
    }

    /// <summary>
    /// What the player has found and done: discovered entry ids, entries already looked at (for a NEW badge), and
    /// numeric counters per entry. Thread-safe (game systems and tests may touch it from different threads).
    /// </summary>
    public sealed class CodexLog
    {
        private readonly object _gate = new();
        private readonly HashSet<string> _discovered = new();
        private readonly HashSet<string> _viewed = new();
        private readonly Dictionary<string, Dictionary<string, double>> _stats = new();

        /// <summary>Something changed since the last <see cref="MarkClean"/> (i.e. it needs saving).</summary>
        public bool IsDirty { get; private set; }

        public void MarkClean() { lock (_gate) IsDirty = false; }
        public void MarkDirty() { lock (_gate) IsDirty = true; }

        public bool IsDiscovered(string id) { lock (_gate) return id != null && _discovered.Contains(id); }

        /// <summary>Marks an entry found. Returns true the first time.</summary>
        public bool Discover(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            lock (_gate)
            {
                if (!_discovered.Add(id)) return false;
                IsDirty = true;
                return true;
            }
        }

        /// <summary>Discovered and not yet looked at in the codex.</summary>
        public bool IsNew(string id) { lock (_gate) return id != null && _discovered.Contains(id) && !_viewed.Contains(id); }

        /// <summary>The player has looked at a discovered entry: its NEW badge goes away.</summary>
        public void MarkViewed(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (_gate)
            {
                if (!_discovered.Contains(id) || !_viewed.Add(id)) return;
                IsDirty = true;
            }
        }

        public double Get(string id, string stat)
        {
            lock (_gate) return id != null && _stats.TryGetValue(id, out var counters) && counters.TryGetValue(stat, out var value) ? value : 0d;
        }

        public bool Has(string id, string stat)
        {
            lock (_gate) return id != null && _stats.TryGetValue(id, out var counters) && counters.ContainsKey(stat);
        }

        public void Add(string id, string stat, double amount = 1d)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(stat) || amount == 0d) return;
            lock (_gate)
            {
                var counters = Counters(id);
                counters[stat] = (counters.TryGetValue(stat, out var value) ? value : 0d) + amount;
                IsDirty = true;
            }
        }

        /// <summary>Keeps the lowest value (e.g. fastest time). Returns true when it is a new record.</summary>
        public bool RecordLowest(string id, string stat, double value)
        {
            if (string.IsNullOrEmpty(id) || value <= 0d) return false;
            lock (_gate)
            {
                var counters = Counters(id);
                if (counters.TryGetValue(stat, out var best) && best > 0d && best <= value) return false;
                counters[stat] = value;
                IsDirty = true;
                return true;
            }
        }

        /// <summary>Raises a counter to at least <paramref name="value"/> (seeding from older saves).</summary>
        public void SetAtLeast(string id, string stat, double value)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (_gate)
            {
                var counters = Counters(id);
                if (counters.TryGetValue(stat, out var current) && current >= value) return;
                counters[stat] = value;
                IsDirty = true;
            }
        }

        public string[] DiscoveredIds() { lock (_gate) return _discovered.OrderBy(id => id, StringComparer.Ordinal).ToArray(); }
        public string[] ViewedIds() { lock (_gate) return _viewed.OrderBy(id => id, StringComparer.Ordinal).ToArray(); }

        /// <summary>A copy of every counter (id -> stat -> value).</summary>
        public Dictionary<string, Dictionary<string, double>> SnapshotStats()
        {
            lock (_gate)
                return _stats.ToDictionary(pair => pair.Key, pair => new Dictionary<string, double>(pair.Value));
        }

        /// <summary>Loads saved state (no dirty flag: it matches the file).</summary>
        internal void Restore(IEnumerable<string> discovered, IEnumerable<string> viewed, Dictionary<string, Dictionary<string, double>> stats)
        {
            lock (_gate)
            {
                foreach (var id in discovered ?? Enumerable.Empty<string>()) if (!string.IsNullOrEmpty(id)) _discovered.Add(id);
                foreach (var id in viewed ?? Enumerable.Empty<string>()) if (!string.IsNullOrEmpty(id)) _viewed.Add(id);
                if (stats != null)
                    foreach (var pair in stats)
                    {
                        if (string.IsNullOrEmpty(pair.Key) || pair.Value == null) continue;
                        var counters = Counters(pair.Key);
                        foreach (var stat in pair.Value)
                            if (!string.IsNullOrEmpty(stat.Key) && !double.IsNaN(stat.Value) && !double.IsInfinity(stat.Value)) counters[stat.Key] = stat.Value;
                    }
                IsDirty = false;
            }
        }

        private Dictionary<string, double> Counters(string id)
        {
            if (!_stats.TryGetValue(id, out var counters)) { counters = new Dictionary<string, double>(); _stats[id] = counters; }
            return counters;
        }
    }
}
