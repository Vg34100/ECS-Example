using System;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using ECS_Base.Mechanics.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// Dig's screens and run HUD in Dig's own UI style (Presentation/Ui: riveted gunmetal plates, hazard stripes,
    /// a stamped pixel font, prison tags, ledger paper and rubber stamps): title, prison hub, the run HUD
    /// (DigHudRenderer), notices, pause, DIVE perk cards, run summary, win. Rows come from DigMenus, so what is drawn
    /// is what the flow hit-tests. Drawn last, point-sampled, through RenderResolution.Matrix.
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        private readonly SpriteBatch _batch;
        private readonly Func<DigMetaState> _meta;
        private readonly DigUiPainter _ui;
        private readonly DigHudRenderer _hud;

        public DigScreenRenderSystem(GraphicsDevice device, ContentManager content, Func<DigMetaState> meta)
        {
            _batch = new SpriteBatch(device);
            _meta = meta;
            _ui = new DigUiPainter(device) { Batch = _batch };
            _hud = new DigHudRenderer(_ui, Restart);
        }

        private void Begin(Matrix transform) =>
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointWrap, transformMatrix: transform * RenderResolution.Matrix);

        private void Restart(Matrix transform)
        {
            _batch.End();
            Begin(transform);
        }

        public void Draw(World world)
        {
            DigScreenComponent screen = default;
            bool found = false;
            foreach (var e in world.Query<DigScreenComponent>()) { screen = world.GetComponent<DigScreenComponent>(e); found = true; break; }
            if (!found) return;
            var meta = _meta() ?? new DigMetaState();
            DigWorldUtils.TryGetRun(world, out _, out var run);

            Begin(Matrix.Identity);
            switch (screen.Screen)
            {
                case DigScreen.Title: DrawTitle(screen, meta); break;
                case DigScreen.Hub: DrawHub(screen, meta); break;
                case DigScreen.Run:
                    _hud.DrawRun(world, run, meta, showPanels: true);
                    if (!screen.Paused && !run.Ended) _hud.LiftPanel(world);
                    if (run.PerkPending) DrawPerks(run);
                    if (screen.Paused) DrawPause(screen);
                    break;
                case DigScreen.Summary:
                    _hud.DrawRun(world, run, meta, showPanels: false);
                    DrawSummary(screen, run, meta);
                    break;
                case DigScreen.Win: DrawWin(screen, meta); break;
            }
            if (screen.NoticeTime > 0f && !string.IsNullOrEmpty(screen.Notice) && (screen.Screen == DigScreen.Hub || (screen.Screen == DigScreen.Run && !screen.Paused)))
                _hud.Notice(screen.Notice.ToUpperInvariant(), screen.Screen == DigScreen.Hub ? 676f : 118f, Math.Min(1f, screen.NoticeTime * 2f));
            if (screen.Screen != DigScreen.Run) _hud.StyleLabelOutsideRun(world);
            _batch.End();
        }

        // ---------- title ----------
        private void DrawTitle(DigScreenComponent screen, DigMetaState meta)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(6, 5, 9, 150));
            // Logo: big stamped letters with a hard shadow between hazard bars.
            _ui.Hazard(new Rectangle(0, 92, 1280, 12));
            _ui.Rect(new Rectangle(0, 104, 1280, 2), DigUiPalette.Edge);
            var logoCenter = new Vector2(640, 196);
            _ui.Font.DrawCentered(_batch, "DIG", logoCenter + new Vector2(10, 10), new Color(20, 10, 6), 20);
            _ui.Font.DrawCentered(_batch, "DIG", logoCenter + new Vector2(4, 4), DigUiPalette.OrangeDark, 20);
            _ui.Font.DrawCentered(_batch, "DIG", logoCenter, DigUiPalette.Orange, 20);
            _ui.Hazard(new Rectangle(0, 286, 1280, 12));
            _ui.Rect(new Rectangle(0, 298, 1280, 2), DigUiPalette.Edge);

            var tagText = "SENTENCED TO THE MINES. DIG YOUR WAY OUT OF DEBT.";
            var size = DigPixelFont.Measure(tagText, 2);
            var tag = new Rectangle((int)(640 - size.X / 2 - 30), 320, (int)size.X + 48, 30);
            _ui.Tag(tag);
            _ui.Font.Draw(_batch, tagText, new Vector2(tag.X + 32, tag.Y + 8), DigUiPalette.HazardDark, 2);

            Menu(DigScreen.Title, DigMenus.Title, screen.MenuIndex);

            var record = new Rectangle(220, 600, 840, 66);
            _ui.Paper(record, 1f, 22);
            _ui.Font.Draw(_batch, "INMATE RECORD", new Vector2(record.X + 50, record.Y + 8), DigUiPalette.Stamp, 2);
            string records = $"DEBT {meta.DebtPaid}/{meta.DebtTotal}   SENTENCE {meta.Sentence}   BEST {meta.BestDepthMetres}M   DIVE {meta.DiveBestMetres}M   CONTRACTS {meta.ContractBest}";
            _ui.Font.Draw(_batch, records, new Vector2(record.X + 50, record.Y + 34), DigUiPalette.PaperInk, DigUiPainter.FitScale(records, record.Width - 64, 2));
            _ui.TextCentered("W/S OR MOUSE TO CHOOSE    ENTER / SPACE / CLICK TO CONFIRM", new Vector2(640, 696), DigUiPalette.Dim, 1);
        }

        // ---------- hub ----------
        private void DrawHub(DigScreenComponent screen, DigMetaState meta)
        {
            int standing = DigMilestones.Standing(meta);
            HubBackdrop(standing);

            // Top bar: where you live now + the debt ledger with its milestone ticks.
            _ui.Plate(new Rectangle(0, 0, 1280, 76));
            _ui.Tag(new Rectangle(24, 14, 400, 34));
            _ui.Font.Draw(_batch, $"{DigMilestones.HubName(standing)}   SENT. {meta.Sentence}", new Vector2(54, 24), DigUiPalette.HazardDark, 2);
            _ui.Text($"STANDING: {DigMilestones.StandingName(standing)}", new Vector2(56, 54), standing == 2 ? DigUiPalette.Mint : standing == 1 ? DigUiPalette.Amber : DigUiPalette.Dim, 1);
            var bar = new Rectangle(640, 14, 600, 30);
            float paid = meta.DebtTotal <= 0 ? 1f : MathHelper.Clamp(meta.DebtPaid / (float)meta.DebtTotal, 0f, 1f);
            _ui.Rect(bar, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(bar.X + 2, bar.Y + 2, bar.Width - 4, bar.Height - 4), DigUiPalette.SteelDark);
            _ui.Hazard(new Rectangle(bar.X + 2, bar.Y + 2, (int)((bar.Width - 4) * paid), bar.Height - 4));
            foreach (var m in DigMilestones.All)
            {
                if (m.AfterShifts > 0) continue;
                int x = bar.X + 2 + (bar.Width - 4) * m.Percent / 100;
                bool fired = DigMilestones.Fired(meta, m);
                _ui.Rect(new Rectangle(x - 1, bar.Bottom, 3, 6), fired ? DigUiPalette.Orange : DigUiPalette.Edge);
                _ui.Rect(new Rectangle(x, bar.Y + 2, 1, bar.Height - 4), DigUiPalette.Edge * 0.7f);
            }
            var debtText = $"DEBT PAID {meta.DebtPaid} / {meta.DebtTotal}";
            var dsize = DigPixelFont.Measure(debtText, 2);
            _ui.Rect(new Rectangle((int)(bar.Center.X - dsize.X / 2 - 8), bar.Y + 5, (int)dsize.X + 16, 20), DigUiPalette.HazardDark);
            _ui.TextCentered(debtText, bar.Center.ToVector2(), DigUiPalette.Ink, 2);
            var nextMilestone = DigMilestones.Next(meta);
            string nextLine = nextMilestone == null ? "EVERY MILESTONE REACHED"
                : nextMilestone.AfterShifts > 0 ? $"NEXT: WORK A SHIFT  -  {RewardSummary(nextMilestone)}"
                : $"NEXT AT {nextMilestone.Percent}%  -  {RewardSummary(nextMilestone)}";
            _ui.TextRight(nextLine, new Vector2(bar.Right, 56), DigUiPalette.Amber, DigUiPainter.FitScale(nextLine, 600, 1));

            // Workshop panel (left): currencies and the selected upgrade spelled out.
            var shop = new Rectangle(24, 96, 260, 330);
            _ui.HeaderPlate(shop, "WORKSHOP");
            int y0 = shop.Y + _ui.HeaderHeight() + 12;
            _ui.Icon(DigSprites.IconIron, "iron", new Vector2(shop.X + 16, y0), 3, DigUiPalette.Iron);
            _ui.Text($"{meta.Iron} IRON", new Vector2(shop.X + 52, y0 + 6), DigUiPalette.Iron, 2);
            _ui.Sprite(DigSprites.Relic, "relic", DigSpriteFamily.Relic, 0, new Vector2(shop.X + 20, y0 + 32), 3);
            _ui.Text($"{meta.Relics} RELICS", new Vector2(shop.X + 52, y0 + 40), DigUiPalette.Mint, 2);
            if (DigEconomy.GemModeOf(meta) == DigGemMode.Resource) // gems:resource (DigEconomy): banked gems beside the relics
                _ui.Text($"{meta.Gems} GEMS", new Vector2(shop.X + 160, y0 + 40), ECS_Base.Mechanics.Dig.Data.DigClarityRules.Gem, 2);
            _ui.Rect(new Rectangle(shop.X + 12, y0 + 72, shop.Width - 24, 2), DigUiPalette.SteelDark);
            if (screen.MenuIndex >= 0 && screen.MenuIndex < DigUpgrades.All.Count)
            {
                var u = DigUpgrades.All[screen.MenuIndex];
                int cost = DigRunRules.NextCost(meta, u);
                _ui.Text(u.Name, new Vector2(shop.X + 16, y0 + 86), DigUiPalette.Hazard, DigUiPainter.FitScale(u.Name, shop.Width - 32, 2));
                var lines = DigPixelFont.Wrap(u.Description.ToUpperInvariant(), shop.Width - 32, 2);
                for (int i = 0; i < lines.Count && i < 5; i++)
                    _ui.Text(lines[i], new Vector2(shop.X + 16, y0 + 110 + i * 20), DigUiPalette.Ink, 2);
                string price = !DigLicenses.Has(meta, u.License) ? $"NEEDS {DigLicenses.Info(u.License)?.Name} LICENSE"
                    : cost < 0 ? "FULLY UPGRADED" : $"NEXT: {cost} {DigEconomy.CurrencyName(DigRunRules.NextCurrency(meta, u))}";
                _ui.Text(price, new Vector2(shop.X + 16, shop.Bottom - 30), cost < 0 ? DigUiPalette.Dim : DigUiPalette.Gold, DigUiPainter.FitScale(price, shop.Width - 32, 2));
            }
            else
            {
                var lines = DigPixelFont.Wrap("SPEND IRON ON GEAR THAT STAYS WITH YOU. RELICS BUY RARE MODS.", shop.Width - 32, 2);
                for (int i = 0; i < lines.Count; i++) _ui.Text(lines[i], new Vector2(shop.X + 16, y0 + 86 + i * 20), DigUiPalette.Dim, 2);
            }

            // Upgrade rows.
            for (int i = 0; i < DigUpgrades.All.Count; i++)
            {
                var u = DigUpgrades.All[i];
                var r = DigMenus.Row(DigScreen.Hub, i);
                bool sel = screen.MenuIndex == i;
                int rank = meta.RankOf(u.Id);
                int cost = DigRunRules.NextCost(meta, u);
                bool afford = cost >= 0 && DigEconomy.Balance(meta, DigRunRules.NextCurrency(meta, u)) >= cost;
                bool licensed = DigLicenses.Has(meta, u.License);
                _ui.Plate(r, 1f, sel ? new Color(70, 54, 38) : licensed ? (Color?)null : new Color(30, 30, 34), rivets: false);
                if (sel) _ui.Frame(r, DigUiPalette.Orange, 2);
                _ui.Text(u.Name, new Vector2(r.X + 14, r.Y + 12), sel ? DigUiPalette.Hazard : licensed ? DigUiPalette.Ink : DigUiPalette.Dim, 2);
                if (!licensed)
                {
                    string need = $"{DigLicenses.Info(u.License)?.Name} LICENSE";
                    _ui.TextRight(need, new Vector2(r.Right - 14, r.Y + 12), DigUiPalette.Dim, 2);
                    _ui.Text("LOCK", new Vector2(r.X + 250, r.Y + 15), DigUiPalette.Bad, 1);
                    continue;
                }
                for (int p = 0; p < u.MaxRank; p++)
                {
                    var pip = new Rectangle(r.X + 250 + p * 22, r.Y + 10, 16, 18);
                    _ui.Rect(pip, DigUiPalette.Edge);
                    _ui.Rect(new Rectangle(pip.X + 2, pip.Y + 2, 12, 14), p < rank ? DigUiPalette.Orange : DigUiPalette.SteelDark);
                }
                string price = cost < 0 ? "MAX" : $"{cost} {DigEconomy.CurrencyName(DigRunRules.NextCurrency(meta, u))}";
                _ui.TextRight(price, new Vector2(r.Right - 14, r.Y + 12), cost < 0 ? DigUiPalette.Dim : afford ? DigUiPalette.Iron : DigUiPalette.Bad, 2);
            }
            HubTunnelRows(screen, meta);
            LicenseBoard(meta);
            var start = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartIndex);
            bool startSel = screen.MenuIndex == DigMenus.HubStartIndex;
            _ui.Rect(new Rectangle(start.X + 3, start.Y + 3, start.Width, start.Height), DigUiPalette.Shadow * 0.6f);
            _ui.Rect(start, DigUiPalette.Edge);
            _ui.Hazard(new Rectangle(start.X + 2, start.Y + 2, start.Width - 4, start.Height - 4), startSel ? 1f : 0.55f);
            var label = new Rectangle(start.Center.X - 120, start.Y + 9, 240, start.Height - 18);
            _ui.Rect(label, DigUiPalette.HazardDark);
            _ui.TextCentered("START SHIFT", label.Center.ToVector2(), startSel ? DigUiPalette.Hazard : DigUiPalette.Ink, 3);
            var back = DigMenus.Row(DigScreen.Hub, DigMenus.HubTitleIndex);
            bool backSel = screen.MenuIndex == DigMenus.HubTitleIndex;
            _ui.Plate(back, 1f, backSel ? new Color(70, 54, 38) : (Color?)null, rivets: false);
            if (backSel) _ui.Frame(back, DigUiPalette.Orange, 2);
            _ui.TextCentered("BACK TO TITLE", back.Center.ToVector2(), backSel ? DigUiPalette.Hazard : DigUiPalette.Dim, 2);

            // Next shift: a work order.
            var next = new Rectangle(900, 96, 356, 220);
            _ui.Paper(next, 1f, 24);
            _ui.Font.Draw(_batch, "WORK ORDER", new Vector2(next.X + 50, next.Y + 6), DigUiPalette.Stamp, 2);
            // A shift's goal is the lift; detours are side bets that pay at clock-out (DigShiftRules.ObjectiveText).
            int firstLevel = DigShortcuts.StartLevel(meta);
            string shiftLine = firstLevel == 0 ? $"SHIFT: {DigShiftRules.LevelCount} LEVELS, 3 BIOMES"
                : $"SHIFT: LEVELS {firstLevel + 1}-{DigShiftRules.LevelCount} (SHORTCUT)";
            _ui.Font.Draw(_batch, shiftLine, new Vector2(next.X + 50, next.Y + 32), DigUiPalette.PaperInk, DigUiPainter.FitScale(shiftLine, next.Width - 54, 2));
            string detours = "DETOURS PAY: RELIC, NEST";
            _ui.Font.Draw(_batch, detours, new Vector2(next.X + 50, next.Y + 56), DigUiPalette.PaperInk, DigUiPainter.FitScale(detours, next.Width - 54, 2));
            var rules = DigPixelFont.Wrap("LIFTS: CLOCK OUT TO BANK OR GO DEEPER FOR A DEPTH BONUS. EVERY 3RD LIFT IS A STATION. DYING LOSES WHAT YOU CARRY.", next.Width - 60, 2);
            for (int i = 0; i < rules.Count && i < 5; i++) _ui.Font.Draw(_batch, rules[i], new Vector2(next.X + 50, next.Y + 86 + i * 22), new Color(100, 86, 74), 2);
            _ui.Font.Draw(_batch, $"SEED {screen.NextSeed}", new Vector2(next.X + 50, next.Bottom - 16), new Color(130, 116, 100), 1);

            // Last shift: an incident report with a stamp.
            var last = new Rectangle(900, 340, 356, 220);
            _ui.Paper(last, 1f, 24);
            _ui.Font.Draw(_batch, "LAST SHIFT", new Vector2(last.X + 50, last.Y + 6), DigUiPalette.Stamp, 2);
            var report = meta.LastRun;
            if (report == null) _ui.Font.Draw(_batch, "NO SHIFTS WORKED YET.", new Vector2(last.X + 50, last.Y + 34), DigUiPalette.PaperInk, 2);
            else
            {
                _ui.Font.Draw(_batch, $"BANKED {report.GoldBanked}  LOST {report.GoldLost}", new Vector2(last.X + 50, last.Y + 34), DigUiPalette.PaperInk, 2);
                _ui.Font.Draw(_batch, $"IRON {report.IronBanked}  RELICS {report.RelicsBanked}", new Vector2(last.X + 50, last.Y + 58), DigUiPalette.PaperInk, 2);
                _ui.Font.Draw(_batch, $"{report.DepthMetres}M  {Clock(report.Seconds)}", new Vector2(last.X + 50, last.Y + 82), DigUiPalette.PaperInk, 2);
                string cause = (string.IsNullOrEmpty(report.Cause) ? report.Objective + (report.ObjectiveDone ? " DONE" : "") : report.Cause).ToUpperInvariant();
                _ui.Font.Draw(_batch, cause, new Vector2(last.X + 50, last.Y + 106), new Color(100, 86, 74), DigUiPainter.FitScale(cause, last.Width - 60, 2));
                if (report.LevelsDescended > 0 || report.DepthBonus > 0)
                    _ui.Font.Draw(_batch, $"LEVELS {report.LevelsDescended}  BONUS +{report.DepthBonus}", new Vector2(last.X + 50, last.Y + 130), DigUiPalette.PaperInk, 2);
                bool good = report.Outcome == "EXTRACTED";
                string stamp = good ? "EXTRACTED" : report.Outcome == "DIED" ? "DECEASED" : report.Outcome;
                _ui.Stamp(stamp, new Vector2(last.Center.X + 20, last.Y + 168), 3, -0.12f, (good ? DigUiPalette.StampGreen : DigUiPalette.Stamp) * 0.85f);
            }
            _ui.Text($"RUNS {meta.Runs}  OUT {meta.Extractions}  DIED {meta.Deaths}  BEST {meta.BestDepthMetres}M", new Vector2(904, 580), DigUiPalette.Dim, 1);
            if (meta.PendingCards != null && meta.PendingCards.Count > 0) WardenCard(screen, meta);
            else if (screen.Tunneller) TunnellerPanel(screen, meta);
        }

        // ---------- run overlays ----------
        private void DrawPerks(DigRunComponent run)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 150));
            _hud.Notice($"{DigBiomes.Metres(run.NextPerkDepth - DigRunFactory.DivePerkEvery)}M  -  PICK A PERK", 196f, 1f);
            int[] options = { run.PerkOptionA, run.PerkOptionB, run.PerkOptionC };
            for (int i = 0; i < 3; i++)
            {
                var card = DigMenus.PerkCard(i);
                _ui.Plate(card);
                _ui.Key(new Rectangle(card.Center.X - 14, card.Y + 12, 28, 28), $"{i + 1}");
                string name = DigVariantRules.PerkName((DigPerk)options[i]).ToUpperInvariant();
                _ui.TextCentered(name, new Vector2(card.Center.X, card.Y + 70), DigUiPalette.Hazard, DigUiPainter.FitScale(name, card.Width - 20, 2));
                var lines = DigPixelFont.Wrap(DigVariantRules.PerkText((DigPerk)options[i]).ToUpperInvariant(), card.Width - 24, 2);
                for (int l = 0; l < lines.Count && l < 3; l++) _ui.TextCentered(lines[l], new Vector2(card.Center.X, card.Y + 102 + l * 20), DigUiPalette.Ink, 2);
                _ui.TextCentered($"+{DigVariantRules.PerkAirRefill:0}S AIR", new Vector2(card.Center.X, card.Y + 168), DigUiPalette.Amber, 2);
            }
            _ui.TextCentered("1 / 2 / 3 OR CLICK", new Vector2(640, 470), DigUiPalette.Dim, 2);
        }

        private void DrawPause(DigScreenComponent screen)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 160));
            var panel = new Rectangle(420, 250, 440, 280);
            _ui.HeaderPlate(panel, "SHIFT PAUSED");
            for (int i = 0; i < DigMenus.Pause.Length; i++) Row(DigMenus.PauseRow(i), DigMenus.Pause[i], screen.PauseIndex == i);
            _ui.TextCentered("ABANDONING LOSES WHAT YOU CARRY.", new Vector2(640, 494), DigUiPalette.Dim, 2);
        }

        private void DrawSummary(DigScreenComponent screen, DigRunComponent run, DigMetaState meta)
        {
            float fade = MathHelper.Clamp(screen.ScreenTime * 2.5f, 0f, 1f);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, (int)(170 * fade)));
            var panel = new Rectangle(360, 86, 560, 456);
            _ui.Paper(panel, fade, 32);
            bool good = run.Outcome == DigRunOutcome.Extracted;
            string title = run.Mode switch
            {
                DigMode.Dive => "DIVE LOG",
                DigMode.Contract => $"CONTRACT {run.ContractLevel} REPORT",
                _ => "SHIFT REPORT",
            };
            _ui.Font.Draw(_batch, title, new Vector2(panel.X + 52, panel.Y + 10), DigUiPalette.Stamp * fade, 3);
            string cause = null;
            if (!good && !string.IsNullOrEmpty(run.Cause))
                cause = run.Outcome == DigRunOutcome.Abandoned ? "WALKED AWAY: EVERYTHING CARRIED IS LOST"
                    : run.Outcome == DigRunOutcome.TimeUp ? "THE CONTRACT CLOCK RAN OUT"
                    : run.Mode == DigMode.Dive && run.Cause == "no air" ? "OUT OF AIR" : $"KILLED BY {run.Cause.ToUpperInvariant()}";
            if (cause != null) _ui.Font.Draw(_batch, cause, new Vector2(panel.X + 52, panel.Y + 42), new Color(140, 50, 40) * fade, DigUiPainter.FitScale(cause, panel.Width - 64, 2));

            int y = panel.Y + 74;
            void Line(string label, string value, Color c)
            {
                _ui.Font.Draw(_batch, label, new Vector2(panel.X + 52, y), new Color(110, 96, 84) * fade, 2);
                _ui.Font.DrawRight(_batch, value, new Vector2(panel.Right - 36, y), c * fade, 2);
                y += 32;
            }
            var ink = DigUiPalette.PaperInk;
            var gold = new Color(170, 110, 20);
            var green = new Color(30, 120, 70);
            var red = new Color(170, 40, 30);
            if (run.Mode == DigMode.Dive)
            {
                Line("DEPTH", $"{DigBiomes.Metres(run.MaxDepth)}M", gold);
                Line("BEST", $"{meta.DiveBestMetres}M", ink);
                Line("PERKS TAKEN", run.PerksTaken.ToString(), ink);
            }
            else
            {
                Line(run.Mode == DigMode.Contract ? "GOLD BANKED" : "GOLD BANKED (DEBT)", run.GoldBanked.ToString(), gold);
                Line("GOLD LOST", run.GoldLost.ToString(), run.GoldLost > 0 ? red : ink);
                if (run.Mode == DigMode.Main) Line("IRON BANKED", run.IronBanked.ToString(), green);
                if (run.Mode == DigMode.Contract) Line("QUOTA", $"{run.GoldBanked}/{run.Quota}", ink);
                Line("DEPTH REACHED", $"{DigBiomes.Metres(run.MaxDepth)}M", ink);
                if (run.Mode == DigMode.Main && run.Objective == DigObjectiveType.None) Line("RELICS BANKED", run.RelicsBanked.ToString(), run.RelicsBanked > 0 ? green : ink);
                else if (run.Mode == DigMode.Main) Line("OBJECTIVE", run.ObjectiveRewarded ? "DONE " + DigRunRules.ObjectiveReward(run.Objective) : run.ObjectiveDone ? "NOT EXTRACTED" : "NOT DONE", run.ObjectiveRewarded ? green : ink);
                if (run.Mode == DigMode.Main)
                {
                    Line("LEVELS DESCENDED", $"{run.LevelsDescended} / {DigShiftRules.LevelCount}", ink);
                    Line("DEPTH BONUS", run.DepthBonusGold > 0 ? $"+{run.DepthBonusGold}" : "-", run.DepthBonusGold > 0 ? green : ink);
                }
            }
            Line("TIME", Clock(run.Time), ink);
            Line("KILLS", run.Kills.ToString(), ink);
            if (run.Mode == DigMode.Main) Line("DEBT LEFT", meta.DebtRemaining.ToString(), meta.DebtRemaining == 0 ? green : ink);

            string stamp = run.Mode switch
            {
                DigMode.Dive => "LOGGED",
                DigMode.Contract => good ? "COMPLETE" : "FAILED",
                _ => good ? "EXTRACTED" : run.Outcome == DigRunOutcome.Abandoned ? "ABANDONED" : run.Outcome == DigRunOutcome.TimeUp ? "TIME UP" : "DECEASED",
            };
            float slam = MathHelper.Clamp((screen.ScreenTime - 0.35f) * 6f, 0f, 1f);
            if (slam > 0f)
                _ui.Stamp(stamp, new Vector2(panel.Right - 140, panel.Bottom - 70), slam < 1f ? 5 : 4, -0.2f, (good || run.Mode == DigMode.Dive ? DigUiPalette.StampGreen : DigUiPalette.Stamp) * (0.85f * slam));
            var rows = DigMenus.Summary(run, meta);
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(DigScreen.Summary, i), rows[i], screen.MenuIndex == i, fade);
        }

        private void DrawWin(DigScreenComponent screen, DigMetaState meta)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(10, 12, 12, 240));
            _ui.Hazard(new Rectangle(0, 0, 1280, 14));
            _ui.Hazard(new Rectangle(0, 706, 1280, 14));
            var sheet = new Rectangle(300, 90, 680, 340);
            _ui.Paper(sheet, 1f, 30);
            _ui.Font.Draw(_batch, "RELEASE ORDER", new Vector2(sheet.X + 52, sheet.Y + 10), DigUiPalette.Stamp, 3);
            _ui.Font.Draw(_batch, "SENTENCE SERVED", new Vector2(sheet.X + 52, sheet.Y + 64), DigUiPalette.PaperInk, 4);
            _ui.Font.Draw(_batch, $"DEBT OF {meta.DebtTotal} GOLD PAID IN {meta.Runs} SHIFTS.", new Vector2(sheet.X + 52, sheet.Y + 130), DigUiPalette.PaperInk, 2);
            int next = (int)(MathF.Round(meta.DebtTotal * DigMetaState.NextSentenceDebtFactor / 50f) * 50f);
            var lines = DigPixelFont.Wrap($"THE WARDEN OFFERS A HARDER SENTENCE: {next} GOLD, TOUGHER THINGS BELOW. UPGRADES CARRY OVER.", sheet.Width - 80, 2);
            for (int i = 0; i < lines.Count; i++) _ui.Font.Draw(_batch, lines[i], new Vector2(sheet.X + 52, sheet.Y + 170 + i * 22), new Color(100, 86, 74), 2);
            _ui.Stamp("RELEASED", new Vector2(sheet.Right - 170, sheet.Bottom - 60), 5, -0.18f, DigUiPalette.StampGreen * 0.85f);
            Menu(DigScreen.Win, DigMenus.Win, screen.MenuIndex);
        }

        // ---------- primitives ----------
        private void Menu(DigScreen screen, string[] rows, int selected)
        {
            for (int i = 0; i < rows.Length; i++) Row(DigMenus.Row(screen, i), rows[i], selected == i);
        }

        private void Row(Rectangle r, string label, bool selected, float alpha = 1f) => _ui.MenuRow(r, label, selected, alpha);

        private static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
