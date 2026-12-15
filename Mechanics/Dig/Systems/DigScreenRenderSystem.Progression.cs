using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Hub pieces for plan step 3 (licenses, milestones, standing, tunneller). Plate/text placeholders in Dig's UI
    /// style; art wanted is listed in the step 3 report (cell / crew bunk / trustee room backdrops, warden portrait,
    /// license badges, tunneller portrait, padlock icon).
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        /// <summary>The hub room by standing: CELL (bricks and bars), WORK CREW (barracks: bunks, a lamp, no bars),
        /// TRUSTEE (wood panelling, a barred window with daylight, a rug).</summary>
        private void HubBackdrop(int standing)
        {
            if (standing >= 2)
            {
                _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(46, 34, 28));
                for (int y = 0; y < 640; y += 24)
                {
                    int shade = (y / 24 % 3) * 4;
                    _ui.Rect(new Rectangle(0, y + 1, 1280, 22), new Color(70 + shade, 50 + shade, 38 + shade));
                }
                // A window with daylight (the first one since the sentence began), bars and all.
                var window = new Rectangle(912, 594, 330, 40);
                _ui.Rect(new Rectangle(window.X - 6, window.Y - 6, window.Width + 12, window.Height + 12), new Color(30, 22, 18));
                _ui.Rect(window, new Color(120, 170, 205));
                _ui.Rect(new Rectangle(window.X, window.Bottom - 12, window.Width, 12), new Color(150, 190, 215));
                for (int x = window.X + 30; x < window.Right; x += 40) _ui.Rect(new Rectangle(x, window.Y, 4, window.Height), new Color(40, 40, 46));
                _ui.Rect(new Rectangle(0, 640, 1280, 80), new Color(52, 30, 26));
                _ui.Rect(new Rectangle(320, 648, 640, 60), new Color(120, 40, 36)); // the rug
                _ui.Rect(new Rectangle(330, 656, 620, 44), new Color(150, 64, 48));
                return;
            }
            _ui.Rect(new Rectangle(0, 0, 1280, 720), standing == 1 ? new Color(34, 32, 30) : new Color(30, 30, 36));
            for (int y = 0; y < 640; y += 20)
            {
                int offset = (y / 20 % 2) * 30;
                for (int x = -offset; x < 1280; x += 60)
                {
                    int shade = (Math.Abs(x * 7 + y * 13) / 60 % 3) * 3;
                    var brick = standing == 1 ? new Color(52 + shade, 46 + shade, 40 + shade) : new Color(40 + shade, 41 + shade, 48 + shade);
                    _ui.Rect(new Rectangle(x + 2, y + 2, 56, 16), brick);
                }
            }
            _ui.Rect(new Rectangle(0, 640, 1280, 80), new Color(22, 22, 26));
            _ui.Hazard(new Rectangle(0, 636, 1280, 6));
            if (standing == 0)
            {
                for (int x = 300; x < 880; x += 40) _ui.Rect(new Rectangle(x, 84, 6, 552), new Color(18, 18, 22, 160)); // bars behind the board
                return;
            }
            // Work crew barracks: a bunk frame low on the left, a hanging lamp, a crew roster tag; no bars.
            var bunk = new Rectangle(24, 648, 260, 64);
            _ui.Rect(bunk, new Color(60, 64, 70));
            _ui.Rect(new Rectangle(bunk.X + 6, bunk.Y + 8, bunk.Width - 12, 18), new Color(110, 96, 70));
            _ui.Rect(new Rectangle(bunk.X + 6, bunk.Y + 38, bunk.Width - 12, 18), new Color(110, 96, 70));
            _ui.Rect(new Rectangle(1240, 76, 2, 40), new Color(60, 60, 64));
            _ui.Rect(new Rectangle(1228, 114, 26, 10), DigUiPalette.Amber);
            _ui.Rect(new Rectangle(1150, 124, 182, 400), new Color(255, 200, 110, 14));
        }

        private static string RewardSummary(DigMilestone m)
        {
            var parts = new List<string>();
            foreach (var r in m.Rewards) parts.Add(r.Text);
            return string.Join(", ", parts);
        }

        /// <summary>TUNNELLER and START AT, side by side above START SHIFT.</summary>
        private void HubTunnelRows(DigScreenComponent screen, DigMetaState meta)
        {
            var tunnel = DigMenus.Row(DigScreen.Hub, DigMenus.HubTunnelIndex);
            bool open = DigShortcuts.Open(meta);
            bool sel = screen.MenuIndex == DigMenus.HubTunnelIndex;
            _ui.Plate(tunnel, 1f, sel ? new Color(70, 54, 38) : open ? (Color?)null : new Color(30, 30, 34), rivets: false);
            if (sel) _ui.Frame(tunnel, DigUiPalette.Orange, 2);
            string label = open ? "TUNNELLER" : "TUNNELLER: LOCKED";
            _ui.Text(label, new Vector2(tunnel.X + 12, tunnel.Y + 7), sel ? DigUiPalette.Hazard : open ? DigUiPalette.Ink : DigUiPalette.Dim, DigUiPainter.FitScale(label, tunnel.Width - 24, 2));
            string sub = !open ? "OPENS WITH THE WORK CREW"
                : DigShortcuts.Project(meta) is DigShortcut p ? $"{p.Name}: {meta.TunnelGold}/{p.Gold}G {meta.TunnelIron}/{p.Iron} IRON"
                : meta.Shortcuts >= DigShortcuts.All.Count ? "EVERY SHORTCUT DUG" : "NEXT ROUTE NOT OPEN YET";
            _ui.Text(sub, new Vector2(tunnel.X + 12, tunnel.Y + 27), DigUiPalette.Dim, 1);

            var startAt = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartAtIndex);
            bool any = meta.Shortcuts > 0;
            bool selStart = screen.MenuIndex == DigMenus.HubStartAtIndex;
            _ui.Plate(startAt, 1f, selStart ? new Color(70, 54, 38) : any ? (Color?)null : new Color(30, 30, 34), rivets: false);
            if (selStart) _ui.Frame(startAt, DigUiPalette.Orange, 2);
            var biome = DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)];
            string start = $"START: {biome.Name}";
            _ui.Text(start, new Vector2(startAt.X + 12, startAt.Y + 7), any ? biome.Accent : DigUiPalette.Dim, DigUiPainter.FitScale(start, startAt.Width - 24, 2));
            _ui.Text(any ? "LEFT / RIGHT: CHANGE" : "NO SHORTCUTS YET", new Vector2(startAt.X + 12, startAt.Y + 27), DigUiPalette.Dim, 1);
        }

        /// <summary>Left column under the workshop: the pickaxe and every license, held or locked (with the milestone that grants it).</summary>
        private void LicenseBoard(DigMetaState meta)
        {
            var board = new Rectangle(24, 440, 260, 190);
            _ui.HeaderPlate(board, "LICENSES");
            int y = board.Y + _ui.HeaderHeight() + 8;
            Line("PICKAXE", "ISSUED", DigUiPalette.Mint);
            foreach (var l in DigLicenses.All)
            {
                bool held = DigLicenses.Has(meta, l.License);
                string state = held ? (l.ToolBuilt ? "ISSUED" : "ISSUED*") : WhereFrom(l.License);
                Line(l.Name, state, held ? DigUiPalette.Mint : DigUiPalette.Bad);
            }
            if (DigLicenses.Has(meta, DigLicense.Scanner) && DigLicenses.Info(DigLicense.Scanner)?.ToolBuilt == false) _ui.Text("*TOOL NOT BUILT YET", new Vector2(board.X + 14, board.Bottom - 14), DigUiPalette.Dim, 1);

            void Line(string name, string state, Color color)
            {
                bool locked = color == DigUiPalette.Bad;
                _ui.Rect(new Rectangle(board.X + 12, y + 2, 10, 10), locked ? DigUiPalette.Edge : color);
                _ui.Text(name, new Vector2(board.X + 30, y), locked ? DigUiPalette.Dim : DigUiPalette.Ink, 2);
                _ui.TextRight(state, new Vector2(board.Right - 12, y + 3), locked ? DigUiPalette.Dim : color, 1);
                y += 26;
            }
        }

        private static string WhereFrom(DigLicense license)
        {
            foreach (var m in DigMilestones.All)
                foreach (var r in m.Rewards)
                    if (r.Kind == DigRewardKind.License && r.License == license)
                        return m.AfterShifts > 0 ? "AFTER 1 SHIFT" : $"AT {m.Percent}% DEBT";
            return "LOCKED";
        }

        /// <summary>The front pending warden card (one at a time; the flow pops it on confirm).</summary>
        private void WardenCard(DigScreenComponent screen, DigMetaState meta)
        {
            var card = DigMilestones.Card(meta.PendingCards[0]);
            float fade = MathHelper.Clamp(screen.ScreenTime * 4f, 0f, 1f);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, (int)(170 * fade)));
            var panel = DigMenus.CardPanel;
            _ui.HeaderPlate(panel, "FROM THE WARDEN'S DESK", fade, 3);
            var lines = DigPixelFont.Wrap(card.Message, panel.Width - 128, 2);
            const int height = 262; // 4 message lines + 2 rewards fit (every card in the table does)
            var paper = new Rectangle(panel.X + 24, panel.Y + _ui.HeaderHeight(3) + 14, panel.Width - 48, height);
            _ui.Paper(paper, fade, 26);
            _ui.Font.Draw(_batch, card.Title, new Vector2(paper.X + 50, paper.Y + 10), DigUiPalette.Stamp * fade, DigUiPainter.FitScale(card.Title, paper.Width - 70, 3));
            int y = paper.Y + 52;
            for (int i = 0; i < lines.Count && i < 4; i++, y += 26) _ui.Font.Draw(_batch, lines[i], new Vector2(paper.X + 50, y), DigUiPalette.PaperInk * fade, 2);
            y += 8;
            foreach (var reward in card.Rewards)
            {
                _ui.Font.Draw(_batch, "+ " + reward, new Vector2(paper.X + 50, y), new Color(30, 120, 70) * fade, DigUiPainter.FitScale("+ " + reward, paper.Width - 70, 2));
                y += 26;
            }
            _ui.Stamp("APPROVED", new Vector2(paper.Right - 110, paper.Bottom - 40), 3, -0.15f, DigUiPalette.StampGreen * (0.8f * fade));
            string more = meta.PendingCards.Count > 1 ? $"CONTINUE  ({meta.PendingCards.Count - 1} MORE)" : "CONTINUE";
            var button = DigMenus.CardButton;
            _ui.MenuRow(button, more, true, fade);
        }

        /// <summary>The tunneller: the current project (gold and iron bars), PAY IRON, DIVERT GOLD, BACK.</summary>
        private void TunnellerPanel(DigScreenComponent screen, DigMetaState meta)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 160));
            var panel = DigMenus.TunnelPanel;
            _ui.HeaderPlate(panel, "THE TUNNELLER", 1f, 3);
            var paper = new Rectangle(panel.X + 24, panel.Y + _ui.HeaderHeight(3) + 12, panel.Width - 48, 270);
            _ui.Paper(paper, 1f, 26);
            int y = paper.Y + 10;
            var project = DigShortcuts.Project(meta);
            string say = project != null
                ? $"\"A TUNNEL TO {project.Name}? PAY ME IN GOLD AND IRON. A BIT EACH SHIFT IS FINE. I DON'T FORGET A DEBT.\""
                : meta.Shortcuts >= DigShortcuts.All.Count ? "\"THAT'S EVERY SHAFT I KNOW. GO ON, DROP IN WHERE YOU LIKE.\""
                : "\"NEXT ROUTE ISN'T SAFE YET. PAY DOWN YOUR DEBT AND ASK AGAIN.\"";
            var lines = DigPixelFont.Wrap(say, paper.Width - 80, 2);
            foreach (var line in lines) { _ui.Font.Draw(_batch, line, new Vector2(paper.X + 50, y), DigUiPalette.PaperInk, 2); y += 24; }
            y += 6;
            if (project != null)
            {
                Bar("GOLD", meta.TunnelGold, project.Gold, DigUiPalette.Gold);
                Bar("IRON", meta.TunnelIron, project.Iron, DigUiPalette.Iron);
            }
            string owned = meta.Shortcuts == 0 ? "SHORTCUTS: NONE" : $"SHORTCUTS: {meta.Shortcuts} (START AT {DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name})";
            _ui.Font.Draw(_batch, owned, new Vector2(paper.X + 50, paper.Bottom - 28), new Color(100, 86, 74), DigUiPainter.FitScale(owned, paper.Width - 70, 2));

            string[] rows =
            {
                project == null ? "PAY IRON: -" : DigShortcuts.IronOwed(meta) <= 0 ? "IRON PAID IN FULL" : $"PAY IRON: {Math.Min(meta.Iron, DigShortcuts.IronOwed(meta))} OF {DigShortcuts.IronOwed(meta)} OWED",
                $"DIVERT GOLD: {meta.TunnelDivert}%",
                "BACK",
            };
            for (int i = 0; i < rows.Length; i++) _ui.MenuRow(DigMenus.TunnelRow(i), rows[i], screen.TunnelIndex == i);
            _ui.TextCentered("AT CLOCK-OUT, DIVERTED GOLD PAYS THE TUNNEL INSTEAD OF THE DEBT", new Vector2(640, panel.Bottom - 12), DigUiPalette.Dim, 1);

            void Bar(string label, int have, int need, Color color)
            {
                _ui.Font.Draw(_batch, label, new Vector2(paper.X + 50, y + 2), DigUiPalette.PaperInk, 2);
                var r = new Rectangle(paper.X + 120, y, paper.Width - 280, 18);
                _ui.Rect(r, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.SteelDark);
                _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, (int)((r.Width - 4) * MathHelper.Clamp(have / (float)Math.Max(1, need), 0f, 1f)), r.Height - 4), color);
                _ui.Font.DrawRight(_batch, $"{have}/{need}", new Vector2(paper.Right - 24, y + 2), DigUiPalette.PaperInk, 2);
                y += 28;
            }
        }
    }
}
