using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The end-of-run report (shift / dive / contract) in the three looks (<see cref="DigFrontStyle"/>): A = a steel
    /// plate with an outcome banner over the dimmed level, B = the terminal printing the report line by line,
    /// C = a huge outcome word, the gold as one big number and the shift's depth on a cutaway bar. No paper.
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

        private void DrawSummary(DigScreenComponent screen, DigRunComponent run, DigMetaState meta, DigFrontStyle style)
        {
            var rows = DigMenus.Summary(run, meta);
            switch (style)
            {
                case DigFrontStyle.B: ReportTerminal(screen, run, meta, rows); break;
                case DigFrontStyle.C: ReportCutaway(screen, run, meta, rows); break;
                default: ReportPainted(screen, run, meta, rows); break;
            }
            var hints = rows.Length > 1 ? DigPrompts.Menu(DigPrompts.Pad) : DigPrompts.Continue(DigPrompts.Pad, rows[0]);
            if (screen.ScreenTime > 0.8f) PromptBar(hints, style);
        }

        private void ReportPainted(DigScreenComponent screen, DigRunComponent run, DigMetaState meta, string[] rows)
        {
            float fade = MathHelper.Clamp(screen.ScreenTime * 2.5f, 0f, 1f);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, (int)(225 * fade)));
            var panel = new Rectangle(340, 40, 600, 536);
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
            }
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(DigScreen.Summary, i, DigFrontStyle.A), rows[i], screen.MenuIndex == i, fade);
        }

        private void ReportTerminal(DigScreenComponent screen, DigRunComponent run, DigMetaState meta, string[] rows)
        {
            var s = TerminalCasing("PENAL COLONY 9  -  " + ReportTitle(run));
            var (word, good) = ReportOutcome(run);
            // The report prints line by line.
            int shown = (int)(screen.ScreenTime / 0.09f);
            int n = 0;
            int y = s.Y + 50;
            bool Next() => n++ < shown;
            if (Next()) _ui.Font.Draw(_batch, $"INMATE STATUS: {word}", new Vector2(s.X + 50, y), good ? DigUiPalette.Amber : DigUiPalette.Bad, 4);
            y += 50;
            string cause = ReportCause(run);
            if (cause != null) { if (Next()) _ui.Font.Draw(_batch, cause, new Vector2(s.X + 50, y), DigUiPalette.Bad, 2); y += 28; }
            y += 8;
            foreach (var line in ReportLines(run, meta))
            {
                if (!Next()) break;
                string dots = new string('.', Math.Max(2, 30 - line.Label.Length));
                _ui.Font.Draw(_batch, line.Label + " " + dots, new Vector2(s.X + 50, y), DigUiPalette.AmberDim, 2);
                _ui.Font.DrawRight(_batch, line.Value, new Vector2(s.X + 620, y), line.Tone == ReportTone.Bad ? DigUiPalette.Bad : DigUiPalette.Amber, 2);
                y += 26;
            }
            // Right: the debt account after this shift.
            if (run.Mode == DigMode.Main)
            {
                var box = new Rectangle(s.X + 680, s.Y + 110, 360, 150);
                _ui.Frame(box, TermLine, 2);
                _ui.Font.Draw(_batch, "DEBT ACCOUNT", new Vector2(box.X + 16, box.Y + 14), DigUiPalette.AmberDim, 2);
                _ui.Font.Draw(_batch, $"{meta.DebtPaid} / {meta.DebtTotal}", new Vector2(box.X + 16, box.Y + 44), DigUiPalette.Amber, 4);
                TextGauge(new Vector2(box.X + 16, box.Y + 90), DebtShare(meta), 30);
                _ui.Font.Draw(_batch, NextMilestoneLine(meta), new Vector2(box.X + 16, box.Y + 122), DigUiPalette.AmberDim, DigUiPainter.FitScale(NextMilestoneLine(meta), box.Width - 32, 1));
            }
            if (screen.ScreenTime > 0.8f)
                for (int i = 0; i < rows.Length; i++) TerminalRow(DigMenus.Row(DigScreen.Summary, i, DigFrontStyle.B), rows[i], screen.MenuIndex == i, screen.ScreenTime);
        }

        private void ReportCutaway(DigScreenComponent screen, DigRunComponent run, DigMetaState meta, string[] rows)
        {
            float fade = MathHelper.Clamp(screen.ScreenTime * 3f, 0f, 1f);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), Black * fade);
            var (word, good) = ReportOutcome(run);
            _ui.Text(ReportTitle(run), new Vector2(80, 50), DigUiPalette.Dim * fade, 2, false);
            int scale = DigUiPainter.FitScale(word, 760, 10);
            _ui.Font.Draw(_batch, word, new Vector2(80, 80), (good ? DigUiPalette.Orange : DigUiPalette.Bad) * fade, scale);
            int y = 80 + scale * 7 + 20;
            string cause = ReportCause(run);
            if (cause != null) { _ui.Text(cause, new Vector2(80, y), DigUiPalette.Bad * fade, 2, false); y += 30; }
            var lines = ReportLines(run, meta);
            // The headline number big, the rest in two short columns.
            var head = lines[0];
            _ui.Text(head.Label, new Vector2(80, y + 6), DigUiPalette.Dim * fade, 1, false);
            _ui.Font.Draw(_batch, head.Value, new Vector2(80, y + 20), ToneColor(head.Tone) * fade, 7);
            y += 90;
            for (int i = 1; i < lines.Count; i++)
            {
                int col = (i - 1) % 2, row = (i - 1) / 2;
                var at = new Vector2(80 + col * 330, y + row * 40);
                _ui.Text(lines[i].Label, at, DigUiPalette.Dim * fade, 1, false);
                _ui.Font.Draw(_batch, lines[i].Value, at + new Vector2(0, 12), ToneColor(lines[i].Tone) * fade, 2);
            }
            if (run.Mode == DigMode.Main)
            {
                int by = 80 + scale * 7 + 20 + (cause != null ? 30 : 0) + 90 + ((lines.Count) / 2) * 40 + 16;
                _ui.Text($"DEBT PAID {meta.DebtPaid} / {meta.DebtTotal}", new Vector2(80, by), DigUiPalette.Gold * fade, 2, false);
                var bar = new Rectangle(80, by + 22, 660, 4);
                _ui.Rect(bar, DigUiPalette.SteelDark * fade);
                _ui.Rect(new Rectangle(bar.X, bar.Y, (int)(bar.Width * DebtShare(meta)), bar.Height), DigUiPalette.Orange * fade);
                MilestoneTicks(new Rectangle(bar.X - 2, bar.Y - 2, bar.Width + 4, 6), meta, DigUiPalette.Orange * fade, DigUiPalette.SteelLight * fade);
            }
            DepthBar(new Rectangle(960, 70, 120, 560), run, meta, fade);
            if (screen.ScreenTime > 0.8f)
                for (int i = 0; i < rows.Length; i++) MinimalRow(DigMenus.Row(DigScreen.Summary, i, DigFrontStyle.C), rows[i], screen.MenuIndex == i);
        }

        /// <summary>C: the shift on a cutaway bar: biome bands per level, filled to the levels reached; DIVE and
        /// CONTRACT show depth against the best instead.</summary>
        private void DepthBar(Rectangle r, DigRunComponent run, DigMetaState meta, float fade)
        {
            int levels = DigShiftRules.LevelCount;
            float step = r.Height / (float)levels;
            int reached = run.Mode == DigMode.Main ? Math.Clamp(Math.Max(run.ShiftLevel + 1, run.LevelsDescended), 1, levels) : levels;
            for (int l = 0; l < levels; l++)
            {
                var biome = DigShiftRules.Biomes[DigShiftRules.BiomeIndexOf(l)];
                var band = new Rectangle(r.X, r.Y + (int)(l * step), r.Width, (int)step - 2);
                bool lit = l < reached;
                _ui.Rect(band, Color.Lerp(biome.Accent, Black, lit ? 0.45f : 0.86f) * fade);
                if (l % DigShiftRules.LevelsPerBiome == 0) _ui.Text(biome.Name, new Vector2(r.Right + 14, band.Y + 4), biome.Accent * fade, 1, false);
            }
            if (run.Mode == DigMode.Main)
            {
                int y = r.Y + (int)(reached * step) - 2;
                _ui.Rect(new Rectangle(r.X - 20, y, r.Width + 40, 3), DigUiPalette.Ink * fade);
                _ui.TextRight($"{DigBiomes.Metres(run.MaxDepth)}M", new Vector2(r.X - 26, y - 6), DigUiPalette.Ink * fade, 2, false);
            }
            _ui.Text("DEPTH", new Vector2(r.X, r.Y - 22), DigUiPalette.Dim * fade, 1, false);
        }
    }
}
