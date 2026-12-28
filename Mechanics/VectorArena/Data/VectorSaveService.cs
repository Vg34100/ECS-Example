using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>One mission's record in vector_story.json.</summary>
    public class StoryMissionRecord
    {
        /// <summary>StoryMission.Id.</summary>
        public string Id { get; set; } = string.Empty;
        public bool Completed { get; set; }
        /// <summary>Fastest clear in seconds (0 = unknown, e.g. a clear migrated from an old save).</summary>
        public float BestTime { get; set; }
        /// <summary>SP bonuses already paid out (StoryProgress.Bonus*): replays only pay the ones missing.</summary>
        public int BonusMask { get; set; }
        /// <summary>Route chosen on the briefing (-1 = none).</summary>
        public int Route { get; set; } = -1;
        /// <summary>Version 3: the mission flown after this one on the route map (empty = not known yet).</summary>
        public string NextTaken { get; set; } = string.Empty;
    }

    /// <summary>
    /// vector_story.json. Version 2 (2026-12-04) adds <see cref="FurthestMission"/>, <see cref="Missions"/> and
    /// <see cref="CampaignComplete"/>; the older fields stay so old files load (StoryProgress.Migrate) and old builds still read new files.
    /// </summary>
    public class VectorStorySaveData
    {
        /// <summary>3 (2026-12-27): route map (<see cref="Discovered"/>, <see cref="SeenNear"/>, <see cref="UnlockedMissions"/>, StoryMissionRecord.NextTaken).</summary>
        public const int CurrentVersion = 3;
        public int Version { get; set; } = 0;
        /// <summary>Index of the furthest unlocked mission (missions 0..FurthestMission can be played).</summary>
        public int FurthestMission { get; set; } = 0;
        public bool CampaignComplete { get; set; } = false;
        public List<StoryMissionRecord> Missions { get; set; } = new List<StoryMissionRecord>();
        // ---- version 3: routes ----
        /// <summary>Secret route triggers earned (a mission cleared with its hidden objective met): their paths are open.</summary>
        public List<string> Discovered { get; set; } = new List<string>();
        /// <summary>Secret triggers the player has been near once: the route map draws their faint dotted path.</summary>
        public List<string> SeenNear { get; set; } = new List<string>();
        /// <summary>Missions opened by a reward or a tool (StoryRoutes.Unlock), whatever the route.</summary>
        public List<string> UnlockedMissions { get; set; } = new List<string>();
        /// <summary>The true ending has been seen (THE KEY cleared).</summary>
        public bool TrueEndingComplete { get; set; } = false;
        // ---- version 1 fields (kept for migration / older builds) ----
        public int CheckpointMission { get; set; } = 0;
        public int HighestMission { get; set; } = 0;
        public bool StoryPilotComplete { get; set; } = false;
        public int SkillPoints { get; set; } = 0;
        // Live story upgrades (ArenaStoryComponent). HasStoryUpgrades marks that they were saved.
        public bool HasStoryUpgrades { get; set; } = false;
        public int ShipHullLevel { get; set; } = 0;
        public int PrimaryFirmwareLevel { get; set; } = 0;
        public int AbilityFirmwareLevel { get; set; } = 0;
        public int UnlockedWeaponsMask { get; set; } = 0;
        public int UnlockedAbilitiesMask { get; set; } = 0;
        public int UnlockedAttachmentsMask { get; set; } = 0;
        public int EquippedAttachment { get; set; } = 0;
        public int HullRanks { get; set; } = 0;
        public int CapacitorRanks { get; set; } = 0;
        public int PhaseRanks { get; set; } = 0;
        public int KineticRanks { get; set; } = 0;
        public int MagnetRanks { get; set; } = 0;
        public int PrimaryWeapon { get; set; } = 0;
        public int SecondaryWeapon { get; set; } = 1;
        public int Ability { get; set; } = 0;
    }

    public static class VectorSaveService
    {
        private static string AppDir => SaveLocation.Root;

        private static string SettingsPath => Path.Combine(AppDir, "vector_settings.json");
        private static string StoryPath => Path.Combine(AppDir, "vector_story.json");

        private static VectorSettingsData _currentSettings;
        private static VectorStorySaveData _currentStory;

        public static VectorSettingsData Settings
        {
            get
            {
                if (_currentSettings == null) LoadSettings();
                return _currentSettings;
            }
        }

        public static VectorStorySaveData Story
        {
            get
            {
                if (_currentStory == null) LoadStory();
                return _currentStory;
            }
        }

        /// <summary>Settings JSON format (pure, no file access: tests use these).</summary>
        public static string SerializeSettings(VectorSettingsData settings) =>
            JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });

        public static VectorSettingsData DeserializeSettings(string json) =>
            JsonSerializer.Deserialize<VectorSettingsData>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        public static void LoadSettings()
        {
            try
            {
                _currentSettings = SafeSaveFile.TryRead(SettingsPath, DeserializeSettings, out var loaded) && loaded != null
                    ? loaded : new VectorSettingsData();
            }
            catch
            {
                _currentSettings = new VectorSettingsData();
            }

            // Sync with VectorAudioService
            VectorAudioService.MasterVolume = _currentSettings.MasterVolume;
            VectorAudioService.SfxVolume = _currentSettings.SfxVolume;
            VectorAudioService.MusicVolume = _currentSettings.MusicVolume;
            VectorAudioService.Muted = _currentSettings.Muted;
            VectorAudioService.ReactiveMusic = _currentSettings.ReactiveMusic;
            VectorControls.LoadFrom(_currentSettings);
        }

        public static void SaveSettings()
        {
            try
            {
                if (_currentSettings == null) _currentSettings = new VectorSettingsData();
                Directory.CreateDirectory(AppDir);
                VectorControls.SaveTo(_currentSettings);
                SafeSaveFile.Write(SettingsPath, SerializeSettings(_currentSettings));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VectorSaveService] Failed saving settings: {ex.Message}");
            }
        }

        /// <summary>Story JSON format (pure, no file access: tests use these).</summary>
        public static string SerializeStory(VectorStorySaveData story) =>
            JsonSerializer.Serialize(story, new JsonSerializerOptions { WriteIndented = true });

        public static VectorStorySaveData DeserializeStory(string json) =>
            JsonSerializer.Deserialize<VectorStorySaveData>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        public static void LoadStory()
        {
            try
            {
                _currentStory = SafeSaveFile.TryRead(StoryPath, DeserializeStory, out var loaded) && loaded != null
                    ? loaded : new VectorStorySaveData();
            }
            catch
            {
                _currentStory = new VectorStorySaveData();
            }
            _currentStory.Missions ??= new List<StoryMissionRecord>();
        }

        public static void SaveStory()
        {
            try
            {
                if (_currentStory == null) _currentStory = new VectorStorySaveData();
                Directory.CreateDirectory(AppDir);
                SafeSaveFile.Write(StoryPath, SerializeStory(_currentStory));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VectorSaveService] Failed saving story: {ex.Message}");
            }
        }
    }
}
