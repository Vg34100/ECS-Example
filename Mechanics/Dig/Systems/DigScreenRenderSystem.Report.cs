using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The end-of-run report (shift / dive / contract), 2026-12-15 pick: a steel plate with an outcome banner over the
    /// level, which stays visible behind it, and (shifts) the shaft view beside it showing how deep this shift went
    /// against the deepest ever. No paper.
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        private enum ReportTone { Ink, Gold, Good, Bad }

        private readonly struct ReportLine
        {
            public readonly string Label, Value;
            public readonly ReportTone Tone;
            public ReportLine(string label, string value, ReportTone tone) { Label = label; Value = value; Tone = tone; }
        }

        private static string ReportTitle(DigRunComponent run) => run.Mode switch
        {
            DigMode.Dive => "DIVE LOG",
            DigMode.Contract => DigContractRules.ReportTitle(run.Contract),
            _ => "SHIFT REPORT",
        };

        /// <summary>The outcome in one or two words, and whether it was a good one.</summary>
        private static (string word, bool good) ReportOutcome(DigRunComponent run)
        {
            if (run.Mode == DigMode.Contract) return DigContractRules.Outcome(run.Contract);
            bool good = run.Outcome == DigRunOutcome.Extracted;
            string word = run.Mode switch
            {
                DigMode.Dive => DigDiveRules.NewBest(run) ? "NEW BEST" : "LOGGED",
                DigMode.Contract => good ? "COMPLETE" : "FAILED",
                _ => good ? "CLOCKED OUT" : run.Outcome == DigRunOutcome.Abandoned ? "WALKED AWAY" : run.Outcome == DigRunOutcome.TimeUp ? "TIME UP" : "DIED",
            };
            return (word, good || run.Mode == DigMode.Dive);
        }

        private static string ReportCause(DigRunComponent run)
        {
            if (run.Mode == DigMode.Dive) // the score line: DEPTH N - BEST M (after what ended it)
                return string.IsNullOrEmpty(run.Cause) ? DigDiveRules.DepthLine(run)
                    : $"{(run.Outcome == DigRunOutcome.Abandoned ? "WALKED AWAY" : run.Cause == "no air" ? "OUT OF AIR" : $"KILLED BY {run.Cause.ToUpperInvariant()}")}  -  {DigDiveRules.DepthLine(run)}";
            if (run.Mode == DigMode.Contract) return DigContractRules.Cause(run.Contract, run);
            if (run.Outcome == DigRunOutcome.Extracted || string.IsNullOrEmpty(run.Cause)) return null;
            return run.Outcome == DigRunOutcome.Abandoned ? "YOU WALKED AWAY: EVERYTHING YOU CARRIED IS LOST"
                : run.Outcome == DigRunOutcome.TimeUp ? "THE CONTRACT CLOCK RAN OUT"
                : run.Mode == DigMode.Dive && run.Cause == "no air" ? "OUT OF AIR" : $"KILLED BY {run.Cause.ToUpperInvariant()}";
        }

        private static List<ReportLine> ReportLines(DigRunComponent run, DigMetaState meta)
        {
            var lines = new List<ReportLine>();
            void Add(string l, string v, ReportTone t = ReportTone.Ink) => lines.Add(new ReportLine(l, v, t));
            if (run.Mode == DigMode.Contract && run.Contract != null)
            {
                // CONTRACT rows come from its rules table (tone 0 ink, 1 gold, 2 good, 3 bad).
                foreach (var (label, value, tone) in DigContractRules.ReportLines(run.Contract, run))
                    Add(label, value, tone switch { 1 => ReportTone.Gold, 2 => ReportTone.Good, 3 => ReportTone.Bad, _ => ReportTone.Ink });
            }
            else if (run.Mode == DigMode.Dive)
            {
                Add("DEPTH", $"{DigBiomes.Metres(run.MaxDepth)}M", ReportTone.Gold);
                Add("BEST", $"{meta.DiveBestMetres}M");
                Add("PERKS TAKEN", run.PerksTaken.ToString());
            }
            else
            {
                Add(run.Mode == DigMode.Contract ? "GOLD BANKED" : "GOLD BANKED (DEBT)", run.GoldBanked.ToString(), ReportTone.Gold);
                Add("GOLD LOST", run.GoldLost.ToString(), run.GoldLost > 0 ? ReportTone.Bad : ReportTone.Ink);
                if (run.Mode == DigMode.Main) Add("IRON BANKED", run.IronBanked.ToString(), ReportTone.Good);
                if (run.Mode == DigMode.Contract) Add("QUOTA", $"{run.GoldBanked}/{run.Quota}");
                Add("DEPTH REACHED", $"{DigBiomes.Metres(run.MaxDepth)}M");
                if (run.Mode == DigMode.Main && run.Objective == DigObjectiveType.None) Add("RELICS BANKED", run.RelicsBanked.ToString(), run.RelicsBanked > 0 ? ReportTone.Good : ReportTone.Ink);
                else if (run.Mode == DigMode.Main) Add("OBJECTIVE", run.ObjectiveRewarded ? "DONE " + DigRunRules.ObjectiveReward(run.Objective) : run.ObjectiveDone ? "NOT EXTRACTED" : "NOT DONE", run.ObjectiveRewarded ? ReportTone.Good : ReportTone.Ink);
                if (run.Mode == DigMode.Main)
                {
                    Add("LEVELS DESCENDED", $"{run.LevelsDescended} / {DigShiftRules.LevelCount}");
                    Add("DEPTH BONUS", run.DepthBonusGold > 0 ? $"+{run.DepthBonusGold}" : "-", run.DepthBonusGold > 0 ? ReportTone.Good : ReportTone.Ink);
                }
            }
            Add("TIME", Clock(run.Time));
            Add("KILLS", run.Kills.ToString());
            if (run.Mode == DigMode.Main) Add("DEBT LEFT", meta.DebtRemaining.ToString(), meta.DebtRemaining == 0 ? ReportTone.Good : ReportTone.Ink);
            return lines;
        }

        private static Color ToneColor(ReportTone tone) => tone switch
        {
            ReportTone.Gold => DigUiPalette.Gold,
            ReportTone.Good => DigUiPalette.Mint,
            ReportTone.Bad => DigUiPalette.Bad,
            _ => DigUiPalette.Ink,
        };

        private void DrawSummary(DigScreenComponent screen, DigRunComponent run, DigMetaState meta)
        {
            var rows = DigMenus.Summary(run, meta);
            ReportPlate(screen, run, meta, rows);
            var hints = rows.Length > 1 ? DigPrompts.Menu(DigPrompts.Pad) : DigPrompts.Continue(DigPrompts.Pad, rows[0]);
            if (screen.ScreenTime > 0.8f)
            {
                _ui.Rect(new Rectangle(0, 684, 1280, 36), Color.Black * 0.6f);
                _ui.Prompts(hints, new Vector2(640, 702), DigUiPalette.Ink, 2);
            }
        }

        private void ReportPlate(DigScreenComponent screen, DigRunComponent run, DigMetaState meta, string[] rows)
        {
            float fade = MathHelper.Clamp(screen.ScreenTime * 2.5f, 0f, 1f);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, (int)(DigFrontScreens.ReportShade * fade)));
            var panel = DigFrontScreens.ReportPanel;
            _ui.HeaderPlate(panel, ReportTitle(run), fade, 3);
            var (word, good) = ReportOutcome(run);
            var banner = new Rectangle(panel.X + 16, panel.Y + _ui.HeaderHeight(3) + 12, panel.Width - 32, 56);
            float slam = MathHelper.Clamp((screen.ScreenTime - 0.3f) * 6f, 0f, 1f);
            _ui.Rect(banner, DigUiPalette.Edge * fade);
            if (good) _ui.Rect(new Rectangle(banner.X + 3, banner.Y + 3, banner.Width - 6, banner.Height - 6), new Color(30, 92, 62) * fade);
            else _ui.Hazard(new Rectangle(banner.X + 3, banner.Y + 3, banner.Width - 6, banner.Height - 6), fade);
            var label = new Rectangle(banner.Center.X - 190, banner.Y + 9, 380, banner.Height - 18);
            _ui.Rect(label, DigUiPalette.HazardDark * fade);
            _ui.TextCentered(word, label.Center.ToVector2(), (good ? DigUiPalette.Mint : DigUiPalette.Bad) * (fade * slam), 4);
            int y = banner.Bottom + 12;
            string cause = ReportCause(run);
            if (cause != null) { _ui.TextCentered(cause, new Vector2(panel.Center.X, y + 7), DigUiPalette.Bad * fade, DigUiPainter.FitScale(cause, panel.Width - 40, 2)); y += 26; }
            var well = new Rectangle(panel.X + 16, y, panel.Width - 32, panel.Bottom - 16 - y);
            _ui.Inset(well, fade);
            int ly = well.Y + 12;
            foreach (var line in ReportLines(run, meta))
            {
                _ui.Text(line.Label, new Vector2(well.X + 16, ly + 2), DigUiPalette.Dim * fade, 2);
                _ui.TextRight(line.Value, new Vector2(well.Right - 16, ly), ToneColor(line.Tone) * fade, line.Tone == ReportTone.Gold ? 3 : 2);
                ly += line.Tone == ReportTone.Gold ? 34 : 28;
            }
            if (run.Mode == DigMode.Main)
            {
                // Where the debt stands now, with the milestone ticks.
                var bar = new Rectangle(well.X + 16, well.Bottom - 40, well.Width - 32, 22);
                _ui.Text($"DEBT PAID {meta.DebtPaid} / {meta.DebtTotal}", new Vector2(bar.X, bar.Y - 22), DigUiPalette.Gold * fade, 2);
                _ui.Rect(bar, DigUiPalette.Edge * fade);
                _ui.Hazard(new Rectangle(bar.X + 2, bar.Y + 2, (int)((bar.Width - 4) * DebtShare(meta)), bar.Height - 4), fade);
                MilestoneTicks(bar, meta, DigUiPalette.Orange * fade, DigUiPalette.SteelLight * fade);

                // This shift's depth beside the plate, on a dark strip so it reads over the level.
                var shaft = DigFrontScreens.ReportShaft;
                _ui.Rect(new Rectangle(shaft.X - 56, shaft.Y - 40, shaft.Width + 200, shaft.Height + 60), DigTerminal.Back * (0.85f * fade));
                var marks = MarksFor(meta);
                int metres = DigBiomes.Metres(run.MaxDepth);
                marks.RunMetres = metres;
                marks.RunLevel = DigFrontScreens.LevelAt(metres);
                ShaftView(shaft, marks, fade);
            }
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(DigScreen.Summary, i), rows[i], screen.MenuIndex == i, fade);
        }
    }
}
