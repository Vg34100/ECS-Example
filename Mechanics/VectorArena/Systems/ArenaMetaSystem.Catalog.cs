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
    /// <summary>Display names, descriptions, preview shapes and colors for meta upgrades, weapons and abilities.</summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>Weapons the Story unit printer can make, in printer order (bit i of UnlockedWeaponsMask). The first is free.</summary>
        internal static readonly ArenaLoadoutWeapon[] StoryPrinterWeapons = { ArenaLoadoutWeapon.SingleShot, ArenaLoadoutWeapon.SpreadShot, ArenaLoadoutWeapon.Piercer, ArenaLoadoutWeapon.MineLayer, ArenaLoadoutWeapon.RayGun };
        /// <summary>Abilities the Story unit printer can make, in printer order (bit i of UnlockedAbilitiesMask). The first is free.</summary>
        internal static readonly ArenaLoadoutAbility[] StoryPrinterAbilities = { ArenaLoadoutAbility.Bomb, ArenaLoadoutAbility.DashBurst, ArenaLoadoutAbility.Repulse, ArenaLoadoutAbility.Freeze, ArenaLoadoutAbility.Decoy };

        /// <summary>In Story, only printed weapons can be equipped. Arcade has everything.</summary>
        internal static bool IsStoryUnlocked(ArenaStoryComponent story, ArenaLoadoutWeapon weapon)
        {
            int index = Array.IndexOf(StoryPrinterWeapons, weapon);
            return index == 0 || (index > 0 && (story.UnlockedWeaponsMask & (1 << index)) != 0);
        }

        internal static bool IsStoryUnlocked(ArenaStoryComponent story, ArenaLoadoutAbility ability)
        {
            int index = Array.IndexOf(StoryPrinterAbilities, ability);
            return index == 0 || (index > 0 && (story.UnlockedAbilitiesMask & (1 << index)) != 0);
        }

        private static bool TryGetStory(World world, out ArenaStoryComponent story)
        {
            foreach (var entity in world.Query<ArenaStoryComponent>()) { story = world.GetComponent<ArenaStoryComponent>(entity); return true; }
            story = default;
            return false;
        }

        internal static int MetaModulePrice(int index) => 8 + index * 4;

        /// <summary>Shop (screen 5): unlocks a module if it is still locked and affordable.</summary>
        internal static bool TryBuyMetaModule(ref ArenaMetaProgressionComponent meta, int index)
        {
            int price = MetaModulePrice(index);
            if ((meta.UnlockedMetaMask & (1 << index)) != 0 || meta.Currency < price) return false;
            meta.Currency -= price; meta.UnlockedMetaMask |= 1 << index;
            return true;
        }

        /// <summary>Meta inventory (screen 4): equips/unequips an owned module.</summary>
        internal static bool ToggleMetaModule(ref ArenaMetaProgressionComponent meta, int index)
        {
            if ((meta.UnlockedMetaMask & (1 << index)) == 0) return false;
            meta.EquippedMetaMask ^= 1 << index;
            return true;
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

        /// <summary>Story firmware bay (screen 15): 0 = hull, 1 = primary, 2 = ability; 1 SP per rank, max rank 3.</summary>
        internal static bool TryBuyStoryFirmware(ref ArenaStoryComponent story, int selection)
        {
            if (selection == 0 && story.SkillPoints >= 1 && story.ShipHullLevel < 3) { story.SkillPoints--; story.ShipHullLevel++; return true; }
            if (selection == 1 && story.SkillPoints >= 1 && story.PrimaryFirmwareLevel < 3) { story.SkillPoints--; story.PrimaryFirmwareLevel++; return true; }
            if (selection == 2 && story.SkillPoints >= 1 && story.AbilityFirmwareLevel < 3) { story.SkillPoints--; story.AbilityFirmwareLevel++; return true; }
            return false;
        }

        private static string[] MetaNames(ArenaMetaProgressionComponent meta, bool stateful)
        {
            string[] names = { "FIRE CIRCUIT", "HULL PLATING", "BOMB CELL", "RAY CAPACITOR", "DASH CORE", "KINETIC DRIVE", "MAGNET LENS", "SCORE RELAY" };
            return stateful ? names.Select((name, index) => MetaLabel(meta, index, name)).ToArray() : names;
        }

        private static string[] MetaDescriptions() => new[]
        {
            "Faster primary weapon cadence.", "Increase maximum hull integrity.", "Improve bomb recharge and blast output.", "Shorten secondary weapon recovery.",
            "Shorten dash recovery time.", "Increase base movement speed.", "Increase XP pickup magnet range.", "Increase score earned from every run."
        };

        private static UIPreviewShape[] MetaShapes() => new[]
        { UIPreviewShape.Circle, UIPreviewShape.Octagon, UIPreviewShape.Hexagon, UIPreviewShape.Diamond, UIPreviewShape.Triangle, UIPreviewShape.Plus, UIPreviewShape.Pentagon, UIPreviewShape.RoundedSquare };

        private static Color[] MetaColors() => new[]
        { new Color(245, 239, 184), new Color(201, 128, 132), new Color(255, 163, 92), new Color(183, 219, 255), new Color(157, 226, 213), new Color(124, 228, 240), new Color(178, 121, 235), new Color(255, 215, 115) };

        private static string MetaLabel(ArenaMetaProgressionComponent meta, int index, string name)
        {
            bool unlocked = (meta.UnlockedMetaMask & (1 << index)) != 0;
            bool equipped = (meta.EquippedMetaMask & (1 << index)) != 0;
            return unlocked ? (equipped ? "[EQUIPPED] " + name : "[OWNED] " + name) : "[LOCKED] " + name;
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
