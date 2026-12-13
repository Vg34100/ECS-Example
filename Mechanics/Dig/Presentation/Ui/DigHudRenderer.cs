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
    public sealed class DigHudRenderer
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
            if (ECS_Base.Mechanics.Dig.Systems.DigShiftSystem.TryGetLevel(world, out _, out var shiftLevel)) depth += shiftLevel.Shift?.DepthOffset ?? 0f; // shift: metres across levels
            var biome = DigBiomes.At(map, pos.Y);
            world.TryGetComponent<StatsComponent>(player, out var stats);

            Markers(world, run, dig);
            if (!showPanels) return;

            Pin(DigHudLayout.IdTag); IdTag(stats, meta); Unpin();
            Pin(DigHudLayout.Satchel); Satchel(dig); Unpin();
            if (run.Mode == DigMode.Main) { Pin(DigHudLayout.Iron); IronPlate(dig); Unpin(); }
            Pin(DigHudLayout.Wrist); Wrist(run, dig, depth, biome); Unpin();
            Pin(DigHudLayout.Ledger); Ledger(run, dig, meta); Unpin();
            Pin(DigHudLayout.Belt); Belt(world, dig); Unpin();
            Pin(DigHudLayout.Prompt); Prompt(world); Unpin();
            Menus(world, dig);
            StyleLabel(world);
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
            int area = r.Right - tag.Right - 20;
            int cell = Math.Clamp((area - (max - 1) * 3) / max, 6, 18);
            for (int i = 0; i < max; i++)
            {
                var pip = new Rectangle(tag.Right + 10 + i * (cell + 3), r.Y + 24, cell, 28);
                _ui.Rect(pip, DigUiPalette.Edge);
                Color lit = hp <= 1 ? DigUiPalette.Bad : DigUiPalette.Health;
                var inner = new Rectangle(pip.X + 2, pip.Y + 2, pip.Width - 4, pip.Height - 4);
                _ui.Rect(inner, i < hp ? lit : DigUiPalette.SteelDark);
                if (i < hp) _ui.Rect(new Rectangle(inner.X, inner.Y, inner.Width, 2), Color.White * 0.4f);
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

        private void Wrist(DigRunComponent run, DigPlayerComponent dig, float depth, DigBiome biome)
        {
            var r = DigHudLayout.Wrist;
            // Strap behind, device body, amber glass.
            var strap = new Color(46, 34, 30);
            _ui.Rect(new Rectangle(r.X - 14, r.Y + 22, r.Width + 28, r.Height - 44), strap);
            for (int x = r.X - 12; x < r.X; x += 4) _ui.Rect(new Rectangle(x, r.Y + 24, 1, r.Height - 48), new Color(80, 60, 50));
            for (int x = r.Right + 2; x < r.Right + 14; x += 4) _ui.Rect(new Rectangle(x, r.Y + 24, 1, r.Height - 48), new Color(80, 60, 50));
            _ui.Plate(r);
            var lcd = new Rectangle(r.X + 12, r.Y + 10, r.Width - 24, r.Height - 20);
            _ui.Lcd(lcd);
            var amber = DigUiPalette.Amber;
            var glow = DigUiPalette.AmberDim;

            string metres = $"{DigBiomes.Metres(depth)}M";
            _ui.Font.Draw(_ui.Batch, metres, new Vector2(lcd.X + 10, lcd.Y + 8), amber, 3, glow);
            string place = depth < 4f ? "SURFACE" : biome.Name;
            int placeScale = DigUiPainter.FitScale(place, lcd.Width - 160, 2);
            _ui.Font.Draw(_ui.Batch, place, new Vector2(lcd.X + 22 + DigPixelFont.Measure(metres, 3).X, lcd.Y + 14), amber, placeScale, glow);
            _ui.Icon(DigSprites.IconBomb, "bomb", new Vector2(lcd.Right - 50, lcd.Y + 6), 2, amber);
            _ui.Font.Draw(_ui.Batch, $"{dig.Bombs}", new Vector2(lcd.Right - 30, lcd.Y + 9), amber, 2, glow);

            var line = new Vector2(lcd.X + 10, lcd.Y + 38);
            float lineWidth = lcd.Width - 20;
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
            for (int t = 1; t < 10; t++) _ui.Rect(new Rectangle(inner.X + inner.Width * t / 10, inner.Y, 1, inner.Height), DigUiPalette.Edge * 0.6f);
        }

        private static readonly string[][] ToolIcons = { DigSprites.IconPick, DigSprites.IconDrill, DigSprites.IconGrapple, DigSprites.IconBomb };
        private static readonly string[] ToolNames = { "PICKAXE", "DRILL", "GRAPPLE", "BOMB" };

        private void Belt(World world, DigPlayerComponent dig)
        {
            var r = DigHudLayout.Belt;
            int selected = dig.SelectedTool switch { DigToolType.Drill => 1, DigToolType.Grapple => 2, DigToolType.Bomb => 3, _ => 0 };
            var belt = new Rectangle(r.X, r.Y + 22, r.Width, r.Height - 22);
            _ui.Plate(belt, rivets: false);
            // Name tag of the tool in hand, clipped to the belt.
            string name = ToolNames[selected];
            var size = DigPixelFont.Measure(name, 2);
            var tag = new Rectangle(r.X + 6, r.Y, (int)size.X + 30, 22);
            _ui.Tag(tag);
            _ui.Font.Draw(_ui.Batch, name, new Vector2(tag.X + 20, tag.Y + 4), DigUiPalette.HazardDark, 2);

            _ui.Key(new Rectangle(belt.X + 6, belt.Y + 12, 22, 24), "Q");
            _ui.Key(new Rectangle(belt.Right - 28, belt.Y + 12, 22, 24), "E");
            int slotSize = 44, gap = 4;
            int start = belt.X + 34;
            for (int i = 0; i < 4; i++)
            {
                var slot = new Rectangle(start + i * (slotSize + gap), belt.Y + 3, slotSize, belt.Height - 6);
                bool on = i == selected;
                _ui.Rect(slot, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(slot.X + 2, slot.Y + 2, slot.Width - 4, slot.Height - 4), on ? new Color(70, 52, 36) : DigUiPalette.SteelDark);
                if (on) _ui.Frame(slot, DigUiPalette.Orange, 2);
                Color iconColor = on ? Color.White : new Color(150, 150, 160);
                Color main = i switch { 0 => new Color(200, 204, 216), 1 => new Color(238, 188, 60), 2 => new Color(200, 196, 180), _ => new Color(255, 140, 70) };
                _ui.Icon(ToolIcons[i], "tool-" + i, new Vector2(slot.Center.X - 12, slot.Center.Y - 12), 3, on ? main : DigArtMath.Mix(main, Color.Black, 0.45f));
                if (i == 3) _ui.TextRight($"{dig.Bombs}", new Vector2(slot.Right - 3, slot.Bottom - 11), dig.Bombs > 0 ? iconColor : DigUiPalette.Bad, 1);
            }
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

        // ---------------- world markers, notices, labels ----------------

        private void Markers(World world, DigRunComponent run, DigPlayerComponent dig)
        {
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
            var area = new Rectangle(30, 110, 1220, 500);
            if (area.Contains(screen.ToPoint()))
            {
                int bob = (int)MathF.Round((float)Math.Sin(Environment.TickCount64 / 180.0) * 3f);
                var at = screen + new Vector2(0, -30 + bob);
                Chevron(at, color, down: true);
                _ui.TextCentered(label, at + new Vector2(0, -18), color, 2);
                return;
            }
            var center = new Vector2(640, 360);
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
