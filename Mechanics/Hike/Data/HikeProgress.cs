using System;
using System.Collections.Generic;
using System.Text.Json;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>
    /// Everything a Highpine save keeps. Plain class with properties, serialized as-is by System.Text.Json
    /// (version-tagged; unknown fields are ignored, missing ones keep these defaults).
    /// </summary>
    public sealed class HikeProgress
    {
        public const int CurrentVersion = 3;

        public int Version { get; set; } = CurrentVersion;
        public int Coins { get; set; }
        /// <summary><see cref="HikeGear"/> bits.</summary>
        public int Gear { get; set; }
        /// <summary>Extra stamina segments from sunseeds (start segments are in <see cref="HikeTuning.StartSegments"/>).</summary>
        public int Seeds { get; set; }
        /// <summary>Marker ids of picked-up coins, seeds and items (<see cref="HikeMarkerSpot.Id"/>).</summary>
        public HashSet<string> Collected { get; set; } = new HashSet<string>();
        /// <summary>Story/errand flags (see <see cref="HikeFlags"/>).</summary>
        public HashSet<string> Flags { get; set; } = new HashSet<string>();
        /// <summary>Broken cracked tiles as "x,y".</summary>
        public HashSet<string> Broken { get; set; } = new HashSet<string>();
        /// <summary>Campfires rested at (marker ids): travel targets on the map.</summary>
        public HashSet<string> Campfires { get; set; } = new HashSet<string>();
        /// <summary>The campfire you respawn at when loading.</summary>
        public string LastCampfire { get; set; } = string.Empty;
        public string Discovery { get; set; } = string.Empty;
        public int FishCaught { get; set; }
        public float BestRace { get; set; }
        public float PlayTime { get; set; }
        public int Critters { get; set; }
        /// <summary>Time of day when saved (0..1, 0 = not saved yet: start in the morning) and days passed.</summary>
        public float TimeOfDay { get; set; }
        public int Days { get; set; }
        /// <summary>Round 4: snacks in the satchel (eat one to refill stamina) and the hat Moss wears ("" = none).</summary>
        public int Snacks { get; set; }
        public string Hat { get; set; } = string.Empty;
        /// <summary>Round 4 journal: fish caught by fish id (count).</summary>
        public Dictionary<string, int> FishLog { get; set; } = new Dictionary<string, int>();
        /// <summary>Round 4 journal: critters knocked out by kind name (count).</summary>
        public Dictionary<string, int> CritterLog { get; set; } = new Dictionary<string, int>();

        public HikeGear Abilities => (HikeGear)Gear;
        public bool HasGear(HikeGear a) => (Gear & (int)a) == (int)a;
        public void GiveGear(HikeGear a) => Gear |= (int)a;
        public bool Has(string flag) => Flags.Contains(flag);
        public void Set(string flag) => Flags.Add(flag);
        public int Segments => HikeTuning.StartSegments + Seeds;
        /// <summary>Round 4: sunseeds on the island (4 rewards + 1 on the map); the tests check the map agrees.</summary>
        public const int MaxSeeds = 5;

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);
        public static HikeProgress FromJson(string json)
        {
            var p = JsonSerializer.Deserialize<HikeProgress>(json, Options) ?? throw new FormatException("empty save");
            p.Collected ??= new HashSet<string>();
            p.Flags ??= new HashSet<string>();
            p.Broken ??= new HashSet<string>();
            p.Campfires ??= new HashSet<string>();
            p.LastCampfire ??= string.Empty;
            p.Discovery ??= string.Empty;
            p.FishLog ??= new Dictionary<string, int>();
            p.Hat ??= string.Empty;
            p.CritterLog ??= new Dictionary<string, int>();
            if (p.Version < 2)
            {
                // Round 2 rebuilt the island: everything stored by map position points at the old map. Keep gear,
                // coins, seeds, errands and stats; forget pickups, broken walls, campfires and the explored map.
                p.Collected.Clear();
                p.Broken.Clear();
                p.Campfires.Clear();
                p.LastCampfire = string.Empty;
                p.Discovery = string.Empty;
                // Found sunseeds are on the map again; keep only the ones that were rewards.
                p.Seeds = (p.Has("bought:seed") ? 1 : 0) + (p.Has(HikeFlags.KiteDelivered) ? 1 : 0);
                p.Set(HikeFlags.MovedToNewIsland);
                p.Version = 2;
            }
            if (p.Version < 3)
            {
                // Round 4 cut the sunseeds to 5 (each one opens something): an older save keeps at most that many.
                p.Seeds = Math.Min(p.Seeds, MaxSeeds);
                p.Version = CurrentVersion;
            }
            return p;
        }
    }

    /// <summary>Errand and story flag names (one place, so content, systems and tests agree).</summary>
    public static class HikeFlags
    {
        public const string Started = "started";
        public const string Summit = "summit";
        public const string TutorialDone = "tutorial";
        public const string CompassBought = "compass";
        public const string LunchCarried = "lunch:carried", LunchDelivered = "lunch:done";
        public const string SpoolAsked = "spool:asked", SpoolCarried = "spool:carried", SpoolDelivered = "spool:done";
        public const string KiteAsked = "kite:asked", KiteCarried = "kite:carried", KiteDelivered = "kite:done";
        public const string RaceWon = "race:won";
        public const string FishingDone = "fish:done";
        public const string LetterCarried = "letter:carried", LetterDelivered = "letter:done", LetterThanked = "letter:thanked";
        public const string BellAsked = "bell:asked", BellCarried = "bell:carried", BellDelivered = "bell:done";
        public const string BeesAsked = "bees:asked", BeesDelivered = "bees:done";
        // Round 3 errands.
        public const string CairnsDone = "cairns:done", LookoutsDone = "lookouts:done", LensesDone = "lenses:done",
            FossilsDone = "fossils:done", LanternsDone = "lanterns:done";
        // Round 4.
        public const string MoonpetalsDone = "moonpetals:done";
        /// <summary>A round 1 save was moved onto the round 2 island (pickups and campfires reset).</summary>
        public const string MovedToNewIsland = "moved:2";
        public static string Met(int npc) => "met:" + npc;
    }

    /// <summary>Settings kept apart from the save (volumes, fullscreen, key bindings).</summary>
    public sealed class HikeSettings
    {
        public float Master { get; set; } = .8f;
        public float Music { get; set; } = .7f;
        public float Effects { get; set; } = .85f;
        public bool Fullscreen { get; set; }
        public Dictionary<string, string[]> Bindings { get; set; } = new Dictionary<string, string[]>();

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };
        public string ToJson() => JsonSerializer.Serialize(this, Options);
        public static HikeSettings FromJson(string json)
        {
            var s = JsonSerializer.Deserialize<HikeSettings>(json, Options) ?? throw new FormatException("empty settings");
            s.Bindings ??= new Dictionary<string, string[]>();
            s.Master = Math.Clamp(s.Master, 0f, 1f); s.Music = Math.Clamp(s.Music, 0f, 1f); s.Effects = Math.Clamp(s.Effects, 0f, 1f);
            return s;
        }
    }

    /// <summary>Where saves go. The game uses <see cref="HikeFileStore"/>; tests use <see cref="HikeMemoryStore"/>.</summary>
    public interface IHikeStore
    {
        bool HasSave { get; }
        HikeProgress LoadProgress();
        void SaveProgress(HikeProgress progress);
        void DeleteProgress();
        HikeSettings LoadSettings();
        void SaveSettings(HikeSettings settings);
    }

    /// <summary>%LOCALAPPDATA%\Highpine (via <see cref="SaveLocation"/>, sandboxed under autoplay), written with <see cref="SafeSaveFile"/>.</summary>
    public sealed class HikeFileStore : IHikeStore
    {
        public const string SaveFile = "highpine_save.json", SettingsFile = "highpine_settings.json";

        public bool HasSave => System.IO.File.Exists(SaveLocation.File(SaveFile)) || System.IO.File.Exists(SaveLocation.File(SaveFile) + ".bak");

        public HikeProgress LoadProgress() =>
            SafeSaveFile.TryRead(SaveLocation.File(SaveFile), HikeProgress.FromJson, out var p) ? p : null;

        public void SaveProgress(HikeProgress progress)
        {
            try { SafeSaveFile.Write(SaveLocation.File(SaveFile), progress.ToJson()); }
            catch (Exception ex) { Console.WriteLine($"[hike] save failed: {ex.Message}"); }
        }

        public void DeleteProgress()
        {
            try
            {
                var path = SaveLocation.File(SaveFile);
                if (System.IO.File.Exists(path)) System.IO.File.Move(path, path + ".old-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                if (System.IO.File.Exists(path + ".bak")) System.IO.File.Delete(path + ".bak");
            }
            catch (Exception ex) { Console.WriteLine($"[hike] could not clear the save: {ex.Message}"); }
        }

        public HikeSettings LoadSettings() =>
            SafeSaveFile.TryRead(SaveLocation.File(SettingsFile), HikeSettings.FromJson, out var s) ? s : new HikeSettings();

        public void SaveSettings(HikeSettings settings)
        {
            try { SafeSaveFile.Write(SaveLocation.File(SettingsFile), settings.ToJson()); }
            catch (Exception ex) { Console.WriteLine($"[hike] settings save failed: {ex.Message}"); }
        }
    }

    /// <summary>In-memory store for tests (never touches disk). Round-trips through JSON like the real one.</summary>
    public sealed class HikeMemoryStore : IHikeStore
    {
        private string _save, _settings;
        public int Saves { get; private set; }
        public bool HasSave => _save != null;
        public HikeProgress LoadProgress() => _save == null ? null : HikeProgress.FromJson(_save);
        public void SaveProgress(HikeProgress progress) { _save = progress.ToJson(); Saves++; }
        public void DeleteProgress() => _save = null;
        public HikeSettings LoadSettings() => _settings == null ? new HikeSettings() : HikeSettings.FromJson(_settings);
        public void SaveSettings(HikeSettings settings) => _settings = settings.ToJson();
    }
}
