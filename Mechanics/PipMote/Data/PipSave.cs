using System;
using System.Collections.Generic;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.PipMote.Data
{
    /// <summary>Progress for one level.</summary>
    public sealed class PipLevelRecord
    {
        public bool Cleared { get; set; }
        /// <summary>Bits 0..2: sunstones found (kept across runs).</summary>
        public int Sunstones { get; set; }
        public float BestTime { get; set; }
    }

    /// <summary>
    /// PIP &amp; MOTE's save file (pipmote_save.json in %LOCALAPPDATA%\PipAndMote). Properties only, serialized with
    /// explicit options; new fields must have safe defaults so old saves still load.
    /// </summary>
    public sealed class PipSaveData
    {
        public int Version { get; set; } = 1;
        public bool Started { get; set; }
        public Dictionary<string, PipLevelRecord> Levels { get; set; } = new Dictionary<string, PipLevelRecord>();
        public int Seeds { get; set; }
        public int BadgesOwned { get; set; }
        public int BadgesEquipped { get; set; }
        public string MapNode { get; set; } = "";
        public bool TutorialDone { get; set; }
        public bool EndingSeen { get; set; }
        /// <summary>Story beats already shown (dialogue ids).</summary>
        public List<string> SeenDialogue { get; set; } = new List<string>();
        public float MusicVolume { get; set; } = 0.7f;
        public float SoundVolume { get; set; } = 0.8f;
        public bool Fullscreen { get; set; }
        public Dictionary<string, string[]> Bindings { get; set; } = new Dictionary<string, string[]>();

        public PipLevelRecord Record(string id)
        {
            if (!Levels.TryGetValue(id, out var r)) { r = new PipLevelRecord(); Levels[id] = r; }
            return r;
        }

        public bool IsCleared(string id) => Levels.TryGetValue(id, out var r) && r.Cleared;

        public int TotalSunstones()
        {
            int n = 0;
            foreach (var r in Levels.Values) for (int i = 0; i < 3; i++) if ((r.Sunstones & (1 << i)) != 0) n++;
            return n;
        }

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true, IncludeFields = false };

        public string ToJson() => JsonSerializer.Serialize(this, Options);

        public static PipSaveData FromJson(string text)
        {
            var data = JsonSerializer.Deserialize<PipSaveData>(text, Options) ?? new PipSaveData();
            data.Levels ??= new Dictionary<string, PipLevelRecord>();
            data.SeenDialogue ??= new List<string>();
            data.Bindings ??= new Dictionary<string, string[]>();
            data.MapNode ??= "";
            return data;
        }

        /// <summary>A new game keeps the player's settings (volumes, controls) but nothing else.</summary>
        public PipSaveData FreshGameKeepingSettings() => new PipSaveData
        {
            MusicVolume = MusicVolume,
            SoundVolume = SoundVolume,
            Fullscreen = Fullscreen,
            Bindings = new Dictionary<string, string[]>(Bindings),
            Started = true,
        };
    }

    /// <summary>Where the save goes. Tests use the in-memory store; the game switches to the real file at startup.</summary>
    public static class PipSaveStore
    {
        public const string FileName = "pipmote_save.json";
        public static ITextSaveStore Store { get; set; } = new MemoryTextSaveStore();

        public static void UseGameSave() => Store = new FileTextSaveStore(() => SaveLocation.File(FileName));

        public static PipSaveData Load()
        {
            try
            {
                if (Store.TryRead(PipSaveData.FromJson, out var data) && data != null) return data;
            }
            catch (Exception ex) { Console.WriteLine($"[pip] save unreadable: {ex.Message}"); }
            return new PipSaveData();
        }

        public static void Save(PipSaveData data) => Store.Write(data.ToJson());
    }
}
