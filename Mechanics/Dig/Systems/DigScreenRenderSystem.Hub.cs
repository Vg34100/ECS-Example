using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The start-shift hub and its workshop shop in the three looks (<see cref="DigFrontStyle"/>). Every look shows the
    /// same things: the upgrades as shop items (icon, name, one plain line, rank pips, price or owned/locked state), a
    /// detail area for the selected item, the wallet, the inmate record, the last shift, the tunneller and START AT,
    /// START SHIFT and TITLE. Rows come from DigMenus.Row(Hub, i, look), so what is drawn is what the flow hit-tests
    /// (arrows move spatially through the grid). Warden cards and the tunneller draw over every look.
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        private void DrawHub(DigScreenComponent screen, DigMetaState meta, DigFrontStyle style)
        {
            switch (style)
            {
                case DigFrontStyle.B: HubTerminal(screen, meta); break;
                case DigFrontStyle.C: HubCutaway(screen, meta); break;
                default: HubPainted(screen, meta); break;
            }
            if (meta.PendingCards != null && meta.PendingCards.Count > 0) WardenCard(screen, meta);
            else if (screen.Tunneller) TunnellerPanel(screen, meta);
            else PromptBar(DigPrompts.Hub(DigPrompts.Pad, screen.MenuIndex == DigMenus.HubStartAtIndex), style);
        }

        private static float HubNoticeY(DigFrontStyle style) => style switch { DigFrontStyle.B => 612f, DigFrontStyle.C => 664f, _ => 466f };

        private DigUpgrade Selected(DigScreenComponent screen) =>
            screen.MenuIndex >= 0 && screen.MenuIndex < DigUpgrades.All.Count ? DigUpgrades.All[screen.MenuIndex] : null;

        // ---------- A: painted room, riveted steel shop cards ----------
        private void HubPainted(DigScreenComponent screen, DigMetaState meta)
        {
            int standing = DigMilestones.Standing(meta);
            HubBackdrop(standing);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), Color.Black * 0.3f);
            DebtBar(meta, standing);

            for (int i = 0; i < DigUpgrades.All.Count; i++)
            {
                var u = DigUpgrades.All[i];
                var r = DigMenus.Row(DigScreen.Hub, i, DigFrontStyle.A);
                bool sel = screen.MenuIndex == i;
                var state = ShopState(meta, u);
                _ui.Plate(r, 1f, sel ? new Color(74, 58, 42) : state.locked ? new Color(32, 32, 36) : (Color?)null, rivets: false);
                if (sel) _ui.Frame(r, DigUiPalette.Orange, 3);
                // Full cards up to 9 items; with more the grid packs shorter (and narrower) cards: a smaller icon
                // well, the description only while there is room for it (the detail panel always has it).
                bool compact = r.Height < 110;
                _ui.Text(u.Name, new Vector2(r.X + 10, r.Y + (compact ? 7 : 9)), sel ? DigUiPalette.Hazard : state.locked ? DigUiPalette.Dim : DigUiPalette.Ink, DigUiPainter.FitScale(u.Name, r.Width - 20, 2));
                int wellSize = compact ? 34 : 50;
                var well = new Rectangle(r.X + 10, r.Y + (compact ? 25 : 30), wellSize, wellSize);
                _ui.Inset(well);
                UpgradeIcon(u, well.Center, compact ? 24 : 36, state.locked ? 0.35f : 1f);
                if (state.locked) Padlock(new Point(well.Right - 13, well.Bottom - 15), 2, DigUiPalette.Bad);
                int pip = compact ? 10 : 12;
                Pips(new Point(well.Right + 10, well.Y + 2), meta.RankOf(u.Id), u.MaxRank, Math.Min(pip, (r.Right - well.Right - 20) / Math.Max(1, u.MaxRank) - 4));
                int textW = r.Right - well.Right - 20;
                int maxLines = compact ? (textW >= 110 ? 2 : 0) : 3;
                var lines = DigPixelFont.Wrap(u.Description.ToUpperInvariant(), compact ? textW - 18 : textW, 1);
                for (int l = 0; l < lines.Count && l < maxLines; l++)
                {
                    string line = lines[l];
                    if (l == maxLines - 1 && lines.Count > maxLines) line = line.TrimEnd(',', '.', ' ') + "..."; // cut short: the detail panel has it all
                    _ui.Text(line, new Vector2(well.Right + 10, well.Y + pip + 8 + l * 10), DigUiPalette.Dim, 1);
                }
                int footer = compact ? 24 : 30;
                _ui.Rect(new Rectangle(r.X + 8, r.Bottom - footer, r.Width - 16, 2), DigUiPalette.SteelDark);
                _ui.TextRight(state.text, new Vector2(r.Right - 10, r.Bottom - footer + 8), state.color, DigUiPainter.FitScale(state.text, r.Width - 20, 2));
            }

            // Detail: the wallet and the selected item.
            var detail = new Rectangle(652, 96, 300, 364);
            _ui.HeaderPlate(detail, "WORKSHOP");
            int y = detail.Y + _ui.HeaderHeight() + 10;
            Wallet(new Point(detail.X + 14, y), meta, DigUiPalette.Ink);
            ItemDetail(new Rectangle(detail.X + 12, y + 40, detail.Width - 24, detail.Bottom - y - 52), Selected(screen), meta, DigFrontStyle.A);

            RecordPainted(new Rectangle(966, 96, 290, 190), meta);
            var last = new Rectangle(966, 298, 290, 162);
            _ui.HeaderPlate(last, "LAST SHIFT");
            LastShiftLines(new Rectangle(last.X + 12, last.Y + _ui.HeaderHeight() + 8, last.Width - 24, 110), meta, DigUiPalette.Ink, DigUiPalette.Dim, 1);

            HubTunnelRows(screen, meta, DigFrontStyle.A);
            LicenseStrip(new Rectangle(24, 542, 612, 138), meta);
            var start = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex, DigFrontStyle.A);
            HazardStart(start, screen.MenuIndex == DigMenus.HubStartIndex);
            var order = new Rectangle(652, 558, 604, 80);
            _ui.Plate(order, 1f, null, rivets: false);
            WorkOrderLines(new Rectangle(order.X + 14, order.Y + 10, order.Width - 28, order.Height - 16), meta, DigUiPalette.Ink, DigUiPalette.Dim);
            var back = DigMenus.Row(DigScreen.Hub, DigMenus.HubTitleIndex, DigFrontStyle.A);
            bool backSel = screen.MenuIndex == DigMenus.HubTitleIndex;
            _ui.Plate(back, 1f, backSel ? new Color(70, 54, 38) : (Color?)null, rivets: false);
            if (backSel) _ui.Frame(back, DigUiPalette.Orange, 2);
            _ui.TextCentered("BACK TO TITLE", back.Center.ToVector2(), backSel ? DigUiPalette.Hazard : DigUiPalette.Dim, 2);
        }

        private void DebtBar(DigMetaState meta, int standing)
        {
            _ui.Plate(new Rectangle(0, 0, 1280, 76));
            _ui.Tag(new Rectangle(24, 14, 400, 34));
            _ui.Font.Draw(_batch, $"{DigMilestones.HubName(standing)}   SENT. {meta.Sentence}", new Vector2(54, 24), DigUiPalette.HazardDark, 2);
            _ui.Text($"STANDING: {DigMilestones.StandingName(standing)}", new Vector2(56, 54), standing == 2 ? DigUiPalette.Mint : standing == 1 ? DigUiPalette.Amber : DigUiPalette.Dim, 1);
            var bar = new Rectangle(640, 14, 600, 30);
            _ui.Rect(bar, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(bar.X + 2, bar.Y + 2, bar.Width - 4, bar.Height - 4), DigUiPalette.SteelDark);
            _ui.Hazard(new Rectangle(bar.X + 2, bar.Y + 2, (int)((bar.Width - 4) * DebtShare(meta)), bar.Height - 4));
            MilestoneTicks(bar, meta, DigUiPalette.Orange, DigUiPalette.Edge);
            var debtText = $"DEBT PAID {meta.DebtPaid} / {meta.DebtTotal}";
            var dsize = DigPixelFont.Measure(debtText, 2);
            _ui.Rect(new Rectangle((int)(bar.Center.X - dsize.X / 2 - 8), bar.Y + 5, (int)dsize.X + 16, 20), DigUiPalette.HazardDark);
            _ui.TextCentered(debtText, bar.Center.ToVector2(), DigUiPalette.Ink, 2);
            string nextLine = NextMilestoneLine(meta);
            _ui.TextRight(nextLine, new Vector2(bar.Right, 56), DigUiPalette.Amber, DigUiPainter.FitScale(nextLine, 600, 1));
        }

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

        private void Wallet(Point at, DigMetaState meta, Color ink)
        {
            _ui.Icon(Presentation.Sprites.DigSprites.IconIron, "iron", new Vector2(at.X, at.Y), 3, DigUiPalette.Iron);
            _ui.Text($"{meta.Iron} IRON", new Vector2(at.X + 32, at.Y + 5), DigUiPalette.Iron, 2);
            _ui.Sprite(Presentation.Sprites.DigSprites.Relic, "relic", Presentation.Sprites.DigSpriteFamily.Relic, 0, new Vector2(at.X + 150, at.Y + 2), 3);
            _ui.Text($"{meta.Relics} RELICS", new Vector2(at.X + 172, at.Y + 5), DigUiPalette.Mint, 2);
            if (DigEconomy.GemModeOf(meta) == DigGemMode.Resource) // gems:resource (DigEconomy): banked gems too
                _ui.Text($"{meta.Gems} GEMS", new Vector2(at.X + 290, at.Y + 5), DigClarityRules.Gem, 2);
            _ = ink;
        }

        /// <summary>The selected item, spelled out: big icon, name, what it does, rank, price or why it is locked,
        /// and the buy prompt. With nothing selected, a short line on how the workshop works.</summary>
        private void ItemDetail(Rectangle r, DigUpgrade u, DigMetaState meta, DigFrontStyle style)
        {
            Color ink = style == DigFrontStyle.B ? DigUiPalette.Amber : DigUiPalette.Ink;
            Color dim = style == DigFrontStyle.B ? DigUiPalette.AmberDim : DigUiPalette.Dim;
            bool shadow = style != DigFrontStyle.B;
            if (u == null)
            {
                var help = DigPixelFont.Wrap("UPGRADES BOUGHT HERE STAY WITH YOU FOR EVERY SHIFT. IRON BUYS MOST OF THEM; RELICS BUY SECOND WIND.", r.Width, 2);
                for (int i = 0; i < help.Count; i++) _ui.Text(help[i], new Vector2(r.X, r.Y + i * 22), dim, 2, shadow);
                return;
            }
            var state = ShopState(meta, u);
            var well = new Rectangle(r.X, r.Y, 96, 96);
            if (style == DigFrontStyle.B) _ui.Frame(well, TermLine, 2); else _ui.Inset(well);
            UpgradeIcon(u, well.Center, 72, state.locked ? 0.4f : 1f);
            int x = well.Right + 14;
            _ui.Text(u.Name, new Vector2(x, r.Y + 4), ink, DigUiPainter.FitScale(u.Name, r.Right - x, 3), shadow);
            int rank = meta.RankOf(u.Id);
            _ui.Text($"RANK {rank} / {u.MaxRank}", new Vector2(x, r.Y + 34), dim, 2, shadow);
            if (style == DigFrontStyle.B) TextGauge(new Vector2(x, r.Y + 58), rank / (float)Math.Max(1, u.MaxRank), u.MaxRank * 2);
            else Pips(new Point(x, r.Y + 58), rank, u.MaxRank, 16);
            int y = well.Bottom + 14;
            foreach (var line in DigPixelFont.Wrap(u.Description.ToUpperInvariant() + ".", r.Width, 2))
            {
                _ui.Text(line, new Vector2(r.X, y), ink, 2, shadow);
                y += 22;
            }
            y += 6;
            if (state.locked)
            {
                Padlock(new Point(r.X, y), 3, DigUiPalette.Bad);
                foreach (var line in DigPixelFont.Wrap($"{state.text}: {WhereFrom(u.License)}", r.Width - 26, 2)) { _ui.Text(line, new Vector2(r.X + 26, y), DigUiPalette.Bad, 2, shadow); y += 22; }
            }
            else if (state.maxed) _ui.Text("FULLY UPGRADED", new Vector2(r.X, y), DigUiPalette.Mint, 2, shadow);
            else
            {
                _ui.Text("NEXT RANK", new Vector2(r.X, y + 4), dim, 1, shadow);
                _ui.Text(state.text, new Vector2(r.X + 70, y), state.color, 2, shadow);
                if (!state.afford) _ui.Text("NOT ENOUGH IN THE BANK", new Vector2(r.X, y + 22), DigUiPalette.Bad, 1, shadow);
                else _ui.Prompts(new[] { DigPrompts.Confirm(DigPrompts.Pad, "BUY") }, new Vector2(r.X + 50, y + 32), ink, 2);
            }
        }

        private void Pips(Point at, int rank, int max, int size)
        {
            for (int p = 0; p < max; p++)
            {
                var pip = new Rectangle(at.X + p * (size + 4), at.Y, size, size);
                _ui.Rect(pip, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(pip.X + 2, pip.Y + 2, size - 4, size - 4), p < rank ? DigUiPalette.Orange : DigUiPalette.SteelDark);
            }
        }

        private void LastShiftLines(Rectangle r, DigMetaState meta, Color ink, Color dim, int scale)
        {
            var report = meta.LastRun;
            bool shadow = ink != DigUiPalette.Amber;
            if (report == null) { _ui.Text("NO SHIFTS WORKED YET", new Vector2(r.X, r.Y), dim, 2, shadow); return; }
            bool good = report.Outcome == "EXTRACTED";
            _ui.Text(LastShiftOutcome(report), new Vector2(r.X, r.Y), good ? DigUiPalette.Mint : DigUiPalette.Bad, 2, shadow);
            int y = r.Y + 26;
            void L(string label, string value)
            {
                _ui.Text(label, new Vector2(r.X, y + 2), dim, scale, shadow);
                _ui.TextRight(value, new Vector2(r.Right, y), ink, 2, shadow);
                y += 22;
            }
            L("BANKED / LOST", $"{report.GoldBanked} / {report.GoldLost}");
            L("IRON / RELICS", $"{report.IronBanked} / {report.RelicsBanked}");
            L("DEPTH / TIME", $"{report.DepthMetres}M / {Clock(report.Seconds)}");
            if (!good && !string.IsNullOrEmpty(report.Cause)) L("CAUSE", report.Cause.ToUpperInvariant());
        }

        private void WorkOrderLines(Rectangle r, DigMetaState meta, Color ink, Color dim)
        {
            bool shadow = ink != DigUiPalette.Amber;
            int firstLevel = DigShortcuts.StartLevel(meta);
            string shiftLine = firstLevel == 0 ? $"NEXT SHIFT: {DigShiftRules.LevelCount} LEVELS IN 3 BIOMES"
                : $"NEXT SHIFT: LEVELS {firstLevel + 1}-{DigShiftRules.LevelCount} (SHORTCUT)";
            _ui.Text(shiftLine, new Vector2(r.X, r.Y), ink, DigUiPainter.FitScale(shiftLine, r.Width, 2), shadow);
            _ui.Text("LIFTS: CLOCK OUT TO BANK, OR GO DEEPER FOR A DEPTH BONUS. EVERY 3RD LIFT IS A STATION.", new Vector2(r.X, r.Y + 26), dim, 1, shadow);
            _ui.Text("DYING LOSES WHAT YOU CARRY. RELICS AND NESTS OFF THE ROUTE PAY EXTRA.", new Vector2(r.X, r.Y + 40), dim, 1, shadow);
        }

        /// <summary>A: licenses as chips in two columns (held = lit, locked = where it comes from).</summary>
        private void LicenseStrip(Rectangle r, DigMetaState meta)
        {
            _ui.HeaderPlate(r, "LICENSES");
            int i = 0;
            Chip("PICKAXE", "ISSUED", true);
            foreach (var l in DigLicenses.All)
            {
                bool held = DigLicenses.Has(meta, l.License);
                Chip(l.Name, held ? (l.ToolBuilt ? "ISSUED" : "NOT BUILT") : WhereFrom(l.License), held);
            }

            void Chip(string name, string state, bool held)
            {
                int col = i % 2, row = i / 2;
                var c = new Rectangle(r.X + 12 + col * 298, r.Y + _ui.HeaderHeight() + 6 + row * 24, 290, 20);
                if (c.Bottom > r.Bottom - 4) { i++; return; }
                _ui.Rect(c, held ? new Color(28, 56, 46) : new Color(26, 26, 30));
                _ui.Rect(new Rectangle(c.X, c.Y, 4, c.Height), held ? DigUiPalette.Mint : DigUiPalette.Edge);
                _ui.Text(name, new Vector2(c.X + 10, c.Y + 3), held ? DigUiPalette.Ink : DigUiPalette.Dim, 2);
                _ui.TextRight(state, new Vector2(c.Right - 8, c.Y + 6), held ? DigUiPalette.Mint : DigUiPalette.Dim, 1);
                i++;
            }
        }

        private void HazardStart(Rectangle start, bool sel)
        {
            _ui.Rect(new Rectangle(start.X + 3, start.Y + 3, start.Width, start.Height), DigUiPalette.Shadow * 0.6f);
            _ui.Rect(start, DigUiPalette.Edge);
            _ui.Hazard(new Rectangle(start.X + 2, start.Y + 2, start.Width - 4, start.Height - 4), sel ? 1f : 0.55f);
            var label = new Rectangle(start.Center.X - 130, start.Y + 10, 260, start.Height - 20);
            _ui.Rect(label, DigUiPalette.HazardDark);
            _ui.TextCentered("START SHIFT", label.Center.ToVector2(), sel ? DigUiPalette.Hazard : DigUiPalette.Ink, 3);
        }

        // ---------- B: the workshop terminal ----------
        private void HubTerminal(DigScreenComponent screen, DigMetaState meta)
        {
            var s = TerminalCasing("PENAL COLONY 9  -  WORKSHOP REQUISITIONS");
            int standing = DigMilestones.Standing(meta);
            _ui.Font.Draw(_batch, $"{DigMilestones.HubName(standing)}  /  {DigMilestones.StandingName(standing)}", new Vector2(s.X + 28, s.Y + 42), DigUiPalette.Amber, 2);
            _ui.Font.DrawRight(_batch, $"IRON {meta.Iron}   RELICS {meta.Relics}{(DigEconomy.GemModeOf(meta) == DigGemMode.Resource ? $"   GEMS {meta.Gems}" : "")}", new Vector2(s.Right - 28, s.Y + 42), DigUiPalette.Amber, 2);
            // One column (up to ~15 items) keeps the ITEM / RANK / PRICE table; past that the list splits into
            // columns with no rank column (the detail panel shows the rank).
            bool table = DigUpgrades.All.Count == 0 || DigMenus.Row(DigScreen.Hub, 0, DigFrontStyle.B).Width > 400;
            _ui.Font.Draw(_batch, "ITEM", new Vector2(124, 128), DigUiPalette.AmberDim, 1);
            if (table) _ui.Font.Draw(_batch, "RANK", new Vector2(390, 128), DigUiPalette.AmberDim, 1);
            _ui.Font.DrawRight(_batch, "PRICE", new Vector2(640, 128), DigUiPalette.AmberDim, 1);
            for (int i = 0; i < DigUpgrades.All.Count; i++)
            {
                var u = DigUpgrades.All[i];
                var r = DigMenus.Row(DigScreen.Hub, i, DigFrontStyle.B);
                bool sel = screen.MenuIndex == i;
                var state = ShopState(meta, u);
                Color ink = sel ? TermBack : state.locked ? DigUiPalette.AmberDim : DigUiPalette.Amber;
                if (sel) _ui.Rect(r, DigUiPalette.Amber);
                UpgradeIcon(u, new Point(r.X + 18, r.Center.Y), Math.Min(20, r.Height - 2), 1f, ink);
                string price = state.locked ? "LOCKED" : state.maxed ? "MAX" : state.text;
                int priceW = (int)DigPixelFont.Measure(price, 2).X;
                int nameRoom = (table ? 278 : r.Width - priceW - 24) - 40 - 8;
                _ui.Font.Draw(_batch, u.Name, new Vector2(r.X + 40, r.Center.Y - 7), ink, DigUiPainter.FitScale(u.Name, nameRoom, 2));
                int rank = meta.RankOf(u.Id);
                int pipH = Math.Min(12, r.Height - 6);
                if (table)
                    for (int p = 0; p < u.MaxRank; p++)
                        _ui.Rect(new Rectangle(r.X + 278 + p * 14, r.Center.Y - pipH / 2, 10, pipH), p < rank ? ink : (sel ? TermBack * 0.5f : TermLine));
                _ui.Font.DrawRight(_batch, price, new Vector2(r.Right - 12, r.Center.Y - 7), sel ? TermBack : state.locked ? DigUiPalette.AmberDim : state.maxed || state.afford ? DigUiPalette.Amber : DigUiPalette.Bad, 2);
            }
            TerminalOption(DigMenus.Row(DigScreen.Hub, DigMenus.HubTunnelIndex, DigFrontStyle.B), DigShortcuts.Open(meta) ? "TUNNELLER" : "TUNNELLER (LOCKED)", screen.MenuIndex == DigMenus.HubTunnelIndex, screen.ScreenTime);
            string startAt = meta.Shortcuts > 0 ? $"START: {DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name} <>" : "START: TOPSOIL";
            TerminalOption(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartAtIndex, DigFrontStyle.B), startAt, screen.MenuIndex == DigMenus.HubStartAtIndex, screen.ScreenTime);
            var start = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex, DigFrontStyle.B);
            bool startSel = screen.MenuIndex == DigMenus.HubStartIndex;
            _ui.Frame(start, DigUiPalette.Amber, 2);
            if (startSel) _ui.Rect(new Rectangle(start.X + 4, start.Y + 4, start.Width - 8, start.Height - 8), DigUiPalette.Amber);
            _ui.Font.DrawCentered(_batch, "[ START SHIFT ]", start.Center.ToVector2(), startSel ? TermBack : DigUiPalette.Amber, 3);
            TerminalOption(DigMenus.Row(DigScreen.Hub, DigMenus.HubTitleIndex, DigFrontStyle.B), "LOG OUT (TITLE)", screen.MenuIndex == DigMenus.HubTitleIndex, screen.ScreenTime);

            // Right column: the selected item, then the record.
            var detail = new Rectangle(690, 128, 466, 292);
            _ui.Frame(detail, TermLine, 2);
            ItemDetail(new Rectangle(detail.X + 16, detail.Y + 16, detail.Width - 32, detail.Height - 28), Selected(screen), meta, DigFrontStyle.B);
            var record = new Rectangle(690, 440, 466, 172);
            _ui.Frame(record, TermLine, 2);
            var mug = Presentation.DigArtAssets.Mugshot(_device);
            if (mug != null) _ui.Texture(mug, new Rectangle(record.X + 14, record.Y + 14, 72, 72), DigUiPalette.Amber);
            int x = record.X + 100, y = record.Y + 14;
            _ui.Font.Draw(_batch, $"DEBT {meta.DebtPaid}/{meta.DebtTotal}", new Vector2(x, y), DigUiPalette.Amber, 2);
            TextGauge(new Vector2(x, y + 24), DebtShare(meta), 24);
            _ui.Font.Draw(_batch, NextMilestoneLine(meta), new Vector2(x, y + 48), DigUiPalette.AmberDim, DigUiPainter.FitScale(NextMilestoneLine(meta), record.Right - x - 12, 1));
            _ui.Font.Draw(_batch, $"BEST {meta.BestDepthMetres}M   SHIFTS {meta.Runs}", new Vector2(x, y + 64), DigUiPalette.Amber, 2);
            string last = meta.LastRun == null ? "LAST SHIFT: NONE YET" : $"LAST SHIFT: {LastShiftOutcome(meta.LastRun)}, BANKED {meta.LastRun.GoldBanked}";
            _ui.Font.Draw(_batch, last, new Vector2(record.X + 14, record.Y + 98), DigUiPalette.Amber, DigUiPainter.FitScale(last, record.Width - 28, 2));
            string licenses = "LICENSES: PICKAXE";
            foreach (var l in DigLicenses.All) if (DigLicenses.Has(meta, l.License)) licenses += ", " + l.Name;
            foreach (var line in DigPixelFont.Wrap(licenses, record.Width - 28, 1)) { _ui.Font.Draw(_batch, line, new Vector2(record.X + 14, record.Y + 126), DigUiPalette.AmberDim, 1); break; }
            int firstLevel = DigShortcuts.StartLevel(meta);
            string order = firstLevel == 0 ? $"NEXT SHIFT: {DigShiftRules.LevelCount} LEVELS IN 3 BIOMES. CLOCK OUT AT A LIFT TO BANK."
                : $"NEXT SHIFT: LEVELS {firstLevel + 1}-{DigShiftRules.LevelCount} (SHORTCUT). CLOCK OUT AT A LIFT TO BANK.";
            _ui.Font.Draw(_batch, order, new Vector2(112, 612), DigUiPalette.AmberDim, 1);
        }

        private void TerminalOption(Rectangle r, string label, bool selected, float time)
        {
            _ui.Frame(r, selected ? DigUiPalette.Amber : TermLine, 2);
            TerminalRow(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), label, selected, time);
        }

        // ---------- C: black, a shaft diagram, icon tiles ----------
        private void HubCutaway(DigScreenComponent screen, DigMetaState meta)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), Black);
            ShaftDiagram(new Rectangle(70, 112, 120, 524), meta);
            _ui.Font.Draw(_batch, "DIG", new Vector2(40, 30), DigUiPalette.Orange, 7);
            _ui.Font.Draw(_batch, $"SHIFT {meta.Runs + 1}", new Vector2(330, 34), DigUiPalette.Ink, 5);
            _ui.Text("DEBT PAID", new Vector2(812, 30), DigUiPalette.Dim, 1);
            _ui.Font.Draw(_batch, $"{meta.DebtPaid} / {meta.DebtTotal}", new Vector2(812, 46), DigUiPalette.Gold, 4);
            var line = new Rectangle(330, 88, 910, 4);
            _ui.Rect(line, DigUiPalette.SteelDark);
            _ui.Rect(new Rectangle(line.X, line.Y, (int)(line.Width * DebtShare(meta)), line.Height), DigUiPalette.Orange);
            MilestoneTicks(new Rectangle(line.X - 2, line.Y - 2, line.Width + 4, 6), meta, DigUiPalette.Orange, DigUiPalette.SteelLight);
            _ui.TextRight(NextMilestoneLine(meta), new Vector2(1240, 98), DigUiPalette.Dim, 1);

            for (int i = 0; i < DigUpgrades.All.Count; i++)
            {
                var u = DigUpgrades.All[i];
                var r = DigMenus.Row(DigScreen.Hub, i, DigFrontStyle.C);
                bool sel = screen.MenuIndex == i;
                var state = ShopState(meta, u);
                _ui.Rect(r, sel ? new Color(34, 26, 20) : new Color(18, 18, 22));
                if (sel) _ui.Frame(r, DigUiPalette.Orange, 3);
                // Up to 9 items: big tiles with names that wrap. More: shorter tiles, a smaller icon and one name line.
                bool compact = r.Height < 90;
                UpgradeIcon(u, new Point(r.Center.X, r.Y + (compact ? 17 : 24)), compact ? 22 : 32, state.locked ? 0.3f : 1f);
                if (state.locked) Padlock(new Point(r.Right - 22, r.Y + 8), 2, DigUiPalette.Dim);
                Color nameInk = state.locked ? DigUiPalette.Dim : DigUiPalette.Ink;
                if (compact)
                {
                    var nameLines = DigPixelFont.Wrap(u.Name, r.Width - 10, 1);
                    if (DigPixelFont.Measure(u.Name, 2).X <= r.Width - 10) _ui.TextCentered(u.Name, new Vector2(r.Center.X, r.Y + 40), nameInk, 2, false);
                    else for (int l = 0; l < nameLines.Count && l < 2; l++) _ui.TextCentered(nameLines[l], new Vector2(r.Center.X, r.Y + (nameLines.Count > 1 ? 36 + l * 10 : 40)), nameInk, 1, false);
                }
                else
                {
                    // Names at one size: long ones wrap to two lines instead of shrinking.
                    var nameLines = DigPixelFont.Wrap(u.Name, r.Width - 8, 2);
                    for (int l = 0; l < nameLines.Count && l < 2; l++)
                        _ui.TextCentered(nameLines[l], new Vector2(r.Center.X, r.Y + (nameLines.Count > 1 ? 50 + l * 16 : 58)), nameInk, 2, false);
                }
                int rank = meta.RankOf(u.Id);
                for (int p = 0; p < u.MaxRank; p++) _ui.Rect(new Rectangle(r.X + 8 + p * 10, r.Bottom - 12, 8, 4), p < rank ? DigUiPalette.Orange : DigUiPalette.SteelDark);
                string tag = state.locked ? "LOCKED" : state.maxed ? "MAX" : state.text.Split(' ')[0];
                _ui.TextRight(tag, new Vector2(r.Right - 8, r.Bottom - 16), state.locked ? DigUiPalette.Dim : state.maxed ? DigUiPalette.Mint : state.color, 1, false);
            }
            CutawayTile(DigMenus.Row(DigScreen.Hub, DigMenus.HubTunnelIndex, DigFrontStyle.C), "TUNNELLER",
                DigShortcuts.Open(meta) ? (DigShortcuts.Project(meta) is DigShortcut proj ? $"{proj.Name}: {meta.TunnelGold}/{proj.Gold}G" : "NOTHING TO DIG") : "OPENS WITH THE WORK CREW",
                screen.MenuIndex == DigMenus.HubTunnelIndex, DigShortcuts.Open(meta));
            CutawayTile(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartAtIndex, DigFrontStyle.C), "START AT",
                meta.Shortcuts > 0 ? $"< {DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name} >" : "TOPSOIL (NO SHORTCUTS)",
                screen.MenuIndex == DigMenus.HubStartAtIndex, meta.Shortcuts > 0);
            BigButton(DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex, DigFrontStyle.C), "START SHIFT", screen.MenuIndex == DigMenus.HubStartIndex);
            MinimalRow(DigMenus.Row(DigScreen.Hub, DigMenus.HubTitleIndex, DigFrontStyle.C), "BACK TO TITLE", screen.MenuIndex == DigMenus.HubTitleIndex);

            var detail = new Rectangle(830, 112, 410, 330);
            ItemDetail(detail, Selected(screen), meta, DigFrontStyle.C);
            _ui.Rect(new Rectangle(830, 452, 410, 2), DigUiPalette.SteelDark);
            WalletBig(meta);
            _ui.Text("LAST SHIFT", new Vector2(830, 512), DigUiPalette.Dim, 1, false);
            LastShiftLines(new Rectangle(830, 526, 410, 110), meta, DigUiPalette.Ink, DigUiPalette.Dim, 1);
        }

        /// <summary>C: the wallet as two big numbers.</summary>
        private void WalletBig(DigMetaState meta)
        {
            _ui.Text("IRON", new Vector2(830, 464), DigUiPalette.Dim, 1, false);
            _ui.Font.Draw(_batch, meta.Iron.ToString(), new Vector2(830, 476), DigUiPalette.Iron, 3);
            _ui.Text("RELICS", new Vector2(990, 464), DigUiPalette.Dim, 1, false);
            _ui.Font.Draw(_batch, meta.Relics.ToString(), new Vector2(990, 476), DigUiPalette.Mint, 3);
        }

        private void CutawayTile(Rectangle r, string title, string sub, bool selected, bool enabled)
        {
            _ui.Rect(r, selected ? new Color(34, 26, 20) : new Color(18, 18, 22));
            if (selected) _ui.Frame(r, DigUiPalette.Orange, 3);
            _ui.Text(title, new Vector2(r.X + 12, r.Y + 10), enabled ? DigUiPalette.Ink : DigUiPalette.Dim, 2, false);
            _ui.Text(sub, new Vector2(r.X + 12, r.Y + 36), DigUiPalette.Dim, DigUiPainter.FitScale(sub, r.Width - 24, 1), false);
        }

        /// <summary>C: the shift as a vertical cutaway diagram: three biome bands, a tick per level, the start level
        /// (tunneller shortcut) and the best depth reached.</summary>
        private void ShaftDiagram(Rectangle r, DigMetaState meta)
        {
            int levels = DigShiftRules.LevelCount;
            float step = r.Height / (float)levels;
            for (int l = 0; l < levels; l++)
            {
                var biome = DigShiftRules.Biomes[DigShiftRules.BiomeIndexOf(l)];
                var band = new Rectangle(r.X, r.Y + (int)(l * step), r.Width, (int)step + 1);
                _ui.Rect(band, Color.Lerp(biome.Accent, Black, 0.78f + (l % 2) * 0.04f));
                _ui.Rect(new Rectangle(r.X, band.Y, 8, 1), DigUiPalette.SteelLight * 0.5f);
                if (l % DigShiftRules.LevelsPerBiome == 0)
                {
                    _ui.Rect(new Rectangle(r.X - 14, band.Y, r.Width + 14, 2), biome.Accent);
                    _ui.Text(biome.Name, new Vector2(r.Right + 12, band.Y + 6), biome.Accent, 1, false);
                }
                _ui.Text($"{l + 1}", new Vector2(r.X - 22, band.Y + step / 2 - 4), DigUiPalette.Dim, 1, false);
            }
            // The shaft itself and the lift cage at the start level.
            _ui.Rect(new Rectangle(r.Center.X - 6, r.Y - 20, 12, r.Height + 20), new Color(8, 8, 10));
            _ui.Rect(new Rectangle(r.Center.X - 1, r.Y - 20, 2, r.Height + 20), DigUiPalette.SteelLight * 0.5f);
            int startLevel = DigShortcuts.StartLevel(meta);
            int cageY = r.Y + (int)(startLevel * step) + 4;
            _ui.Rect(new Rectangle(r.Center.X - 10, cageY, 20, 18), DigUiPalette.Amber);
            _ui.Rect(new Rectangle(r.Center.X - 7, cageY + 3, 14, 12), new Color(60, 40, 14));
            _ui.Text("START", new Vector2(r.X - 60, cageY + 4), DigUiPalette.Amber, 1, false);
            _ui.Rect(new Rectangle(r.X - 14, r.Bottom, r.Width + 14, 2), DigUiPalette.SteelDark);
        }
    }
}
