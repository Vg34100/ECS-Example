using System;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// Layout variants A-C (prototypes, 2026-12-14) of the loadout, run complete and shop layouts, picked by
    /// <see cref="UISelectionMenuComponent.LayoutVariant"/>. Geometry in <see cref="UIMenuVariantGeometry"/>. Self-contained:
    /// once a variant is picked, delete the others here and in the geometry.
    /// </summary>
    public partial class UIOverlayPanelSystem
    {
        private static readonly Color VariantInk = new Color(11, 10, 20, 240);
        private static readonly Color VariantCard = new Color(22, 26, 36, 238);
        private static readonly Color VariantCardHot = new Color(40, 60, 90, 250);
        private static readonly Color VariantEdge = new Color(78, 88, 108);
        private static readonly Color VariantFocus = new Color(137, 218, 255);
        private static readonly Color VariantGold = new Color(246, 220, 146);
        private static readonly Color VariantGreen = new Color(117, 240, 160);
        private static readonly Color VariantCyan = new Color(126, 225, 246);
        private static readonly Color VariantLocked = new Color(112, 120, 138);

        private static string At(string[] values, int index) => values != null && index >= 0 && index < values.Length ? values[index] ?? string.Empty : string.Empty;
        private static Color ColorAt(Color[] values, int index, Color fallback) => values != null && index >= 0 && index < values.Length ? values[index] : fallback;
        private static bool Hovered(Rectangle rect) => rect != Rectangle.Empty && rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));

        /// <summary>A selectable card: brighter fill when selected or hovered, a focus bar on the left when selected.</summary>
        private void DrawVariantCard(SpriteBatch spriteBatch, Rectangle rect, bool selected, Color? edge = null)
        {
            bool hot = selected || Hovered(rect);
            DrawPanel(spriteBatch, rect, hot ? VariantCardHot : VariantCard, selected ? Color.White : hot ? new Color(190, 220, 245) : edge ?? VariantEdge);
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 3, rect.Height), VariantFocus);
        }

        private static Color StateColor(string badge) => badge switch
        {
            "EQUIPPED" => VariantGreen,
            "OWNED" => VariantCyan,
            _ => VariantLocked,
        };

        /// <summary>The focused loadout entry's name and line (steppers and the corner button keep theirs outside Entries).</summary>
        private static (string name, string detail) LoadoutFocus(UISelectionMenuComponent menu)
        {
            int s = menu.SelectedIndex;
            if (s == menu.LoadoutSideStepperIndex) return (menu.LoadoutSideStepperLabel, menu.LoadoutSideStepperDetail);
            if (s == menu.LoadoutCornerIndex) return (menu.LoadoutCornerLabel, menu.LoadoutCornerDetail);
            if (s == UILoadoutPart.PanelDone) return ("DONE", "Back to the loadout.");
            string kicker = At(menu.EntryKickers, s);
            string name = At(menu.Entries, s);
            return (string.IsNullOrEmpty(kicker) ? name : $"{kicker}  {name}", At(menu.Details, s));
        }

        private static string ModeName(UISelectionMenuComponent menu)
        {
            string label = menu.LoadoutSideStepperLabel ?? string.Empty;
            return label.StartsWith("MODE") ? label.Substring(4).Trim() : label;
        }

        private static string VoltageSummary(UISelectionMenuComponent menu)
        {
            string detail = At(menu.Details, UILoadoutPart.Stepper);
            return detail.StartsWith("OFF IN") ? "STANDARD VOLTAGE" : At(menu.Entries, UILoadoutPart.Stepper);
        }

        private void DrawVariantTitle(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, string title, float scale)
        {
            DrawText(spriteBatch, font, title, new Vector2(menu.Bounds.X + 70, menu.Bounds.Y + 34), new Color(225, 237, 255), scale);
            DrawCurrency(spriteBatch, font, new Vector2(menu.Bounds.Right - 70, menu.Bounds.Y + 46), At(menu.Details, UILoadoutPart.Shop), TextAlignment.Right, .95f);
        }

        // ---------------- Loadout ----------------

        private void DrawLoadoutVariant(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, VariantInk);
            switch (menu.LayoutVariant)
            {
                case 1: DrawLoadoutA(spriteBatch, font, menu); break;
                case 2: DrawLoadoutB(spriteBatch, font, menu); break;
                default: DrawLoadoutC(spriteBatch, font, menu); break;
            }
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 34), TextAlignment.Center);
        }

        private Rectangle LoadoutRect(UISelectionMenuComponent menu, int part) => UIMenuVariantGeometry.Loadout(menu.LayoutVariant, menu.Bounds, part, menu.LayoutState);

        /// <summary>A kit row: icon, slot kicker, name (variant A's list and variant B's KIT step).</summary>
        private void DrawKitRow(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int i, Rectangle row)
        {
            bool selected = menu.SelectedIndex == i;
            DrawVariantCard(spriteBatch, row, selected);
            DrawEntryPreview(spriteBatch, menu, i, new Vector2(row.X + 36, row.Center.Y), ColorAt(menu.EntryPreviewColors, i, Color.White), 1.15f);
            DrawText(spriteBatch, font, At(menu.EntryKickers, i), new Vector2(row.X + 72, row.Y + 10), SettingsMuted, .62f);
            DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(row.X + 72, row.Y + 28), row.Width - 90, selected ? Color.White : new Color(220, 226, 236), 1.0f);
        }

        /// <summary>A module chip: icon, name, and its state as a coloured word and base line (EQUIPPED / OWNED / LOCKED).</summary>
        private void DrawModuleChip(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int i, Rectangle chip, bool compact = false)
        {
            bool selected = menu.SelectedIndex == i;
            string badge = At(menu.EntryBadges, i);
            bool locked = badge == "LOCKED";
            Color state = StateColor(badge);
            DrawVariantCard(spriteBatch, chip, selected, badge == "EQUIPPED" ? VariantGreen * .7f : null);
            spriteBatch.Draw(_pixel, new Rectangle(chip.X + 1, chip.Bottom - 4, chip.Width - 2, 3), state * (locked ? .45f : .9f));
            Color tint = ColorAt(menu.EntryPreviewColors, i, Color.White);
            if (locked) tint = Color.Lerp(tint, new Color(60, 66, 80), .65f);
            if (compact)
            {
                DrawPreviewShape(spriteBatch, new Vector2(chip.X + 22, chip.Center.Y - 1), At2(menu.EntryPreviewShapes, i), tint, .78f);
                DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(chip.X + 42, chip.Y + 10), chip.Width - 48, locked ? VariantLocked : selected ? Color.White : new Color(214, 220, 232), .62f);
                DrawText(spriteBatch, font, badge, new Vector2(chip.X + 42, chip.Y + 31), state, .5f);
                if (locked) DrawLock(spriteBatch, new Vector2(chip.Right - 14, chip.Y + 16), VariantLocked);
                return;
            }
            DrawPreviewShape(spriteBatch, new Vector2(chip.Center.X, chip.Y + 26), At2(menu.EntryPreviewShapes, i), tint, .95f);
            DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(chip.Center.X, chip.Y + 48), chip.Width - 10, locked ? VariantLocked : selected ? Color.White : new Color(214, 220, 232), .58f, TextAlignment.Center);
            DrawFittedText(spriteBatch, font, badge, new Vector2(chip.Center.X, chip.Y + 68), chip.Width - 10, state, .5f, TextAlignment.Center);
            if (locked) DrawLock(spriteBatch, new Vector2(chip.Right - 13, chip.Y + 15), VariantLocked);
        }

        private static UIPreviewShape At2(UIPreviewShape[] shapes, int index) => shapes != null && index >= 0 && index < shapes.Length ? shapes[index] : UIPreviewShape.Circle;

        private void DrawShopChip(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, Rectangle chip, bool compact = false)
        {
            bool selected = menu.SelectedIndex == UILoadoutPart.Shop;
            DrawVariantCard(spriteBatch, chip, selected, VariantGold * .6f);
            DrawText(spriteBatch, font, At(menu.Entries, UILoadoutPart.Shop), new Vector2(chip.Center.X, chip.Y + (compact ? 8 : 20)), Color.White, compact ? .74f : .86f, TextAlignment.Center);
            DrawFittedText(spriteBatch, font, At(menu.Details, UILoadoutPart.Shop), new Vector2(chip.Center.X, chip.Y + (compact ? 32 : 50)), chip.Width - 12, VariantGold, .58f, TextAlignment.Center);
        }

        /// <summary>The ship card's art: its outline (or VECTOR's filled square), centred.</summary>
        private void DrawShipArt(SpriteBatch spriteBatch, UISelectionMenuComponent menu, Vector2 center, float size)
        {
            int hero = UILoadoutPart.Hero;
            DrawEntryPreview(spriteBatch, menu, hero, center, ColorAt(menu.EntryPreviewColors, hero, Color.White), size, UIPreviewShape.RoundedSquare);
        }

        /// <summary>Variant A: two columns, the run setup collapsed into one chip that opens a panel.</summary>
        private void DrawLoadoutA(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            DrawVariantTitle(spriteBatch, font, menu, menu.Title, 1.6f);
            var b = menu.Bounds;
            DrawText(spriteBatch, font, "KIT", new Vector2(b.X + 590, b.Y + 96), SettingsMuted, .66f);
            DrawText(spriteBatch, font, "MODULES", new Vector2(b.X + 590, b.Y + 350), SettingsMuted, .66f);
            bool panelOpen = menu.LayoutState == 1;
            int hero = UILoadoutPart.Hero;
            var heroRect = UIMenuVariantGeometry.Loadout(1, b, hero, 0);
            bool heroSelected = !panelOpen && menu.SelectedIndex == hero;
            DrawVariantCard(spriteBatch, heroRect, heroSelected);
            DrawShipArt(spriteBatch, menu, new Vector2(heroRect.X + 112, heroRect.Center.Y), 4.4f);
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.LoadoutHeroKicker) ? "SHIP" : menu.LoadoutHeroKicker, new Vector2(heroRect.X + 226, heroRect.Y + 40), SettingsMuted, .66f);
            DrawFittedText(spriteBatch, font, At(menu.Entries, hero), new Vector2(heroRect.X + 226, heroRect.Y + 60), heroRect.Width - 240, ColorAt(menu.EntryPreviewColors, hero, Color.White), 1.6f);
            DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, hero), new Rectangle(heroRect.X + 226, heroRect.Y + 112, heroRect.Width - 244, 100), new Color(184, 194, 212), .7f);

            // The run setup chip: MODE and VOLTAGE in one line; CONFIRM opens the panel.
            var chip = UIMenuVariantGeometry.Loadout(1, b, UILoadoutPart.SideStepper, 0);
            DrawVariantCard(spriteBatch, chip, !panelOpen && menu.SelectedIndex == UILoadoutPart.SideStepper, menu.LoadoutSideStepperAccent * .7f);
            spriteBatch.Draw(_pixel, new Rectangle(chip.Right - 5, chip.Y + 1, 4, chip.Height - 2), menu.LoadoutSideStepperAccent);
            DrawText(spriteBatch, font, "RUN SETUP", new Vector2(chip.X + 18, chip.Y + 8), SettingsMuted, .58f);
            DrawFittedText(spriteBatch, font, $"{ModeName(menu)}  ·  {VoltageSummary(menu)}", new Vector2(chip.X + 18, chip.Y + 26), chip.Width - 80, menu.LoadoutSideStepperAccent, .9f);
            DrawText(spriteBatch, font, "EDIT", new Vector2(chip.Right - 18, chip.Y + 20), new Color(200, 212, 230), .66f, TextAlignment.Right);

            DrawLaunchButton(spriteBatch, font, UIMenuVariantGeometry.Loadout(1, b, UILoadoutPart.Launch, 0), At(menu.Entries, UILoadoutPart.Launch), !panelOpen && menu.SelectedIndex == UILoadoutPart.Launch);
            var corner = UIMenuVariantGeometry.Loadout(1, b, UILoadoutPart.Corner, 0);
            DrawVariantCard(spriteBatch, corner, !panelOpen && menu.SelectedIndex == UILoadoutPart.Corner);
            DrawText(spriteBatch, font, menu.LoadoutCornerLabel, new Vector2(corner.X + 18, corner.Y + 12), new Color(220, 232, 248), .78f);
            DrawText(spriteBatch, font, menu.LoadoutCornerDetail, new Vector2(corner.Right - 18, corner.Y + 14), new Color(255, 204, 92), .64f, TextAlignment.Right);

            for (int i = 0; i < 3; i++) DrawKitRow(spriteBatch, font, panelOpen ? Unselected(menu) : menu, i, UIMenuVariantGeometry.Loadout(1, b, i, 0));
            for (int i = 0; i < UILoadoutPart.ModuleCount; i++)
                DrawModuleChip(spriteBatch, font, panelOpen ? Unselected(menu) : menu, UILoadoutPart.Module0 + i, UIMenuVariantGeometry.Loadout(1, b, UILoadoutPart.Module0 + i, 0));
            DrawShopChip(spriteBatch, font, panelOpen ? Unselected(menu) : menu, UIMenuVariantGeometry.Loadout(1, b, UILoadoutPart.Shop, 0));

            var detail = UIMenuVariantGeometry.LoadoutADetail(b);
            DrawPanel(spriteBatch, detail, new Color(16, 19, 28, 240), new Color(54, 62, 80));
            var (name, line) = LoadoutFocus(menu);
            DrawFittedText(spriteBatch, font, name, new Vector2(detail.X + 18, detail.Y + 14), detail.Width - 36, Color.White, .9f);
            DrawWrappedTextLeft(spriteBatch, font, line, new Rectangle(detail.X + 18, detail.Y + 44, detail.Width - 36, 56), new Color(184, 194, 212), .7f);

            if (!panelOpen) return;
            spriteBatch.Draw(_pixel, b, new Color(4, 4, 10, 190));
            var panel = UIMenuVariantGeometry.LoadoutAPanel(b);
            DrawPanel(spriteBatch, panel, new Color(20, 24, 36, 252), VariantFocus);
            DrawText(spriteBatch, font, "RUN SETUP", new Vector2(panel.X + 40, panel.Y + 26), Color.White, 1.2f);
            DrawText(spriteBatch, font, "How this run plays.", new Vector2(panel.Right - 40, panel.Y + 34), SettingsMuted, .66f, TextAlignment.Right);
            DrawStepperCard(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.SideStepper), menu.SelectedIndex == UILoadoutPart.SideStepper,
                menu.LoadoutSideStepperLabel, menu.LoadoutSideStepperDetail, menu.LoadoutSideStepperAccent, menu.LoadoutSideStepper);
            DrawFittedText(spriteBatch, font, At(menu.Details, UILoadoutPart.Launch), new Vector2(panel.Center.X, panel.Y + 152), panel.Width - 80, new Color(176, 186, 204), .62f, TextAlignment.Center);
            DrawStepperCard(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.Stepper), menu.SelectedIndex == UILoadoutPart.Stepper,
                At(menu.Entries, UILoadoutPart.Stepper), At(menu.Details, UILoadoutPart.Stepper), ColorAt(menu.EntryPreviewColors, UILoadoutPart.Stepper, new Color(255, 176, 84)), menu.Stepper);
            DrawLaunchButton(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.PanelDone), "DONE", menu.SelectedIndex == UILoadoutPart.PanelDone);
        }

        private static UISelectionMenuComponent Unselected(UISelectionMenuComponent menu) { menu.SelectedIndex = -1; return menu; }

        /// <summary>Variant B: three numbered steps (RUN, SHIP, KIT); the focused step opens wide, the others show a summary.</summary>
        private void DrawLoadoutB(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            DrawVariantTitle(spriteBatch, font, menu, menu.Title, 1.6f);
            var b = menu.Bounds;
            int expanded = Math.Clamp(menu.LayoutState, 0, 2);
            string[] names = { "RUN", "SHIP", "KIT" };
            for (int step = 0; step < 3; step++)
            {
                var column = UIMenuVariantGeometry.LoadoutBColumn(b, step, expanded);
                bool open = step == expanded;
                DrawPanel(spriteBatch, column, open ? new Color(18, 23, 35, 246) : new Color(15, 17, 26, 236), open ? new Color(110, 140, 175) : new Color(52, 58, 74));
                var badge = new Rectangle(column.X + 14, column.Y + 14, 26, 26);
                DrawPanel(spriteBatch, badge, open ? VariantFocus : new Color(40, 46, 60), open ? Color.White : new Color(80, 90, 108));
                DrawText(spriteBatch, font, (step + 1).ToString(), new Vector2(badge.Center.X, badge.Y + 3), open ? new Color(12, 18, 28) : new Color(190, 200, 216), .8f, TextAlignment.Center);
                DrawText(spriteBatch, font, names[step], new Vector2(column.X + 52, column.Y + 15), open ? Color.White : new Color(170, 180, 198), .95f);
                if (open) DrawStepOpen(spriteBatch, font, menu, step);
                else DrawStepSummary(spriteBatch, font, menu, step);
            }
            // The trail to GO, then the launch button.
            float x = b.X + 70;
            for (int step = 0; step < 4; step++)
            {
                string label = step < 3 ? $"{step + 1} {names[step]}" : "GO";
                bool on = step == expanded || (step == 3 && menu.SelectedIndex == UILoadoutPart.Launch);
                DrawText(spriteBatch, font, label, new Vector2(x, b.Y + 606), on ? VariantFocus : new Color(120, 130, 150), .8f);
                x += UIFonts.Measure(font, label, .8f).X + 14;
                if (step < 3) { DrawArrowGlyph(spriteBatch, new Vector2(x + 4, b.Y + 616), Vector2.UnitX, 5f, new Color(90, 100, 120)); x += 22; }
            }
            DrawLaunchButton(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.Launch), At(menu.Entries, UILoadoutPart.Launch), menu.SelectedIndex == UILoadoutPart.Launch);
        }

        private void DrawStepSummary(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int step)
        {
            int first = step == 0 ? UILoadoutPart.SideStepper : step == 1 ? UILoadoutPart.Hero : UILoadoutPart.Slot0;
            var body = LoadoutRect(menu, first);
            DrawVariantCard(spriteBatch, body, false);
            int x = body.X + 16, w = body.Width - 32;
            if (step == 0)
            {
                DrawText(spriteBatch, font, "MODE", new Vector2(x, body.Y + 18), SettingsMuted, .58f);
                DrawFittedText(spriteBatch, font, ModeName(menu), new Vector2(x, body.Y + 36), w, menu.LoadoutSideStepperAccent, 1.0f);
                DrawText(spriteBatch, font, "VOLTAGE", new Vector2(x, body.Y + 86), SettingsMuted, .58f);
                DrawFittedText(spriteBatch, font, VoltageSummary(menu), new Vector2(x, body.Y + 104), w, new Color(255, 196, 110), .9f);
                DrawText(spriteBatch, font, menu.LoadoutCornerLabel, new Vector2(x, body.Bottom - 58), SettingsMuted, .58f);
                DrawFittedText(spriteBatch, font, menu.LoadoutCornerDetail, new Vector2(x, body.Bottom - 40), w, new Color(255, 204, 92), .7f);
            }
            else if (step == 1)
            {
                DrawShipArt(spriteBatch, menu, new Vector2(body.Center.X, body.Y + 110), 3.2f);
                DrawFittedText(spriteBatch, font, At(menu.Entries, UILoadoutPart.Hero), new Vector2(body.Center.X, body.Y + 190), w, ColorAt(menu.EntryPreviewColors, UILoadoutPart.Hero, Color.White), 1.1f, TextAlignment.Center);
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    DrawEntryPreview(spriteBatch, menu, i, new Vector2(x + 12, body.Y + 30 + i * 52), ColorAt(menu.EntryPreviewColors, i, Color.White), .8f);
                    DrawText(spriteBatch, font, At(menu.EntryKickers, i), new Vector2(x + 34, body.Y + 14 + i * 52), SettingsMuted, .52f);
                    DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(x + 34, body.Y + 28 + i * 52), w - 34, new Color(214, 220, 232), .74f);
                }
                DrawText(spriteBatch, font, "MODULES", new Vector2(x, body.Y + 182), SettingsMuted, .58f);
                for (int i = 0; i < UILoadoutPart.ModuleCount; i++)
                {
                    var dot = new Rectangle(x + i * 26, body.Y + 204, 20, 20);
                    string badge = At(menu.EntryBadges, UILoadoutPart.Module0 + i);
                    DrawPanel(spriteBatch, dot, badge == "EQUIPPED" ? VariantGreen * .8f : new Color(30, 35, 48), StateColor(badge));
                }
            }
        }

        private void DrawStepOpen(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int step)
        {
            if (step == 0)
            {
                var mode = LoadoutRect(menu, UILoadoutPart.SideStepper);
                DrawStepperCard(spriteBatch, font, mode, menu.SelectedIndex == UILoadoutPart.SideStepper, menu.LoadoutSideStepperLabel, menu.LoadoutSideStepperDetail,
                    menu.LoadoutSideStepperAccent, menu.LoadoutSideStepper);
                DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, UILoadoutPart.Launch), new Rectangle(mode.X + 6, mode.Bottom + 14, mode.Width - 12, 60), new Color(184, 194, 212), .72f);
                var voltage = LoadoutRect(menu, UILoadoutPart.Stepper);
                DrawText(spriteBatch, font, "VOLTAGE: harder waves, more score and CORE.", new Vector2(voltage.X + 6, voltage.Y - 24), SettingsMuted, .6f);
                DrawStepperCard(spriteBatch, font, voltage, menu.SelectedIndex == UILoadoutPart.Stepper, At(menu.Entries, UILoadoutPart.Stepper), At(menu.Details, UILoadoutPart.Stepper),
                    ColorAt(menu.EntryPreviewColors, UILoadoutPart.Stepper, new Color(255, 176, 84)), menu.Stepper);
                var corner = LoadoutRect(menu, UILoadoutPart.Corner);
                DrawVariantCard(spriteBatch, corner, menu.SelectedIndex == UILoadoutPart.Corner);
                DrawText(spriteBatch, font, menu.LoadoutCornerLabel, new Vector2(corner.X + 18, corner.Y + 17), new Color(220, 232, 248), .82f);
                DrawText(spriteBatch, font, menu.LoadoutCornerDetail, new Vector2(corner.Right - 18, corner.Y + 19), new Color(255, 204, 92), .66f, TextAlignment.Right);
            }
            else if (step == 1)
            {
                var body = LoadoutRect(menu, UILoadoutPart.Hero);
                DrawVariantCard(spriteBatch, body, menu.SelectedIndex == UILoadoutPart.Hero);
                DrawShipArt(spriteBatch, menu, new Vector2(body.X + 150, body.Center.Y - 10), 6f);
                int x = body.X + 300;
                DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.LoadoutHeroKicker) ? "SHIP" : menu.LoadoutHeroKicker, new Vector2(x, body.Y + 70), SettingsMuted, .66f);
                DrawFittedText(spriteBatch, font, At(menu.Entries, UILoadoutPart.Hero), new Vector2(x, body.Y + 92), body.Right - 20 - x, ColorAt(menu.EntryPreviewColors, UILoadoutPart.Hero, Color.White), 1.9f);
                DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, UILoadoutPart.Hero), new Rectangle(x, body.Y + 160, body.Right - 24 - x, 120), new Color(196, 204, 220), .78f);
                DrawHintRow(spriteBatch, font, new[] { UIKeyHints.Confirm("CHANGE SHIP") }, new Vector2(x, body.Bottom - 40), TextAlignment.Left);
            }
            else
            {
                for (int i = 0; i < 3; i++) DrawKitRow(spriteBatch, font, menu, i, LoadoutRect(menu, i));
                for (int i = 0; i < UILoadoutPart.ModuleCount; i++) DrawModuleChip(spriteBatch, font, menu, UILoadoutPart.Module0 + i, LoadoutRect(menu, UILoadoutPart.Module0 + i));
                DrawShopChip(spriteBatch, font, menu, LoadoutRect(menu, UILoadoutPart.Shop));
                var shop = LoadoutRect(menu, UILoadoutPart.Shop);
                var (name, line) = LoadoutFocus(menu);
                if (menu.SelectedIndex >= 0 && menu.SelectedIndex <= UILoadoutPart.Shop)
                    DrawFittedText(spriteBatch, font, $"{name}:  {line}", new Vector2(LoadoutRect(menu, 0).X, shop.Bottom + 12), shop.Right - LoadoutRect(menu, 0).X, new Color(176, 186, 204), .64f);
            }
        }

        /// <summary>Variant C: four big cards (ship + kit), a module strip, one focus panel, a slim run bar.</summary>
        private void DrawLoadoutC(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            DrawVariantTitle(spriteBatch, font, menu, "ARCADE", 1.4f);
            int[] cards = { UILoadoutPart.Hero, 0, 1, 2 };
            foreach (int i in cards)
            {
                var card = LoadoutRect(menu, i);
                bool selected = menu.SelectedIndex == i;
                Color accent = ColorAt(menu.EntryPreviewColors, i, Color.White);
                DrawVariantCard(spriteBatch, card, selected);
                if (selected) spriteBatch.Draw(_pixel, new Rectangle(card.X + 1, card.Y + 1, card.Width - 2, 3), accent);
                if (i == UILoadoutPart.Hero) DrawShipArt(spriteBatch, menu, new Vector2(card.Center.X, card.Y + 96), 3.4f);
                else DrawEntryPreview(spriteBatch, menu, i, new Vector2(card.Center.X, card.Y + 96), accent, 2.4f);
                string kicker = i == UILoadoutPart.Hero ? (string.IsNullOrEmpty(menu.LoadoutHeroKicker) ? "SHIP" : menu.LoadoutHeroKicker) : At(menu.EntryKickers, i);
                DrawText(spriteBatch, font, kicker, new Vector2(card.Center.X, card.Y + 166), SettingsMuted, .62f, TextAlignment.Center);
                DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(card.Center.X, card.Y + 188), card.Width - 24, selected ? Color.White : new Color(214, 220, 232), 1.1f, TextAlignment.Center);
            }
            for (int i = 0; i < UILoadoutPart.ModuleCount; i++) DrawModuleChip(spriteBatch, font, menu, UILoadoutPart.Module0 + i, LoadoutRect(menu, UILoadoutPart.Module0 + i), compact: true);
            DrawShopChip(spriteBatch, font, menu, LoadoutRect(menu, UILoadoutPart.Shop), compact: true);

            var focus = UIMenuVariantGeometry.LoadoutCFocus(menu.Bounds);
            DrawPanel(spriteBatch, focus, new Color(16, 19, 28, 240), new Color(54, 62, 80));
            var (name, line) = LoadoutFocus(menu);
            DrawFittedText(spriteBatch, font, name, new Vector2(focus.X + 22, focus.Y + 16), focus.Width - 44, Color.White, 1.2f);
            DrawWrappedTextLeft(spriteBatch, font, line, new Rectangle(focus.X + 22, focus.Y + 56, focus.Width - 44, 46), new Color(184, 194, 212), .76f);

            DrawStepperCard(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.SideStepper), menu.SelectedIndex == UILoadoutPart.SideStepper, ModeName(menu),
                menu.LoadoutSideStepperDetail, menu.LoadoutSideStepperAccent, menu.LoadoutSideStepper);
            DrawStepperCard(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.Stepper), menu.SelectedIndex == UILoadoutPart.Stepper, At(menu.Entries, UILoadoutPart.Stepper),
                At(menu.Details, UILoadoutPart.Stepper), ColorAt(menu.EntryPreviewColors, UILoadoutPart.Stepper, new Color(255, 176, 84)), menu.Stepper);
            var corner = LoadoutRect(menu, UILoadoutPart.Corner);
            DrawVariantCard(spriteBatch, corner, menu.SelectedIndex == UILoadoutPart.Corner);
            DrawFittedText(spriteBatch, font, menu.LoadoutCornerLabel, new Vector2(corner.Center.X, corner.Y + 10), corner.Width - 12, new Color(220, 232, 248), .72f, TextAlignment.Center);
            DrawFittedText(spriteBatch, font, menu.LoadoutCornerDetail, new Vector2(corner.Center.X, corner.Y + 34), corner.Width - 12, new Color(255, 204, 92), .58f, TextAlignment.Center);
            DrawLaunchButton(spriteBatch, font, LoadoutRect(menu, UILoadoutPart.Launch), At(menu.Entries, UILoadoutPart.Launch), menu.SelectedIndex == UILoadoutPart.Launch);
        }

        // ---------------- Run complete (results) ----------------

        private void DrawRunCompleteVariant(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(9, 10, 18, 250));
            switch (menu.LayoutVariant)
            {
                case 1: DrawResultsA(spriteBatch, font, menu); break;
                case 2: DrawResultsB(spriteBatch, font, menu); break;
                default: DrawResultsC(spriteBatch, font, menu); break;
            }
        }

        private static bool IsNewBest(UISelectionMenuComponent menu) => At(menu.Details, 0).StartsWith("NEW");

        /// <summary>The two result buttons; NEW RUN is the focus (filled, bright), MAIN MENU a quiet second choice.</summary>
        private void DrawResultButtons(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, float primaryScale)
        {
            var again = UIMenuVariantGeometry.RunCompleteButton(menu.LayoutVariant, menu.Bounds, 0);
            bool hot = Hovered(again);
            float pulse = menu.CalmMotion ? 1f : .85f + .15f * MathF.Sin(menu.AnimationTime * 3f);
            DrawPanel(spriteBatch, again, hot ? new Color(60, 132, 150) : new Color(38, 100, 118), Color.Lerp(new Color(137, 214, 237), Color.White, hot ? 1f : pulse * .5f));
            spriteBatch.Draw(_pixel, new Rectangle(again.X, again.Y, 4, again.Height), Color.White);
            DrawText(spriteBatch, font, At(menu.Entries, 6), new Vector2(again.Center.X, again.Center.Y - (font?.LineSpacing ?? 16) * primaryScale / 2f), Color.White, primaryScale, TextAlignment.Center);
            float capX = again.Right - 14;
            capX -= DrawKeycapAt(spriteBatch, font, new Vector2(capX, again.Center.Y - 10), At(menu.Details, 6), 20, TextAlignment.Right) + 6;
            DrawKeycapAt(spriteBatch, font, new Vector2(capX, again.Center.Y - 10), UIKeyHints.ConfirmKey, 20, TextAlignment.Right);
            var home = UIMenuVariantGeometry.RunCompleteButton(menu.LayoutVariant, menu.Bounds, 1);
            bool homeHot = Hovered(home);
            DrawPanel(spriteBatch, home, homeHot ? new Color(36, 46, 64) : new Color(18, 22, 32, 230), homeHot ? new Color(190, 220, 245) : new Color(70, 80, 98));
            float cap = KeycapWidth(font, At(menu.Details, 7), 18), label = UIFonts.Measure(font, At(menu.Entries, 7), .8f).X;
            float x = home.Center.X - (cap + 8 + label) / 2f;
            DrawKeycapAt(spriteBatch, font, new Vector2(x, home.Center.Y - 9), At(menu.Details, 7), 18, TextAlignment.Left);
            DrawText(spriteBatch, font, At(menu.Entries, 7), new Vector2(x + cap + 8, home.Center.Y - (font?.LineSpacing ?? 16) * .8f / 2f), homeHot ? Color.White : new Color(190, 200, 218), .8f);
        }

        private void DrawRewardChip(SpriteBatch spriteBatch, SpriteFont font, Rectangle rect, string label, string value, Color color)
        {
            DrawPanel(spriteBatch, rect, color * .12f, color * .8f);
            DrawText(spriteBatch, font, label, new Vector2(rect.X + 14, rect.Y + 8), color * .85f, .58f);
            DrawFittedText(spriteBatch, font, value, new Vector2(rect.X + 14, rect.Y + 26), rect.Width - 28, color, .9f);
        }

        private void DrawDefeat(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, Vector2 center, float size)
        {
            UIPreviewShape shape = menu.SidePreviewShapes != null && menu.SidePreviewShapes.Length > 0 ? menu.SidePreviewShapes[0] : UIPreviewShape.Circle;
            Color color = menu.SidePreviewColors != null && menu.SidePreviewColors.Length > 0 ? menu.SidePreviewColors[0] : new Color(235, 90, 105);
            DrawPreviewShape(spriteBatch, center, shape, color, size);
        }

        /// <summary>Results A: the score is the hero (a gold NEW BEST moment), stats in one row, rewards as their own beat, NEW RUN the focus.</summary>
        private void DrawResultsA(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            DrawText(spriteBatch, font, menu.Title, new Vector2(b.Center.X, 40), new Color(238, 91, 81), 1.5f, TextAlignment.Center);
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.Footnote) ? "ENDLESS ARCADE" : menu.Footnote, new Vector2(b.Center.X, 82), new Color(156, 192, 212), .7f, TextAlignment.Center);
            bool best = IsNewBest(menu);
            Color gold = new Color(255, 213, 111);
            DrawText(spriteBatch, font, At(menu.Entries, 0), new Vector2(b.Center.X, 108), best ? gold : Color.White, 4.2f, TextAlignment.Center);
            string bestLine = At(menu.Details, 0);
            if (best)
            {
                float width = UIFonts.Measure(font, bestLine, .9f).X + 40;
                var pill = new Rectangle((int)(b.Center.X - width / 2f), 226, (int)width, 34);
                float glow = menu.CalmMotion ? 1f : .75f + .25f * MathF.Sin(menu.AnimationTime * 4f);
                DrawPanel(spriteBatch, pill, gold * (.25f * glow), gold);
                DrawText(spriteBatch, font, bestLine, new Vector2(pill.Center.X, pill.Y + 7), gold, .9f, TextAlignment.Center);
            }
            else DrawText(spriteBatch, font, bestLine, new Vector2(b.Center.X, 232), new Color(200, 210, 226), .8f, TextAlignment.Center);

            for (int i = 1; i <= 4; i++)
            {
                var tile = new Rectangle(b.Center.X - 470 + (i - 1) * 238, 288, 226, 78);
                DrawPanel(spriteBatch, tile, new Color(22, 30, 44, 240), new Color(66, 86, 110));
                DrawText(spriteBatch, font, At(menu.Entries, i), new Vector2(tile.Center.X, tile.Y + 12), Color.White, 1.25f, TextAlignment.Center);
                DrawText(spriteBatch, font, At(menu.Details, i), new Vector2(tile.Center.X, tile.Y + 50), new Color(150, 176, 200), .6f, TextAlignment.Center);
            }
            // Defeated by: one quiet line.
            float lineWidth = UIFonts.Measure(font, $"{menu.SideDetails}  {menu.SideTitle}", .72f).X + 30;
            float start = b.Center.X - lineWidth / 2f;
            DrawDefeat(spriteBatch, font, menu, new Vector2(start + 10, 397), .55f);
            DrawText(spriteBatch, font, $"{menu.SideDetails}  {menu.SideTitle}", new Vector2(start + 30, 388), new Color(190, 200, 218), .72f);

            // Rewards: CORE, then any unlock banner.
            DrawText(spriteBatch, font, "REWARDS", new Vector2(b.Center.X, 432), SettingsMuted, .6f, TextAlignment.Center);
            bool banner = !string.IsNullOrEmpty(menu.Banner);
            int width2 = banner ? 300 : 360;
            var core = new Rectangle(banner ? b.Center.X - 310 : b.Center.X - width2 / 2, 456, width2, 62);
            DrawRewardChip(spriteBatch, font, core, At(menu.Details, 5), At(menu.Entries, 5), VariantGold);
            if (banner) DrawRewardChip(spriteBatch, font, new Rectangle(b.Center.X + 10, 456, 300, 62), "UNLOCKED", menu.Banner, new Color(255, 204, 92));
            DrawResultButtons(spriteBatch, font, menu, 1.3f);
        }

        /// <summary>Results B: a dossier. Left, what ended the run; right, the score, a stat list and rewards; buttons side by side.</summary>
        private void DrawResultsB(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            var left = new Rectangle(b.X + 70, 56, 540, 600);
            DrawPanel(spriteBatch, left, new Color(20, 16, 26, 246), new Color(110, 70, 82));
            DrawText(spriteBatch, font, menu.Title, new Vector2(left.X + 30, left.Y + 26), new Color(238, 91, 81), 2.0f);
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.Footnote) ? "ENDLESS ARCADE" : menu.Footnote, new Vector2(left.X + 32, left.Y + 84), new Color(156, 192, 212), .7f);
            DrawText(spriteBatch, font, menu.SideDetails, new Vector2(left.Center.X, left.Y + 150), SettingsMuted, .7f, TextAlignment.Center);
            DrawDefeat(spriteBatch, font, menu, new Vector2(left.Center.X, left.Y + 262), 4.2f);
            DrawText(spriteBatch, font, menu.SideTitle, new Vector2(left.Center.X, left.Y + 360), Color.White, 1.3f, TextAlignment.Center);
            // The wave reached, as a short track (pips to the next boss wave every 5).
            DrawText(spriteBatch, font, At(menu.Details, 1), new Vector2(left.X + 32, left.Bottom - 110), SettingsMuted, .6f);
            DrawText(spriteBatch, font, At(menu.Entries, 1), new Vector2(left.Right - 32, left.Bottom - 114), Color.White, 1.0f, TextAlignment.Right);
            int digits = 0; foreach (char c in At(menu.Entries, 1)) if (char.IsDigit(c)) digits = digits * 10 + (c - '0');
            int reached = Math.Clamp(digits % 10 == 0 && digits > 0 ? 10 : digits % 10, 0, 10);
            for (int pip = 0; pip < 10; pip++)
            {
                var part = new Rectangle(left.X + 32 + pip * 48, left.Bottom - 70, 40, 12);
                bool boss = pip == 4 || pip == 9;
                DrawPanel(spriteBatch, part, pip < reached ? (boss ? new Color(238, 91, 81) : VariantFocus) : new Color(36, 40, 54), boss ? new Color(238, 91, 81) : new Color(80, 90, 110));
            }
            DrawText(spriteBatch, font, "BOSS EVERY 5 WAVES", new Vector2(left.X + 32, left.Bottom - 46), new Color(120, 130, 150), .52f);

            var right = new Rectangle(b.X + 640, 56, 570, 520);
            bool best = IsNewBest(menu);
            DrawText(spriteBatch, font, "FINAL SCORE", new Vector2(right.X, right.Y + 4), SettingsMuted, .7f);
            DrawText(spriteBatch, font, At(menu.Entries, 0), new Vector2(right.X, right.Y + 26), best ? new Color(255, 213, 111) : Color.White, 3.0f);
            if (best) DrawBadge(spriteBatch, font, new Vector2(right.X, right.Y + 116), At(menu.Details, 0));
            else DrawText(spriteBatch, font, At(menu.Details, 0), new Vector2(right.X, right.Y + 114), new Color(190, 200, 218), .74f);
            for (int i = 2; i <= 4; i++)
            {
                int row = right.Y + 160 + (i - 2) * 44;
                spriteBatch.Draw(_pixel, new Rectangle(right.X, row + 36, right.Width, 1), new Color(50, 58, 76));
                DrawText(spriteBatch, font, At(menu.Details, i), new Vector2(right.X, row + 10), SettingsMuted, .7f);
                DrawText(spriteBatch, font, At(menu.Entries, i), new Vector2(right.Right, row + 4), Color.White, 1.0f, TextAlignment.Right);
            }
            DrawText(spriteBatch, font, "REWARDS", new Vector2(right.X, right.Y + 310), SettingsMuted, .7f);
            DrawRewardChip(spriteBatch, font, new Rectangle(right.X, right.Y + 336, right.Width, 62), At(menu.Details, 5), At(menu.Entries, 5), VariantGold);
            if (!string.IsNullOrEmpty(menu.Banner)) DrawRewardChip(spriteBatch, font, new Rectangle(right.X, right.Y + 410, right.Width, 62), "UNLOCKED", menu.Banner, new Color(255, 204, 92));
            DrawResultButtons(spriteBatch, font, menu, 1.15f);
        }

        /// <summary>Results C: fast retry. One line of score, one dim line of stats, reward chips, and a huge NEW RUN.</summary>
        private void DrawResultsC(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            DrawText(spriteBatch, font, $"{menu.Title}  ·  {menu.SideDetails} {menu.SideTitle}", new Vector2(b.Center.X, 92), new Color(238, 91, 81), .95f, TextAlignment.Center);
            bool best = IsNewBest(menu);
            DrawText(spriteBatch, font, At(menu.Entries, 0), new Vector2(b.Center.X, 140), best ? new Color(255, 213, 111) : Color.White, 3.0f, TextAlignment.Center);
            DrawText(spriteBatch, font, At(menu.Details, 0), new Vector2(b.Center.X, 222), best ? new Color(255, 213, 111) : new Color(190, 200, 218), .8f, TextAlignment.Center);
            string stats = $"{At(menu.Entries, 1)}   ·   {At(menu.Entries, 2)}   ·   {At(menu.Entries, 3)}   ·   {At(menu.Entries, 4)}";
            DrawText(spriteBatch, font, stats, new Vector2(b.Center.X, 262), new Color(150, 166, 192), .78f, TextAlignment.Center);
            string reward = At(menu.Entries, 5) + (string.IsNullOrEmpty(menu.Banner) ? string.Empty : $"   ·   {menu.Banner}");
            float width = UIFonts.Measure(font, reward, .8f).X + 40;
            var chip = new Rectangle((int)(b.Center.X - width / 2f), 304, (int)width, 34);
            DrawPanel(spriteBatch, chip, VariantGold * .12f, VariantGold * .8f);
            DrawText(spriteBatch, font, reward, new Vector2(chip.Center.X, chip.Y + 7), VariantGold, .8f, TextAlignment.Center);
            DrawText(spriteBatch, font, At(menu.Details, 5), new Vector2(b.Center.X, 346), new Color(150, 160, 180), .58f, TextAlignment.Center);
            DrawResultButtons(spriteBatch, font, menu, 2.0f);
        }

        // ---------------- Shop / inventory ----------------

        private static int CurrencyOf(UISelectionMenuComponent menu)
        {
            string title = menu.Title ?? string.Empty;
            int value = 0, i = 0;
            while (i < title.Length && char.IsDigit(title[i])) value = value * 10 + (title[i++] - '0');
            return value;
        }

        private static int RankOf(UISelectionMenuComponent menu, int i) => menu.EntryCurrentRanks != null && i < menu.EntryCurrentRanks.Length ? menu.EntryCurrentRanks[i] : 0;
        private static int MaxRankOf(UISelectionMenuComponent menu, int i) => menu.EntryMaxRanks != null && i < menu.EntryMaxRanks.Length ? Math.Max(1, menu.EntryMaxRanks[i]) : 1;
        private static int CostOf(UISelectionMenuComponent menu, int i) => menu.EntryCosts != null && i < menu.EntryCosts.Length ? menu.EntryCosts[i] : 0;

        /// <summary>What CONFIRM does on module <paramref name="i"/>, and whether it can.</summary>
        private static (string text, bool can) ShopAction(UISelectionMenuComponent menu, int i)
        {
            string badge = At(menu.EntryBadges, i);
            if (menu.ShopEquipMode)
                return badge == "LOCKED" ? ("BUY IT IN THE SHOP FIRST", false) : badge == "EQUIPPED" ? ("UNEQUIP", true) : ("EQUIP", true);
            int rank = RankOf(menu, i), max = MaxRankOf(menu, i);
            if (rank >= max) return ("MAX RANK", false);
            int cost = CostOf(menu, i);
            return ($"{(rank == 0 ? "BUY" : $"RANK {rank + 1}")}  ·  {cost} CORE", cost <= CurrencyOf(menu));
        }

        private void DrawShopVariant(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            spriteBatch.Draw(_pixel, b, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, menu.ShopEquipMode ? "MODULES" : "SHOP", new Vector2(b.X + 70, b.Y + 36), new Color(242, 222, 157), 2.1f);
            DrawText(spriteBatch, font, menu.ShopEquipMode ? "OWNED MODULES: EQUIP THEM FOR YOUR RUNS" : "BUY MODULES AND RANKS WITH CORE", new Vector2(b.X + 72, b.Y + 92), SettingsMuted, .66f);
            DrawCurrency(spriteBatch, font, new Vector2(b.Right - 70, b.Y + 50), $"{CurrencyOf(menu)} CORE", TextAlignment.Right, 1.05f);
            // Legend: the three states.
            float lx = b.Right - 70;
            foreach (var state in new[] { "LOCKED", "OWNED", "EQUIPPED" }) lx -= DrawBadge(spriteBatch, font, new Vector2(lx, b.Y + 92), state, TextAlignment.Right) + 8;
            switch (menu.LayoutVariant)
            {
                case 1: DrawShopA(spriteBatch, font, menu); break;
                case 2: DrawShopB(spriteBatch, font, menu); break;
                default: DrawShopC(spriteBatch, font, menu); break;
            }
            DrawBackButton(spriteBatch, font, UIMenuVariantGeometry.ShopBack(b), menu.SelectedIndex == 999);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(b.X + 72, b.Bottom - 54), TextAlignment.Left);
        }

        /// <summary>A tile's frame by state: EQUIPPED green, OWNED cyan, LOCKED dim with a lock.</summary>
        private void DrawStateFrame(SpriteBatch spriteBatch, Rectangle rect, string badge, bool selected)
        {
            bool hot = selected || Hovered(rect);
            bool locked = badge == "LOCKED";
            Color edge = StateColor(badge);
            Color fill = hot ? VariantCardHot : badge == "EQUIPPED" ? new Color(20, 40, 34, 245) : locked ? new Color(17, 18, 26, 240) : VariantCard;
            DrawPanel(spriteBatch, rect, fill, selected ? Color.White : edge * (locked ? .5f : .85f));
            if (badge == "EQUIPPED") DrawOutline(spriteBatch, new Rectangle(rect.X + 3, rect.Y + 3, rect.Width - 6, rect.Height - 6), VariantGreen * .45f, 1);
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 3, rect.Height), VariantFocus);
        }

        private Color ShopTint(UISelectionMenuComponent menu, int i) =>
            At(menu.EntryBadges, i) == "LOCKED" ? Color.Lerp(ColorAt(menu.EntryPreviewColors, i, Color.White), new Color(60, 66, 80), .6f) : ColorAt(menu.EntryPreviewColors, i, Color.White);

        /// <summary>Shop A: a 4 x 2 grid of tiles and a detail pane for the focused module.</summary>
        private void DrawShopA(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            int count = menu.Entries.Length;
            for (int i = 0; i < count; i++)
            {
                var tile = UIMenuVariantGeometry.ShopItem(1, menu.Bounds, i, count);
                string badge = At(menu.EntryBadges, i);
                bool selected = menu.SelectedIndex == i;
                DrawStateFrame(spriteBatch, tile, badge, selected);
                DrawPreviewShape(spriteBatch, new Vector2(tile.Center.X, tile.Y + 46), At2(menu.EntryPreviewShapes, i), ShopTint(menu, i), 1.6f);
                DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(tile.Center.X, tile.Y + 86), tile.Width - 14, badge == "LOCKED" ? VariantLocked : selected ? Color.White : new Color(220, 226, 236), .7f, TextAlignment.Center);
                DrawRankPips(spriteBatch, font, menu, i, new Point(tile.Center.X, tile.Y + 118), 24, 8, 6, ColorAt(menu.EntryPreviewColors, i, Color.White));
                if (badge == "LOCKED")
                {
                    DrawLock(spriteBatch, new Vector2(tile.X + 16, tile.Y + 18), VariantLocked);
                    DrawCurrency(spriteBatch, font, new Vector2(tile.Right - 10, tile.Y + 8), CostOf(menu, i).ToString(), TextAlignment.Right, .6f);
                }
                else DrawText(spriteBatch, font, badge, new Vector2(tile.Right - 10, tile.Y + 8), StateColor(badge), .5f, TextAlignment.Right);
            }
            int sel = Math.Clamp(menu.SelectedIndex == 999 ? 0 : menu.SelectedIndex, 0, Math.Max(0, count - 1));
            var pane = UIMenuVariantGeometry.ShopDetail(1, menu.Bounds);
            DrawPanel(spriteBatch, pane, new Color(19, 22, 33, 248), new Color(79, 91, 112));
            DrawPreviewShape(spriteBatch, new Vector2(pane.Center.X, pane.Y + 82), At2(menu.EntryPreviewShapes, sel), ShopTint(menu, sel), 3.2f);
            DrawText(spriteBatch, font, At(menu.Entries, sel), new Vector2(pane.Center.X, pane.Y + 150), Color.White, 1.3f, TextAlignment.Center);
            DrawBadge(spriteBatch, font, new Vector2(pane.Center.X, pane.Y + 186), At(menu.EntryBadges, sel), TextAlignment.Center);
            DrawRankPips(spriteBatch, font, menu, sel, new Point(pane.Center.X, pane.Y + 226), 40, 12, 8, ColorAt(menu.EntryPreviewColors, sel, Color.White));
            DrawText(spriteBatch, font, $"RANK {RankOf(menu, sel)} OF {MaxRankOf(menu, sel)}", new Vector2(pane.Center.X, pane.Y + 242), SettingsMuted, .6f, TextAlignment.Center);
            DrawWrappedText(spriteBatch, font, At(menu.Details, sel), new Rectangle(pane.X + 28, pane.Y + 276, pane.Width - 56, 110), new Color(196, 204, 220), .74f);
            DrawShopActionBar(spriteBatch, font, menu, sel, new Rectangle(pane.X + 24, pane.Bottom - 70, pane.Width - 48, 48));
        }

        private void DrawShopActionBar(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int i, Rectangle bar)
        {
            var (text, can) = ShopAction(menu, i);
            DrawPanel(spriteBatch, bar, can ? new Color(38, 100, 118) : new Color(30, 32, 42), can ? new Color(137, 214, 237) : new Color(70, 76, 92));
            int room = bar.Width - (can ? 90 : 20); // keep clear of the keycap on the right
            DrawFittedText(spriteBatch, font, text, new Vector2(bar.X + 10 + room / 2f, bar.Center.Y - (font?.LineSpacing ?? 16) * .9f / 2f), room, can ? Color.White : VariantLocked, .9f, TextAlignment.Center);
            if (can) DrawKeycapAt(spriteBatch, font, new Vector2(bar.Right - 10, bar.Center.Y - 9), UIKeyHints.ConfirmKey, 18, TextAlignment.Right);
        }

        /// <summary>Shop B: what is equipped as sockets on top, then a two-column catalogue, one detail strip.</summary>
        private void DrawShopB(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            int count = menu.Entries.Length;
            DrawText(spriteBatch, font, "EQUIPPED", new Vector2(b.X + 70, b.Y + 116), SettingsMuted, .6f);
            int sockets = count, filled = 0;
            for (int i = 0; i < count; i++)
            {
                if (At(menu.EntryBadges, i) != "EQUIPPED") continue;
                var socket = UIMenuVariantGeometry.ShopSocket(b, filled++, sockets);
                DrawPanel(spriteBatch, socket, new Color(20, 40, 34, 245), VariantGreen * .8f);
                DrawPreviewShape(spriteBatch, new Vector2(socket.Center.X, socket.Y + 30), At2(menu.EntryPreviewShapes, i), ColorAt(menu.EntryPreviewColors, i, Color.White), 1.1f);
                DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(socket.Center.X, socket.Y + 56), socket.Width - 10, new Color(220, 240, 228), .54f, TextAlignment.Center);
            }
            for (int s = filled; s < sockets; s++)
            {
                var socket = UIMenuVariantGeometry.ShopSocket(b, s, sockets);
                DrawPanel(spriteBatch, socket, new Color(14, 16, 24, 200), new Color(46, 52, 66));
                DrawText(spriteBatch, font, "EMPTY", new Vector2(socket.Center.X, socket.Center.Y - 7), new Color(70, 78, 94), .55f, TextAlignment.Center);
            }
            DrawText(spriteBatch, font, "CATALOGUE", new Vector2(b.X + 70, b.Y + 230), SettingsMuted, .6f);
            for (int i = 0; i < count; i++)
            {
                var row = UIMenuVariantGeometry.ShopItem(2, b, i, count);
                string badge = At(menu.EntryBadges, i);
                bool selected = menu.SelectedIndex == i;
                DrawStateFrame(spriteBatch, row, badge, selected);
                DrawPreviewShape(spriteBatch, new Vector2(row.X + 36, row.Center.Y), At2(menu.EntryPreviewShapes, i), ShopTint(menu, i), 1.2f);
                DrawText(spriteBatch, font, At(menu.Entries, i), new Vector2(row.X + 72, row.Y + 12), badge == "LOCKED" ? VariantLocked : selected ? Color.White : new Color(220, 226, 236), .84f);
                DrawText(spriteBatch, font, badge, new Vector2(row.X + 72, row.Y + 40), StateColor(badge), .52f);
                DrawRankPips(spriteBatch, font, menu, i, new Point(row.Right - 150, row.Center.Y), 20, 8, 5, ColorAt(menu.EntryPreviewColors, i, Color.White));
                if (RankOf(menu, i) >= MaxRankOf(menu, i)) DrawBadge(spriteBatch, font, new Vector2(row.Right - 14, row.Center.Y - 8), "MAX", TextAlignment.Right);
                else DrawCurrency(spriteBatch, font, new Vector2(row.Right - 14, row.Center.Y - 9), CostOf(menu, i).ToString(), TextAlignment.Right, .74f);
            }
            int sel = Math.Clamp(menu.SelectedIndex == 999 ? 0 : menu.SelectedIndex, 0, Math.Max(0, count - 1));
            var strip = UIMenuVariantGeometry.ShopDetail(2, b);
            DrawPanel(spriteBatch, strip, new Color(19, 22, 33, 248), new Color(79, 91, 112));
            DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, sel), new Rectangle(strip.X + 18, strip.Y + 12, strip.Width - 330, 54), new Color(196, 204, 220), .7f);
            DrawShopActionBar(spriteBatch, font, menu, sel, new Rectangle(strip.Right - 300, strip.Y + 13, 286, 48));
        }

        /// <summary>Shop C: one rank ladder per module (rank 3 on top), the next rank priced; a detail strip under it.</summary>
        private void DrawShopC(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            int count = menu.Entries.Length;
            for (int i = 0; i < count; i++)
            {
                var column = UIMenuVariantGeometry.ShopItem(3, menu.Bounds, i, count);
                string badge = At(menu.EntryBadges, i);
                bool selected = menu.SelectedIndex == i;
                DrawStateFrame(spriteBatch, column, badge, selected);
                Color accent = ColorAt(menu.EntryPreviewColors, i, Color.White);
                DrawPreviewShape(spriteBatch, new Vector2(column.Center.X, column.Y + 38), At2(menu.EntryPreviewShapes, i), ShopTint(menu, i), 1.4f);
                var nameLines = WrapLines(font, At(menu.Entries, i), column.Width - 12, .62f, 2);
                for (int l = 0; l < nameLines.Count; l++)
                    DrawText(spriteBatch, font, nameLines[l], new Vector2(column.Center.X, column.Y + 70 + l * 17), badge == "LOCKED" ? VariantLocked : Color.White, .62f, TextAlignment.Center);
                int rank = RankOf(menu, i), max = MaxRankOf(menu, i);
                for (int r = max; r >= 1; r--)
                {
                    var cell = new Rectangle(column.X + 10, column.Y + 116 + (max - r) * 70, column.Width - 20, 60);
                    bool owned = r <= rank, next = r == rank + 1;
                    DrawPanel(spriteBatch, cell, owned ? accent * .55f : next ? new Color(36, 42, 58) : new Color(20, 22, 30), owned ? Color.White * .8f : next ? accent * .9f : new Color(52, 58, 72));
                    DrawText(spriteBatch, font, $"RANK {r}", new Vector2(cell.Center.X, cell.Y + 8), owned ? new Color(16, 18, 26) : next ? Color.White : new Color(80, 88, 104), .56f, TextAlignment.Center);
                    if (next) DrawCurrency(spriteBatch, font, new Vector2(cell.Center.X, cell.Y + 30), CostOf(menu, i).ToString(), TextAlignment.Center, .62f);
                    else if (owned) DrawText(spriteBatch, font, "OWNED", new Vector2(cell.Center.X, cell.Y + 32), new Color(16, 18, 26), .5f, TextAlignment.Center);
                }
                DrawFittedText(spriteBatch, font, badge, new Vector2(column.Center.X, column.Bottom - 50), column.Width - 10, StateColor(badge), .52f, TextAlignment.Center);
            }
            int sel = Math.Clamp(menu.SelectedIndex == 999 ? 0 : menu.SelectedIndex, 0, Math.Max(0, count - 1));
            var strip = UIMenuVariantGeometry.ShopDetail(3, menu.Bounds);
            DrawPanel(spriteBatch, strip, new Color(19, 22, 33, 248), new Color(79, 91, 112));
            DrawText(spriteBatch, font, At(menu.Entries, sel), new Vector2(strip.X + 18, strip.Y + 12), Color.White, .95f);
            DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, sel), new Rectangle(strip.X + 18, strip.Y + 42, strip.Width - 330, 40), new Color(196, 204, 220), .66f);
            DrawShopActionBar(spriteBatch, font, menu, sel, new Rectangle(strip.Right - 300, strip.Y + 20, 286, 48));
        }
    }
}
