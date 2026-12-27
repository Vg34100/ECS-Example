using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Audio;
using ECS_Base.Mechanics.Audio.UiSounds;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.RunModes.Data;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;
using ECS_Base.Mechanics.VectorArena.Components;
using ECS_Base.Mechanics.VectorArena.Data;

namespace ECS_Base.Mechanics.VectorArena.Systems
{
    /// <summary>
    /// Arcade modes on the front end: the MODE row (loadout entry 13, a stepper left of VOLTAGE), the DAILY kit shown in the
    /// slots, the launch label, and the game-over title, best line and footnote per mode.
    /// </summary>
    public partial class ArenaMetaSystem
    {
        /// <summary>The MODE stepper on the Arcade loadout (not one of the menu's Entries; drawn as its side stepper).</summary>
        public const int LoadoutModeEntry = 13;

        /// <summary>LEFT/RIGHT or CONFIRM (or a click on an arrow / the middle) steps through the modes (locked ones show what unlocks them).</summary>
        private static void UpdateLoadoutMode(UISelectionCommandComponent command, bool confirm, Point? click)
        {
            int direction = command.Left ? -1 : command.Right || confirm ? 1 : 0;
            if (click.HasValue)
            {
                var stepper = LoadoutPartRect(UILoadoutPart.SideStepper);
                direction = click.Value.X < stepper.X + UIMenuGeometry.StepperArrowWidth ? -1 : 1;
            }
            if (direction == 0) return;
            ArenaModeRun.Select(ArenaModeRun.Step(ArenaModeRun.SelectedMode(), direction));
            VectorAudioService.PlayUiSound(UiSound.Toggle, direction > 0 ? 1f : 0f);
        }

        /// <summary>BEGIN on the Arcade loadout: refused (warning) while the selected mode is locked.</summary>
        private static bool TryBeginArcadeRun(World world, ref ArenaMetaProgressionComponent meta)
        {
            if (!ArenaModeRun.IsUnlocked(ArenaModeRun.SelectedMode())) { VectorAudioService.PlayUiSound(UiSound.Locked); return false; }
            ArenaModeRun.BeginRun(world);
            ApplyToPlayer(world, meta);
            meta.HomeOpen = false;
            return true;
        }

        /// <summary>Short status under the mode's name on the MODE row.</summary>
        internal static string ModeRowDetail(ArenaMode mode)
        {
            var data = ArenaArcadeProgress.Data;
            if (!ArenaModeRun.IsUnlocked(mode))
            {
                string hint = ArenaModes.Get(mode).UnlockHint;
                return string.IsNullOrEmpty(hint) ? "LOCKED" : $"LOCKED  ·  {hint}";
            }
            switch (mode)
            {
                case ArenaMode.Daily:
                {
                    int today = DateSeed.Today();
                    int best = data.Daily.Best(today);
                    if (data.Daily.HasRankedAttempt(today)) return "RANKED TRY READY";
                    return best > 0 ? $"TODAY'S BEST {best:N0}" : "PRACTICE ONLY TODAY";
                }
                case ArenaMode.Arcade:
                {
                    int best = data.Voltage.Best(ArenaVoltageRun.SelectedTier());
                    return best > 0 ? $"BEST {best:N0}" : "ENDLESS WAVES";
                }
                default:
                {
                    int best = data.ModeBest(mode);
                    string what = mode == ArenaMode.BossRush ? $"{ArenaModes.RushBosses} BOSSES BACK TO BACK" : $"{ArenaModes.Get(mode).TimeLimit / 60f:0}:00 ON THE CLOCK";
                    return best > 0 ? $"BEST {best:N0}" : what;
                }
            }
        }

        /// <summary>The MODE row: the selected mode's name, status, accent and arrows (a lock when the next mode is locked).</summary>
        private static void FillLoadoutMode(ref UISelectionMenuComponent menu)
        {
            var mode = ArenaModeRun.SelectedMode();
            var definition = ArenaModes.Get(mode);
            bool unlocked = ArenaModeRun.IsUnlocked(mode);
            menu.LoadoutSideStepperIndex = LoadoutModeEntry;
            menu.LoadoutSideStepperLabel = $"MODE  {definition.Name}";
            menu.LoadoutSideStepperDetail = ModeRowDetail(mode);
            menu.LoadoutSideStepperAccent = unlocked ? definition.Accent : Color.Lerp(definition.Accent, LockedTint, .6f);
            menu.LoadoutSideStepper = new UIStepperState
            {
                CanDecrease = true,
                CanIncrease = true,
                NextLocked = !ArenaModeRun.IsUnlocked(ArenaModeRun.Step(mode, 1)),
            };
            // The launch button names the mode (and refuses a locked one).
            if (menu.Entries != null && menu.Entries.Length > 9) menu.Entries[9] = unlocked ? definition.LaunchLabel : $"{definition.Name} LOCKED";
            if (menu.Details != null && menu.Details.Length > 9) menu.Details[9] = definition.Text;
            if (mode != ArenaMode.Arcade) menu.Kicker = $"{menu.Kicker}  ·  {definition.Text.TrimEnd('.').ToUpperInvariant()}";
            // DAILY plays at standard VOLTAGE: say so on the selector (the selected tier is kept for the other modes).
            if (!definition.UsesVoltage && menu.Details != null && menu.Details.Length > LoadoutVoltageEntry) menu.Details[LoadoutVoltageEntry] = $"OFF IN {definition.Name}";
        }

        /// <summary>DAILY selected: the slots show the day's fixed kit (the player's own loadout is untouched).</summary>
        private static void ApplyDailyKitToLoadout(ref UISelectionMenuComponent menu, out ArenaShip? ship)
        {
            ship = null;
            if (!ArenaModes.Get(ArenaModeRun.EffectiveSelectedMode()).FixedLoadout) return;
            var kit = ArenaModeRun.DailyKit(DateSeed.Today());
            ship = kit.Ship;
            menu.Entries[0] = ArenaLoadouts.Weapon(kit.Primary).Name;
            menu.Entries[1] = ArenaLoadouts.Weapon(kit.Secondary).Name;
            menu.Entries[2] = ArenaLoadouts.Ability(kit.Ability).Name;
            menu.Details[0] = menu.Details[1] = menu.Details[2] = "Today's DAILY kit.";
            menu.EntryPreviewShapes[0] = WeaponPreview(kit.Primary);
            menu.EntryPreviewShapes[1] = WeaponPreview(kit.Secondary);
            menu.EntryPreviewShapes[2] = AbilityPreview(kit.Ability);
            menu.EntryPreviewColors[0] = ArenaLoadouts.Weapon(kit.Primary).Color;
            menu.EntryPreviewColors[1] = ArenaLoadouts.Weapon(kit.Secondary).Color;
            menu.EntryPreviewColors[2] = AbilityColor(kit.Ability);
            menu.EntryKickers = new[] { "DAILY PRIMARY", "DAILY SECONDARY", "DAILY ABILITY" };
        }

        /// <summary>The loadout's slot / ship cards can't be changed while DAILY (a fixed kit) is selected.</summary>
        private static bool DailyKitLocked() => ArenaModes.Get(ArenaModeRun.EffectiveSelectedMode()).FixedLoadout;

        // ---------------- game over ----------------

        /// <summary>Results title: GAME OVER, or how a mode's own rule ended the run.</summary>
        internal static string EndRunTitle(World world) =>
            ArenaModeRun.IsFinished(world, out string reason) && !string.IsNullOrEmpty(reason) ? reason : "GAME OVER";

        /// <summary>Results best line (under the score) for this run's mode, or null to use ARCADE's.</summary>
        internal static string ModeBestLine(World world, in ArenaRunComponent run)
        {
            var mode = ArenaModeRun.Mode(world);
            if (mode == ArenaMode.Arcade || ArenaVoltageRun.IsUnranked(world)) return null;
            var data = ArenaArcadeProgress.Data;
            if (mode == ArenaMode.Daily)
            {
                int day = ArenaModeRun.PendingDay(world);
                if (ArenaModeRun.IsPractice(world)) return $"PRACTICE  ·  TODAY'S BEST {data.Daily.Best(day):N0}";
                return run.IsNewHighScore ? $"DAILY {DateSeed.Label(day)} RECORDED" : $"DAILY BEST {data.Daily.Best(day):N0}";
            }
            string name = ArenaModes.Get(mode).Name;
            return run.IsNewHighScore ? $"NEW {name} BEST!" : $"{name} BEST {data.ModeBest(mode):N0}";
        }

        /// <summary>Results footnote for a non-ARCADE mode (null: ARCADE's footnote).</summary>
        internal static string ModeFootnote(World world)
        {
            var mode = ArenaModeRun.Mode(world);
            if (mode == ArenaMode.Arcade) return null;
            var definition = ArenaModes.Get(mode);
            if (mode == ArenaMode.Daily)
                return $"DAILY  ·  {DateSeed.Label(ArenaModeRun.PendingDay(world))}  ·  {(ArenaModeRun.IsPractice(world) ? "PRACTICE: NO CORE OR RECORDS" : "RANKED ATTEMPT")}";
            int tier = ArenaVoltageRun.ActiveTier(world);
            return tier > 0 ? $"{definition.Name}  ·  {ArenaVoltage.TierName(tier)}  ·  SCORE {ArenaVoltage.Multiplier(ArenaVoltage.Ladder.ScoreMultiplier(tier))}" : $"{definition.Name}  ·  RESULTS";
        }

        /// <summary>Second results stat: WAVE for wave modes, bosses beaten for BOSS RUSH.</summary>
        internal static (string value, string label) ModeProgressStat(World world, in ArenaRunComponent run)
        {
            if (ArenaModeRun.Current(world).Bosses == ArenaModeBosses.Rush && ArenaModeRun.TryGet(world, out _, out var state))
                return ($"{state.BossesBeaten} / {ArenaModes.RushBosses}", "BOSSES DOWN");
            return ($"WAVE {run.Wave:00}", "WAVE REACHED");
        }
    }
}
