using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.SaveLoad;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    public class VectorStorySaveData
    {
        public int CheckpointMission { get; set; } = 0;
        public int HighestMission { get; set; } = 0;
        public bool StoryPilotComplete { get; set; } = false;
        public int TotalDataPods { get; set; } = 0;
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
        public List<string> UnlockedRoutes { get; set; } = new List<string> { "SIGNAL WAKE" };
        public Dictionary<int, int> BestScores { get; set; } = new Dictionary<int, int>();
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

        public static void LoadStory()
        {
            try
            {
                _currentStory = SafeSaveFile.TryRead(StoryPath, json => JsonSerializer.Deserialize<VectorStorySaveData>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }), out var loaded)
                    ? loaded : new VectorStorySaveData();
            }
            catch
            {
                _currentStory = new VectorStorySaveData();
            }
        }

        public static void SaveStory()
        {
            try
            {
                if (_currentStory == null) _currentStory = new VectorStorySaveData();
                Directory.CreateDirectory(AppDir);
                string json = JsonSerializer.Serialize(_currentStory, new JsonSerializerOptions { WriteIndented = true });
                SafeSaveFile.Write(StoryPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VectorSaveService] Failed saving story: {ex.Message}");
            }
        }
    }
}
