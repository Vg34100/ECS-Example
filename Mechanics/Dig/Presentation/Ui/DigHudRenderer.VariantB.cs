using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// HUD B, diegetic (2026-12-14 prototype): the readouts are the miner's own kit. Three helmet-visor pods along the
    /// top edge (dark smoked glass, amber segment readouts, a faint visor rim joining them), the wrist device bottom
    /// left (the tool belt as LCD cells, the fuel line on its top row) and an LCD work-order tag. The lift panel is
    /// the lift's own amber terminal. Layout in <see cref="DigHudLayoutB"/>.
    /// </summary>
    public sealed partial class DigHudRenderer
    {
        private static readonly Color Glass = new Color(10, 8, 7);
        private static readonly Color GlassRim = new Color(92, 62, 30);
        private static readonly Color Strap = new Color(46, 34, 30);
        private static readonly Color StrapEdge = new Color(24, 17, 15);

        private void DrawRunB(RunFrame f)
        {
            // The visor's rim: a thin dim line across the top joining the pods (unscaled decoration, behind them).
            _ui.Rect(new Rectangle(0, 0, 1280, 3), Glass * 0.55f);
            _ui.Rect(new Rectangle(0, 3, 1280, 1), GlassRim * 0.45f);

            Pin(DigHudLayoutB.VisorLeft); VisorLeftB(f); Unpin();
            Pin(DigHudLayoutB.VisorCentre); VisorCentreB(f); Unpin();
            Pin(DigHudLayoutB.VisorRight); VisorRightB(f); Unpin();
            Pin(DigHudLayoutB.Wrist); WristB(f); Unpin();
            Pin(DigHudLayoutB.Prompt); PromptB(f.World); Unpin();
        }

        /// <summary>A visor pod: smoked glass with chamfered corners and an amber rim on the inner edge.</summary>
        private void Pod(Rectangle r, float alpha = 1f)
        {
            // Chamfer: the body minus 3 px corners, drawn as three bands.
            _ui.Rect(new Rectangle(r.X + 3, r.Y, r.Width - 6, r.Height), Glass * (0.78f * alpha));
            _ui.Rect(new Rectangle(r.X, r.Y + 3, 3, r.Height - 6), Glass * (0.78f * alpha));
            _ui.Rect(new Rectangle(r.Right - 3, r.Y + 3, 3, r.Height - 6), Glass * (0.78f * alpha));
            _ui.Rect(new Rectangle(r.X + 3, r.Bottom - 2, r.Width - 6, 2), GlassRim * alpha);
            _ui.Rect(new Rectangle(r.X + 3, r.Y, r.Width - 6, 1), GlassRim * (0.5f * alpha));
            // A sliver of reflection in the top-left corner.
            _ui.Rect(new Rectangle(r.X + 6, r.Y + 3, 14, 1), Color.White * (0.12f * alpha));
            _ui.Rect(new Rectangle(r.X + 4, r.Y + 5, 1, 6), Color.White * (0.10f * alpha));
        }

        private void LcdText(string text, Vector2 at, Color color, int scale) => _ui.Font.Draw(_ui.Batch, text, at, color, scale, DigUiPalette.AmberDim * 0.8f);

        private void VisorLeftB(RunFrame f)
        {
            var r = DigHudLayoutB.VisorLeft;
            Pod(r);
            var amber = DigUiPalette.Amber;
            _ui.Font.Draw(_ui.Batch, "SUIT", new Vector2(r.X + 10, r.Y + 9), DigUiPalette.AmberDim * 1.6f, 1);
            _ui.Meter(SuitMeterB, f.Hp, f.MaxHp, f.Hp <= 1 ? DigUiPalette.Bad : DigUiPalette.Health, new Color(30, 26, 20));

            var dig = f.Dig;
            bool full = dig.CarryCap > 0 && dig.Gold >= dig.CarryCap;
            int y = r.Y + 30;
            _ui.Icon(DigSprites.IconGold, "gold", new Vector2(r.X + 10, y), 2, DigUiPalette.Gold);
            string gold = $"{dig.Gold}/{dig.CarryCap}";
            LcdText(gold, new Vector2(r.X + 32, y + 2), full ? DigUiPalette.Bad : amber, DigUiPainter.FitScale(gold, 120, 2));
            if (f.Run.Mode == DigMode.Main)
            {
                _ui.Icon(DigSprites.IconIron, "iron", new Vector2(r.X + 170, y), 2, DigUiPalette.Iron);
                LcdText($"{dig.Iron}", new Vector2(r.X + 192, y + 2), DigUiPalette.Iron, DigUiPainter.FitScale($"{dig.Iron}", r.Right - 10 - (r.X + 192), 2));
            }
            else if (full) LcdText("FULL", new Vector2(r.X + 170, y + 2), DigUiPalette.Bad, 2);
        }

        /// <summary>HUD B's suit meter inside the left visor pod.</summary>
        public static Rectangle SuitMeterB
        {
            get
            {
                var r = DigHudLayoutB.VisorLeft;
                return new Rectangle(r.X + 42, r.Y + 8, r.Width - 52, 14);
            }
        }

        private void VisorCentreB(RunFrame f)
        {
            var r = DigHudLayoutB.VisorCentre;
            Pod(r);
            var amber = DigUiPalette.Amber;
            string metres = $"{DigBiomes.Metres(f.Depth)}M";
            string place = f.Shift is DigLevelComponent lv ? $"{lv.Biome.Name} {DigShiftRules.LevelInBiome(lv.Level)}" : f.Depth < 4f ? "SURFACE" : f.Biome.Name;
            LcdText(metres, new Vector2(r.X + 12, r.Y + 8), amber, 2);
            float mx = r.X + 12 + DigPixelFont.Measure(metres, 2).X + 10;
            LcdText(place, new Vector2(mx, r.Y + 8), amber, DigUiPainter.FitScale(place, r.Right - 56 - mx, 2));
            _ui.Icon(DigSprites.IconBomb, "bomb", new Vector2(r.Right - 44, r.Y + 6), 2, amber);
            LcdText($"{f.Dig.Bombs}", new Vector2(r.Right - 24, r.Y + 8), amber, 2);

            var line2 = new Vector2(r.X + 12, r.Y + 28);
            var line3 = new Vector2(r.X + 12, r.Y + 50);
            float width = r.Width - 24;
            if (f.Shift is DigLevelComponent level)
            {
                LcdText($"LEVEL {level.Level + 1}/{DigShiftRules.LevelCount}", line2, amber, 2);
                string tag = level.Station ? "STATION" : !level.Last && DigShiftRules.IsStation(level.Level + 1) ? "NEXT: STATION" : string.Empty;
                if (tag.Length > 0) _ui.Font.DrawRight(_ui.Batch, tag, new Vector2(r.Right - 12, line2.Y), level.Station ? DigUiPalette.Mint : amber, 2, DigUiPalette.AmberDim);
            }
            else if (f.Run.Mode == DigMode.Dive)
            {
                float air = f.Run.OxygenMax <= 0 ? 0 : f.Run.Oxygen / f.Run.OxygenMax;
                LcdText("AIR", line2, amber, 2);
                _ui.Gauge(new Rectangle((int)line2.X + 42, (int)line2.Y, 200, 14), air, air < 0.25f ? DigUiPalette.Bad : amber, 12);
                LcdText($"{f.Run.Oxygen:0}S", new Vector2(line2.X + 252, line2.Y), amber, 2);
            }
            string objective = ObjectiveLine(f, out bool urgent);
            Color oc = urgent && ((int)(f.Run.Time * 2f) & 1) == 0 ? Color.White : amber;
            LcdText(objective, f.Shift.HasValue || f.Run.Mode == DigMode.Dive ? line3 : line2, oc, DigUiPainter.FitScale(objective, width, 2));
        }

        /// <summary>The objective / clock line of the run (all HUD looks but A, which draws its own on the wrist LCD).</summary>
        private string ObjectiveLine(RunFrame f, out bool urgent)
        {
            var run = f.Run; var dig = f.Dig;
            urgent = false;
            if (f.Shift.HasValue)
            {
                var tremor = DigTremorPressure.WristText(f.World);
                if (tremor != null) { urgent = true; return tremor; }
                var countdown = DigTremorPressure.Countdown(f.World);
                if (countdown.HasValue) { urgent = countdown.Value < 10f; return $"TREMORS IN {Clock(countdown.Value)}"; }
                urgent = dig.CarryingRelic;
                return DigShiftSystem.ObjectiveText(f.World);
            }
            switch (run.Mode)
            {
                case DigMode.Dive:
                    return run.ObjectiveDone ? "OBJECTIVE DONE" : $"BEST {f.Meta?.DiveBestMetres ?? 0}M";
                case DigMode.Contract:
                {
                    float left = DigVariantRules.ContractTimeLeft(run);
                    urgent = left < 20f;
                    return DigVariantRules.QuotaMet(run, dig) ? $"QUOTA MET  {Clock(left)}  TO THE LIFT" : $"C{run.ContractLevel}  {Clock(left)}  BANKED {run.GoldBanked}/{run.Quota}";
                }
                default:
                    urgent = run.ObjectiveDone || dig.CarryingRelic;
                    return run.ObjectiveDone ? "OBJECTIVE DONE: EXTRACT"
                        : dig.CarryingRelic ? "RELIC IN HAND: EXTRACT"
                        : run.Objective == DigObjectiveType.Depth ? $"REACH {DigBiomes.Metres(run.ObjectiveDepth)}M"
                        : DigRunRules.ObjectiveName(run.Objective);
            }
        }

        /// <summary>The ledger figure of the run: DEBT (main), QUOTA (contract) or BEST (dive), with its fill.</summary>
        private static (string Label, string Value, float Fraction) LedgerFigure(RunFrame f)
        {
            var run = f.Run; var meta = f.Meta;
            switch (run.Mode)
            {
                case DigMode.Contract:
                    return ("QUOTA", $"{run.GoldBanked}/{run.Quota}", run.Quota <= 0 ? 0f : run.GoldBanked / (float)run.Quota);
                case DigMode.Dive:
                    return ("BEST", $"{meta?.DiveBestMetres ?? 0}M", (meta?.DiveBestMetres ?? 0) <= 0 ? 0f : MathHelper.Clamp(run.MaxDepth / DigBiomes.PixelsPerMetre / Math.Max(1, meta.DiveBestMetres), 0f, 1f));
                default:
                    return ("DEBT", meta != null ? $"{meta.DebtPaid}/{meta.DebtTotal}" : "0/0", meta == null || meta.DebtTotal <= 0 ? 0f : meta.DebtPaid / (float)meta.DebtTotal);
            }
        }

        private int ShownBank(RunFrame f, out float glow)
        {
            glow = 0f;
            int bank = f.Shift is DigLevelComponent level ? DigReasonsRules.BankValue(f.Dig.Gold, level.Level) : f.Dig.Gold;
            if (f.Shift.HasValue && DigClaritySystem.TryGet(f.World, out var clarity) && !float.IsNaN(clarity.ShownBank)) { bank = (int)MathF.Round(clarity.ShownBank); glow = clarity.BankGlow; }
            return bank;
        }

        private void VisorRightB(RunFrame f)
        {
            var r = DigHudLayoutB.VisorRight;
            Pod(r);
            var amber = DigUiPalette.Amber;
            var (label, value, fraction) = LedgerFigure(f);
            _ui.Font.Draw(_ui.Batch, label, new Vector2(r.X + 10, r.Y + 9), DigUiPalette.AmberDim * 1.6f, 1);
            _ui.Font.DrawRight(_ui.Batch, value, new Vector2(r.Right - 10, r.Y + 6), amber, DigUiPainter.FitScale(value, r.Width - 60, 2), DigUiPalette.AmberDim);
            // A thin progress line under it (no hazard fill on the visor).
            var bar = new Rectangle(r.X + 10, r.Y + 24, r.Width - 20, 3);
            _ui.Rect(bar, new Color(30, 26, 20));
            _ui.Rect(new Rectangle(bar.X, bar.Y, (int)(bar.Width * MathHelper.Clamp(fraction, 0f, 1f)), bar.Height), DigUiPalette.Hazard);

            if (!f.Shift.HasValue) return;
            int bank = ShownBank(f, out float glow);
            _ui.Font.Draw(_ui.Batch, "BANK", new Vector2(r.X + 10, r.Y + 37), DigUiPalette.AmberDim * 1.6f, 1);
            var bankColor = glow > 0f ? Color.Lerp(DigUiPalette.Gold, Color.White, Math.Min(1f, glow * 1.6f)) : DigUiPalette.Gold;
            LcdText($"{bank}", new Vector2(r.X + 40, r.Y + 33), bankColor, 2);
            bool heavy = DigHeavyPocketsSystem.IsOn(f.World);
            float load = DigReasonsRules.Load(f.Dig);
            int slow = (int)MathF.Round((1f - DigReasonsRules.SpeedFactor(load)) * 100f);
            Color c = !heavy ? DigUiPalette.Dim : load >= 0.75f ? DigUiPalette.Bad : load >= 0.4f ? amber : DigUiPalette.Mint;
            string text = !heavy ? "LOAD OFF" : slow > 0 ? $"-{slow}% SPD" : "LIGHT";
            _ui.Font.DrawRight(_ui.Batch, text, new Vector2(r.Right - 10, r.Y + 33), c, 2, DigUiPalette.AmberDim);
        }

        private void WristB(RunFrame f)
        {
            var r = DigHudLayoutB.Wrist;
            var dig = f.Dig;
            // Strap across the bottom-left corner, then the device body.
            _ui.Rect(new Rectangle(r.X - 12, r.Y + 18, r.Width + 24, r.Height - 30), StrapEdge);
            _ui.Rect(new Rectangle(r.X - 12, r.Y + 20, r.Width + 24, r.Height - 34), Strap);
            var body = new Rectangle(r.X + 6, r.Y, r.Width - 12, r.Height);
            _ui.Rect(new Rectangle(body.X + 3, body.Y + 3, body.Width, body.Height), DigUiPalette.Shadow * 0.6f);
            _ui.Rect(body, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(body.X + 2, body.Y + 2, body.Width - 4, body.Height - 4), DigUiPalette.SteelDark);
            var glass = new Rectangle(body.X + 5, body.Y + 4, body.Width - 10, body.Height - 8);
            _ui.Lcd(glass);

            var tools = DigToolBelt.Tools;
            int selected = DigToolBelt.IndexOf(dig.SelectedTool);
            var amber = DigUiPalette.Amber;
            LcdText(tools[selected].Name, new Vector2(glass.X + 6, glass.Y + 5), amber, 1);
            if (dig.FuelMax > 0f)
            {
                float fuel = MathHelper.Clamp(dig.Fuel / dig.FuelMax, 0f, 1f);
                bool drill = tools[selected].Type == DigToolType.Drill;
                var gauge = new Rectangle(glass.Right - 98, glass.Y + 3, 92, 11);
                _ui.Font.Draw(_ui.Batch, "FUEL", new Vector2(gauge.X - 30, glass.Y + 5), drill ? amber : DigUiPalette.AmberDim * 1.6f, 1);
                _ui.Gauge(gauge, fuel, fuel < 0.25f ? DigUiPalette.Bad : drill ? amber : DigArtMath.Mix(amber, Color.Black, 0.35f), 8);
            }

            for (int i = 0; i < tools.Length; i++)
            {
                var tool = tools[i];
                var slot = DigHudLayoutB.Slot(i);
                bool on = i == selected;
                bool empty = tool.Empty?.Invoke(dig) ?? false;
                // Selected = lit cell (amber), the rest dark cells with amber outlines of their icons.
                _ui.Rect(slot, on ? (empty ? DigUiPalette.Bad : amber) : new Color(26, 18, 10));
                Color icon = on ? DigUiPalette.LcdBack : empty ? DigUiPalette.AmberDim : DigArtMath.Mix(amber, Color.Black, 0.3f);
                _ui.Icon(tool.Icon, "tool-" + tool.Name, new Vector2(slot.Center.X - 12, slot.Center.Y - 13), 3, icon);
                string count = tool.Count?.Invoke(dig) ?? (empty ? "0" : null);
                if (count != null) _ui.Font.DrawRight(_ui.Batch, count, new Vector2(slot.Right - 2, slot.Bottom - 9), on ? DigUiPalette.LcdBack : empty ? DigUiPalette.Bad : amber, 1);
                if (tool.KeyHint != null) _ui.Font.Draw(_ui.Batch, tool.KeyHint, new Vector2(slot.X + 2, slot.Y + 2), on ? DigUiPalette.LcdBack : amber, 1);
            }
            _ui.Font.Draw(_ui.Batch, "Q", new Vector2(glass.X + 2, DigHudLayoutB.Slot(0).Center.Y - 3), DigUiPalette.AmberDim * 1.6f, 1);
            _ui.Font.DrawRight(_ui.Batch, "E", new Vector2(glass.Right - 2, DigHudLayoutB.Slot(0).Center.Y - 3), DigUiPalette.AmberDim * 1.6f, 1);
        }

        private void PromptB(World world)
        {
            foreach (var e in world.Query<UIContextPromptComponent>())
            {
                var prompt = world.GetComponent<UIContextPromptComponent>(e);
                if (!prompt.Visible) return;
                var r = DigHudLayoutB.Prompt;
                Pod(r);
                string key = string.IsNullOrEmpty(prompt.KeyText) ? "F" : prompt.KeyText;
                var keyRect = new Rectangle(r.X + 10, r.Y + 9, 30, 30);
                _ui.Rect(keyRect, DigUiPalette.Amber);
                _ui.TextCentered(key, keyRect.Center.ToVector2(), DigUiPalette.LcdBack, key.Length > 2 ? 1 : 2, shadow: false);
                float width = r.Right - (r.X + 52) - 10;
                string action = (prompt.ActionText ?? string.Empty).ToUpperInvariant();
                string detail = (prompt.DetailText ?? string.Empty).ToUpperInvariant();
                LcdText(action, new Vector2(r.X + 52, r.Y + 8), DigUiPalette.Amber, DigUiPainter.FitScale(action, width, 2));
                if (detail.Length > 0) LcdText(detail, new Vector2(r.X + 52, r.Y + 28), DigUiPalette.AmberDim * 1.8f, DigUiPainter.FitScale(detail, width, 2));
                return;
            }
        }

        // ---------------- lift terminal (B) ----------------

        /// <summary>The lift's own amber terminal: same rectangles as HUD A's panel (DigLiftPanel hit tests), drawn as
        /// one dark glass screen with LCD lines; the selected row is lit amber.</summary>
        private void LiftPanelB(World world, DigLevelComponent level, DigPlayerComponent dig, StatsComponent stats)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 120));
            var f = DigLiftPanel.Frame(level);
            // Terminal casing and screen.
            _ui.Rect(new Rectangle(f.X + 4, f.Y + 4, f.Width, f.Height), DigUiPalette.Shadow * 0.6f);
            _ui.Rect(f, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(f.X + 2, f.Y + 2, f.Width - 4, f.Height - 4), DigUiPalette.SteelDark);
            var screen = new Rectangle(f.X + 10, f.Y + 10, f.Width - 20, f.Height - 20);
            _ui.Lcd(screen);
            var amber = DigUiPalette.Amber;
            var dim = DigUiPalette.AmberDim * 1.8f;
            string title = level.Station ? "STATION LIFT" : "SHAFT LIFT";
            _ui.Font.DrawCentered(_ui.Batch, title, new Vector2(f.Center.X, f.Y + 26), amber, 3, DigUiPalette.AmberDim);
            var band = DigLiftPanel.Band(level);
            string bandText = $"LEVEL {level.Level + 1}/{DigShiftRules.LevelCount}   {level.Biome.Name} {DigShiftRules.LevelInBiome(level.Level)}";
            _ui.Rect(new Rectangle(band.X, band.Bottom - 2, band.Width, 1), DigUiPalette.AmberDim);
            _ui.Font.DrawCentered(_ui.Batch, bandText, band.Center.ToVector2(), level.Biome.Accent, DigUiPainter.FitScale(bandText, band.Width - 16, 2));

            var paper = DigLiftPanel.Paper(level);
            int y = paper.Y + 7;
            foreach (var (label, value, good) in LiftLines(world, level, dig, stats))
            {
                _ui.Font.Draw(_ui.Batch, label, new Vector2(paper.X + 10, y), dim, 2);
                int scale = DigUiPainter.FitScale(value, paper.Width - 20 - DigPixelFont.Measure(label, 2).X - 20, 2);
                _ui.Font.DrawRight(_ui.Batch, value, new Vector2(paper.Right - 10, y + (scale == 1 ? 4 : 0)), good == 1 ? DigUiPalette.Mint : good < 0 ? DigUiPalette.Bad : amber, scale, DigUiPalette.AmberDim);
                y += DigLiftPanel.InfoLine;
            }

            var rows = DigLiftPanel.Choices(level);
            int bonus = DigShiftRules.DepthBonus(dig.Gold, level.Level + 1);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = DigLiftPanel.Row(level, i);
                bool on = i == level.PanelIndex;
                string text = DigLiftPanel.Label(rows[i], level, dig.Gold + bonus, dig.Gold).ToUpperInvariant();
                if (on) _ui.Rect(row, amber);
                else _ui.Rect(new Rectangle(row.X, row.Bottom - 1, row.Width, 1), DigUiPalette.AmberDim);
                string shown = on ? "> " + text : text;
                _ui.Font.DrawCentered(_ui.Batch, shown, row.Center.ToVector2(), on ? DigUiPalette.LcdBack : amber, DigUiPainter.FitScale(shown, row.Width - 20, 2), on ? (Color?)null : DigUiPalette.AmberDim);
            }
            _ui.Font.DrawCentered(_ui.Batch, "W/S  ENTER TO CHOOSE    ESC TO CLOSE", new Vector2(f.Center.X, f.Bottom - 20), dim, 1);
            if (level.PanelNoticeTime > 0f && !string.IsNullOrEmpty(level.PanelNotice))
                Notice(level.PanelNotice.ToUpperInvariant(), f.Bottom + 24, Math.Min(1f, level.PanelNoticeTime * 2f));
        }

        /// <summary>The lift panel's info lines (label, value, +1 good / -1 risk / 0 plain), counted up as it opens.</summary>
        private static System.Collections.Generic.List<(string Label, string Value, int Good)> LiftLines(World world, DigLevelComponent level, DigPlayerComponent dig, StatsComponent stats)
        {
            int descended = level.Level + 1;
            int bonus = DigShiftRules.DepthBonus(dig.Gold, descended);
            float count = DigClaritySystem.TryGet(world, out var clarity) ? Math.Clamp(clarity.PanelOpenFor / DigClarityRules.PanelCountTime, 0f, 1f) : 1f;
            count = 1f - (1f - count) * (1f - count);
            int Counted(int v) => (int)MathF.Round(v * count);
            var lines = new System.Collections.Generic.List<(string, string, int)>
            {
                ("CARRYING", $"{Counted(dig.Gold)} GOLD  {Counted(dig.Iron)} IRON{(dig.CarryingRelic ? "  RELIC" : "")}", 0),
                ($"DEPTH BONUS {descended}X{(int)MathF.Round(DigShiftRules.DepthBonusPerLevel * 100f)}%", $"+{Counted(bonus)} GOLD", bonus > 0 ? 1 : 0),
                ("CLOCK OUT BANKS", $"{Counted(dig.Gold + bonus)} GOLD", 1),
            };
            if (!level.Last) lines.Add(("GO DEEPER RISKS", $"{Counted(dig.Gold)} GOLD IF YOU DIE", -1));
            if (level.Last) lines.Add(("NEXT", "THE OLD WORKS: LOCKED", 0));
            else
            {
                int next = level.Level + 1;
                lines.Add(("NEXT", $"LEVEL {next + 1} {DigShiftRules.BiomeOf(next).Name}{(DigShiftRules.IsStation(next) ? " STATION" : "")}", 0));
            }
            if (level.Station) { var st = DigLiftPanel.StationLine(level, dig, stats.Health, stats.MaxHealth); lines.Add((st.Label, st.Value, 0)); }
            return lines;
        }
    }
}
