using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.SaveLoad;
using ECS_Base.Mechanics.Input.Components;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Rendering.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.Stats.Systems;
using ECS_Base.Mechanics.PlayerController.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Camera.Components;
using ECS_Base.Mechanics.Collision.Components;
using ECS_Base.Mechanics.Combat.Components;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;
using ECS_Base.Mechanics.VectorArena.Bosses;
using ECS_Base.Mechanics.VectorArena.Story;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.AI.Components;
using ECS_Base.Mechanics.Progression.Components;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Settings application, applying meta upgrades to the player, and meta save/load.</summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Pushes display settings into the world: CRT filter strengths (Presentation.fx) and UI scale.</summary>
        private static void ApplySettings(World world, ArenaMetaProgressionComponent meta)
        {
            var settings = VectorSaveService.Settings;
            foreach (var entity in world.Query<PresentationFilterComponent>())
            {
                var filter = world.GetComponent<PresentationFilterComponent>(entity);
                if (!meta.FiltersEnabled) { filter.VignetteStrength = 0f; filter.ChromaticOffset = 0f; filter.Curvature = 0f; }
                else
                {
                    filter.VignetteStrength = Math.Clamp(settings.VignetteStrength, 0f, VignetteMax);
                    filter.ChromaticOffset = Math.Clamp(settings.ChromaticOffset, 0f, ChromaticMax);
                    filter.Curvature = Math.Clamp(settings.CrtCurvature, 0f, CurvatureMax);
                }
                world.AddComponent(entity, filter);
            }
            UIScaling.Scale = meta.UiScale;
            // SCREEN SHAKE: every shake in this world (impacts, boss attacks, Story) goes through the camera's scale.
            ECS_Base.Mechanics.Camera.Systems.CameraShakeSystem.SetScale(world, ArenaFeelSettings.ShakeScale(ArenaFeelSettings.Shake(settings)));
        }

        internal static void ApplyToPlayer(World world, ArenaMetaProgressionComponent meta)
        {
            // DAILY: the day's fixed ship and kit, no modules (the meta save itself is untouched).
            var ship = ArenaShipProgress.Selected;
            if (ArenaModes.Get(ArenaModeRun.PendingMode(world)).FixedLoadout)
            {
                var kit = ArenaModeRun.DailyKit(ArenaModeRun.PendingDay(world));
                meta = ArenaModeRun.EffectiveMeta(world, meta);
                meta.PrimaryWeapon = kit.Primary; meta.SecondaryWeapon = kit.Secondary; meta.Ability = kit.Ability;
                ship = kit.Ship;
            }
            foreach (var player in world.Query<PlayerComponent, ArenaWeaponComponent, StatsComponent>())
            {
                var weapon = world.GetComponent<ArenaWeaponComponent>(player);
                weapon.FireRateLevel = (int)ArenaMetaModules.Resolve(meta, ArenaMetaStats.FireRateLevel, meta.FireLevel);
                weapon.SpreadLevel = 0;
                weapon.ProjectileDamage = ArenaWeaponSystem.BaseProjectileDamage;
                weapon.AbilityInterval = Math.Max(3f, ArenaMetaModules.Resolve(meta, ArenaMetaStats.AbilityInterval, 8f) - meta.BombLevel * .55f);
                weapon.SecondaryInterval = ArenaMetaModules.Resolve(meta, ArenaMetaStats.SecondaryInterval, 1.2f);
                var stats = world.GetComponent<StatsComponent>(player);
                stats.MaxHealth = ArenaMetaModules.Resolve(meta, ArenaMetaStats.MaxHealth, 10f + meta.HullLevel * 2f);
                // VOLTAGE THIN HULL (Arcade only; never below one heart).
                float hullDelta = ArenaVoltage.Ladder.Resolve(ArenaVoltageRun.PendingTier(world), ArenaVoltageStats.PlayerMaxHealth, 0f);
                if (hullDelta != 0f) stats.MaxHealth = Math.Max(2f, stats.MaxHealth + hullDelta);
                stats.Health = stats.MaxHealth;
                world.AddComponent(player, weapon);
                world.AddComponent(player, stats);
                ArenaShips.Apply(world, player, ship); // the ship's rule (and its hull change) on top
                world.AddComponent(player, new ArenaLoadoutComponent(meta.PrimaryWeapon, meta.SecondaryWeapon, meta.Ability));
                world.AddComponent(player, new LoadoutSlotsComponent(meta.PrimaryWeapon.ToString(), meta.SecondaryWeapon.ToString(), meta.Ability.ToString()));
                if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = ArenaMetaModules.Resolve(meta, ArenaMetaStats.DashCooldown, .65f); world.AddComponent(player, dash); }
                if (world.TryGetComponent<TopDownMovementComponent>(player, out var movement)) { movement.MoveSpeed = ArenaMetaModules.Resolve(meta, ArenaMetaStats.MoveSpeed, 155f); world.AddComponent(player, movement); }
                ArenaMetaPerks.Apply(world, player, meta); // SECOND CHARGE, dash modules, QUICK START, REROLL, BANISH (DAILY: none)
                if (world.TryGetComponent<ArenaExperienceComponent>(player, out var experience))
                {
                    experience.Required = 6;
                    experience.Current = 0;
                    experience.Level = 0;
                    experience.Choosing = false;
                    world.AddComponent(player, experience);
                }
            }
        }


        /// <summary>The vector-arena-meta.json format: the whole component, fields included. Do not change its shape.</summary>
        internal static string ToSaveJson(ArenaMetaProgressionComponent meta) => JsonSerializer.Serialize(meta, SaveJsonOptions);

        internal static ArenaMetaProgressionComponent ParseSaveJson(string json) => JsonSerializer.Deserialize<ArenaMetaProgressionComponent>(json, SaveJsonOptions);

        private static readonly JsonSerializerOptions SaveJsonOptions = new JsonSerializerOptions { IncludeFields = true };

        /// <summary>Copies the persisted fields of a loaded save onto the live component (session fields stay as they are).</summary>
        internal static void RestoreSaved(ref ArenaMetaProgressionComponent meta, ArenaMetaProgressionComponent saved)
        {
            meta.Currency = saved.Currency; meta.FireLevel = saved.FireLevel; meta.HullLevel = saved.HullLevel; meta.BombLevel = saved.BombLevel;
            meta.PrimaryWeapon = saved.PrimaryWeapon; meta.SecondaryWeapon = saved.SecondaryWeapon; meta.Ability = saved.Ability; meta.UnlockedMetaMask = saved.UnlockedMetaMask == 0 ? 1 : saved.UnlockedMetaMask; meta.EquippedMetaMask = saved.EquippedMetaMask; meta.FiltersEnabled = saved.FiltersEnabled; meta.ReducedFlashing = saved.ReducedFlashing; meta.UiScale = saved.UiScale <= 0f ? 1f : saved.UiScale; meta.MenuHistory = saved.MenuHistory; meta.MenuHistoryCount = saved.MenuHistoryCount;
            meta.StoryCheckpoint = Math.Clamp(saved.StoryCheckpoint, 0, 4); meta.StoryHighestMission = Math.Clamp(saved.StoryHighestMission, 0, 5); meta.StoryPilotComplete = saved.StoryPilotComplete;
            meta.CampaignSkillPoints = saved.CampaignSkillPoints; meta.CampaignHullRanks = saved.CampaignHullRanks; meta.CampaignCapacitorRanks = saved.CampaignCapacitorRanks; meta.CampaignPhaseRanks = saved.CampaignPhaseRanks; meta.CampaignKineticRanks = saved.CampaignKineticRanks; meta.CampaignMagnetRanks = saved.CampaignMagnetRanks;
            meta.HardMode = saved.HardMode; // ignored (old toggle), carried through so the save round-trips unchanged
            meta.BestScore = Math.Max(0, saved.BestScore); // was saved but never restored: BEST reset every launch
            meta.CampaignPrimaryWeapon = saved.CampaignPrimaryWeapon; meta.CampaignSecondaryWeapon = saved.CampaignSecondaryWeapon; meta.CampaignAbility = saved.CampaignAbility;
        }

        private static void Load(ref ArenaMetaProgressionComponent meta)
        {
            try
            {
                VectorSaveService.LoadSettings();
                VectorAudioService.MasterVolume = VectorSaveService.Settings.MasterVolume;
                VectorAudioService.SfxVolume = VectorSaveService.Settings.SfxVolume;
                VectorAudioService.MusicVolume = VectorSaveService.Settings.MusicVolume;
                VectorAudioService.Muted = VectorSaveService.Settings.Muted;
                if (!SafeSaveFile.TryRead(SavePath, ParseSaveJson, out var saved))
                {
                    StoryProgress.Migrate(StoryProgress.Store.Data, StoryProgress.Campaign);
                    return;
                }
                RestoreSaved(ref meta, saved);
                // Old Story progress also lived in this file (StoryCheckpoint / StoryHighestMission / StoryPilotComplete):
                // fold it into vector_story.json once. The meta fields stay as they are (format pinned) but are no longer written.
                if (StoryProgress.Migrate(StoryProgress.Store.Data, StoryProgress.Campaign, saved.StoryCheckpoint, saved.StoryHighestMission, saved.StoryPilotComplete))
                    StoryProgress.Persist();
                if (VectorSaveService.Story != null)
                {
                    if (meta.CampaignSkillPoints == 0 && VectorSaveService.Story.SkillPoints > 0) meta.CampaignSkillPoints = VectorSaveService.Story.SkillPoints;
                    if (meta.CampaignHullRanks == 0 && VectorSaveService.Story.HullRanks > 0) meta.CampaignHullRanks = VectorSaveService.Story.HullRanks;
                }
            }
            catch { }
        }

        /// <summary>Explicit persistence boundary for campaign systems; they never own the save format.</summary>
        public static void SaveProgress(ArenaMetaProgressionComponent meta) => Save(meta);

        private static void Save(ArenaMetaProgressionComponent meta)
        {
            try
            {
                SafeSaveFile.Write(SavePath, ToSaveJson(meta));
                // Story SkillPoints are owned by ArenaStorySystem.PersistUpgrades; the legacy
                // meta.CampaignSkillPoints field is never set and used to zero them here.
                VectorSaveService.Story.HullRanks = meta.CampaignHullRanks;
                VectorSaveService.Story.CapacitorRanks = meta.CampaignCapacitorRanks;
                VectorSaveService.Story.PhaseRanks = meta.CampaignPhaseRanks;
                VectorSaveService.Story.KineticRanks = meta.CampaignKineticRanks;
                VectorSaveService.Story.MagnetRanks = meta.CampaignMagnetRanks;
                VectorSaveService.Story.PrimaryWeapon = (int)meta.CampaignPrimaryWeapon;
                VectorSaveService.Story.SecondaryWeapon = (int)meta.CampaignSecondaryWeapon;
                VectorSaveService.Story.Ability = (int)meta.CampaignAbility;
                // Story progress (missions, routes, best times) is owned by StoryProgress, not copied from the meta file.
                VectorSaveService.SaveStory();
                VectorSaveService.SaveSettings();
            }
            catch { }
        }
    }
}
