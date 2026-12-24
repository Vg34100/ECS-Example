using System;
using System.Collections.Generic;
using System.Text.Json;
using ECS_Base.Mechanics.Inventory.Data;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.SaveLoad.Data;

namespace ECS_Base.Mechanics.TopDown.Data
{
    /// <summary>One THORNVALE adventure (thornvale_save.json). A class with properties: serialized as-is by System.Text.Json.</summary>
    public sealed class TdSave
    {
        public int Version { get; set; } = CurrentVersion;
        /// <summary>2 = the open overworld (round 2): overworld tiles changed, so v1 overworld flags/spots are dropped.</summary>
        public const int CurrentVersion = 2;
        public int Hearts { get; set; } = TdTuning.StartHearts;
        public int HeartPieces { get; set; }
        /// <summary>Half hearts.</summary>
        public int Health { get; set; } = TdTuning.StartHearts * 2;
        public int Glints { get; set; }
        public int Seeds { get; set; }
        public int SeedsMax { get; set; } = TdTuning.SeedsMax;
        public bool HasSeeds { get; set; }
        public bool HasBoots { get; set; }
        public bool HasHook { get; set; }
        public int Wardstones { get; set; }
        /// <summary>Dungeon tools owned (round 3: "heft", "swap", "bind"), in the order found, and the one on the TOOL button.</summary>
        public List<string> Tools { get; set; } = new List<string>();
        public string EquippedTool { get; set; }
        public bool Finished { get; set; }
        public HashSet<string> Flags { get; set; } = new HashSet<string>();
        public Dictionary<string, int> SmallKeys { get; set; } = new Dictionary<string, int>();
        public HashSet<string> GreatKeys { get; set; } = new HashSet<string>();
        public HashSet<string> Visited { get; set; } = new HashSet<string>();
        /// <summary>Open maps' fog for the map screen, per area id (DiscoveryGrid strings).</summary>
        public Dictionary<string, string> Seen { get; set; } = new Dictionary<string, string>();
        /// <summary>Where Continue starts: area id + global tile.</summary>
        public string Area { get; set; } = TdWorld.StartArea;
        public int TileX { get; set; } = -1;
        public int TileY { get; set; } = -1;
        public bool TutorialDone { get; set; }
        public float PlaySeconds { get; set; }
        public int Deaths { get; set; }

        public int MaxHealth => Hearts * 2;

        /// <summary>Round 4: a pitch's throwaway adventure. Never written to disk (it must not replace the real save).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool Transient { get; set; }

        public FlagSet FlagView() => new FlagSet { Flags = Flags };
        public KeyRing Keys() => new KeyRing { Small = SmallKeys, Great = GreatKeys };

        public static TdSave NewGame() => new TdSave { Seeds = 0 };
    }

    /// <summary>Settings shared by all saves (thornvale_settings.json): volumes and key bindings.</summary>
    public sealed class TdSettings
    {
        public float Master { get; set; } = 0.8f;
        public float Music { get; set; } = 0.7f;
        public float Sfx { get; set; } = 0.9f;
        /// <summary>Fullscreen (borderless by default, see Game1.FullscreenStyle); F11 / Alt+Enter keep it in sync.</summary>
        public bool Fullscreen { get; set; }
        public Dictionary<string, string[]> Bindings { get; set; }

        public float SfxVolume => Math.Clamp(Master * Sfx, 0f, 1f);
        public float MusicVolume => Math.Clamp(Master * Music * 0.6f, 0f, 1f);
    }

    /// <summary>
    /// Save storage. Tests and fresh worlds use the in-memory store; the game calls <see cref="UseGameSave"/> once
    /// (files in SaveLocation.Root, which IGameIdentity points at %LOCALAPPDATA%\Thornvale and autoplay sandboxes).
    /// </summary>
    public static class TdSaveStore
    {
        public const string SaveFile = "thornvale_save.json", SettingsFile = "thornvale_settings.json";
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true };

        private static bool _useFiles;
        private static TdSave _memorySave;
        private static TdSettings _settings = new TdSettings();

        public static TdSettings Settings => _settings;

        public static void UseGameSave()
        {
            _useFiles = true;
            _settings = SafeSaveFile.TryRead(SaveLocation.File(SettingsFile), text => JsonSerializer.Deserialize<TdSettings>(text, Json), out var s) && s != null ? s : new TdSettings();
            TdControls.Bindings.LoadSaveData(_settings.Bindings);
        }

        /// <summary>Back to memory only (tests).</summary>
        public static void UseMemory()
        {
            _useFiles = false;
            _memorySave = null;
            _settings = new TdSettings();
        }

        public static bool HasSave() => Load() != null;

        public static TdSave Load()
        {
            if (!_useFiles) return _memorySave == null ? null : Clone(_memorySave);
            return SafeSaveFile.TryRead(SaveLocation.File(SaveFile), text => JsonSerializer.Deserialize<TdSave>(text, Json), out var save) ? Sanitize(save) : null;
        }

        public static void Save(TdSave save)
        {
            if (save == null || save.Transient) return;
            if (!_useFiles) { _memorySave = Clone(save); return; }
            try { SafeSaveFile.Write(SaveLocation.File(SaveFile), JsonSerializer.Serialize(save, Json)); }
            catch (Exception ex) { Console.WriteLine($"[thornvale] save failed: {ex.Message}"); }
        }

        public static void SaveSettings()
        {
            _settings.Bindings = TdControls.Bindings.ToSaveData();
            if (!_useFiles) return;
            try { SafeSaveFile.Write(SaveLocation.File(SettingsFile), JsonSerializer.Serialize(_settings, Json)); }
            catch (Exception ex) { Console.WriteLine($"[thornvale] settings save failed: {ex.Message}"); }
        }

        /// <summary>
        /// v1 -> v2: the overworld was re-laid out as one open map, so its tile-keyed flags (opened chests, blown walls,
        /// picked-up pieces) and the saved overworld spot no longer mean anything. Items, hearts, dungeon progress stay.
        /// </summary>
        public static void Migrate(TdSave save)
        {
            if (save.Version >= TdSave.CurrentVersion) return;
            string ow = ":" + TdWorld.Overworld + ":";
            save.Flags.RemoveWhere(f => f.Contains(ow));
            save.Visited.RemoveWhere(v => v.StartsWith(TdWorld.Overworld + ":"));
            if (save.Area == TdWorld.Overworld) { save.TileX = -1; save.TileY = -1; }
            save.Version = TdSave.CurrentVersion;
        }

        public static TdSave Clone(TdSave save) => Sanitize(JsonSerializer.Deserialize<TdSave>(JsonSerializer.Serialize(save, Json), Json));

        private static TdSave Sanitize(TdSave save)
        {
            if (save == null) return null;
            save.Flags ??= new HashSet<string>();
            save.SmallKeys ??= new Dictionary<string, int>();
            save.GreatKeys ??= new HashSet<string>();
            save.Visited ??= new HashSet<string>();
            save.Seen ??= new Dictionary<string, string>();
            save.Tools ??= new List<string>();
            if (save.EquippedTool != null && !save.Tools.Contains(save.EquippedTool)) save.EquippedTool = save.Tools.Count > 0 ? save.Tools[0] : null;
            save.Hearts = Math.Clamp(save.Hearts, 1, 20);
            save.Health = Math.Clamp(save.Health, 1, save.MaxHealth);
            if (string.IsNullOrEmpty(save.Area)) save.Area = TdWorld.StartArea;
            if (TdWorld.Areas.TryGetValue(save.Area, out var area) && area.Prototype) { save.Area = TdWorld.StartArea; save.TileX = -1; save.TileY = -1; } // gimmick labs are not saved places
            Migrate(save);
            return save;
        }
    }
}
