using System;
using Microsoft.Xna.Framework;
using ECS_Base.Mechanics.Camera.Systems;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Sprites;
using ECS_Base.Mechanics.Dig.Systems;
using ECS_Base.Mechanics.Movement.Components;
using ECS_Base.Mechanics.Stats.Components;
using ECS_Base.Mechanics.UI.Components;
using ECS_Base.Mechanics.UI.Systems;

namespace ECS_Base.Mechanics.Dig.Presentation.Ui
{
    /// <summary>
    /// Dig's in-run HUD in its own style (the shared HUD components keep the data but are tagged UICustomDrawn):
    /// inmate ID tag with suit pips, satchel and iron plates, the amber wrist device (depth, biome, bombs, objective
    /// or variant clock), the debt ledger, the tool belt, the work-order prompt, the commissary (shop) and the
    /// manifest (inventory), world markers, notices and the art-style label.
    /// </summary>
    public sealed partial class DigHudRenderer
    {
        private readonly DigUiPainter _ui;
        private readonly Action<Matrix> _restart;

        /// <param name="restart">Restarts the screen batch under a transform (identity = plain screen space).</param>
        public DigHudRenderer(DigUiPainter painter, Action<Matrix> restart)
        {
            _ui = painter;
            _restart = restart;
        }

        private void Pin(Rectangle element)
        {
            if (UIScaling.IsActive) _restart(UIScaling.HudMatrix(element.Center.ToVector2()));
        }

        private void Unpin()
        {
            if (UIScaling.IsActive) _restart(Matrix.Identity);
        }

        public void DrawRun(World world, DigRunComponent run, DigMetaState meta, bool showPanels)
        {
            if (!DigWorldUtils.TryGetWorld(world, out _, out var map)) return;
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, PositionComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var pos = world.GetComponent<PositionComponent>(player).Value + new Vector2(3, 5);
            float depth = Math.Max(0f, pos.Y - map.SurfaceY);
            bool shift = DigShiftSystem.TryGetLevel(world, out _, out var shiftLevel);
            if (shift) depth += shiftLevel.Shift?.DepthOffset ?? 0f; // shift: metres across levels
            var biome = DigBiomes.At(map, pos.Y);
            world.TryGetComponent<StatsComponent>(player, out var stats);

            var variant = DigPresentation.Get(world).Hud;
            Markers(world, run, dig, variant);
            if (!showPanels) return;
            Clarity(world, run, pos);

            var frame = new RunFrame { World = world, Run = run, Meta = meta, Dig = dig, Stats = stats, Depth = depth, Biome = biome, Shift = shift ? shiftLevel : (DigLevelComponent?)null, Player = player, PlayerCenter = pos };
            if (variant == DigHudVariant.B) { DrawRunB(frame); Menus(world, dig); StyleLabel(world); return; }
            if (variant == DigHudVariant.C) { DrawRunC(frame); Menus(world, dig); StyleLabel(world); return; }
            DrawPanelsA(frame);
            Menus(world, dig);
            StyleLabel(world);
        }

        /// <summary>What one frame of the run HUD reads (shared by the three looks).</summary>
        private struct RunFrame
        {
            public World World;
            public DigRunComponent Run;
            public DigMetaState Meta;
            public DigPlayerComponent Dig;
            public StatsComponent Stats;
            public float Depth;
            public DigBiome Biome;
            public DigLevelComponent? Shift;
            public Entity Player;
            public Vector2 PlayerCenter;
            public int Hp => Math.Max(0, (int)MathF.Ceiling(Stats.Health));
            public int MaxHp => Math.Max(1, (int)MathF.Ceiling(Stats.MaxHealth));
        }

        /// <summary>HUD A: riveted plates pinned to the corners (the original layout, cleaned up).</summary>
        private void DrawPanelsA(RunFrame f)
        {
            var world = f.World; var run = f.Run; var meta = f.Meta; var dig = f.Dig; var stats = f.Stats;
            bool shift = f.Shift.HasValue;
            var shiftLevel = f.Shift ?? default;
            float depth = f.Depth; var biome = f.Biome;
            Pin(DigHudLayout.IdTag); IdTag(stats, meta); Unpin();
            Pin(DigHudLayout.Satchel); Satchel(dig); Unpin();
            if (run.Mode == DigMode.Main) { Pin(DigHudLayout.Iron); IronPlate(dig); Unpin(); }
            if (shift) { Pin(DigHudLayout.Haul); Haul(world, dig, shiftLevel); Unpin(); }
            var wrist = shift ? DigHudLayout.WristShift : DigHudLayout.Wrist;
            Pin(wrist); Wrist(world, wrist, run, dig, depth, biome, shift ? shiftLevel : (DigLevelComponent?)null); Unpin();
            Pin(DigHudLayout.Ledger); Ledger(run, dig, meta); Unpin();
            Pin(DigHudLayout.Belt); Belt(world, dig); Unpin();
            Pin(DigHudLayout.Prompt); Prompt(world); Unpin();
        }

        // ---------------- panels ----------------

        private void IdTag(StatsComponent stats, DigMetaState meta)
        {
            var r = DigHudLayout.IdTag;
            _ui.Plate(r);
            var tag = new Rectangle(r.X + 6, r.Y + 8, 112, r.Height - 16);
            _ui.Tag(tag);
            _ui.Font.Draw(_ui.Batch, "INMATE", new Vector2(tag.X + 18, tag.Y + 6), DigUiPalette.HazardDark, 1);
            int sentence = meta?.Sentence ?? 1;
            _ui.Font.Draw(_ui.Batch, $"D-{4470 + sentence}", new Vector2(tag.X + 18, tag.Y + 20), DigUiPalette.HazardDark, 2);

            int max = Math.Max(1, (int)MathF.Ceiling(stats.MaxHealth));
            int hp = Math.Max(0, (int)MathF.Ceiling(stats.Health));
            _ui.Text("SUIT", new Vector2(tag.Right + 10, r.Y + 10), DigUiPalette.Dim, 1);
            // Pips while they stay readable, else a segmented bar with the number (never past the plate: DigUiTests).
            _ui.Meter(SuitMeterArea, hp, max, hp <= 1 ? DigUiPalette.Bad : DigUiPalette.Health, DigUiPalette.SteelDark);
        }

        /// <summary>Where HUD A's suit meter goes inside the ID tag plate.</summary>
        public static Rectangle SuitMeterArea
        {
            get
            {
                var r = DigHudLayout.IdTag;
                int tagRight = r.X + 6 + 112;
                return new Rectangle(tagRight + 10, r.Y + 24, r.Right - tagRight - 20, 28);
            }
        }

        private void Satchel(DigPlayerComponent dig)
        {
            var r = DigHudLayout.Satchel;
            bool full = dig.CarryCap > 0 && dig.Gold >= dig.CarryCap;
            _ui.Plate(r, rivets: false);
            _ui.Icon(DigSprites.IconGold, "gold", new Vector2(r.X + 8, r.Y + 5), 3, DigUiPalette.Gold);
            _ui.Text($"{dig.Gold}/{dig.CarryCap}", new Vector2(r.X + 42, r.Y + 7), full ? DigUiPalette.Bad : DigUiPalette.Gold, 2);
            _ui.Gauge(new Rectangle(r.X + 42, r.Y + 25, r.Width - 54, 8), dig.CarryCap <= 0 ? 0f : dig.Gold / (float)dig.CarryCap, full ? DigUiPalette.Bad : DigUiPalette.Gold, 10);
            if (full) _ui.TextRight("FULL", new Vector2(r.Right - 10, r.Y + 7), DigUiPalette.Bad, 2);
        }

        private void IronPlate(DigPlayerComponent dig)
        {
            var r = DigHudLayout.Iron;
            _ui.Plate(r, rivets: false);
            _ui.Icon(DigSprites.IconIron, "iron", new Vector2(r.X + 8, r.Y + 5), 3, DigUiPalette.Iron);
            _ui.Text($"{dig.Iron}", new Vector2(r.X + 42, r.Y + 12), DigUiPalette.Iron, 2);
            _ui.TextRight("IRON", new Vector2(r.Right - 10, r.Y + 14), DigUiPalette.Dim, 1);
        }

        /// <summary>The haul plate: BANK = what CLOCK OUT at the lift would bank now (gold + depth bonus); LOAD = how
        /// much the satchel slows you (HEAVY POCKETS), or OFF.</summary>
        private void Haul(World world, DigPlayerComponent dig, DigLevelComponent level)
        {
            var r = DigHudLayout.Haul;
            _ui.Plate(r, rivets: false);
            int bank = DigReasonsRules.BankValue(dig.Gold, level.Level);
            float glow = 0f;
            if (DigClaritySystem.TryGet(world, out var clarity) && !float.IsNaN(clarity.ShownBank)) { bank = (int)MathF.Round(clarity.ShownBank); glow = clarity.BankGlow; }
            _ui.Text("BANK", new Vector2(r.X + 8, r.Y + 6), DigUiPalette.Dim, 1);
            // The number ticks up as ore comes in and glows white for a moment.
            var bankColor = glow > 0f ? Color.Lerp(DigUiPalette.Gold, Color.White, Math.Min(1f, glow * 1.6f)) : DigUiPalette.Gold;
            _ui.Text($"{bank}", new Vector2(r.X + 8, r.Y + 17 - (glow > 0.45f ? 1 : 0)), bankColor, 2);
            bool heavy = DigHeavyPocketsSystem.IsOn(world);
            float load = DigReasonsRules.Load(dig);
            int slow = (int)MathF.Round((1f - DigReasonsRules.SpeedFactor(load)) * 100f);
            _ui.TextRight("LOAD", new Vector2(r.Right - 10, r.Y + 6), DigUiPalette.Dim, 1);
            if (!heavy) { _ui.TextRight("OFF", new Vector2(r.Right - 10, r.Y + 17), DigUiPalette.Dim, 2); return; }
            Color c = load >= 0.75f ? DigUiPalette.Bad : load >= 0.4f ? DigUiPalette.Amber : DigUiPalette.Mint;
            _ui.TextRight(slow > 0 ? $"-{slow}% SPD" : "LIGHT", new Vector2(r.Right - 10, r.Y + 17), c, 2);
            _ui.Gauge(new Rectangle(r.X + 92, r.Y + 7, 56, 6), load, c, 6);
        }

        private void Wrist(World world, Rectangle r, DigRunComponent run, DigPlayerComponent dig, float depth, DigBiome biome, DigLevelComponent? shift)
        {
            // Strap behind, device body, amber glass.
            var strap = new Color(46, 34, 30);
            _ui.Rect(new Rectangle(r.X - 14, r.Y + 22, r.Width + 28, r.Height - 44), strap);
            // Stitching: dots along the strap's edges (the old 1 px vertical lines read as stray stripes).
            var stitch = new Color(80, 60, 50);
            for (int x = r.X - 11; x < r.X - 1; x += 4) { _ui.Rect(new Rectangle(x, r.Y + 25, 2, 2), stitch); _ui.Rect(new Rectangle(x, r.Bottom - 27, 2, 2), stitch); }
            for (int x = r.Right + 3; x < r.Right + 13; x += 4) { _ui.Rect(new Rectangle(x, r.Y + 25, 2, 2), stitch); _ui.Rect(new Rectangle(x, r.Bottom - 27, 2, 2), stitch); }
            _ui.Plate(r);
            var lcd = new Rectangle(r.X + 12, r.Y + 10, r.Width - 24, r.Height - 20);
            _ui.Lcd(lcd);
            var amber = DigUiPalette.Amber;
            var glow = DigUiPalette.AmberDim;

            string metres = $"{DigBiomes.Metres(depth)}M";
            string place = shift is DigLevelComponent lv ? $"{lv.Biome.Name} {DigShiftRules.LevelInBiome(lv.Level)}" : depth < 4f ? "SURFACE" : biome.Name;
            // The depth shrinks to scale 2 before a long place name ("STONE CAVERNS 1") would drop to scale 1.
            int metresScale = DigUiPainter.FitScale(place, lcd.Width - 32 - DigPixelFont.Measure(metres, 3).X - 58, 2) >= 2 ? 3 : 2;
            int placeScale = DigUiPainter.FitScale(place, lcd.Width - 32 - DigPixelFont.Measure(metres, metresScale).X - 58, 2);
            _ui.Font.Draw(_ui.Batch, metres, new Vector2(lcd.X + 10, lcd.Y + 8 + (3 - metresScale) * 3), amber, metresScale, glow);
            _ui.Font.Draw(_ui.Batch, place, new Vector2(lcd.X + 22 + DigPixelFont.Measure(metres, metresScale).X, lcd.Y + 14), amber, placeScale, glow);
            _ui.Icon(DigSprites.IconBomb, "bomb", new Vector2(lcd.Right - 50, lcd.Y + 6), 2, amber);
            _ui.Font.Draw(_ui.Batch, $"{dig.Bombs}", new Vector2(lcd.Right - 30, lcd.Y + 9), amber, 2, glow);

            var line = new Vector2(lcd.X + 10, lcd.Y + 38);
            float lineWidth = lcd.Width - 20;
            if (shift is DigLevelComponent level)
            {
                // LEVEL n/9 with the station tag, then the level's objective / detours (DigShiftSystem.ObjectiveText).
                string counter = $"LEVEL {level.Level + 1}/{DigShiftRules.LevelCount}";
                _ui.Font.Draw(_ui.Batch, counter, line, amber, 2, glow);
                string tag = level.Station ? "STATION" : !level.Last && DigShiftRules.IsStation(level.Level + 1) ? "NEXT: STATION" : string.Empty;
                if (tag.Length > 0) _ui.Font.DrawRight(_ui.Batch, tag, new Vector2(lcd.Right - 10, line.Y), level.Station ? DigUiPalette.Mint : amber, 2, glow);
                var tremor = DigTremorPressure.WristText(world);
                var at = new Vector2(lcd.X + 10, lcd.Y + 60);
                var countdown = tremor == null ? DigTremorPressure.Countdown(world) : null;
                if (countdown.HasValue)
                {
                    TremorCountdown(at, lcd.Right - 10, countdown.Value, countdown.Value < 10f && ((int)(run.Time * 3f) & 1) == 0 ? Color.White : amber, glow);
                    return;
                }
                var objective = tremor ?? DigShiftSystem.ObjectiveText(world);
                bool urgent = dig.CarryingRelic || tremor != null;
                Color oc = urgent && ((int)(run.Time * 2f) & 1) == 0 ? Color.White : amber;
                _ui.Font.Draw(_ui.Batch, objective, at, oc, DigUiPainter.FitScale(objective, lineWidth, 2), glow);
                return;
            }
            switch (run.Mode)
            {
                case DigMode.Dive:
                {
                    float f = run.OxygenMax <= 0 ? 0 : run.Oxygen / run.OxygenMax;
                    _ui.Font.Draw(_ui.Batch, "AIR", line, amber, 2, glow);
                    _ui.Gauge(new Rectangle((int)line.X + 42, (int)line.Y, 150, 14), f, f < 0.25f ? DigUiPalette.Bad : amber, 12);
                    _ui.Font.Draw(_ui.Batch, $"{run.Oxygen:0}S", new Vector2(line.X + 200, line.Y), amber, 2, glow);
                    break;
                }
                case DigMode.Contract:
                {
                    float left = DigVariantRules.ContractTimeLeft(run);
                    bool met = DigVariantRules.QuotaMet(run, dig);
                    string text = met ? $"QUOTA MET  {Clock(left)}  TO THE LIFT" : $"C{run.ContractLevel}  {Clock(left)}  BANKED {run.GoldBanked}/{run.Quota}";
                    Color c = left < 20f && ((int)(left * 4) & 1) == 0 ? DigUiPalette.Bad : amber;
                    _ui.Font.Draw(_ui.Batch, text, line, c, DigUiPainter.FitScale(text, lineWidth, 2), glow);
                    break;
                }
                default:
                {
                    string text = run.ObjectiveDone ? "OBJECTIVE DONE: EXTRACT"
                        : dig.CarryingRelic ? "RELIC IN HAND: EXTRACT"
                        : run.Objective == DigObjectiveType.Depth ? $"REACH {DigBiomes.Metres(run.ObjectiveDepth)}M"
                        : DigRunRules.ObjectiveName(run.Objective);
                    bool done = run.ObjectiveDone || dig.CarryingRelic;
                    Color c = done && ((int)(run.Time * 2f) & 1) == 0 ? Color.White : amber;
                    _ui.Font.Draw(_ui.Batch, text, line, c, DigUiPainter.FitScale(text, lineWidth, 2), glow);
                    break;
                }
            }
        }

        private void Ledger(DigRunComponent run, DigPlayerComponent dig, DigMetaState meta)
        {
            var r = DigHudLayout.Ledger;
            _ui.Plate(r);
            string label, value;
            float fraction;
            switch (run.Mode)
            {
                case DigMode.Contract:
                    label = "QUOTA"; value = $"{run.GoldBanked}/{run.Quota}";
                    fraction = run.Quota <= 0 ? 0f : run.GoldBanked / (float)run.Quota;
                    break;
                case DigMode.Dive:
                    label = "BEST"; value = $"{meta?.DiveBestMetres ?? 0}M";
                    fraction = (meta?.DiveBestMetres ?? 0) <= 0 ? 0f : MathHelper.Clamp(run.MaxDepth / DigBiomes.PixelsPerMetre / Math.Max(1, meta.DiveBestMetres), 0f, 1f);
                    break;
                default:
                    label = "DEBT"; value = meta != null ? $"{meta.DebtPaid}/{meta.DebtTotal}" : "0/0";
                    fraction = meta == null || meta.DebtTotal <= 0 ? 0f : meta.DebtPaid / (float)meta.DebtTotal;
                    break;
            }
            _ui.Text(label, new Vector2(r.X + 12, r.Y + 10), DigUiPalette.Hazard, 2);
            _ui.TextRight(value, new Vector2(r.Right - 12, r.Y + 10), DigUiPalette.Ink, 2);
            var bar = new Rectangle(r.X + 12, r.Y + 32, r.Width - 24, 18);
            _ui.Rect(bar, DigUiPalette.Edge);
            var inner = new Rectangle(bar.X + 2, bar.Y + 2, bar.Width - 4, bar.Height - 4);
            _ui.Rect(inner, DigUiPalette.SteelDark);
            int filled = (int)(inner.Width * MathHelper.Clamp(fraction, 0f, 1f));
            _ui.Hazard(new Rectangle(inner.X, inner.Y, filled, inner.Height));
            for (int t = 1; t < 10; t++)
                if (inner.Width * t / 10 < filled) _ui.Rect(new Rectangle(inner.X + inner.Width * t / 10, inner.Y, 1, inner.Height), DigUiPalette.Edge * 0.6f);
        }

        private void Belt(World world, DigPlayerComponent dig)
        {
            var r = DigHudLayout.Belt;
            var tools = DigToolBelt.Tools;
            int selected = DigToolBelt.IndexOf(dig.SelectedTool);
            var belt = new Rectangle(r.X, r.Y + DigHudLayout.BeltHeader, r.Width, r.Height - DigHudLayout.BeltHeader);
            _ui.Plate(belt, rivets: false);
            // Name tag of the tool in hand, clipped to the belt.
            string name = tools[selected].Name;
            var size = DigPixelFont.Measure(name, 2);
            var tag = new Rectangle(r.X + 6, r.Y, (int)size.X + 30, DigHudLayout.BeltHeader);
            _ui.Tag(tag);
            _ui.Font.Draw(_ui.Batch, name, new Vector2(tag.X + 20, tag.Y + 4), DigUiPalette.HazardDark, 2);
            if (dig.FuelMax > 0f) FuelGauge(dig, tools[selected].Type == DigToolType.Drill);

            _ui.Key(new Rectangle(belt.X + 5, belt.Y + 12, 22, 24), "Q");
            _ui.Key(new Rectangle(belt.Right - 27, belt.Y + 12, 22, 24), "E");
            int start = belt.X + DigHudLayout.BeltKeyMargin;
            for (int i = 0; i < tools.Length; i++)
            {
                var tool = tools[i];
                var slot = new Rectangle(start + i * (DigHudLayout.BeltSlotSize + DigHudLayout.BeltSlotGap), belt.Y + 3, DigHudLayout.BeltSlotSize, belt.Height - 6);
                bool on = i == selected;
                bool empty = tool.Empty?.Invoke(dig) ?? false;
                if (DigToolBelt.Locked(tool, dig)) { LockedSlot(slot, tool); continue; } // no license yet (DigHudRenderer.Licenses.cs)
                _ui.Rect(slot, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(slot.X + 2, slot.Y + 2, slot.Width - 4, slot.Height - 4), on ? new Color(70, 52, 36) : DigUiPalette.SteelDark);
                if (on) _ui.Frame(slot, empty ? DigUiPalette.Bad : DigUiPalette.Orange, 2);
                Color iconColor = on ? Color.White : new Color(150, 150, 160);
                Color main = empty ? DigArtMath.Mix(tool.Main, Color.Black, 0.6f) : on ? tool.Main : DigArtMath.Mix(tool.Main, Color.Black, 0.45f);
                _ui.Icon(tool.Icon, "tool-" + tool.Name, new Vector2(slot.Center.X - 12, slot.Center.Y - 12), 3, main);
                string count = tool.Count?.Invoke(dig);
                if (count != null) _ui.TextRight(count, new Vector2(slot.Right - 3, slot.Bottom - 11), empty ? DigUiPalette.Bad : iconColor, 1);
                else if (empty) _ui.TextRight("0", new Vector2(slot.Right - 3, slot.Bottom - 11), DigUiPalette.Bad, 1);
                if (tool.KeyHint != null) _ui.Font.Draw(_ui.Batch, tool.KeyHint, new Vector2(slot.X + 4, slot.Y + 3), DigUiPalette.Orange, 1);
            }
        }

        /// <summary>Drill fuel: "FUEL" stencil and a segmented gauge in the belt's header row (amber, red under a
        /// quarter, blinking when empty); brighter while the drill is in hand.</summary>
        private void FuelGauge(DigPlayerComponent dig, bool drillInHand)
        {
            var r = DigHudLayout.FuelGauge;
            float f = dig.FuelMax <= 0f ? 0f : MathHelper.Clamp(dig.Fuel / dig.FuelMax, 0f, 1f);
            bool empty = f <= 0f;
            bool blink = empty && ((int)(Environment.TickCount64 / 300) & 1) == 0;
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width, r.Height), DigUiPalette.Shadow * 0.6f);
            _ui.Rect(r, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), drillInHand ? new Color(58, 44, 30) : DigUiPalette.HazardDark);
            Color label = empty ? (blink ? DigUiPalette.Bad : DigUiPalette.Dim) : drillInHand ? DigUiPalette.Amber : DigUiPalette.Dim;
            _ui.Font.Draw(_ui.Batch, "FUEL", new Vector2(r.X + 6, r.Y + 6), label, 1);
            Color lit = f < 0.25f ? DigUiPalette.Bad : drillInHand ? DigUiPalette.Amber : DigArtMath.Mix(DigUiPalette.Amber, Color.Black, 0.25f);
            _ui.Gauge(new Rectangle(r.X + 33, r.Y + 4, r.Width - 38, r.Height - 8), f, lit, 8);
        }

        private void Prompt(World world)
        {
            foreach (var e in world.Query<UIContextPromptComponent>())
            {
                var prompt = world.GetComponent<UIContextPromptComponent>(e);
                if (!prompt.Visible) return;
                var r = DigHudLayout.Prompt;
                _ui.Plate(r, rivets: false);
                _ui.Hazard(new Rectangle(r.X + 2, r.Y + 2, 6, r.Height - 4));
                _ui.Key(new Rectangle(r.X + 16, r.Y + 10, 36, 36), string.IsNullOrEmpty(prompt.KeyText) ? "F" : prompt.KeyText);
                float width = r.Right - (r.X + 62) - 10;
                string action = (prompt.ActionText ?? string.Empty).ToUpperInvariant();
                string detail = (prompt.DetailText ?? string.Empty).ToUpperInvariant();
                _ui.Text(action, new Vector2(r.X + 62, r.Y + 9), DigUiPalette.Ink, DigUiPainter.FitScale(action, width, 2));
                if (detail.Length > 0) _ui.Text(detail, new Vector2(r.X + 62, r.Y + 31), DigUiPalette.Dim, DigUiPainter.FitScale(detail, width, 2));
                return;
            }
        }

        // ---------------- menus ----------------

        private void Menus(World world, DigPlayerComponent dig)
        {
            foreach (var e in world.Query<UISelectionMenuComponent>())
            {
                var menu = world.GetComponent<UISelectionMenuComponent>(e);
                if (!menu.Visible || menu.Entries == null) continue;
                if (UIScaling.IsActive) _restart(UIScaling.MenuMatrix());
                if (menu.Title == "Shop") Commissary(world, menu, dig);
                else Manifest(menu);
                Unpin();
            }
        }

        private void Commissary(World world, UISelectionMenuComponent menu, DigPlayerComponent dig)
        {
            var r = new Rectangle(menu.Bounds.X, menu.Bounds.Y - 20, menu.Bounds.Width, menu.Bounds.Height + 50);
            _ui.HeaderPlate(r, "COMMISSARY");
            int top = r.Y + _ui.HeaderHeight() + 8;
            string purse = $"{dig.Gold} GOLD";
            int purseW = (int)DigPixelFont.Measure(purse, 2).X + 40;
            var purseRect = new Rectangle(r.Right - purseW - 12, r.Y + 5, purseW, 20);
            _ui.Rect(purseRect, DigUiPalette.HazardDark);
            _ui.Icon(DigSprites.IconGold, "gold", new Vector2(purseRect.X + 4, purseRect.Y + 2), 2, DigUiPalette.Gold);
            _ui.Text(purse, new Vector2(purseRect.X + 26, purseRect.Y + 3), DigUiPalette.Gold, 2);

            int count = menu.Entries.Length;
            int gap = 12;
            int cardW = (r.Width - 32 - gap * (Math.Max(1, count) - 1)) / Math.Max(1, count);
            int cardH = r.Bottom - top - 40;
            for (int i = 0; i < count; i++)
            {
                var card = new Rectangle(r.X + 16 + i * (cardW + gap), top, cardW, cardH);
                bool on = i == menu.SelectedIndex;
                bool sold = menu.Entries[i].EndsWith(" SOLD", StringComparison.Ordinal);
                _ui.Rect(card, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(card.X + 2, card.Y + 2, card.Width - 4, card.Height - 4), on ? new Color(66, 50, 36) : DigUiPalette.SteelDark);
                if (on) _ui.Frame(card, DigUiPalette.Orange, 3);

                DigShopItemType type = DigShopItemType.PatchKit;
                int cost = 0;
                if (menu.EntryEntityIds != null && i < menu.EntryEntityIds.Length)
                    foreach (var item in world.Query<DigShopItemComponent>())
                        if (item.Id == menu.EntryEntityIds[i]) { var c = world.GetComponent<DigShopItemComponent>(item); type = c.Type; cost = c.Cost; break; }

                _ui.Sprite(DigSpritePalettes.WareMask(type), "ware-" + type, DigSpriteFamily.Ware, (int)type, new Vector2(card.Center.X - 25, card.Y + 12), 10, sold ? 0.3f : 1f);
                string name = menu.Entries[i].Replace(" SOLD", string.Empty).ToUpperInvariant();
                _ui.TextCentered(name, new Vector2(card.Center.X, card.Y + 84), DigUiPalette.Ink, DigUiPainter.FitScale(name, card.Width - 12, 2));
                string detail = menu.Details != null && i < menu.Details.Length ? menu.Details[i] : string.Empty;
                string[] lines = detail.Split('\n');
                string what = (lines.Length > 1 ? lines[1] : lines[0]).ToUpperInvariant();
                _ui.TextCentered(what, new Vector2(card.Center.X, card.Y + 106), DigUiPalette.Dim, DigUiPainter.FitScale(what, card.Width - 12, 2));
                if (sold) _ui.Stamp("SOLD", new Vector2(card.Center.X, card.Y + 40), 3, -0.25f, DigUiPalette.Stamp * 0.9f);
                else
                {
                    bool afford = dig.Gold >= cost;
                    var price = new Rectangle(card.Center.X - 46, card.Bottom - 28, 92, 20);
                    _ui.Rect(price, DigUiPalette.HazardDark);
                    _ui.TextCentered($"{cost} GOLD", price.Center.ToVector2(), afford ? DigUiPalette.Gold : DigUiPalette.Bad, 2);
                }
            }
            _ui.TextCentered("A/D CHOOSE    F BUY    ESC LEAVE", new Vector2(r.Center.X, r.Bottom - 20), DigUiPalette.Dim, 2);
        }

        private void Manifest(UISelectionMenuComponent menu)
        {
            var r = menu.Bounds;
            _ui.Paper(r, 1f, 26);
            _ui.Rect(new Rectangle(r.Center.X - 30, r.Y - 8, 60, 16), DigUiPalette.SteelLight); // clipboard clip
            _ui.Rect(new Rectangle(r.Center.X - 26, r.Y - 6, 52, 12), DigUiPalette.Steel);
            _ui.Font.Draw(_ui.Batch, "MANIFEST", new Vector2(r.X + 50, r.Y + 12), DigUiPalette.PaperInk, 2);
            for (int i = 0; i < menu.Entries.Length; i++)
            {
                string line = menu.Entries[i].ToUpperInvariant();
                _ui.Font.Draw(_ui.Batch, line, new Vector2(r.X + 50, r.Y + 44 + i * 26), DigUiPalette.PaperInk, DigUiPainter.FitScale(line, r.Width - 60, 2));
            }
        }

        // ---------------- lift panel ----------------

        /// <summary>The CLOCK OUT / GO DEEPER panel at a lift: a riveted plate with a hazard header, the level band, a
        /// work order on ledger paper (carried, depth bonus, what clocking out banks, what's next; fuel and suit at a
        /// station, stamped STATION) and the choice rows. Geometry from <see cref="DigLiftPanel"/> (= DigShiftSystem's
        /// hit tests), so it is drawn in plain frame space, not under the menu scale.</summary>
        public void LiftPanel(World world)
        {
            if (!DigShiftSystem.TryGetLevel(world, out _, out var level) || !level.PanelOpen) return;
            Entity player = null;
            foreach (var e in world.Query<DigPlayerComponent, StatsComponent>()) { player = e; break; }
            if (player == null) return;
            var dig = world.GetComponent<DigPlayerComponent>(player);
            var stats = world.GetComponent<StatsComponent>(player);
            var variant = DigPresentation.Get(world).Hud;
            if (variant == DigHudVariant.B) { LiftPanelB(world, level, dig, stats); return; }
            if (variant == DigHudVariant.C) { LiftPanelC(world, level, dig, stats); return; }

            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 130));
            var f = DigLiftPanel.Frame(level);
            _ui.HeaderPlate(f, level.Station ? "STATION LIFT" : "SHAFT LIFT", 1f, 3);
            // Level band: the biome's accent on a dark strip.
            var band = DigLiftPanel.Band(level);
            _ui.Rect(band, DigUiPalette.Edge);
            _ui.Rect(new Rectangle(band.X + 2, band.Y + 2, band.Width - 4, band.Height - 4), DigUiPalette.HazardDark);
            string bandText = $"LEVEL {level.Level + 1}/{DigShiftRules.LevelCount}   {level.Biome.Name} {DigShiftRules.LevelInBiome(level.Level)}";
            _ui.TextCentered(bandText, band.Center.ToVector2(), level.Biome.Accent, DigUiPainter.FitScale(bandText, band.Width - 16, 2));

            // Work order.
            var paper = DigLiftPanel.Paper(level);
            _ui.Paper(paper, 1f, DigLiftPanel.InfoLine);
            int descended = level.Level + 1;
            int bonus = DigShiftRules.DepthBonus(dig.Gold, descended);
            // The haul is counted in as the panel opens (carried, bonus, total roll up together).
            float count = DigClaritySystem.TryGet(world, out var clarity) ? Math.Clamp(clarity.PanelOpenFor / DigClarityRules.PanelCountTime, 0f, 1f) : 1f;
            count = 1f - (1f - count) * (1f - count);
            int Counted(int v) => (int)MathF.Round(v * count);
            int y = paper.Y + 7;
            var labelInk = new Color(110, 96, 84);
            var gold = new Color(170, 110, 20);
            var green = new Color(30, 120, 70);
            var blue = new Color(40, 90, 150);
            void Line(string label, string value, Color c)
            {
                _ui.Font.Draw(_ui.Batch, label, new Vector2(paper.X + 50, y), labelInk, 2);
                int scale = DigUiPainter.FitScale(value, paper.Width - 64 - DigPixelFont.Measure(label, 2).X - 20, 2);
                _ui.Font.DrawRight(_ui.Batch, value, new Vector2(paper.Right - 14, y + (scale == 1 ? 4 : 0)), c, scale);
                y += DigLiftPanel.InfoLine;
            }
            Line("CARRYING", $"{Counted(dig.Gold)} GOLD  {Counted(dig.Iron)} IRON{(dig.CarryingRelic ? "  RELIC" : "")}", gold);
            Line($"DEPTH BONUS {descended}X{(int)MathF.Round(DigShiftRules.DepthBonusPerLevel * 100f)}%", $"+{Counted(bonus)} GOLD", bonus > 0 ? green : DigUiPalette.PaperInk);
            Line("CLOCK OUT BANKS", $"{Counted(dig.Gold + bonus)} GOLD", green);
            if (!level.Last) Line("GO DEEPER RISKS", $"{Counted(dig.Gold)} GOLD IF YOU DIE", DigUiPalette.Stamp);
            if (level.Last) Line("NEXT", "THE OLD WORKS: LOCKED", labelInk);
            else
            {
                int next = level.Level + 1;
                Line("NEXT", $"LEVEL {next + 1} {DigShiftRules.BiomeOf(next).Name}{(DigShiftRules.IsStation(next) ? " STATION" : "")}", DigUiPalette.PaperInk);
            }
            if (level.Station) { var st = DigLiftPanel.StationLine(level, dig, stats.Health, stats.MaxHealth); Line(st.Label, st.Value, blue); }

            var rows = DigLiftPanel.Choices(level);
            for (int i = 0; i < rows.Count; i++)
                _ui.MenuRow(DigLiftPanel.Row(level, i), DigLiftPanel.Label(rows[i], level, dig.Gold + bonus, dig.Gold), i == level.PanelIndex);
            _ui.TextCentered("W/S  ENTER TO CHOOSE    ESC TO CLOSE", new Vector2(f.Center.X, f.Bottom - 16), DigUiPalette.Dim, 1);
            if (level.PanelNoticeTime > 0f && !string.IsNullOrEmpty(level.PanelNotice))
                Notice(level.PanelNotice.ToUpperInvariant(), f.Bottom + 24, Math.Min(1f, level.PanelNoticeTime * 2f));
        }

        // ---------------- world markers, notices, labels ----------------

        private Rectangle _markerArea = new Rectangle(30, 110, 1220, 500);

        private void Markers(World world, DigRunComponent run, DigPlayerComponent dig, DigHudVariant variant)
        {
            // Edge arrows and their labels stay in the band between the top and bottom panels (they used to tuck a
            // label like RELIC under the satchel plate).
            var safe = DigHudLayouts.SafeArea(variant, UIScaling.Scale);
            _markerArea = new Rectangle(safe.X + 24, safe.Y + 28, safe.Width - 48, Math.Max(40, safe.Height - 40));
            foreach (var e in world.Query<DigRelicComponent, PositionComponent>()) Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(2, 3), DigUiPalette.Mint, "RELIC");
            foreach (var e in world.Query<DigNestHeartComponent, PositionComponent>()) Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(5, 5), new Color(255, 90, 130), "NEST");
            bool goHome = run.Mode != DigMode.Dive && (run.ObjectiveDone || dig.CarryingRelic || dig.Gold >= dig.CarryCap || (run.Mode == DigMode.Contract && DigVariantRules.QuotaMet(run, dig)));
            if (goHome)
                foreach (var e in world.Query<DigDepositPointComponent, PositionComponent>())
                    if (world.GetComponent<DigDepositPointComponent>(e).IsSurface)
                        Marker(world, world.GetComponent<PositionComponent>(e).Value + new Vector2(3, 5), new Color(140, 255, 215), "LIFT");
        }

        private void Marker(World world, Vector2 worldPoint, Color color, string label)
        {
            var screen = CameraSystem.WorldToScreen(world, worldPoint);
            var area = _markerArea;
            if (area.Contains(screen.ToPoint()))
            {
                int bob = (int)MathF.Round((float)Math.Sin(Environment.TickCount64 / 180.0) * 3f);
                var at = screen + new Vector2(0, -30 + bob);
                Chevron(at, color, down: true);
                _ui.TextCentered(label, at + new Vector2(0, -18), color, 2);
                return;
            }
            var center = area.Center.ToVector2();
            var dir = screen - center;
            if (dir.LengthSquared() < 1f) return;
            dir.Normalize();
            float t = Math.Min(area.Width / 2f / Math.Max(0.001f, Math.Abs(dir.X)), area.Height / 2f / Math.Max(0.001f, Math.Abs(dir.Y)));
            var edge = center + dir * t;
            var perp = new Vector2(-dir.Y, dir.X);
            for (int pass = 0; pass < 2; pass++)
            {
                Color c = pass == 0 ? DigUiPalette.Edge : color;
                float w = pass == 0 ? 7f : 4f;
                for (int k = 0; k < 2; k++)
                {
                    var tip = edge + dir * (6f - k * 9f);
                    _ui.Line(tip - dir * 9f + perp * 9f, tip, w, c);
                    _ui.Line(tip - dir * 9f - perp * 9f, tip, w, c);
                }
            }
            _ui.TextCentered(label, edge - dir * 38f, color, 2);
        }

        private void Chevron(Vector2 at, Color color, bool down)
        {
            int x = (int)at.X, y = (int)at.Y;
            for (int i = 0; i < 6; i++)
            {
                _ui.Rect(new Rectangle(x - 7 + i, y + (down ? i : -i) - 1, 2, 4), DigUiPalette.Edge);
                _ui.Rect(new Rectangle(x + 5 - i, y + (down ? i : -i) - 1, 2, 4), DigUiPalette.Edge);
                _ui.Rect(new Rectangle(x - 6 + i, y + (down ? i : -i), 2, 2), color);
                _ui.Rect(new Rectangle(x + 4 - i, y + (down ? i : -i), 2, 2), color);
            }
        }

        /// <summary>A notice across the top: hazard-edged dark plate, amber stencil.</summary>
        public void Notice(string text, float y, float alpha)
        {
            var size = DigPixelFont.Measure(text, 2);
            var r = new Rectangle((int)(640 - size.X / 2 - 30), (int)y - 8, (int)size.X + 60, (int)size.Y + 16);
            _ui.Rect(new Rectangle(r.X + 3, r.Y + 3, r.Width, r.Height), DigUiPalette.Shadow * (0.6f * alpha));
            _ui.Rect(r, DigUiPalette.HazardDark * alpha);
            _ui.Hazard(new Rectangle(r.X, r.Y, 14, r.Height), alpha);
            _ui.Hazard(new Rectangle(r.Right - 14, r.Y, 14, r.Height), alpha);
            _ui.TextCentered(text, new Vector2(640, r.Center.Y), DigUiPalette.Amber * alpha, 2);
        }

        private void StyleLabel(World world)
        {
            foreach (var e in world.Query<DigArtStyleLabelComponent>())
            {
                var label = world.GetComponent<DigArtStyleLabelComponent>(e);
                if (string.IsNullOrEmpty(label.Text)) continue;
                float a = MathHelper.Clamp(label.TimeLeft * 3f, 0f, 1f);
                var size = DigPixelFont.Measure(label.Text, 2);
                var r = new Rectangle((int)(640 - size.X / 2 - 14), 104, (int)size.X + 28, (int)size.Y + 14);
                _ui.Plate(r, a, rivets: false);
                _ui.TextCentered(label.Text, r.Center.ToVector2(), DigUiPalette.Ink * a, 2);
            }
        }

        public void StyleLabelOutsideRun(World world) => StyleLabel(world);

        private static string Clock(float seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return $"{s / 60}:{s % 60:00}";
        }
    }
}
