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
using ECS_Base.Mechanics.Economy.Systems;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Display names, descriptions, preview shapes and colors for meta upgrades, weapons and abilities.</summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Weapons the Story unit printer can make, in printer order (bit i of UnlockedWeaponsMask). The first is free.</summary>
        /// <remarks>The index is the save bit: ONLY append. Acts II-III rewards: Ricochet, Pulse, Lance, Arc Gun (see StoryMission.RewardWeapons).</remarks>
        internal static readonly ArenaLoadoutWeapon[] StoryPrinterWeapons =
        {
            ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.SpreadShot, ArenaLoadoutWeapon.Piercer, ArenaLoadoutWeapon.MineLayer, ArenaLoadoutWeapon.RayGun,
            ArenaLoadoutWeapon.Ricochet, ArenaLoadoutWeapon.Pulse, ArenaLoadoutWeapon.Lance, ArenaLoadoutWeapon.ArcGun,
        };
        /// <summary>Abilities the Story unit printer can make, in printer order (bit i of UnlockedAbilitiesMask). The first is free.</summary>
        /// <remarks>The index is the save bit: ONLY append. Acts II-III rewards: Blink, Overdrive, Time Slow, Drone.</remarks>
        internal static readonly ArenaLoadoutAbility[] StoryPrinterAbilities =
        {
            ArenaLoadoutAbility.Bomb, ArenaLoadoutAbility.DashBurst, ArenaLoadoutAbility.Repulse, ArenaLoadoutAbility.Freeze, ArenaLoadoutAbility.Decoy,
            ArenaLoadoutAbility.Blink, ArenaLoadoutAbility.Overdrive, ArenaLoadoutAbility.TimeSlow, ArenaLoadoutAbility.Drone,
        };

        /// <summary>In Story, only printed weapons can be equipped. Arcade has everything.</summary>
        internal static bool IsStoryUnlocked(ArenaStoryComponent story, ArenaLoadoutWeapon weapon)
        {
            int index = Array.IndexOf(StoryPrinterWeapons, weapon);
            return index == 0 || (index > 0 && ModifierFlags.Has(story.UnlockedWeaponsMask, index));
        }

        internal static bool IsStoryUnlocked(ArenaStoryComponent story, ArenaLoadoutAbility ability)
        {
            int index = Array.IndexOf(StoryPrinterAbilities, ability);
            return index == 0 || (index > 0 && ModifierFlags.Has(story.UnlockedAbilitiesMask, index));
        }

        /// <summary>
        /// The kit a Story mission really launches with: the equipped weapons and ability where they are printed in Story, else
        /// a printed stand-in (Arcade-only gear like BURST SHOT, or something not printed yet). The primary falls back to the free
        /// SINGLE SHOT, the secondary to the first printed weapon that is not the primary (so a fallback never doubles one gun
        /// unless only one is printed), the ability to the free BOMB. The Story loadout screen shows exactly this kit and the
        /// mission spawn uses it (ArenaStorySystem.ConfigureMissionLoadout); Arcade's own picks in the meta save are untouched.
        /// </summary>
        internal static ArenaLoadoutComponent StoryEffectiveLoadout(ArenaStoryComponent story, in ArenaMetaProgressionComponent meta)
        {
            var primary = IsStoryUnlocked(story, meta.PrimaryWeapon) ? meta.PrimaryWeapon : StoryPrinterWeapons[0];
            var secondary = meta.SecondaryWeapon;
            if (!IsStoryUnlocked(story, secondary))
            {
                secondary = StoryPrinterWeapons[0];
                foreach (var weapon in StoryPrinterWeapons)
                    if (weapon != primary && IsStoryUnlocked(story, weapon)) { secondary = weapon; break; }
            }
            var ability = IsStoryUnlocked(story, meta.Ability) ? meta.Ability : StoryPrinterAbilities[0];
            return new ArenaLoadoutComponent(primary, secondary, ability);
        }

        private static bool TryGetStory(World world, out ArenaStoryComponent story)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>()) { story = world.GetComponent<ArenaStoryComponent>(entity); return true; }
            story = default;
            return false;
        }

        /// <summary>Arcade end-of-run CORE reward: 2 + wave + kills/8 + peak style/10.</summary>
        internal static int CalculateRunReward(World world)
        {
            int reward = 2;
            foreach (var run in world.Query<ArenaRunComponent>())
            {
                reward += world.GetComponent<ArenaRunComponent>(run).Wave + world.GetComponent<ArenaRunComponent>(run).Kills / 8;
                if (world.TryGetComponent<ArenaStyleChainComponent>(run, out var chain)) reward += chain.Peak / 10;
            }
            return reward;
        }

        private const int StoryFirmwareMaxRank = StoryFirmware.MaxRank;
        /// <summary>SP cost of one firmware rank or one printer unlock (weapon, ability or attachment).</summary>
        private const int StorySkillPointPrice = StoryFirmware.PricePerRank;

        /// <summary>Story firmware bay (screen 15): 0 = hull, 1 = primary, 2 = ability; 1 SP per rank, max rank 3.</summary>
        internal static bool TryBuyStoryFirmware(ref ArenaStoryComponent story, int selection)
        {
            return selection switch
            {
                0 => CurrencyWallet.TryBuyRank(ref story.SkillPoints, ref story.ShipHullLevel, StoryFirmwareMaxRank, StorySkillPointPrice),
                1 => CurrencyWallet.TryBuyRank(ref story.SkillPoints, ref story.PrimaryFirmwareLevel, StoryFirmwareMaxRank, StorySkillPointPrice),
                2 => CurrencyWallet.TryBuyRank(ref story.SkillPoints, ref story.AbilityFirmwareLevel, StoryFirmwareMaxRank, StorySkillPointPrice),
                _ => false
            };
        }

        private static string[] MetaNames() => ArenaMetaModules.All.Select(module => module.Name).ToArray();

        /// <summary>Status badges (EQUIPPED / OWNED / LOCKED), drawn as pills beside the names.</summary>
        private static string[] MetaBadges(ArenaMetaProgressionComponent meta) =>
            Enumerable.Range(0, ArenaMetaModules.Count).Select(index => MetaBadge(meta, index)).ToArray();

        private static string[] MetaDescriptions() => ArenaMetaModules.All.Select(module => module.Description).ToArray();

        private static UIPreviewShape[] MetaShapes() => ArenaMetaModules.All.Select(module => module.Shape).ToArray();

        private static Color[] MetaColors() => ArenaMetaModules.All.Select(module => module.Color).ToArray();

        private static string MetaBadge(ArenaMetaProgressionComponent meta, int index)
        {
            bool unlocked = ArenaMetaModules.IsOwned(meta, index);
            bool equipped = ArenaMetaModules.IsEquipped(meta, index);
            return unlocked ? (equipped ? "EQUIPPED" : "OWNED") : "LOCKED";
        }

        private static UIPreviewShape WeaponPreview(ArenaLoadoutWeapon weapon) => weapon switch
        {
            ArenaLoadoutWeapon.SingleShot or ArenaLoadoutWeapon.SpreadShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.RayGun => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Piercer => UIPreviewShape.Triangle,
            ArenaLoadoutWeapon.MineLayer => UIPreviewShape.Octagon,
            ArenaLoadoutWeapon.Lance => UIPreviewShape.Diamond,
            ArenaLoadoutWeapon.Boomerang => UIPreviewShape.Pentagon,
            ArenaLoadoutWeapon.OrbitShot => UIPreviewShape.Circle,
            ArenaLoadoutWeapon.BurstShot => UIPreviewShape.TripleDot,
            ArenaLoadoutWeapon.Splitter => UIPreviewShape.Bullseye,
            _ => UIPreviewShape.Octagon
        };

        private static UIPreviewShape AbilityPreview(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => UIPreviewShape.Octagon,
            ArenaLoadoutAbility.Freeze or ArenaLoadoutAbility.Shield or ArenaLoadoutAbility.TimeSlow => UIPreviewShape.Hexagon,
            ArenaLoadoutAbility.BlackHole => UIPreviewShape.Circle,
            ArenaLoadoutAbility.Blink or ArenaLoadoutAbility.PhaseDash => UIPreviewShape.Diamond,
            ArenaLoadoutAbility.Drone => UIPreviewShape.Pentagon,
            ArenaLoadoutAbility.Decoy => UIPreviewShape.RoundedSquare,
            ArenaLoadoutAbility.Repulse => UIPreviewShape.Circle,
            _ => UIPreviewShape.Triangle
        };

        private static Color AbilityColor(ArenaLoadoutAbility ability) => ability switch
        {
            ArenaLoadoutAbility.Bomb => new Color(255, 142, 97),
            ArenaLoadoutAbility.Freeze => new Color(135, 218, 255),
            ArenaLoadoutAbility.Shield => new Color(113, 169, 255),
            ArenaLoadoutAbility.BlackHole => new Color(178, 121, 235),
            ArenaLoadoutAbility.DashBurst => new Color(255, 173, 83),
            ArenaLoadoutAbility.PhaseDash => new Color(126, 229, 246),
            ArenaLoadoutAbility.Blink => new Color(213, 169, 255),
            ArenaLoadoutAbility.Overdrive => new Color(255, 211, 112),
            ArenaLoadoutAbility.Repulse => new Color(255, 150, 118),
            ArenaLoadoutAbility.Decoy => new Color(194, 142, 239),
            ArenaLoadoutAbility.TimeSlow => new Color(106, 193, 246),
            ArenaLoadoutAbility.Drone => new Color(135, 218, 255),
            ArenaLoadoutAbility.MissileBarrage => new Color(255, 150, 105),
            _ => new Color(247, 230, 183)
        };
    }
}
