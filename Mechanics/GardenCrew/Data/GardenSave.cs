using System;
using System.Collections.Generic;
using System.Text.Json;
using ECS_Base.Mechanics.GardenCrew.Components;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.GardenCrew.Data
{
    /// <summary>
    /// The saved game, written at the end of each day (quitting mid-day loses that day). Properties, never fields, so the
    /// JSON format is explicit. <see cref="Version"/> gates migrations.
    /// </summary>
    public sealed class GardenProgress
    {
        public const int CurrentVersion = 1;
        public int Version { get; set; } = CurrentVersion;
        public bool Started { get; set; }
        public int Day { get; set; } = 1;
        /// <summary>Helpers waiting at the nest, per kind (index = <see cref="HelperKind"/>).</summary>
        public int[] Stored { get; set; } = new int[GardenKinds.Count];
        /// <summary>Helpers that start the day in the keeper's squad (taken from <see cref="Stored"/>).</summary>
        public int[] Squad { get; set; } = new int[GardenKinds.Count];
        /// <summary>Bit per <see cref="HelperKind"/> found so far.</summary>
        public int Unlocked { get; set; }
        /// <summary>Bit per treasure id brought home.</summary>
        public long Treasures { get; set; }
        /// <summary>Bit per <see cref="GardenFlag"/>.</summary>
        public long Flags { get; set; }
        public bool Complete { get; set; }
        public int DaysToComplete { get; set; }
        public int TotalBorn { get; set; }
        public int TotalLost { get; set; }
        /// <summary>Bit per <see cref="GardenArea"/> the keeper has walked into (the map shows the rest as unknown).</summary>
        public int Visited { get; set; } = 3; // camp and the lawn round it

        public bool Has(GardenFlag flag) => (Flags & (1L << (int)flag)) != 0;
        public void Set(GardenFlag flag) => Flags |= 1L << (int)flag;
        public bool HasTreasure(int id) => (Treasures & (1L << id)) != 0;
        public void AddTreasure(int id) => Treasures |= 1L << id;
        public bool IsUnlocked(HelperKind kind) => (Unlocked & (1 << (int)kind)) != 0;
        public void Unlock(HelperKind kind) => Unlocked |= 1 << (int)kind;
        public bool HasVisited(GardenArea area) => (Visited & (1 << (int)area)) != 0;
        public void Visit(GardenArea area) => Visited |= 1 << (int)area;

        public int DialPieces
        {
            get { int n = 0; foreach (var t in GardenTreasures.All) if (t.IsDialPiece && HasTreasure(t.Id)) n++; return n; }
        }

        public int TreasuresFound
        {
            get { int n = 0; foreach (var t in GardenTreasures.All) if (!t.IsDialPiece && HasTreasure(t.Id)) n++; return n; }
        }

        public int TotalHelpers(int kind) => (Stored != null && kind < Stored.Length ? Stored[kind] : 0) + (Squad != null && kind < Squad.Length ? Squad[kind] : 0);

        public GardenProgress Clone()
        {
            var c = (GardenProgress)MemberwiseClone();
            c.Stored = (int[])Stored.Clone();
            c.Squad = (int[])Squad.Clone();
            return c;
        }

        public void Normalize()
        {
            if (Stored == null || Stored.Length != GardenKinds.Count) Stored = Resize(Stored);
            if (Squad == null || Squad.Length != GardenKinds.Count) Squad = Resize(Squad);
            if (Day < 1) Day = 1;
        }

        private static int[] Resize(int[] old)
        {
            var a = new int[GardenKinds.Count];
            if (old != null) Array.Copy(old, a, Math.Min(old.Length, a.Length));
            return a;
        }
    }

    /// <summary>Volumes, key bindings and the tutorial flag (saved on change).</summary>
    public sealed class GardenSettings
    {
        public float MusicVolume { get; set; } = .7f;
        public float SfxVolume { get; set; } = .8f;
        public bool TutorialDone { get; set; }
        public bool Fullscreen { get; set; }
        /// <summary>Retro look strength (<see cref="GardenLookLevel"/>; files without it get the default).</summary>
        public int RetroLook { get; set; } = (int)GardenLook.Default;
        public Dictionary<string, string[]> Bindings { get; set; } = new Dictionary<string, string[]>();
    }

    /// <summary>Save files of GARDEN CREW. Tests keep the in-memory stores; the game calls <see cref="UseGameSave"/>.</summary>
    public static class GardenSaveStore
    {
        public const string ProgressFile = "garden_save.json";
        public const string SettingsFile = "garden_settings.json";
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true, IncludeFields = false };

        public static ITextSaveStore Progress { get; set; } = new MemoryTextSaveStore();
        public static ITextSaveStore Settings { get; set; } = new MemoryTextSaveStore();

        public static void UseGameSave()
        {
            if (Progress is FileTextSaveStore) return;
            Progress = new FileTextSaveStore(() => SaveLocation.File(ProgressFile));
            Settings = new FileTextSaveStore(() => SaveLocation.File(SettingsFile));
        }

        public static string Serialize(GardenProgress p) => JsonSerializer.Serialize(p, Options);
        public static string Serialize(GardenSettings s) => JsonSerializer.Serialize(s, Options);

        public static GardenProgress ParseProgress(string text)
        {
            var p = JsonSerializer.Deserialize<GardenProgress>(text, Options) ?? throw new FormatException("empty garden save");
            p.Normalize();
            return p;
        }

        public static GardenSettings ParseSettings(string text)
        {
            var s = JsonSerializer.Deserialize<GardenSettings>(text, Options) ?? throw new FormatException("empty garden settings");
            s.Bindings ??= new Dictionary<string, string[]>();
            return s;
        }

        /// <summary>The saved game, or null when there is none (no CONTINUE).</summary>
        public static GardenProgress LoadProgress() =>
            Progress.TryRead(ParseProgress, out var p) && p.Started ? p : null;

        public static GardenSettings LoadSettings() =>
            Settings.TryRead(ParseSettings, out var s) ? s : new GardenSettings();

        public static void SaveProgress(GardenProgress p) => Progress.Write(Serialize(p));
        public static void SaveSettings(GardenSettings s) => Settings.Write(Serialize(s));

        /// <summary>A fresh game: day 1, nothing found yet.</summary>
        public static GardenProgress NewGame() => new GardenProgress { Started = true, Day = 1 };
    }
}
