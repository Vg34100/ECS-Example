using System;
using System.Collections.Generic;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.Codex.Data
{
    /// <summary>
    /// The codex save format (explicit properties, never the live object). Version 1:
    /// { "Version": 1, "Discovered": [ids], "Viewed": [ids], "Stats": { id: { stat: number } } }.
    /// Unknown ids are kept (content may come back), missing lists load as empty.
    /// </summary>
    public sealed class CodexSaveData
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public List<string> Discovered { get; set; } = new();
        public List<string> Viewed { get; set; } = new();
        public Dictionary<string, Dictionary<string, double>> Stats { get; set; } = new();
    }

    public static class CodexSaveFormat
    {
        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

        public static string Serialize(CodexLog log)
        {
            var data = new CodexSaveData
            {
                Discovered = new List<string>(log.DiscoveredIds()),
                Viewed = new List<string>(log.ViewedIds()),
                Stats = log.SnapshotStats(),
            };
            return JsonSerializer.Serialize(data, Options);
        }

        /// <summary>Parses a save. Throws on unreadable JSON (SafeSaveFile then falls back to the backup).</summary>
        public static CodexLog Deserialize(string json)
        {
            var data = JsonSerializer.Deserialize<CodexSaveData>(json, Options) ?? throw new JsonException("empty codex save");
            if (data.Version > CodexSaveData.CurrentVersion)
                Console.WriteLine($"[codex] save version {data.Version} is newer than {CodexSaveData.CurrentVersion}; reading what is known");
            var log = new CodexLog();
            log.Restore(data.Discovered, data.Viewed, data.Stats);
            return log;
        }
    }

    /// <summary>Where a codex is loaded from and saved to.</summary>
    public interface ICodexStore
    {
        /// <summary>False when there is no save yet (a new player, or one from before the codex existed).</summary>
        bool TryLoad(out CodexLog log);
        void Save(CodexLog log);
    }

    /// <summary>In-memory store for tests and tools. Keeps the serialized text so round trips use the real format.</summary>
    public sealed class MemoryCodexStore : ICodexStore
    {
        public string Json { get; set; }
        public int SaveCount { get; private set; }

        public bool TryLoad(out CodexLog log)
        {
            log = null;
            if (string.IsNullOrEmpty(Json)) return false;
            try { log = CodexSaveFormat.Deserialize(Json); return true; }
            catch { log = null; return false; }
        }

        public void Save(CodexLog log) { Json = CodexSaveFormat.Serialize(log); SaveCount++; }
    }

    /// <summary>A JSON file written through <see cref="SafeSaveFile"/> (tmp + swap, .bak, corrupt files kept aside).</summary>
    public sealed class FileCodexStore : ICodexStore
    {
        private readonly Func<string> _path;
        /// <param name="path">Resolved on every call, so a save folder chosen later (autoplay sandbox) is honoured.</param>
        public FileCodexStore(Func<string> path) { _path = path; }

        public string Path => _path();

        public bool TryLoad(out CodexLog log) => SafeSaveFile.TryRead(_path(), CodexSaveFormat.Deserialize, out log) && log != null;

        public void Save(CodexLog log)
        {
            try { SafeSaveFile.Write(_path(), CodexSaveFormat.Serialize(log)); }
            catch (Exception ex) { Console.WriteLine($"[codex] save failed: {ex.Message}"); }
        }
    }
}
