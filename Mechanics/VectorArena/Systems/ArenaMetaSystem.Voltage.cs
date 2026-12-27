using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.Difficulty.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>Arcade economy screens: the VOLTAGE selector (loadout entry 10) and tier list (screen 22), and module ranks in the shop.</summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>VOLTAGE tier list (opened from the loadout selector). Check findings.md before taking a screen number.</summary>
        public const int VoltageScreen = 22;
        /// <summary>Arcade loadout entries: 0-2 slots, 3-7 modules, 8 shop, 9 launch, 10 = the VOLTAGE selector (centred above
        /// the launch button; the old HARD MODE toggle that was entry 10 is gone: Hard Mode is the second boss loop).</summary>
        internal const int LoadoutVoltageEntry = 10, LoadoutEntryCount = 12; // 11 = SHIP (ArenaMetaSystem.Ships)
        internal static int VoltageEntryCount => ArenaVoltage.MaxTier + 1;

        /// <summary>Loadout selector: LEFT/RIGHT (or a click on an arrow) steps through unlocked tiers; CONFIRM (or a click on the middle) opens the tier list.</summary>
        private static void UpdateLoadoutVoltage(ref ArenaMetaProgressionComponent meta, UISelectionCommandComponent command, bool confirm, Point? click)
        {
            int direction = command.Left ? -1 : command.Right ? 1 : 0;
            if (click.HasValue)
            {
                var stepper = LoadoutPartRect(UILoadoutPart.Stepper);
                direction = click.Value.X < stepper.X + UIMenuGeometry.StepperArrowWidth ? -1 : click.Value.X > stepper.Right - UIMenuGeometry.StepperArrowWidth ? 1 : 0;
                if (direction == 0) confirm = true;
                else confirm = false;
            }
            if (direction != 0) StepVoltage(direction);
            else if (confirm)
            {
                PushMenuScreen(ref meta, VoltageScreen);
                meta.MenuSelection = ArenaVoltageRun.SelectedTier();
            }
        }

        /// <summary>Moves the selected tier; a step into a locked tier is refused with a warning.</summary>
        internal static bool StepVoltage(int direction)
        {
            var record = ArenaArcadeProgress.Data.Voltage;
            int next = ArenaVoltage.Ladder.Step(record.SelectedTier, direction, VectorDemo.CapTier(record.UnlockedTier));
            if (!record.Select(next)) { VectorAudioService.PlayUiSound(UiSound.Locked); return false; }
            VectorAudioService.PlayUiSound(UiSound.Toggle, direction > 0 ? 1f : 0f);
            ArenaArcadeProgress.Persist();
            return true;
        }

        /// <summary>Tier list: CONFIRM on an unlocked tier picks it and goes back; a locked tier warns.</summary>
        private static void UpdateVoltageScreen(ref ArenaMetaProgressionComponent meta, bool confirm, int pointerSelection)
        {
            if (!confirm) return;
            if (meta.MenuSelection == 999 || pointerSelection == 999) { PopMenuScreen(ref meta); meta.MenuSelection = LoadoutVoltageEntry; return; }
            var record = ArenaArcadeProgress.Data.Voltage;
            int tier = Math.Clamp(meta.MenuSelection, 0, ArenaVoltage.MaxTier);
            if (!DifficultyLadder.IsUnlocked(VectorDemo.CapTier(record.UnlockedTier), tier)) { VectorAudioService.PlayUiSound(UiSound.Locked); return; }
            if (record.Select(tier)) ArenaArcadeProgress.Persist();
            PopMenuScreen(ref meta);
            meta.MenuSelection = LoadoutVoltageEntry;
        }

        /// <summary>Shop: unlock (rank 1) or rank up the selected module.</summary>
        private static void BuyModuleRank(ref ArenaMetaProgressionComponent meta, int index)
        {
            if (index < 0 || index >= ArenaMetaModules.Count) return;
            if (ArenaMetaModules.TryBuyNextRank(ref meta, ArenaArcadeProgress.Data.ModuleRanks, index))
            {
                VectorAudioService.PlayUiSound(UiSound.Purchase);
                Save(meta);
                ArenaArcadeProgress.Persist();
            }
            else VectorAudioService.PlayUiSound(UiSound.Error);
        }

        /// <summary>"SCORE x1.45  ·  CORE x1.45" for a tier.</summary>
        internal static string VoltageMultipliers(int tier) =>
            $"SCORE {ArenaVoltage.Multiplier(ArenaVoltage.Ladder.ScoreMultiplier(tier))}  ·  CORE {ArenaVoltage.Multiplier(ArenaVoltage.Ladder.RewardMultiplier(tier))}";

        /// <summary>Loadout entry 10: label, detail line and arrow states.</summary>
        private static void FillLoadoutVoltage(ref UISelectionMenuComponent menu)
        {
            var record = ArenaArcadeProgress.Data.Voltage;
            int tier = ArenaVoltageRun.SelectedTier();
            menu.Entries = menu.Entries.Concat(new[] { ArenaVoltage.TierName(tier) }).ToArray();
            menu.Details = menu.Details.Concat(new[] { tier == 0 ? "STANDARD ARCADE" : VoltageMultipliers(tier) }).ToArray();
            menu.Stepper = new UIStepperState
            {
                CanDecrease = tier > 0,
                CanIncrease = tier < record.UnlockedTier,
                NextLocked = tier == record.UnlockedTier && tier < ArenaVoltage.MaxTier,
            };
        }

        /// <summary>Screen 22: every tier, what it adds, locked/active state, multipliers and best score.</summary>
        private static void FillVoltageMenu(ref UISelectionMenuComponent menu)
        {
            var record = ArenaArcadeProgress.Data.Voltage;
            int selected = ArenaVoltageRun.SelectedTier();
            // BACK (999) or no row: describe the selected tier.
            int shown = menu.SelectedIndex >= 0 && menu.SelectedIndex <= ArenaVoltage.MaxTier ? menu.SelectedIndex : selected;
            menu.UseLadderLayout = true;
            menu.Title = ArenaVoltage.DisplayName;
            menu.Kicker = $"{record.UnlockedTier} / {ArenaVoltage.MaxTier} UNLOCKED  ·  BEAT THE WAVE {ArenaVoltage.UnlockWave} BOSS TO UNLOCK THE NEXT TIER";
            menu.Entries = Enumerable.Range(0, VoltageEntryCount).Select(t => t == 0 ? "STANDARD" : ArenaVoltage.Ladder.Tier(t).Name).ToArray();
            menu.Details = Enumerable.Range(0, VoltageEntryCount).Select(t => t == 0 ? "The Arcade as it is. No modifiers." : ArenaVoltage.Ladder.Tier(t).Text).ToArray();
            menu.EntryKickers = Enumerable.Range(0, VoltageEntryCount).Select(t => t.ToString()).ToArray();
            menu.EntryBadges = Enumerable.Range(0, VoltageEntryCount)
                .Select(t => !VectorDemo.AllowsTier(t) ? "FULL GAME" : !DifficultyLadder.IsUnlocked(record.UnlockedTier, t) ? "LOCKED" : t == selected ? "SELECTED" : t > 0 && t <= selected ? "ACTIVE" : string.Empty).ToArray();
            bool locked = !DifficultyLadder.IsUnlocked(record.UnlockedTier, shown);
            menu.SideTitle = ArenaVoltage.TierName(shown);
            int best = record.Best(shown);
            menu.SideDetails = (!VectorDemo.AllowsTier(shown) ? VectorDemo.ArcadeEndLine : locked ? $"LOCKED. Beat the wave {ArenaVoltage.UnlockWave} boss at {ArenaVoltage.TierName(shown - 1)}." : shown == 0 ? "No modifiers." : $"{shown} modifier{(shown == 1 ? "" : "s")} active.")
                + $"\n{VoltageMultipliers(shown)}" + (best > 0 ? $"\nBEST {best:N0}" : string.Empty);
            menu.Hints = new[] { UIKeyHints.Vertical("BROWSE"), UIKeyHints.Confirm("SELECT"), UIKeyHints.Back() };
        }

        /// <summary>Shop row text: the module's description and what its next rank gives.</summary>
        private static string ShopRankLine(in ArenaMetaProgressionComponent meta, int[] ranks, int index)
        {
            var module = ArenaMetaModules.All[index];
            int rank = ArenaMetaModules.IsOwned(meta, index) ? ArenaMetaModules.Rank(meta, ranks, index) : 0;
            if (rank >= ArenaMetaModules.MaxRankOf(index)) return module.Description + (module.MaxRank > 1 ? " MAX RANK." : string.Empty);
            return $"{module.Description} RANK {rank + 1}: {ArenaMetaModules.RankLine(index, rank + 1)}.";
        }

        /// <summary>Game-over line under GAME OVER: mode, tier and score multiplier (or that the sandbox records nothing).</summary>
        internal static string EndRunFootnote(Core.World world)
        {
            if (ArenaVoltageRun.IsUnranked(world)) return "SANDBOX  \u00B7  NO CORE OR RECORDS";
            int tier = ArenaVoltageRun.ActiveTier(world);
            // HARD MODE: the run reached the second boss loop (it changes the bosses, not the score).
            bool hard = ArenaHardMode.InHardLoop(world);
            string mode = hard ? "HARD MODE" : "ENDLESS ARCADE";
            if (tier > 0) return $"{mode}  \u00B7  {ArenaVoltage.TierName(tier)}  \u00B7  SCORE {ArenaVoltage.Multiplier(ArenaVoltage.Ladder.ScoreMultiplier(tier))}";
            return hard ? "ENDLESS ARCADE  \u00B7  HARD MODE" : "ENDLESS ARCADE  \u00B7  RESULTS";
        }
    }
}
