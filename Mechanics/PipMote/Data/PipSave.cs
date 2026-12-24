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
        /// <summary>The level's secret exit was used at least once.</summary>
        public bool SecretExit { get; set; }
    }

    /// <summary>
    /// PIP &amp; MOTE's save file (pipmote_save.json in %LOCALAPPDATA%\PipAndMote). Properties only, serialized with
    /// explicit options; new fields must have safe defaults so old saves still load.
    /// </summary>
    public sealed class PipSaveData
    {
        public int Version { get; set; } = CurrentVersion;
        public const int CurrentVersion = 3;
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
        /// <summary>Power-up picked at the Mossy Inn for the next level (a <see cref="PipPower"/> value, 0 = none).</summary>
        public int InnPower { get; set; }
        /// <summary>The seed bridge across the river (a shortcut) has been paid for.</summary>
        public bool SeedBridge { get; set; }
        /// <summary>Garden decorations bought for Wren's house (bit = <see cref="PipOverworld.Decor"/> index).</summary>
        public int Decor { get; set; }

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
            Migrate(data);
            return data;
        }

        /// <summary>
        /// Version 1 (round 1) had Thornback as level 1-7. Version 2 moved him to his own arena node; a v1 save that beat him
        /// keeps the boss cleared (and the ending seen) under the new id. Levels were rebuilt, so sunstone bits stay as found.
        /// </summary>
        public static void Migrate(PipSaveData data)
        {
            if (data.Version >= CurrentVersion) return;
            // v2 -> v3 (round 4): the map became a walkable field and levels grew a second half. Level ids are unchanged,
            // so records and the map spot carry over; new fields (seed bridge, decorations, inn power) default to none.
            // A save standing on a spot that no longer exists goes home.
            if (data.Version <= 1 && data.Levels.TryGetValue("1-7", out var old) && old.Cleared)
            {
                var boss = data.Record(PipMapData.Boss);
                boss.Cleared = true;
                boss.BestTime = old.BestTime;
                old.Sunstones = 0; // the old boss level had none
                if (data.MapNode == "1-7") data.MapNode = PipMapData.Boss;
            }
            if (!string.IsNullOrEmpty(data.MapNode) && PipOverworld.SpotIndex(data.MapNode) < 0) data.MapNode = PipMapData.Home;
            data.Version = CurrentVersion;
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
