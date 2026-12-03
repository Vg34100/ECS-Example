using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ECS_Base.Mechanics.Core;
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
    public class ArenaProgressionSystem
    {
        public void Update(World world, float deltaTime)
        {
            if (ArenaStorySystem.IsInStoryRun(world))
            {
                bool isStoryPaused = ArenaPauseSystem.IsPaused(world);
                foreach (var pauseEntity in world.Query<GameplayPauseComponent>()) world.AddComponent(pauseEntity, new GameplayPauseComponent(isStoryPaused));
                foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent, UIScreenComponent>())
                {
                    var experience = world.GetComponent<ArenaExperienceComponent>(player); experience.Choosing = false; world.AddComponent(player, experience);
                    var screen = world.GetComponent<UIScreenComponent>(player); screen.Visible = false; world.AddComponent(player, screen);
                }
                foreach (var menuEntity in world.Query<UISelectionMenuComponent, ArenaUpgradeMenuComponent>())
                {
                    var menu = world.GetComponent<UISelectionMenuComponent>(menuEntity); menu.Visible = false; world.AddComponent(menuEntity, menu);
                }
                return;
            }
            bool upgradeOpen = IsUpgradeOpen(world);
            bool isPaused = upgradeOpen || ArenaPauseSystem.IsPaused(world);
            foreach (var pauseEntity in world.Query<GameplayPauseComponent>())
                world.AddComponent(pauseEntity, new GameplayPauseComponent(isPaused));
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
            {
                var experience = world.GetComponent<ArenaExperienceComponent>(player);
                var screen = world.GetComponent<UIScreenComponent>(player);
                screen.Visible = experience.Choosing;
                world.AddComponent(player, screen);
                if (!experience.Choosing) continue;
                experience.InputLockout = Math.Max(0f, experience.InputLockout - deltaTime);
                foreach (var inputEntity in world.Query<InputComponent>())
                {
                    var input = world.GetComponent<InputComponent>(inputEntity);
                    input.Movement = Vector2.Zero;
                    world.AddComponent(inputEntity, input);
                }
                // Freeze every already-moving body before movement systems run this frame.
                foreach (var entity in world.Query<VelocityComponent>())
                {
                    var velocity = world.GetComponent<VelocityComponent>(entity);
                    velocity.Value = Vector2.Zero;
                    world.AddComponent(entity, velocity);
                }
                var cursor = world.GetComponent<UISelectionCursorComponent>(player);
                var command = world.GetComponent<UISelectionCommandComponent>(player);
                cursor.Count = 3;
                experience.SelectedIndex = cursor.Index;
                int choice = experience.InputLockout <= 0f && command.Confirm ? experience.SelectedIndex + 1 : 0;
                if (choice != 0)
                {
                    ApplyUpgrade(world, player, choice == 1 ? experience.First : choice == 2 ? experience.Second : experience.Third);
                    experience.Current -= experience.Required;
                    experience.Level++;
                    experience.Required = 6 + experience.Level * 3;
                    experience.Choosing = false;
                }
                // Persist the lockout countdown and selection cursor even before a choice is made.
                world.AddComponent(player, experience);
                cursor.Index = experience.SelectedIndex;
                world.AddComponent(player, cursor);
                var sharedExperience = world.TryGetComponent<ExperienceComponent>(player, out var existing) ? existing : new ExperienceComponent(experience.Required);
                sharedExperience.Current = experience.Current;
                sharedExperience.Required = experience.Required;
                sharedExperience.Level = experience.Level;
                world.AddComponent(player, sharedExperience);
            }
            foreach (var entity in world.Query<UITextComponent, ArenaUpgradeTextComponent>())
            {
                var text = world.GetComponent<UITextComponent>(entity);
                ArenaExperienceComponent experience = default;
                foreach (var experiencePlayer in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(experiencePlayer); break; }
                text.Text = string.Empty;
                world.AddComponent(entity, text);
            }
            foreach (var entity in world.Query<UISelectionMenuComponent, ArenaUpgradeMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(entity);
                ArenaExperienceComponent experience = default;
                foreach (var experiencePlayer in world.Query<PlayerComponent, ArenaExperienceComponent>()) { experience = world.GetComponent<ArenaExperienceComponent>(experiencePlayer); break; }
                menu.Visible = experience.Choosing;
                menu.Title = "LEVEL UP // CHOOSE A MODULE";
                Entity player = null;
                foreach (var candidate in world.Query<PlayerComponent, ArenaExperienceComponent>()) { player = candidate; break; }
                menu.Entries = new[] { UpgradeLabel(world, player, experience.First), UpgradeLabel(world, player, experience.Second), UpgradeLabel(world, player, experience.Third) };
                menu.Details = new[] { UpgradeDescription(experience.First) + "\nA / ENTER SELECT", UpgradeDescription(experience.Second) + "\nA / ENTER SELECT", UpgradeDescription(experience.Third) + "\nA / ENTER SELECT" };
                menu.EntryPreviewShapes = new[] { UpgradePreview(experience.First), UpgradePreview(experience.Second), UpgradePreview(experience.Third) };
                menu.EntryPreviewColors = new[] { UpgradeColor(experience.First), UpgradeColor(experience.Second), UpgradeColor(experience.Third) };
                menu.EntryCurrentRanks = new[] { UpgradeRank(world, player, experience.First), UpgradeRank(world, player, experience.Second), UpgradeRank(world, player, experience.Third) };
                menu.EntryMaxRanks = new[] { UpgradeMaxRank(experience.First), UpgradeMaxRank(experience.Second), UpgradeMaxRank(experience.Third) };
                menu.HorizontalLayout = true;
                menu.UseLargeCardLayout = true;
                menu.SelectedIndex = experience.SelectedIndex;
                menu.ShowControls = false;
                world.AddComponent(entity, menu);
            }
        }

        public static bool IsUpgradeOpen(World world)
        {
            foreach (var player in world.Query<PlayerComponent, ArenaExperienceComponent>())
                return world.GetComponent<ArenaExperienceComponent>(player).Choosing;
            return false;
        }

        private static readonly Random UpgradeRandom = new Random();

        /// <summary>
        /// Three distinct random upgrade offers from the upgrades the player can still rank up.
        /// Pads with ReinforcedHull (a heal) when fewer than three remain.
        /// </summary>
        internal static ArenaUpgradeKind[] AvailableUpgrades(World world, Entity player, Random random = null)
        {
            var available = new List<ArenaUpgradeKind>
            {
                ArenaUpgradeKind.RapidFire, ArenaUpgradeKind.PowerShot, ArenaUpgradeKind.SpreadShot,
                ArenaUpgradeKind.PiercingRounds, ArenaUpgradeKind.SwiftBolts, ArenaUpgradeKind.AbilityCapacitor,
                ArenaUpgradeKind.BlastRadius, ArenaUpgradeKind.DashDrive, ArenaUpgradeKind.ReinforcedHull
            };
            if (world.TryGetComponent<ArenaLoadoutComponent>(player, out var loadout) &&
                (loadout.Primary == ArenaLoadoutWeapon.RayGun || loadout.Secondary == ArenaLoadoutWeapon.RayGun))
                available.Add(ArenaUpgradeKind.RayCapacitor);
            if (world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null)
                available = available.Where(upgrade => (int)upgrade >= ranks.Ranks.Length || ranks.Ranks[(int)upgrade] < UpgradeMaxRank(upgrade)).ToList();
            random ??= UpgradeRandom;
            // Fisher-Yates shuffle, then take the first three distinct upgrades.
            for (int i = available.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (available[i], available[j]) = (available[j], available[i]);
            }
            var offers = available.Take(3).ToList();
            while (offers.Count < 3) offers.Add(ArenaUpgradeKind.ReinforcedHull);
            return offers.ToArray();
        }

        private static string Describe(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "RAPID FIRE  // faster primary shots",
            ArenaUpgradeKind.PowerShot => "POWER SHOT  // +1 primary damage",
            ArenaUpgradeKind.SpreadShot => "SPLIT SHOT  // add two side rounds",
            ArenaUpgradeKind.RayCapacitor => "RAY CAPACITOR  // ray recharges faster",
            ArenaUpgradeKind.PiercingRounds => "PIERCING ROUNDS  // shots pass through +1 target",
            ArenaUpgradeKind.SwiftBolts => "SWIFT BOLTS  // projectile speed +45",
            ArenaUpgradeKind.AbilityCapacitor => "ABILITY CAPACITOR  // ability recharges faster",
            ArenaUpgradeKind.BlastRadius => "BLAST RADIUS  // pulse and bomb area +20",
            ArenaUpgradeKind.DashDrive => "DASH DRIVE  // recharge faster and travel farther",
            _ => "REINFORCED HULL  // restore 2 health"
        };

        internal static string UpgradeName(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "RAPID FIRE",
            ArenaUpgradeKind.PowerShot => "POWER SHOT",
            ArenaUpgradeKind.SpreadShot => "SPLIT SHOT",
            ArenaUpgradeKind.RayCapacitor => "RAY CAPACITOR",
            ArenaUpgradeKind.PiercingRounds => "PIERCING ROUNDS",
            ArenaUpgradeKind.SwiftBolts => "SWIFT BOLTS",
            ArenaUpgradeKind.AbilityCapacitor => "ABILITY CAPACITOR",
            ArenaUpgradeKind.BlastRadius => "BLAST RADIUS",
            ArenaUpgradeKind.DashDrive => "DASH DRIVE",
            _ => "REINFORCED HULL"
        };

        internal static string UpgradeDescription(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => "Increase primary firing cadence.",
            ArenaUpgradeKind.PowerShot => "Increase primary projectile damage.",
            ArenaUpgradeKind.SpreadShot => "Add two extra side rounds per level.",
            ArenaUpgradeKind.PiercingRounds => "Each projectile pierces one additional enemy.",
            ArenaUpgradeKind.SwiftBolts => "Increase projectile travel speed by 45.",
            ArenaUpgradeKind.AbilityCapacitor => "Shorten the equipped ability's recharge.",
            ArenaUpgradeKind.RayCapacitor => "Shorten secondary ray recharge.",
            ArenaUpgradeKind.BlastRadius => "Increase bomb and pulse radius by 20.",
            ArenaUpgradeKind.DashDrive => "Shorten recharge and extend dash distance.",
            _ => "Restore two points of hull integrity."
        };

        internal static UIPreviewShape UpgradePreview(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => UIPreviewShape.Triangle,
            ArenaUpgradeKind.PowerShot => UIPreviewShape.Octagon,
            ArenaUpgradeKind.SpreadShot => UIPreviewShape.Diamond,
            ArenaUpgradeKind.PiercingRounds => UIPreviewShape.Hexagon,
            ArenaUpgradeKind.SwiftBolts => UIPreviewShape.Triangle,
            ArenaUpgradeKind.AbilityCapacitor => UIPreviewShape.Circle,
            ArenaUpgradeKind.RayCapacitor => UIPreviewShape.Diamond,
            ArenaUpgradeKind.BlastRadius => UIPreviewShape.Circle,
            ArenaUpgradeKind.DashDrive => UIPreviewShape.Plus,
            _ => UIPreviewShape.RoundedSquare
        };

        internal static Color UpgradeColor(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire => new Color(248, 221, 112),
            ArenaUpgradeKind.PowerShot => new Color(244, 126, 104),
            ArenaUpgradeKind.SpreadShot => new Color(157, 226, 213),
            ArenaUpgradeKind.PiercingRounds => new Color(135, 218, 255),
            ArenaUpgradeKind.SwiftBolts => new Color(255, 185, 95),
            ArenaUpgradeKind.AbilityCapacitor => new Color(178, 121, 235),
            ArenaUpgradeKind.RayCapacitor => new Color(247, 230, 183),
            ArenaUpgradeKind.BlastRadius => new Color(255, 142, 97),
            ArenaUpgradeKind.DashDrive => new Color(124, 228, 240),
            _ => new Color(192, 255, 203)
        };

        internal static int UpgradeMaxRank(ArenaUpgradeKind upgrade) => upgrade switch
        {
            ArenaUpgradeKind.RapidFire or ArenaUpgradeKind.PowerShot or ArenaUpgradeKind.ReinforcedHull => 4,
            ArenaUpgradeKind.SpreadShot or ArenaUpgradeKind.PiercingRounds or ArenaUpgradeKind.SwiftBolts or
                ArenaUpgradeKind.AbilityCapacitor or ArenaUpgradeKind.RayCapacitor or ArenaUpgradeKind.BlastRadius or ArenaUpgradeKind.DashDrive => 3,
            _ => 1
        };

        internal static string UpgradeLabel(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            int rank = 0;
            if (player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) && ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length)
                rank = ranks.Ranks[(int)upgrade];
            return $"{UpgradeName(upgrade)}  {rank}/{UpgradeMaxRank(upgrade)}";
        }

        private static int UpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            if (player != null && world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) &&
                ranks.Ranks != null && (int)upgrade < ranks.Ranks.Length)
                return ranks.Ranks[(int)upgrade];
            return 0;
        }

        internal static void ApplyUpgrade(World world, Entity player, ArenaUpgradeKind upgrade)
        {
            var ranks = world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var existingRanks) ? existingRanks : new ArenaUpgradeRanksComponent();
            if (ranks.Ranks == null || ranks.Ranks.Length != Enum.GetValues(typeof(ArenaUpgradeKind)).Length) ranks = new ArenaUpgradeRanksComponent();
            int index = (int)upgrade;
            if (ranks.Ranks[index] >= UpgradeMaxRank(upgrade)) return;
            ranks.Ranks[index]++;
            world.AddComponent(player, ranks);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel++; break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage += 1f; break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel++; break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel++; break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus += 45f; break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval = Math.Max(.35f, weapon.SecondaryInterval - .2f); break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval = Math.Max(3f, weapon.AbilityInterval - .8f); break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus += 20f; break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration = Math.Max(.22f, dash.CooldownDuration - .06f); dash.DistanceLevel++; world.AddComponent(player, dash); }
                    break;
                case ArenaUpgradeKind.ReinforcedHull:
                    if (world.TryGetComponent<StatsComponent>(player, out var stats)) { stats.Health = Math.Min(stats.MaxHealth, stats.Health + 2f); world.AddComponent(player, stats); }
                    break;
            }
                world.AddComponent(player, weapon);
        }

        internal static void ChangeUpgradeRank(World world, Entity player, ArenaUpgradeKind upgrade, int direction)
        {
            if (direction > 0) { ApplyUpgrade(world, player, upgrade); return; }
            if (!world.TryGetComponent<ArenaUpgradeRanksComponent>(player, out var ranks) || ranks.Ranks == null) return;
            int index = (int)upgrade;
            if (index >= ranks.Ranks.Length || ranks.Ranks[index] <= 0) return;
            ranks.Ranks[index]--;
            world.AddComponent(player, ranks);
            var weapon = world.GetComponent<ArenaWeaponComponent>(player);
            switch (upgrade)
            {
                case ArenaUpgradeKind.RapidFire: weapon.FireRateLevel = Math.Max(0, weapon.FireRateLevel - 1); break;
                case ArenaUpgradeKind.PowerShot: weapon.ProjectileDamage = Math.Max(0f, weapon.ProjectileDamage - 1f); break;
                case ArenaUpgradeKind.SpreadShot: weapon.SpreadLevel = Math.Max(0, weapon.SpreadLevel - 1); break;
                case ArenaUpgradeKind.PiercingRounds: weapon.PierceLevel = Math.Max(0, weapon.PierceLevel - 1); break;
                case ArenaUpgradeKind.SwiftBolts: weapon.ProjectileSpeedBonus = Math.Max(0f, weapon.ProjectileSpeedBonus - 45f); break;
                case ArenaUpgradeKind.RayCapacitor: weapon.SecondaryInterval += .2f; break;
                case ArenaUpgradeKind.AbilityCapacitor: weapon.AbilityInterval += .8f; break;
                case ArenaUpgradeKind.BlastRadius: weapon.AreaRadiusBonus = Math.Max(0f, weapon.AreaRadiusBonus - 20f); break;
                case ArenaUpgradeKind.DashDrive:
                    if (world.TryGetComponent<ArenaDashComponent>(player, out var dash)) { dash.CooldownDuration += .06f; dash.DistanceLevel = Math.Max(0, dash.DistanceLevel - 1); world.AddComponent(player, dash); }
                    break;
            }
            world.AddComponent(player, weapon);
        }
    }
}
