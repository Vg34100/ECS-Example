using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dig's front screens in three looks to pick from (<see cref="DigFrontStyle"/>, 2026-12-15): the title (with the
    /// first-shift intake card), the inmate record, and the shared pieces they use. A = PAINTED (hand-drawn cutaway +
    /// riveted steel), B = TERMINAL (the prison's amber computer), C = CUTAWAY (bold logo on black + a framed, slowly
    /// scrolling live cross-section of the shaft). No paper, clipboards or rubber stamps in any look. Control prompts
    /// follow the last device (<see cref="DigPrompts"/>).
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        private static readonly Color Black = new Color(7, 7, 9);
        private static readonly Color TermBack = new Color(22, 15, 8);
        private static readonly Color TermLine = new Color(92, 58, 20);

        // ---------- title ----------
        private void DrawTitle(DigScreenComponent screen, DigMetaState meta, DigFrontStyle style)
        {
            switch (style)
            {
                case DigFrontStyle.B: TitleTerminal(screen, meta); break;
                case DigFrontStyle.C: TitleCutaway(screen, meta); break;
                default: TitlePainted(screen, meta); break;
            }
            if (screen.Intro) IntroCard(screen, meta, style);
        }

        private void TitlePainted(DigScreenComponent screen, DigMetaState meta)
        {
            var painting = DigArtAssets.TitlePainting(_device);
            if (painting != null) _ui.Texture(painting, new Rectangle(0, 0, 1280, 720));
            else _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(14, 12, 18));
            // Shade the left side so the logo and the plates sit on a calm area of the painting.
            for (int i = 0; i < 6; i++) _ui.Rect(new Rectangle(0, 0, 560 - i * 60, 720), Color.Black * 0.07f);

            var logo = new Vector2(64, 44);
            _ui.Font.Draw(_batch, "DIG", logo + new Vector2(10, 10), new Color(20, 10, 6), 22);
            _ui.Font.Draw(_batch, "DIG", logo + new Vector2(4, 4), DigUiPalette.OrangeDark, 22);
            _ui.Font.Draw(_batch, "DIG", logo, DigUiPalette.Orange, 22);
            _ui.Hazard(new Rectangle(64, 214, 392, 10));
            _ui.Text("MINE ORE, BANK IT AT THE LIFTS,", new Vector2(64, 240), DigUiPalette.Ink, 2);
            _ui.Text("PAY OFF YOUR PRISON DEBT.", new Vector2(64, 262), DigUiPalette.Ink, 2);

            Menu(DigScreen.Title, DigMenus.Title, screen.MenuIndex, DigFrontStyle.A);
            RecordPainted(new Rectangle(840, 486, 404, 178), meta);
            if (!screen.Intro) PromptBar(DigPrompts.Menu(DigPrompts.Pad), DigFrontStyle.A);
        }

        private void TitleTerminal(DigScreenComponent screen, DigMetaState meta)
        {
            var screenArea = TerminalCasing("PENAL COLONY 9  -  INMATE TERMINAL");
            _ui.Font.Draw(_batch, "DIG", new Vector2(150, 110), DigUiPalette.AmberDim, 14);
            _ui.Font.Draw(_batch, "DIG", new Vector2(146, 106), DigUiPalette.Amber, 14);
            _ui.Font.Draw(_batch, "MINING DETAIL. DEBT REPAYMENT PROGRAMME.", new Vector2(150, 222), DigUiPalette.Amber, 2);
            _ui.Font.Draw(_batch, "SELECT AN OPTION:", new Vector2(150, 278), DigUiPalette.AmberDim, 2);
            for (int i = 0; i < DigMenus.Title.Length; i++)
                TerminalRow(DigMenus.Row(DigScreen.Title, i, DigFrontStyle.B), DigMenus.Title[i], screen.MenuIndex == i, screen.ScreenTime);
            RecordTerminal(new Rectangle(640, 290, 486, 230), meta);
            if (!screen.Intro) PromptBar(DigPrompts.Menu(DigPrompts.Pad), DigFrontStyle.B);
        }

        private void TitleCutaway(DigScreenComponent screen, DigMetaState meta)
        {
            // Black everywhere but the framed window: the live shaft shows only there (DigCameraSystem.Cutaway).
            var w = DigFrontStyles.CutawayWindow;
            _ui.Rect(new Rectangle(0, 0, 1280, w.Y), Black);
            _ui.Rect(new Rectangle(0, w.Bottom, 1280, 720 - w.Bottom), Black);
            _ui.Rect(new Rectangle(0, w.Y, w.X, w.Height), Black);
            _ui.Rect(new Rectangle(w.Right, w.Y, 1280 - w.Right, w.Height), Black);
            _ui.Frame(new Rectangle(w.X - 6, w.Y - 6, w.Width + 12, w.Height + 12), DigUiPalette.SteelDark, 4);
            _ui.Frame(new Rectangle(w.X - 2, w.Y - 2, w.Width + 4, w.Height + 4), DigUiPalette.Orange, 2);
            // Depth ruler down the window's left edge, like a survey drawing.
            for (int y = w.Y + 20, n = 0; y < w.Bottom - 4; y += 40, n++)
                _ui.Rect(new Rectangle(w.X - 16, y, n % 2 == 0 ? 10 : 6, 2), DigUiPalette.Dim);
            _ui.Text("SHAFT CROSS-SECTION", new Vector2(w.X, w.Bottom + 12), DigUiPalette.Dim, 1);

            _ui.Font.Draw(_batch, "DIG", new Vector2(80, 70), DigUiPalette.Orange, 30);
            _ui.Rect(new Rectangle(80, 300, 440, 4), DigUiPalette.Orange);
            for (int i = 0; i < DigMenus.Title.Length; i++)
                MinimalRow(DigMenus.Row(DigScreen.Title, i, DigFrontStyle.C), DigMenus.Title[i], screen.MenuIndex == i);
            RecordCutaway(new Rectangle(80, 584, 600, 70), meta);
            if (!screen.Intro) PromptBar(DigPrompts.Menu(DigPrompts.Pad), DigFrontStyle.C);
        }

        /// <summary>The first-shift intake card over the title (fresh save): what the job is, then START SHIFT.</summary>
        private void IntroCard(DigScreenComponent screen, DigMetaState meta, DigFrontStyle style)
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
            Color ink = DigUiPalette.Ink, head = DigUiPalette.Hazard;
            int textX = panel.X + 40, textW = panel.Width - 80, y;
            switch (style)
            {
                case DigFrontStyle.B:
                    _ui.Rect(panel, TermBack * fade);
                    _ui.Frame(panel, DigUiPalette.Amber * fade, 2);
                    _ui.Frame(new Rectangle(panel.X + 6, panel.Y + 6, panel.Width - 12, panel.Height - 12), TermLine * fade, 1);
                    _ui.Font.Draw(_batch, "FIRST SHIFT: BRIEFING", new Vector2(textX, panel.Y + 28), DigUiPalette.Amber * fade, 3);
                    ink = DigUiPalette.Amber; head = DigUiPalette.Amber;
                    y = panel.Y + 80;
                    break;
                case DigFrontStyle.C:
                    _ui.Rect(panel, Black * fade);
                    _ui.Rect(new Rectangle(panel.X, panel.Y, panel.Width, 6), DigUiPalette.Orange * fade);
                    _ui.Font.Draw(_batch, "FIRST SHIFT", new Vector2(textX, panel.Y + 30), DigUiPalette.Ink * fade, 5);
                    y = panel.Y + 100;
                    break;
                default:
                    _ui.HeaderPlate(panel, "FIRST SHIFT", fade, 3);
                    y = panel.Y + _ui.HeaderHeight(3) + 28;
                    break;
            }
            foreach (var text in lines)
            {
                foreach (var line in DigPixelFont.Wrap(text, textW, 2))
                {
                    _ui.Text(line, new Vector2(textX, y), ink * fade, 2, style != DigFrontStyle.B);
                    y += 24;
                }
                y += 14;
            }
            var button = DigMenus.IntroButton;
            if (style == DigFrontStyle.B) TerminalRow(button, "START SHIFT", true, screen.ScreenTime, fade);
            else if (style == DigFrontStyle.C) BigButton(button, "START SHIFT", true, fade);
            else _ui.MenuRow(button, "START SHIFT", true, fade);
            _ui.Prompts(new[] { DigPrompts.Confirm(DigPrompts.Pad, "START SHIFT"), DigPrompts.Back(DigPrompts.Pad) },
                new Vector2(640, panel.Bottom + 30), DigUiPalette.Ink, 2, fade);
            _ = head;
        }

        // ---------- inmate record (one per look) ----------

        /// <summary>A: a stamped steel ID plate: mugshot, inmate line, debt gauge, records.</summary>
        private void RecordPainted(Rectangle r, DigMetaState meta)
        {
            _ui.Plate(r);
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 26), DigUiPalette.OrangeDark);
            _ui.Text("INMATE RECORD", new Vector2(r.X + 16, r.Y + 8), DigUiPalette.Ink, 2);
            _ui.TextRight($"SENTENCE {meta.Sentence}", new Vector2(r.Right - 16, r.Y + 10), DigUiPalette.Ink, 1);
            var photo = new Rectangle(r.X + 14, r.Y + 40, 104, 104);
            _ui.Inset(photo);
            for (int i = 0; i < 4; i++) _ui.Rect(new Rectangle(photo.X + 4, photo.Y + 18 + i * 22, photo.Width - 8, 1), DigUiPalette.SteelLight * 0.25f);
            var mug = DigArtAssets.Mugshot(_device);
            if (mug != null) _ui.Texture(mug, new Rectangle(photo.X + 4, photo.Y + 4, 96, 96));
            int x = photo.Right + 16, w = r.Right - 16 - x;
            int y = r.Y + 38;
            Stat("DEBT PAID", $"{meta.DebtPaid} / {meta.DebtTotal}", DigUiPalette.Gold);
            _ui.Gauge(new Rectangle(x, y - 4, w, 10), DebtShare(meta), DigUiPalette.Gold, 10);
            y += 12;
            Stat("BEST DEPTH", $"{meta.BestDepthMetres}M", DigUiPalette.Ink);
            Stat("SHIFTS WORKED", $"{meta.Runs}  ({meta.Extractions} CLOCKED OUT)", DigUiPalette.Ink);
            if (y + 26 <= r.Bottom - 6) Stat("DIVE / CONTRACT", $"{meta.DiveBestMetres}M / {meta.ContractBest}", DigUiPalette.Ink);

            // Label above value: stays readable on narrow plates.
            void Stat(string label, string value, Color color)
            {
                _ui.Text(label, new Vector2(x, y), DigUiPalette.Dim, 1);
                _ui.Text(value, new Vector2(x, y + 10), color, DigUiPainter.FitScale(value, w, 2));
                y += 30;
            }
        }

        /// <summary>B: the terminal's record readout: amber mugshot and aligned key/value lines.</summary>
        private void RecordTerminal(Rectangle r, DigMetaState meta)
        {
            _ui.Frame(r, TermLine, 2);
            _ui.Rect(new Rectangle(r.X + 14, r.Y - 8, 196, 16), TermBack);
            _ui.Font.Draw(_batch, " INMATE RECORD ", new Vector2(r.X + 16, r.Y - 6), DigUiPalette.Amber, 2);
            var mug = DigArtAssets.Mugshot(_device);
            var photo = new Rectangle(r.X + 18, r.Y + 24, 96, 96);
            _ui.Frame(new Rectangle(photo.X - 4, photo.Y - 4, photo.Width + 8, photo.Height + 8), TermLine, 2);
            if (mug != null) _ui.Texture(mug, photo, DigUiPalette.Amber);
            int x = photo.Right + 20;
            int y = r.Y + 26;
            Field("SENTENCE", meta.Sentence.ToString());
            Field("DEBT", $"{meta.DebtPaid}/{meta.DebtTotal}");
            TextGauge(new Vector2(x, y), DebtShare(meta), 20);
            y += 28;
            Field("BEST", $"{meta.BestDepthMetres}M");
            Field("SHIFTS", $"{meta.Runs} ({meta.Extractions} OUT)");
            y = Math.Max(y, photo.Bottom + 16);
            x = r.X + 18;
            Field("DIVE BEST", $"{meta.DiveBestMetres}M");
            Field("CONTRACTS", meta.ContractBest.ToString());

            void Field(string label, string value)
            {
                _ui.Font.Draw(_batch, label, new Vector2(x, y), DigUiPalette.AmberDim, 2);
                _ui.Font.DrawRight(_batch, value, new Vector2(r.Right - 18, y), DigUiPalette.Amber, 2);
                y += 26;
            }
        }

        /// <summary>C: one row of big numbers with small labels.</summary>
        private void RecordCutaway(Rectangle r, DigMetaState meta)
        {
            (string label, string value, Color color)[] stats =
            {
                ("DEBT PAID", $"{meta.DebtPaid}/{meta.DebtTotal}", DigUiPalette.Gold),
                ("BEST DEPTH", $"{meta.BestDepthMetres}M", DigUiPalette.Ink),
                ("SHIFTS", meta.Runs.ToString(), DigUiPalette.Ink),
            };
            int x = r.X;
            foreach (var s in stats)
            {
                _ui.Text(s.label, new Vector2(x, r.Y), DigUiPalette.Dim, 1);
                _ui.Font.Draw(_batch, s.value, new Vector2(x, r.Y + 16), s.color, 4);
                x += Math.Max(140, (int)DigPixelFont.Measure(s.value, 4).X + 40);
            }
            _ui.Rect(new Rectangle(r.X, r.Y + 58, Math.Max(0, x - r.X - 40), 2), DigUiPalette.SteelDark);
            _ui.Rect(new Rectangle(r.X, r.Y + 58, (int)(Math.Max(0, x - r.X - 40) * DebtShare(meta)), 2), DigUiPalette.Orange);
        }

        private static float DebtShare(DigMetaState meta) =>
            meta.DebtTotal <= 0 ? 1f : MathHelper.Clamp(meta.DebtPaid / (float)meta.DebtTotal, 0f, 1f);

        // ---------- look primitives ----------

        /// <summary>B: the terminal's machine casing (steel, bolts, a status lamp) around a dark amber screen; returns
        /// the screen area.</summary>
        private Rectangle TerminalCasing(string header)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(12, 12, 14));
            var casing = new Rectangle(60, 14, 1160, 692);
            _ui.Plate(casing, 1f, new Color(58, 60, 64));
            var screenArea = new Rectangle(100, 44, 1080, 590);
            _ui.Rect(new Rectangle(screenArea.X - 8, screenArea.Y - 8, screenArea.Width + 16, screenArea.Height + 16), DigUiPalette.Edge);
            _ui.Rect(screenArea, TermBack);
            _ui.Rect(new Rectangle(screenArea.X, screenArea.Y, screenArea.Width, 3), new Color(40, 28, 14));
            _ui.Font.Draw(_batch, header, new Vector2(screenArea.X + 28, screenArea.Y + 16), DigUiPalette.AmberDim, 1);
            _ui.Rect(new Rectangle(screenArea.X + 24, screenArea.Y + 30, screenArea.Width - 48, 1), TermLine);
            // Status lamp and a maker's plate on the casing's lower lip.
            _ui.Disc(new Rectangle(casing.Right - 52, casing.Bottom - 36, 14, 14), DigUiPalette.Edge);
            _ui.Disc(new Rectangle(casing.Right - 50, casing.Bottom - 34, 10, 10), DigUiPalette.Mint);
            return screenArea;
        }

        /// <summary>B: a terminal menu row: "> LABEL" with a blinking cursor when selected (inverse amber bar).</summary>
        private void TerminalRow(Rectangle r, string label, bool selected, float time, float alpha = 1f)
        {
            if (selected)
            {
                _ui.Rect(r, DigUiPalette.Amber * alpha);
                _ui.Font.Draw(_batch, "> " + label.ToUpperInvariant(), new Vector2(r.X + 12, r.Center.Y - 7), TermBack * alpha, 2);
                if (((int)(time * 2.5f)) % 2 == 0)
                    _ui.Rect(new Rectangle(r.X + 16 + (int)DigPixelFont.Measure("> " + label, 2).X, r.Center.Y - 7, 10, 14), TermBack * alpha);
            }
            else _ui.Font.Draw(_batch, "  " + label.ToUpperInvariant(), new Vector2(r.X + 12, r.Center.Y - 7), DigUiPalette.Amber * (0.85f * alpha), 2);
        }

        /// <summary>B: a text gauge "[#####.....]" in amber blocks.</summary>
        private void TextGauge(Vector2 at, float fraction, int cells)
        {
            int lit = (int)MathF.Round(MathHelper.Clamp(fraction, 0f, 1f) * cells);
            _ui.Font.Draw(_batch, "[", at, DigUiPalette.AmberDim, 2);
            for (int i = 0; i < cells; i++)
                _ui.Rect(new Rectangle((int)at.X + 14 + i * 9, (int)at.Y + 2, 7, 10), i < lit ? DigUiPalette.Amber : TermLine);
            _ui.Font.Draw(_batch, "]", at + new Vector2(16 + cells * 9, 0), DigUiPalette.AmberDim, 2);
        }

        /// <summary>C: a text-only menu row; the selected one gets an orange block and bright text.</summary>
        private void MinimalRow(Rectangle r, string label, bool selected, float alpha = 1f)
        {
            string text = label.ToUpperInvariant();
            int scale = DigUiPainter.FitScale(text, r.Width - 40, 3);
            if (selected) _ui.Rect(new Rectangle(r.X, r.Y + 6, 12, r.Height - 12), DigUiPalette.Orange * alpha);
            _ui.Font.Draw(_batch, text, new Vector2(r.X + 28, r.Center.Y - scale * 7 / 2f), (selected ? DigUiPalette.Ink : DigUiPalette.Dim) * alpha, scale);
        }

        /// <summary>C: a solid orange button with dark bold text.</summary>
        private void BigButton(Rectangle r, string label, bool selected, float alpha = 1f)
        {
            _ui.Rect(r, (selected ? DigUiPalette.Orange : DigUiPalette.OrangeDark) * alpha);
            int scale = DigUiPainter.FitScale(label, r.Width - 30, 4);
            _ui.Font.DrawCentered(_batch, label, r.Center.ToVector2(), Black * alpha, scale);
        }

        /// <summary>The device-aware prompt row along the bottom, styled per look.</summary>
        private void PromptBar(ECS_Base.Mechanics.UI.Components.UIKeyHint[] hints, DigFrontStyle style)
        {
            switch (style)
            {
                case DigFrontStyle.B:
                    _ui.Prompts(hints, new Vector2(640, 668), DigUiPalette.Ink, 2);
                    break;
                case DigFrontStyle.C:
                    _ui.Prompts(hints, new Vector2(400, 700), DigUiPalette.Dim, 2);
                    break;
                default:
                    _ui.Rect(new Rectangle(0, 684, 1280, 36), Color.Black * 0.6f);
                    _ui.Prompts(hints, new Vector2(640, 702), DigUiPalette.Ink, 2);
                    break;
            }
        }

        private void Menu(DigScreen screen, string[] rows, int selected, DigFrontStyle style)
        {
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(screen, i, style), rows[i], selected == i);
        }

        // ---------- shop item art ----------

        /// <summary>Draws an upgrade's item icon centred on <paramref name="center"/>, about <paramref name="size"/> px.</summary>
        private void UpgradeIcon(DigUpgrade u, Point center, int size, float alpha = 1f, Color? mono = null)
        {
            string[] mask;
            DigShopItemType? ware = null;
            bool relic = false;
            Color main = new Color(206, 210, 222);
            switch (u.Id)
            {
                case "pick": mask = DigSprites.IconPick; break;
                case "cable": mask = DigSprites.IconGrapple; break;
                case "drill": ware = DigShopItemType.DrillMod; mask = DigSpritePalettes.WareMask(ware.Value); break;
                case "hull": ware = DigShopItemType.ReinforcedSuit; mask = DigSpritePalettes.WareMask(ware.Value); break;
                case "lantern": ware = DigShopItemType.LanternOil; mask = DigSpritePalettes.WareMask(ware.Value); break;
                case "satchel": ware = DigShopItemType.SatchelStrap; mask = DigSpritePalettes.WareMask(ware.Value); break;
                case "bombs": ware = DigShopItemType.BombPack; mask = DigSpritePalettes.WareMask(ware.Value); break;
                case DigUpgrades.FuelTankId: mask = DigSprites.IconDrill; main = DigUiPalette.Amber; break;
                case "secondwind": mask = DigSprites.Relic; relic = true; break;
                default: mask = DigSprites.IconIron; break;
            }
            int cols = mask[0].Length, rows = mask.Length;
            int scale = Math.Max(1, size / Math.Max(cols, rows));
            var at = new Vector2(center.X - cols * scale / 2, center.Y - rows * scale / 2);
            if (mono.HasValue) { _ui.Icon(mask, "mono-" + u.Id, at, scale, mono.Value, alpha); return; }
            if (relic) _ui.Sprite(mask, "relic", DigSpriteFamily.Relic, 0, at, scale, alpha);
            else if (ware.HasValue) _ui.Sprite(mask, "ware-" + ware.Value, DigSpriteFamily.Ware, (int)ware.Value, at, scale, alpha);
            else _ui.Icon(mask, "shop-" + u.Id, at, scale, main, alpha);
        }

        /// <summary>A small padlock (locked-by-license state).</summary>
        private void Padlock(Point at, int s, Color color)
        {
            _ui.Frame(new Rectangle(at.X + s, at.Y, s * 3, s * 3), color, Math.Max(1, s / 2 + 1));
            _ui.Rect(new Rectangle(at.X, at.Y + s * 2, s * 5, s * 3), color);
            _ui.Rect(new Rectangle(at.X + s * 2, at.Y + s * 3, s, s), DigUiPalette.Edge);
        }

        /// <summary>The state of an upgrade in the shop, in plain words.</summary>
        private static (string text, Color color, bool locked, bool maxed, bool afford) ShopState(DigMetaState meta, DigUpgrade u)
        {
            int cost = DigRunRules.NextCost(meta, u);
            bool licensed = DigLicenses.Has(meta, u.License);
            if (!licensed) return ($"NEEDS {DigLicenses.Info(u.License)?.Name} LICENSE", DigUiPalette.Dim, true, false, false);
            if (cost < 0) return ("FULLY UPGRADED", DigUiPalette.Mint, false, true, false);
            var currency = DigRunRules.NextCurrency(meta, u); // gems:resource prices some lines in gems (DigEconomy)
            bool afford = DigEconomy.Balance(meta, currency) >= cost;
            string price = $"{cost} {(currency == DigCurrency.Relic ? (cost == 1 ? "RELIC" : "RELICS") : DigEconomy.CurrencyName(currency))}";
            return (price, afford ? DigUiPalette.Gold : DigUiPalette.Bad, false, false, afford);
        }

        private static string LastShiftOutcome(DigRunReport report) =>
            report == null ? "NONE YET" : report.Outcome == "DIED" ? "DIED" : report.Outcome;
    }
}
