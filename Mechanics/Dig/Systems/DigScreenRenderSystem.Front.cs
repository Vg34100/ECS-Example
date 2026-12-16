using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The title (with the first-shift intake card) and the pieces the front screens share: the shaft view, the
    /// prompt bar, the debt rule. One design (2026-12-15 picks): a minimal terminal menu (<see cref="DigTerminal"/>,
    /// calm green-grey, orange only on the focused row) beside a framed, slowly scrolling cutaway of the real shaft.
    /// No portrait of the inmate anywhere; the record is one short line of text. Prompts follow the last device.
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        // ---------- title ----------
        private void DrawTitle(DigScreenComponent screen, DigMetaState meta)
        {
            // Terminal black everywhere but the framed window: the live shaft shows only there (DigCameraSystem.Cutaway).
            var w = DigFrontScreens.CutawayWindow;
            _ui.Rect(new Rectangle(0, 0, 1280, w.Y), DigTerminal.Back);
            _ui.Rect(new Rectangle(0, w.Bottom, 1280, 720 - w.Bottom), DigTerminal.Back);
            _ui.Rect(new Rectangle(0, w.Y, w.X, w.Height), DigTerminal.Back);
            _ui.Rect(new Rectangle(w.Right, w.Y, 1280 - w.Right, w.Height), DigTerminal.Back);
            _ui.Frame(new Rectangle(w.X - 4, w.Y - 4, w.Width + 8, w.Height + 8), DigTerminal.Line, 1);
            _ui.Frame(new Rectangle(w.X - 1, w.Y - 1, w.Width + 2, w.Height + 2), DigTerminal.LineBright, 1);
            for (int y = w.Y + 20, n = 0; y < w.Bottom - 4; y += 40, n++)
                _ui.Rect(new Rectangle(w.X - 16, y, n % 2 == 0 ? 10 : 6, 1), DigTerminal.Dim);
            _ui.Text("SHAFT CROSS-SECTION", new Vector2(w.X, w.Bottom + 12), DigTerminal.Dim, 1, false);

            _ui.Text("PENAL COLONY 9  -  MINING DETAIL", new Vector2(80, 46), DigTerminal.Dim, 2, false);
            _ui.Font.Draw(_batch, "DIG", new Vector2(80, 80), DigTerminal.Bright, 28);
            _ui.Rect(new Rectangle(80, 300, 440, 1), DigTerminal.LineBright);
            for (int i = 0; i < DigMenus.Title.Length; i++)
                DigTerminal.Row(_ui, DigMenus.Row(DigScreen.Title, i), DigMenus.Title[i], screen.MenuIndex == i && !screen.Intro);
            RecordLine(new Vector2(80, 596), meta);
            if (!screen.Intro) PromptBar(DigPrompts.Menu(DigPrompts.Pad), new Vector2(360, 696));
            if (screen.Intro) IntroCard(screen, meta);
        }

        /// <summary>The inmate record as text only: debt paid (with a thin rule), best depth, shifts worked.</summary>
        private void RecordLine(Vector2 at, DigMetaState meta)
        {
            (string label, string value, Color color)[] stats =
            {
                ("DEBT PAID", $"{meta.DebtPaid} / {meta.DebtTotal}", DigUiPalette.Gold),
                ("BEST DEPTH", $"{meta.BestDepthMetres}M", DigTerminal.Text),
                ("SHIFTS", meta.Runs.ToString(), DigTerminal.Text),
            };
            float x = at.X;
            foreach (var s in stats)
            {
                _ui.Text(s.label, new Vector2(x, at.Y), DigTerminal.Dim, 1, false);
                _ui.Text(s.value, new Vector2(x, at.Y + 14), s.color, 2, false);
                x += Math.Max(130, DigPixelFont.Measure(s.value, 2).X + 40);
            }
            DigTerminal.Rule(_ui, new Rectangle((int)at.X, (int)at.Y + 38, 440, 2), DebtShare(meta), DigTerminal.Text);
        }

        /// <summary>The first-shift intake card over the title (fresh save): what the job is, then START SHIFT.</summary>
        private void IntroCard(DigScreenComponent screen, DigMetaState meta)
        {
            float fade = MathHelper.Clamp(screen.ScreenTime * 4f, 0f, 1f);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), Color.Black * (0.7f * fade));
            var panel = DigMenus.IntroPanel;
            string[] lines =
            {
                $"YOU OWE {meta.DebtTotal} GOLD. MINE ORE AND BANK IT TO PAY IT OFF.",
                "EVERY LEVEL ENDS AT A LIFT. CLOCK OUT THERE TO BANK WHAT YOU CARRY, OR GO DEEPER FOR A BONUS.",
                "IF YOU DIE, YOU LOSE WHAT YOU CARRY. YOU START WITH A PICKAXE; MORE TOOLS COME AS THE DEBT GOES DOWN.",
            };
            DigTerminal.PanelBox(_ui, panel, null, fade);
            int textX = panel.X + 40, textW = panel.Width - 80;
            _ui.Text("FIRST SHIFT", new Vector2(textX, panel.Y + 30), DigTerminal.Bright * fade, 4, false);
            int y = panel.Y + 90;
            foreach (var text in lines)
            {
                foreach (var line in DigPixelFont.Wrap(text, textW, 2))
                {
                    _ui.Text(line, new Vector2(textX, y), DigTerminal.Text * fade, 2, false);
                    y += 24;
                }
                y += 14;
            }
            DigTerminal.Button(_ui, DigMenus.IntroButton, "START SHIFT", true, true, fade);
            _ui.Prompts(new[] { DigPrompts.Confirm(DigPrompts.Pad, "START SHIFT"), DigPrompts.Back(DigPrompts.Pad) },
                new Vector2(640, panel.Bottom + 30), DigTerminal.Text, 2, fade);
        }

        // ---------- shared pieces ----------

        /// <summary>What the shaft view marks: where shifts start, shortcuts owned, the deepest point ever reached and
        /// (shift report) how far this shift went. Levels are 0-based and may be fractional.</summary>
        private struct ShaftMarks
        {
            public int StartLevel;
            public int Shortcuts;
            public float BestLevel;
            public int BestMetres;
            /// <summary>This shift's deepest point (report), or -1.</summary>
            public float RunLevel;
            public int RunMetres;
        }

        private static ShaftMarks MarksFor(DigMetaState meta) => new ShaftMarks
        {
            StartLevel = DigShortcuts.StartLevel(meta),
            Shortcuts = Math.Min(meta.Shortcuts, DigShiftRules.Biomes.Length - 1),
            BestLevel = DigFrontScreens.LevelAt(meta.BestDepthMetres),
            BestMetres = meta.BestDepthMetres,
            RunLevel = -1f,
        };

        /// <summary>
        /// The shaft as a vertical cutaway: a band per level in its biome's colour (numbered, biome names beside), the
        /// lift shaft down the middle, the start level's cage, a mark at each shortcut owned, the deepest point ever
        /// reached and, on the report, this shift's depth (the levels it reached lit).
        /// </summary>
        private void ShaftView(Rectangle r, ShaftMarks marks, float alpha = 1f)
        {
            int levels = DigShiftRules.LevelCount;
            float step = r.Height / (float)levels;
            _ui.Text("DEPTH", new Vector2(r.X, r.Y - 24), DigTerminal.Dim * alpha, 2, false);
            for (int l = 0; l < levels; l++)
            {
                var biome = DigShiftRules.Biomes[DigShiftRules.BiomeIndexOf(l)];
                var band = new Rectangle(r.X, r.Y + (int)(l * step), r.Width, (int)step - 1);
                bool lit = marks.RunLevel >= 0f && l < marks.RunLevel;
                float darkness = lit ? 0.5f : 0.8f + (l % 2) * 0.04f;
                _ui.Rect(band, Color.Lerp(biome.Accent, DigTerminal.Back, darkness) * alpha);
                _ui.Text($"{l + 1}", new Vector2(r.X - 18, band.Y + step / 2 - 4), DigTerminal.Dim * alpha, 1, false);
                if (l % DigShiftRules.LevelsPerBiome == 0)
                {
                    var ink = Color.Lerp(biome.Accent, DigTerminal.Text, 0.3f);
                    _ui.Rect(new Rectangle(r.X, band.Y, r.Width + 10, 1), ink * alpha);
                    _ui.Text(biome.Name, new Vector2(r.Right + 14, band.Y + 6), ink * alpha, 1, false);
                    int b = l / DigShiftRules.LevelsPerBiome;
                    if (b >= 1 && b <= marks.Shortcuts)
                    {
                        _ui.Text("SHORTCUT", new Vector2(r.Right + 14, band.Y + 18), DigTerminal.Text * alpha, 1, false);
                        _ui.Rect(new Rectangle(r.Center.X - 9, band.Y - 1, 18, 3), DigTerminal.Text * alpha);
                    }
                }
            }
            // The shaft and the cage at the start level.
            _ui.Rect(new Rectangle(r.Center.X - 5, r.Y - 12, 10, r.Height + 12), DigTerminal.Back * alpha);
            _ui.Rect(new Rectangle(r.Center.X, r.Y - 12, 1, r.Height + 12), DigTerminal.Line * alpha);
            int cageY = r.Y + (int)(marks.StartLevel * step) + 4;
            _ui.Frame(new Rectangle(r.Center.X - 8, cageY, 16, 14), DigTerminal.Bright * alpha, 2);
            _ui.TextRight("START", new Vector2(r.X - 26, cageY + 3), DigTerminal.Bright * alpha, 1, false);

            if (marks.BestMetres > 0)
            {
                int y = r.Y + (int)(marks.BestLevel * step);
                _ui.Rect(new Rectangle(r.X - 4, y, r.Width + 8, 2), DigTerminal.Good * alpha);
                _ui.Text($"BEST {marks.BestMetres}M", new Vector2(r.Right + 14, y - 4), DigTerminal.Good * alpha, 1, false);
            }
            if (marks.RunLevel >= 0f)
            {
                int y = r.Y + (int)(marks.RunLevel * step);
                _ui.Rect(new Rectangle(r.X - 10, y - 1, r.Width + 20, 3), DigTerminal.Bright * alpha);
                _ui.TextRight($"{marks.RunMetres}M", new Vector2(r.X - 16, y - 7), DigTerminal.Bright * alpha, 2, false);
            }
        }

        /// <summary>The device-aware prompt row along the bottom.</summary>
        private void PromptBar(ECS_Base.Mechanics.UI.Components.UIKeyHint[] hints, Vector2 center) =>
            _ui.Prompts(hints, center, DigTerminal.Text, 2);

        private static float DebtShare(DigMetaState meta) =>
            meta.DebtTotal <= 0 ? 1f : MathHelper.Clamp(meta.DebtPaid / (float)meta.DebtTotal, 0f, 1f);

        private void MilestoneTicks(Rectangle bar, DigMetaState meta, Color fired, Color pending)
        {
            foreach (var m in DigMilestones.All)
            {
                if (m.AfterShifts > 0) continue;
                int x = bar.X + 2 + (bar.Width - 4) * m.Percent / 100;
                _ui.Rect(new Rectangle(x - 1, bar.Bottom, 3, 6), DigMilestones.Fired(meta, m) ? fired : pending);
            }
        }

        private static string NextMilestoneLine(DigMetaState meta)
        {
            var next = DigMilestones.Next(meta);
            return next == null ? "EVERY MILESTONE REACHED"
                : next.AfterShifts > 0 ? $"NEXT: WORK A SHIFT  -  {RewardSummary(next)}"
                : $"NEXT AT {next.Percent}%  -  {RewardSummary(next)}";
        }
    }
}
