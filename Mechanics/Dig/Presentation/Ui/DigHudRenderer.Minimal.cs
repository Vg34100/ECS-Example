using System;
using System.Linq;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Camera.Systems;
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
    /// The run HUD (the user's pick 2026-12-15, was HUD C "minimal"): bare stencil text on a soft shade in the corners (depth/level/objective
    /// top left, satchel/bank top right), the tool in hand bottom left, the suit meter floating over the miner while
    /// it is not full or just changed, drill fuel under the feet while the drill is in hand. The whole belt peeks for
    /// a moment after a tool switch; the full plates (<see cref="DigHudLayout"/>) come back while the manifest (TAB) is open. The lift
    /// panel is the riveted plate + work order (<see cref="LiftPanel"/>). Layout in <see cref="DigHudLayoutC"/>.
    /// </summary>
    public sealed partial class DigHudRenderer
    {
        public const float BeltPeekSeconds = 1.6f, MeterPeekSeconds = 3f;
        private DigToolType _lastTool;
        private int _lastHp = -1;
        private float _beltPeek, _meterPeek, _lastRunTime = -1f;

        private void DrawRunC(RunFrame f)
        {
            float dt = _lastRunTime < 0f ? 0f : Math.Clamp(f.Run.Time - _lastRunTime, 0f, 0.1f);
            _lastRunTime = f.Run.Time;
            if (f.Dig.SelectedTool != _lastTool) { _lastTool = f.Dig.SelectedTool; _beltPeek = BeltPeekSeconds; }
            if (f.Hp != _lastHp) { if (_lastHp >= 0) _meterPeek = MeterPeekSeconds; _lastHp = f.Hp; }
            _beltPeek = Math.Max(0f, _beltPeek - dt);
            _meterPeek = Math.Max(0f, _meterPeek - dt);

            if (ManifestOpen(f.World)) { DrawPanelsA(f); return; } // on demand: the full plates

            MinerReadouts(f);
            Pin(DigHudLayoutC.TopLeft); TopLeftC(f); Unpin();
            Pin(DigHudLayoutC.TopRight); TopRightC(f); Unpin();
            if (_beltPeek > 0f) { Pin(DigHudLayout.Belt); Belt(f.World, f.Dig); Unpin(); }
            else { Pin(DigHudLayoutC.Tool); ToolC(f); Unpin(); }
            Pin(DigHudLayoutC.Prompt); PromptC(f.World); Unpin();
        }

        private static bool ManifestOpen(World world) =>
            world.Query<UISelectionMenuComponent>().Any(e =>
            {
                var m = world.GetComponent<UISelectionMenuComponent>(e);
                return m.Visible && m.Entries != null && m.Title != "Shop";
            });

        /// <summary>A soft dark shade behind bare text (no edge, no plate).</summary>
        private void Shade(Rectangle r, float alpha = 0.5f)
        {
            _ui.Rect(new Rectangle(r.X + 2, r.Y, r.Width - 4, r.Height), DigUiPalette.Shadow * alpha);
            _ui.Rect(new Rectangle(r.X, r.Y + 2, 2, r.Height - 4), DigUiPalette.Shadow * alpha);
            _ui.Rect(new Rectangle(r.Right - 2, r.Y + 2, 2, r.Height - 4), DigUiPalette.Shadow * alpha);
        }

        private void TopLeftC(RunFrame f)
        {
            var r = DigHudLayoutC.TopLeft;
            string metres = $"{DigBiomes.Metres(f.Depth)}M";
            string place = f.Shift is DigLevelComponent lv ? $"{lv.Biome.Name} {DigShiftRules.LevelInBiome(lv.Level)}  L{lv.Level + 1}/{DigShiftRules.LevelCount}" : f.Depth < 4f ? "SURFACE" : f.Biome.Name;
            string objective = ObjectiveLine(f, out bool urgent);
            int oScale = DigUiPainter.FitScale(objective, r.Width - 16, 2);
            var size1 = DigPixelFont.Measure(metres + "  " + place, 2);
            var size2 = DigPixelFont.Measure(objective, oScale);
            Shade(new Rectangle(r.X, r.Y, (int)Math.Min(r.Width, Math.Max(size1.X, size2.X) + 16), r.Height));
            _ui.Text(metres, new Vector2(r.X + 8, r.Y + 6), DigUiPalette.Amber, 2);
            float px = r.X + 8 + DigPixelFont.Measure(metres + " ", 2).X;
            _ui.Text(place, new Vector2(px, r.Y + 6), DigUiPalette.Ink, DigUiPainter.FitScale(place, r.Right - 8 - px, 2));
            Color oc = urgent && ((int)(f.Run.Time * 2f) & 1) == 0 ? Color.White : DigUiPalette.Dim;
            _ui.Text(objective, new Vector2(r.X + 8, r.Y + 26 + (2 - oScale) * 3), oc, oScale);
        }

        private void TopRightC(RunFrame f)
        {
            var r = DigHudLayoutC.TopRight;
            var dig = f.Dig;
            bool full = dig.CarryCap > 0 && dig.Gold >= dig.CarryCap;
            string gold = $"{dig.Gold}/{dig.CarryCap}";
            int gScale = DigUiPainter.FitScale(gold, r.Width - 40, 2);
            string second;
            Color secondColor = DigUiPalette.Dim;
            if (f.Shift.HasValue)
            {
                int bank = ShownBank(f, out float glow);
                second = $"BANK {bank}";
                if (glow > 0f) secondColor = Color.Lerp(DigUiPalette.Gold, Color.White, Math.Min(1f, glow * 1.6f));
                float load = DigReasonsRules.Load(dig);
                int slow = (int)MathF.Round((1f - DigReasonsRules.SpeedFactor(load)) * 100f);
                if (DigHeavyPocketsSystem.IsOn(f.World) && slow > 0) second += $"  -{slow}% SPD";
            }
            else
            {
                var (label, value, _) = LedgerFigure(f);
                second = $"{label} {value}";
            }
            int sScale = DigUiPainter.FitScale(second, r.Width - 16, 2);
            // Carried iron (MAIN) sits left of the gold, in the iron ore colour.
            string iron = f.Run.Mode == DigMode.Main && dig.Iron > 0 ? dig.Iron.ToString() : null;
            float ironW = iron == null ? 0f : DigPixelFont.Measure(iron, 2).X + 40;
            float w = Math.Max(DigPixelFont.Measure(gold, gScale).X + 30 + ironW, DigPixelFont.Measure(second, sScale).X) + 16;
            Shade(new Rectangle(r.Right - (int)Math.Min(r.Width, w), r.Y, (int)Math.Min(r.Width, w), r.Height));
            _ui.TextRight(gold, new Vector2(r.Right - 8, r.Y + 6), full ? DigUiPalette.Bad : DigUiPalette.Gold, gScale);
            float goldIcon = r.Right - 8 - DigPixelFont.Measure(gold, gScale).X - 24;
            _ui.Icon(DigSprites.IconGold, "gold", new Vector2(goldIcon, r.Y + 4), 2, DigUiPalette.Gold);
            if (iron != null)
            {
                _ui.TextRight(iron, new Vector2(goldIcon - 10, r.Y + 6), DigUiPalette.Iron, 2);
                _ui.Icon(DigSprites.IconIron, "iron", new Vector2(goldIcon - 10 - DigPixelFont.Measure(iron, 2).X - 22, r.Y + 4), 2, DigUiPalette.Iron);
            }
            _ui.TextRight(second, new Vector2(r.Right - 8, r.Y + 26 + (2 - sScale) * 3), secondColor, sScale);
            // gems:resource (DigEconomy): carried gems under the panel, in the gem colour (gems:gold never carries any).
            if (dig.GemsAsResource)
                _ui.TextRight($"{dig.Gems} GEMS", new Vector2(r.Right - 8, r.Bottom + 4), DigClarityRules.Gem, 2);
        }

        /// <summary>Suit meter over the miner's head (while not full / just changed / at 1 HP), fuel under the feet
        /// while the drill is in hand. Clamped into the free band so it never sits under a corner readout.</summary>
        private void MinerReadouts(RunFrame f)
        {
            var head = CameraSystem.WorldToScreen(f.World, f.PlayerCenter - new Vector2(0f, 6f));
            var safe = DigHudLayouts.SafeArea(ECS_Base.Mechanics.UI.Systems.UIScaling.Scale);
            bool showMeter = f.Hp < f.MaxHp || _meterPeek > 0f;
            if (showMeter)
            {
                var area = DigHudLayoutC.MeterOver(head);
                area.X = Math.Clamp(area.X, safe.X, safe.Right - area.Width);
                area.Y = Math.Clamp(area.Y, safe.Y, safe.Bottom - area.Height);
                float alpha = f.Hp < f.MaxHp ? 1f : Math.Min(1f, _meterPeek * 2f);
                _ui.Meter(area, f.Hp, f.MaxHp, f.Hp <= 1 ? DigUiPalette.Bad : DigUiPalette.Health, DigUiPalette.SteelDark, alpha, 1);
            }
            var tool = DigToolBelt.Tools[DigToolBelt.IndexOf(f.Dig.SelectedTool)];
            if (tool.Type == DigToolType.Drill && f.Dig.FuelMax > 0f)
            {
                var feet = CameraSystem.WorldToScreen(f.World, f.PlayerCenter + new Vector2(0f, 7f));
                var bar = new Rectangle((int)feet.X - 20, (int)feet.Y + 10, 40, 5);
                bar.Y = Math.Clamp(bar.Y, safe.Y, safe.Bottom - bar.Height);
                float fuel = MathHelper.Clamp(f.Dig.Fuel / f.Dig.FuelMax, 0f, 1f);
                _ui.Rect(bar, DigUiPalette.Edge * 0.8f);
                _ui.Rect(new Rectangle(bar.X + 1, bar.Y + 1, (int)((bar.Width - 2) * fuel), bar.Height - 2), fuel < 0.25f ? DigUiPalette.Bad : DigUiPalette.Amber);
            }
        }

        private void ToolC(RunFrame f)
        {
            var r = DigHudLayoutC.Tool;
            var dig = f.Dig;
            var tool = DigToolBelt.Tools[DigToolBelt.IndexOf(dig.SelectedTool)];
            bool empty = tool.Empty?.Invoke(dig) ?? false;
            string name = tool.Name;
            string count = tool.Count?.Invoke(dig);
            if (count != null) name += " " + count;
            var size = DigPixelFont.Measure(name, 2);
            Shade(new Rectangle(r.X, r.Y, Math.Min(r.Width, (int)size.X + 58), r.Height));
            _ui.Icon(tool.Icon, "tool-" + tool.Name, new Vector2(r.X + 8, r.Y + 4), 4, empty ? DigArtMath.Mix(tool.Main, Color.Black, 0.6f) : tool.Main);
            _ui.Text(name, new Vector2(r.X + 48, r.Y + 13), empty ? DigUiPalette.Bad : DigUiPalette.Ink, DigUiPainter.FitScale(name, r.Width - 56, 2));
        }

        private void PromptC(World world)
        {
            foreach (var e in world.Query<UIContextPromptComponent>())
            {
                var prompt = world.GetComponent<UIContextPromptComponent>(e);
                if (!prompt.Visible) return;
                var r = DigHudLayoutC.Prompt;
                string action = (prompt.ActionText ?? string.Empty).ToUpperInvariant();
                string detail = (prompt.DetailText ?? string.Empty).ToUpperInvariant();
                string text = detail.Length > 0 ? action + "  " + detail : action;
                int scale = DigUiPainter.FitScale(text, r.Width - 54, 2);
                var size = DigPixelFont.Measure(text, scale);
                int w = Math.Min(r.Width, (int)size.X + 56);
                var box = new Rectangle(r.Center.X - w / 2, r.Y, w, r.Height);
                Shade(box);
                _ui.Key(new Rectangle(box.X + 6, box.Y + 6, 28, 28), string.IsNullOrEmpty(prompt.KeyText) ? "F" : prompt.KeyText);
                _ui.Text(text, new Vector2(box.X + 44, box.Center.Y - size.Y / 2), DigUiPalette.Ink, scale);
                return;
            }
        }

        /// <summary>The objective / clock line of the run (the minimal HUD's top-left line).</summary>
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
    }
}
