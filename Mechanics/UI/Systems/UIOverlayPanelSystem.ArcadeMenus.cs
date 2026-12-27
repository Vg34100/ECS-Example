using System;
using ECS_Base.Mechanics.Input;
using ECS_Base.Mechanics.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ECS_Base.Mechanics.UI.Systems
{
    /// <summary>
    /// The Arcade menus picked from the 2026-12-14 layout prototypes (2026-12-15): the two-column loadout (was variant A),
    /// the results card (was B), the shop catalogue (was B) and the module inventory grid (was A). Geometry in
    /// <see cref="UIArcadeMenuGeometry"/>. The Story loadout keeps the centred layout in UIOverlayPanelSystem.cs.
    /// </summary>
    public partial class UIOverlayPanelSystem
    {
        private static readonly Color ArcadeInk = new Color(11, 10, 20, 240);
        private static readonly Color ArcadeCard = new Color(22, 26, 36, 238);
        private static readonly Color ArcadeCardHot = new Color(40, 60, 90, 250);
        private static readonly Color ArcadeEdge = new Color(78, 88, 108);
        private static readonly Color ArcadeFocus = new Color(137, 218, 255);
        private static readonly Color ArcadeGold = new Color(246, 220, 146);
        private static readonly Color ArcadeGreen = new Color(117, 240, 160);
        private static readonly Color ArcadeCyan = new Color(126, 225, 246);
        private static readonly Color ArcadeLocked = new Color(112, 120, 138);

        private static string At(string[] values, int index) => values != null && index >= 0 && index < values.Length ? values[index] ?? string.Empty : string.Empty;
        private static Color ColorAt(Color[] values, int index, Color fallback) => values != null && index >= 0 && index < values.Length ? values[index] : fallback;
        private static bool Hovered(Rectangle rect) => rect != Rectangle.Empty && rect.Contains(UIScaling.MenuPointer(InputDevices.Mouse().Position));

        /// <summary>A selectable card: brighter fill when selected or hovered, a focus bar on the left when selected.</summary>
        private void DrawArcadeCard(SpriteBatch spriteBatch, Rectangle rect, bool selected, Color? edge = null)
        {
            bool hot = selected || Hovered(rect);
            DrawPanel(spriteBatch, rect, hot ? ArcadeCardHot : ArcadeCard, selected ? Color.White : hot ? new Color(190, 220, 245) : edge ?? ArcadeEdge);
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 3, rect.Height), ArcadeFocus);
        }

        private static Color StateColor(string badge) => badge switch
        {
            "EQUIPPED" => ArcadeGreen,
            "OWNED" => ArcadeCyan,
            _ => ArcadeLocked,
        };

        /// <summary>The focused loadout entry's name and line (steppers and the corner button keep theirs outside Entries).</summary>
        private static (string name, string detail) LoadoutFocus(UISelectionMenuComponent menu)
        {
            int s = menu.SelectedIndex;
            if (s == menu.LoadoutSideStepperIndex) return (menu.LoadoutSideStepperLabel, menu.LoadoutSideStepperDetail);
            if (s == menu.LoadoutCornerIndex) return (menu.LoadoutCornerLabel, menu.LoadoutCornerDetail);
            if (s == UILoadoutPart.PanelDone) return ("DONE", "Back to the loadout.");
            int chip = UILoadoutPart.ChipOf(s);
            if (chip >= 0)
            {
                var modules = menu.LoadoutModules ?? Array.Empty<UIModuleChip>();
                return chip < modules.Length ? (modules[chip].Name, modules[chip].Detail) : (string.Empty, string.Empty);
            }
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

        private void DrawArcadeTitle(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, string title, float scale)
        {
            DrawText(spriteBatch, font, title, new Vector2(menu.Bounds.X + 70, menu.Bounds.Y + 34), new Color(225, 237, 255), scale);
            DrawCurrency(spriteBatch, font, new Vector2(menu.Bounds.Right - 70, menu.Bounds.Y + 46), At(menu.Details, UILoadoutPart.Shop), TextAlignment.Right, .95f);
        }

        // ---------------- Loadout ----------------

        private void DrawArcadeLoadout(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, ArcadeInk);
            DrawLoadoutColumns(spriteBatch, font, menu);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(menu.Bounds.Center.X, menu.Bounds.Bottom - 34), TextAlignment.Center);
        }

        private Rectangle LoadoutRect(UISelectionMenuComponent menu, int part) => UIArcadeMenuGeometry.Loadout(menu.Bounds, part, menu.RunSetupOpen);

        /// <summary>A kit row: icon, slot kicker, name.</summary>
        private void DrawKitRow(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, int i, Rectangle row)
        {
            bool selected = menu.SelectedIndex == i;
            DrawArcadeCard(spriteBatch, row, selected);
            DrawEntryPreview(spriteBatch, menu, i, new Vector2(row.X + 36, row.Center.Y), ColorAt(menu.EntryPreviewColors, i, Color.White), 1.15f);
            DrawText(spriteBatch, font, At(menu.EntryKickers, i), new Vector2(row.X + 72, row.Y + 10), SettingsMuted, .62f);
            DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(row.X + 72, row.Y + 28), row.Width - 90, selected ? Color.White : new Color(220, 226, 236), 1.0f);
        }

        /// <summary>
        /// A module chip: icon, name (on two lines when one is too narrow: "HULL / PLATING", never cut), and its state as a
        /// coloured edge and base line (EQUIPPED green, OWNED cyan; an unequipped module's icon is dimmed); tall chips also
        /// write the state. Short chips (three or more rows) drop the state word and use a smaller icon.
        /// </summary>
        private void DrawModuleChip(SpriteBatch spriteBatch, SpriteFont font, UIModuleChip module, bool selected, Rectangle chip)
        {
            string badge = module.Badge ?? string.Empty;
            bool locked = badge == "LOCKED";
            bool tall = chip.Height >= 90;
            Color state = StateColor(badge);
            DrawArcadeCard(spriteBatch, chip, selected, badge == "EQUIPPED" ? ArcadeGreen * .7f : null);
            spriteBatch.Draw(_pixel, new Rectangle(chip.X + 1, chip.Bottom - 4, chip.Width - 2, 3), state * (locked ? .45f : .9f));
            Color tint = module.Color;
            if (locked) tint = Color.Lerp(tint, new Color(60, 66, 80), .65f);
            else if (badge != "EQUIPPED") tint = Color.Lerp(tint, new Color(60, 66, 80), .35f);
            DrawPreviewShape(spriteBatch, new Vector2(chip.Center.X, chip.Y + (tall ? 24 : 14)), module.Shape, tint, tall ? .95f : .6f);
            float nameScale = TextScale(UIArcadeMenuGeometry.ModuleNameScale);
            var lines = UIArcadeMenuGeometry.ModuleNameLines(module.Name, text => font == null ? 0f : UIFonts.Measure(font, text, nameScale).X, UIArcadeMenuGeometry.ModuleNameWidth(chip));
            Color nameColor = locked ? ArcadeLocked : selected ? Color.White : new Color(214, 220, 232);
            float lineY = tall ? chip.Y + (lines.Length > 1 ? 42 : 50) : chip.Y + (lines.Length > 1 ? 26 : 32);
            foreach (string line in lines)
            {
                DrawFittedText(spriteBatch, font, line, new Vector2(chip.Center.X, lineY), UIArcadeMenuGeometry.ModuleNameWidth(chip), nameColor, nameScale, TextAlignment.Center);
                lineY += tall ? UIArcadeMenuGeometry.ModuleNameLineStep : 12;
            }
            if (tall) DrawFittedText(spriteBatch, font, badge, new Vector2(chip.Center.X, chip.Y + 76), chip.Width - 10, state, .5f, TextAlignment.Center);
            if (locked) DrawLock(spriteBatch, new Vector2(chip.Right - 13, chip.Y + 15), ArcadeLocked);
        }

        private static UIPreviewShape At2(UIPreviewShape[] shapes, int index) => shapes != null && index >= 0 && index < shapes.Length ? shapes[index] : UIPreviewShape.Circle;

        private void DrawShopChip(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, Rectangle chip)
        {
            bool selected = menu.SelectedIndex == UILoadoutPart.Shop;
            DrawArcadeCard(spriteBatch, chip, selected, ArcadeGold * .6f);
            DrawText(spriteBatch, font, At(menu.Entries, UILoadoutPart.Shop), new Vector2(chip.Center.X, chip.Y + 24), Color.White, .86f, TextAlignment.Center);
            DrawFittedText(spriteBatch, font, At(menu.Details, UILoadoutPart.Shop), new Vector2(chip.Center.X, chip.Y + 54), chip.Width - 12, ArcadeGold, .58f, TextAlignment.Center);
        }

        /// <summary>The ship card's art: its outline (or VECTOR's filled square), centred.</summary>
        private void DrawShipArt(SpriteBatch spriteBatch, UISelectionMenuComponent menu, Vector2 center, float size)
        {
            int hero = UILoadoutPart.Hero;
            DrawEntryPreview(spriteBatch, menu, hero, center, ColorAt(menu.EntryPreviewColors, hero, Color.White), size, UIPreviewShape.RoundedSquare);
        }

        /// <summary>Two columns: ship, run setup chip, launch and challenges on the left; kit, modules and a detail box on the right.</summary>
        private void DrawLoadoutColumns(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            DrawArcadeTitle(spriteBatch, font, menu, menu.Title, 1.6f);
            var b = menu.Bounds;
            DrawText(spriteBatch, font, "KIT", new Vector2(b.X + 590, b.Y + 96), SettingsMuted, .66f);
            DrawText(spriteBatch, font, "MODULES", new Vector2(b.X + 590, b.Y + UIArcadeMenuGeometry.ModuleGridTop - 18), SettingsMuted, .66f);
            bool panelOpen = menu.RunSetupOpen;
            int hero = UILoadoutPart.Hero;
            var heroRect = UIArcadeMenuGeometry.Loadout(b, hero, false);
            bool heroSelected = !panelOpen && menu.SelectedIndex == hero;
            DrawArcadeCard(spriteBatch, heroRect, heroSelected);
            DrawShipArt(spriteBatch, menu, new Vector2(heroRect.X + 112, heroRect.Center.Y), 4.4f);
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.LoadoutHeroKicker) ? "SHIP" : menu.LoadoutHeroKicker, new Vector2(heroRect.X + 226, heroRect.Y + 40), SettingsMuted, .66f);
            DrawFittedText(spriteBatch, font, At(menu.Entries, hero), new Vector2(heroRect.X + 226, heroRect.Y + 60), heroRect.Width - 240, ColorAt(menu.EntryPreviewColors, hero, Color.White), 1.6f);
            DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, hero), new Rectangle(heroRect.X + 226, heroRect.Y + 112, heroRect.Width - 244, 100), new Color(184, 194, 212), .7f);

            // The run setup chip: MODE and VOLTAGE in one line; CONFIRM opens the panel.
            var chip = UIArcadeMenuGeometry.Loadout(b, UILoadoutPart.SideStepper, false);
            DrawArcadeCard(spriteBatch, chip, !panelOpen && menu.SelectedIndex == UILoadoutPart.SideStepper, menu.LoadoutSideStepperAccent * .7f);
            spriteBatch.Draw(_pixel, new Rectangle(chip.Right - 5, chip.Y + 1, 4, chip.Height - 2), menu.LoadoutSideStepperAccent);
            DrawText(spriteBatch, font, "RUN SETUP", new Vector2(chip.X + 18, chip.Y + 8), SettingsMuted, .58f);
            DrawFittedText(spriteBatch, font, $"{ModeName(menu)}  ·  {VoltageSummary(menu)}", new Vector2(chip.X + 18, chip.Y + 26), chip.Width - 80, menu.LoadoutSideStepperAccent, .9f);
            DrawText(spriteBatch, font, "EDIT", new Vector2(chip.Right - 18, chip.Y + 20), new Color(200, 212, 230), .66f, TextAlignment.Right);

            DrawLaunchButton(spriteBatch, font, UIArcadeMenuGeometry.Loadout(b, UILoadoutPart.Launch, false), At(menu.Entries, UILoadoutPart.Launch), !panelOpen && menu.SelectedIndex == UILoadoutPart.Launch);
            var corner = UIArcadeMenuGeometry.Loadout(b, UILoadoutPart.Corner, false);
            DrawArcadeCard(spriteBatch, corner, !panelOpen && menu.SelectedIndex == UILoadoutPart.Corner);
            DrawText(spriteBatch, font, menu.LoadoutCornerLabel, new Vector2(corner.X + 18, corner.Y + 12), new Color(220, 232, 248), .78f);
            DrawText(spriteBatch, font, menu.LoadoutCornerDetail, new Vector2(corner.Right - 18, corner.Y + 14), new Color(255, 204, 92), .64f, TextAlignment.Right);

            for (int i = 0; i < 3; i++) DrawKitRow(spriteBatch, font, panelOpen ? Unselected(menu) : menu, i, UIArcadeMenuGeometry.Loadout(b, i, false));
            var chips = menu.LoadoutModules ?? Array.Empty<UIModuleChip>();
            for (int i = 0; i < Math.Min(chips.Length, UILoadoutPart.MaxModules); i++)
            {
                int part = UILoadoutPart.ModuleChip(i);
                DrawModuleChip(spriteBatch, font, chips[i], !panelOpen && menu.SelectedIndex == part, UIArcadeMenuGeometry.Loadout(b, part, false, chips.Length));
            }
            DrawShopChip(spriteBatch, font, panelOpen ? Unselected(menu) : menu, UIArcadeMenuGeometry.Loadout(b, UILoadoutPart.Shop, false));

            var detail = UIArcadeMenuGeometry.LoadoutDetail(b);
            DrawPanel(spriteBatch, detail, new Color(16, 19, 28, 240), new Color(54, 62, 80));
            var (name, line) = LoadoutFocus(menu);
            DrawFittedText(spriteBatch, font, name, new Vector2(detail.X + 18, detail.Y + 9), detail.Width - 36, Color.White, .9f);
            DrawWrappedTextLeft(spriteBatch, font, line, new Rectangle(detail.X + 18, detail.Y + 33, detail.Width - 36, 34), new Color(184, 194, 212), .7f);

            if (!panelOpen) return;
            spriteBatch.Draw(_pixel, b, new Color(4, 4, 10, 190));
            var panel = UIArcadeMenuGeometry.LoadoutPanel(b);
            DrawPanel(spriteBatch, panel, new Color(20, 24, 36, 252), ArcadeFocus);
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

        // ---------------- Run complete (results) ----------------

        private void DrawArcadeRunComplete(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            spriteBatch.Draw(_pixel, menu.Bounds, new Color(9, 10, 18, 250));
            DrawResultsCard(spriteBatch, font, menu);
        }

        private static bool IsNewBest(UISelectionMenuComponent menu) => At(menu.Details, 0).StartsWith("NEW");

        /// <summary>The two result buttons; NEW RUN is the focus (filled, bright), MAIN MENU a quiet second choice.</summary>
        private void DrawResultButtons(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, float primaryScale)
        {
            var again = UIArcadeMenuGeometry.RunCompleteButton(menu.Bounds, 0);
            bool hot = Hovered(again);
            float pulse = menu.CalmMotion ? 1f : .85f + .15f * MathF.Sin(menu.AnimationTime * 3f);
            DrawPanel(spriteBatch, again, hot ? new Color(60, 132, 150) : new Color(38, 100, 118), Color.Lerp(new Color(137, 214, 237), Color.White, hot ? 1f : pulse * .5f));
            spriteBatch.Draw(_pixel, new Rectangle(again.X, again.Y, 4, again.Height), Color.White);
            DrawText(spriteBatch, font, At(menu.Entries, 6), new Vector2(again.Center.X, again.Center.Y - (font?.LineSpacing ?? 16) * primaryScale / 2f), Color.White, primaryScale, TextAlignment.Center);
            float capX = again.Right - 14;
            capX -= DrawKeycapAt(spriteBatch, font, new Vector2(capX, again.Center.Y - 10), At(menu.Details, 6), 20, TextAlignment.Right) + 6;
            DrawKeycapAt(spriteBatch, font, new Vector2(capX, again.Center.Y - 10), UIKeyHints.ConfirmKey, 20, TextAlignment.Right);
            var home = UIArcadeMenuGeometry.RunCompleteButton(menu.Bounds, 1);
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
        /// <summary>
        /// A result card in the dossier's left panel (a daily run): label/value rows and a share code in a box, between the
        /// mode line and the wave track (y 130..400 of the panel).
        /// </summary>
        private void DrawResultCard(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu, Rectangle left)
        {
            int rows = Math.Min(menu.ResultCardLabels.Length, 6);
            for (int i = 0; i < rows; i++)
            {
                int y = left.Y + 128 + i * 34;
                spriteBatch.Draw(_pixel, new Rectangle(left.X + 32, y + 30, left.Width - 64, 1), new Color(62, 54, 72));
                DrawText(spriteBatch, font, menu.ResultCardLabels[i], new Vector2(left.X + 32, y + 6), SettingsMuted, .7f);
                DrawFittedText(spriteBatch, font, At(menu.ResultCardValues, i), new Vector2(left.Right - 32, y + 2), left.Width / 2, Color.White, .9f, TextAlignment.Right);
            }
            if (string.IsNullOrEmpty(menu.ResultCardCode)) return;
            var box = new Rectangle(left.X + 32, left.Y + 128 + rows * 34 + 14, left.Width - 64, 64);
            DrawPanel(spriteBatch, box, new Color(30, 26, 18, 240), new Color(255, 214, 114));
            DrawText(spriteBatch, font, "SHARE CODE", new Vector2(box.X + 14, box.Y + 7), new Color(255, 214, 114) * .85f, .6f);
            DrawFittedText(spriteBatch, font, menu.ResultCardCode, new Vector2(box.Center.X, box.Y + 26), box.Width - 28, Color.White, 1.05f, TextAlignment.Center);
        }

        /// <summary>Results: a dossier. Left, what ended the run; right, the score, a stat list and rewards; buttons side by side.</summary>
        private void DrawResultsCard(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            var left = new Rectangle(b.X + 70, 56, 540, 600);
            DrawPanel(spriteBatch, left, new Color(20, 16, 26, 246), new Color(110, 70, 82));
            DrawText(spriteBatch, font, menu.Title, new Vector2(left.X + 30, left.Y + 26), new Color(238, 91, 81), 2.0f);
            DrawText(spriteBatch, font, string.IsNullOrEmpty(menu.Footnote) ? "ENDLESS ARCADE" : menu.Footnote, new Vector2(left.X + 32, left.Y + 84), new Color(156, 192, 212), .7f);
            if (menu.ResultCardLabels != null && menu.ResultCardLabels.Length > 0) DrawResultCard(spriteBatch, font, menu, left);
            else
            {
                DrawText(spriteBatch, font, menu.SideDetails, new Vector2(left.Center.X, left.Y + 150), SettingsMuted, .7f, TextAlignment.Center);
                DrawDefeat(spriteBatch, font, menu, new Vector2(left.Center.X, left.Y + 262), 4.2f);
                DrawText(spriteBatch, font, menu.SideTitle, new Vector2(left.Center.X, left.Y + 360), Color.White, 1.3f, TextAlignment.Center);
            }
            // The wave reached, as a short track (pips to the next boss wave every 5).
            DrawText(spriteBatch, font, At(menu.Details, 1), new Vector2(left.X + 32, left.Bottom - 110), SettingsMuted, .6f);
            DrawText(spriteBatch, font, At(menu.Entries, 1), new Vector2(left.Right - 32, left.Bottom - 114), Color.White, 1.0f, TextAlignment.Right);
            int digits = 0; foreach (char c in At(menu.Entries, 1)) if (char.IsDigit(c)) digits = digits * 10 + (c - '0');
            int reached = Math.Clamp(digits % 10 == 0 && digits > 0 ? 10 : digits % 10, 0, 10);
            for (int pip = 0; pip < 10; pip++)
            {
                var part = new Rectangle(left.X + 32 + pip * 48, left.Bottom - 70, 40, 12);
                bool boss = pip == 4 || pip == 9;
                DrawPanel(spriteBatch, part, pip < reached ? (boss ? new Color(238, 91, 81) : ArcadeFocus) : new Color(36, 40, 54), boss ? new Color(238, 91, 81) : new Color(80, 90, 110));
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
            DrawRewardChip(spriteBatch, font, new Rectangle(right.X, right.Y + 336, right.Width, 62), At(menu.Details, 5), At(menu.Entries, 5), ArcadeGold);
            if (!string.IsNullOrEmpty(menu.Banner)) DrawRewardChip(spriteBatch, font, new Rectangle(right.X, right.Y + 410, right.Width, 62), menu.BannerLabel ?? "UNLOCKED", menu.Banner, new Color(255, 204, 92));
            DrawResultButtons(spriteBatch, font, menu, 1.15f);
        }

        /// <summary>Results C: fast retry. One line of score, one dim line of stats, reward chips, and a huge NEW RUN.</summary>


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

        private void DrawArcadeShop(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            spriteBatch.Draw(_pixel, b, new Color(14, 12, 23, 246));
            DrawText(spriteBatch, font, menu.ShopEquipMode ? "MODULES" : "SHOP", new Vector2(b.X + 70, b.Y + 36), new Color(242, 222, 157), 2.1f);
            DrawText(spriteBatch, font, menu.ShopEquipMode ? "OWNED MODULES: EQUIP THEM FOR YOUR RUNS" : "BUY MODULES AND RANKS WITH CORE", new Vector2(b.X + 72, b.Y + 92), SettingsMuted, .66f);
            DrawCurrency(spriteBatch, font, new Vector2(b.Right - 70, b.Y + 50), $"{CurrencyOf(menu)} CORE", TextAlignment.Right, 1.05f);
            // Legend: the three states.
            float lx = b.Right - 70;
            foreach (var state in new[] { "LOCKED", "OWNED", "EQUIPPED" }) lx -= DrawBadge(spriteBatch, font, new Vector2(lx, b.Y + 92), state, TextAlignment.Right) + 8;
            if (menu.ShopEquipMode) DrawInventoryGrid(spriteBatch, font, menu);
            else DrawShopCatalogue(spriteBatch, font, menu);
            DrawBackButton(spriteBatch, font, UIArcadeMenuGeometry.ShopBack(b), menu.SelectedIndex == 999);
            DrawHintRow(spriteBatch, font, menu.Hints, new Vector2(b.X + 72, b.Bottom - 54), TextAlignment.Left);
        }

        /// <summary>A tile's frame by state: EQUIPPED green, OWNED cyan, LOCKED dim with a lock.</summary>
        private void DrawStateFrame(SpriteBatch spriteBatch, Rectangle rect, string badge, bool selected)
        {
            bool hot = selected || Hovered(rect);
            bool locked = badge == "LOCKED";
            Color edge = StateColor(badge);
            Color fill = hot ? ArcadeCardHot : badge == "EQUIPPED" ? new Color(20, 40, 34, 245) : locked ? new Color(17, 18, 26, 240) : ArcadeCard;
            DrawPanel(spriteBatch, rect, fill, selected ? Color.White : edge * (locked ? .5f : .85f));
            if (badge == "EQUIPPED") DrawOutline(spriteBatch, new Rectangle(rect.X + 3, rect.Y + 3, rect.Width - 6, rect.Height - 6), ArcadeGreen * .45f, 1);
            if (selected) spriteBatch.Draw(_pixel, new Rectangle(rect.X, rect.Y, 3, rect.Height), ArcadeFocus);
        }

        private Color ShopTint(UISelectionMenuComponent menu, int i) =>
            At(menu.EntryBadges, i) == "LOCKED" ? Color.Lerp(ColorAt(menu.EntryPreviewColors, i, Color.White), new Color(60, 66, 80), .6f) : ColorAt(menu.EntryPreviewColors, i, Color.White);

        /// <summary>Module inventory: a grid of tiles (4 x 2, five columns past eight modules) and a detail pane for the focused module (CONFIRM equips).</summary>
        private void DrawInventoryGrid(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            int count = menu.Entries.Length;
            for (int i = 0; i < count; i++)
            {
                var tile = UIArcadeMenuGeometry.InventoryItem(menu.Bounds, i, count);
                string badge = At(menu.EntryBadges, i);
                bool selected = menu.SelectedIndex == i;
                DrawStateFrame(spriteBatch, tile, badge, selected);
                // Eight modules: 150 px tiles. More: shorter, narrower tiles; the icon sits under the state word and
                // long names wrap onto two lines instead of being cut.
                Color nameColor = badge == "LOCKED" ? ArcadeLocked : selected ? Color.White : new Color(220, 226, 236);
                if (tile.Height >= 140)
                {
                    DrawPreviewShape(spriteBatch, new Vector2(tile.Center.X, tile.Y + 46), At2(menu.EntryPreviewShapes, i), ShopTint(menu, i), 1.6f);
                    DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(tile.Center.X, tile.Y + 86), tile.Width - 14, nameColor, .7f, TextAlignment.Center);
                    DrawRankPips(spriteBatch, font, menu, i, new Point(tile.Center.X, tile.Y + 118), 24, 8, 6, ColorAt(menu.EntryPreviewColors, i, Color.White));
                }
                else
                {
                    DrawPreviewShape(spriteBatch, new Vector2(tile.Center.X, tile.Y + 40), At2(menu.EntryPreviewShapes, i), ShopTint(menu, i), 1.0f);
                    float nameScale = TextScale(.62f);
                    var lines = UIArcadeMenuGeometry.ModuleNameLines(At(menu.Entries, i), text => font == null ? 0f : UIFonts.Measure(font, text, nameScale).X, tile.Width - 12);
                    float lineY = tile.Y + (lines.Length > 1 ? 58 : 64);
                    foreach (string line in lines)
                    {
                        DrawFittedText(spriteBatch, font, line, new Vector2(tile.Center.X, lineY), tile.Width - 12, nameColor, nameScale, TextAlignment.Center);
                        lineY += 14;
                    }
                    DrawRankPips(spriteBatch, font, menu, i, new Point(tile.Center.X, tile.Bottom - 14), 22, 7, 5, ColorAt(menu.EntryPreviewColors, i, Color.White));
                }
                if (badge == "LOCKED")
                {
                    DrawLock(spriteBatch, new Vector2(tile.X + 16, tile.Y + 18), ArcadeLocked);
                    DrawCurrency(spriteBatch, font, new Vector2(tile.Right - 10, tile.Y + 8), CostOf(menu, i).ToString(), TextAlignment.Right, .6f);
                }
                else DrawText(spriteBatch, font, badge, new Vector2(tile.Right - 10, tile.Y + 8), StateColor(badge), .5f, TextAlignment.Right);
            }
            int sel = Math.Clamp(menu.SelectedIndex == 999 ? 0 : menu.SelectedIndex, 0, Math.Max(0, count - 1));
            var pane = UIArcadeMenuGeometry.InventoryDetail(menu.Bounds);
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
            DrawFittedText(spriteBatch, font, text, new Vector2(bar.X + 10 + room / 2f, bar.Center.Y - (font?.LineSpacing ?? 16) * .9f / 2f), room, can ? Color.White : ArcadeLocked, .9f, TextAlignment.Center);
            if (can) DrawKeycapAt(spriteBatch, font, new Vector2(bar.Right - 10, bar.Center.Y - 9), UIKeyHints.ConfirmKey, 18, TextAlignment.Right);
        }

        /// <summary>Shop: what is equipped as sockets on top, then a two-column catalogue, one detail strip.</summary>
        private void DrawShopCatalogue(SpriteBatch spriteBatch, SpriteFont font, UISelectionMenuComponent menu)
        {
            var b = menu.Bounds;
            int count = menu.Entries.Length;
            DrawText(spriteBatch, font, "EQUIPPED", new Vector2(b.X + 70, b.Y + 116), SettingsMuted, .6f);
            int sockets = count, filled = 0;
            for (int i = 0; i < count; i++)
            {
                if (At(menu.EntryBadges, i) != "EQUIPPED") continue;
                var socket = UIArcadeMenuGeometry.ShopSocket(b, filled++, sockets);
                DrawPanel(spriteBatch, socket, new Color(20, 40, 34, 245), ArcadeGreen * .8f);
                bool named = socket.Width >= UIArcadeMenuGeometry.ShopSocketNamedWidth;
                DrawPreviewShape(spriteBatch, new Vector2(named ? socket.X + 24 : socket.Center.X, socket.Center.Y), At2(menu.EntryPreviewShapes, i), ColorAt(menu.EntryPreviewColors, i, Color.White), .9f);
                if (named) DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(socket.X + 44, socket.Center.Y - 7), socket.Width - 50, new Color(220, 240, 228), .54f);
            }
            for (int s = filled; s < sockets; s++)
            {
                var socket = UIArcadeMenuGeometry.ShopSocket(b, s, sockets);
                DrawPanel(spriteBatch, socket, new Color(14, 16, 24, 200), new Color(46, 52, 66));
                if (socket.Width >= UIArcadeMenuGeometry.ShopSocketNamedWidth)
                    DrawText(spriteBatch, font, "EMPTY", new Vector2(socket.Center.X, socket.Center.Y - 7), new Color(70, 78, 94), .55f, TextAlignment.Center);
            }
            DrawText(spriteBatch, font, "CATALOGUE", new Vector2(b.X + 70, b.Y + UIArcadeMenuGeometry.ShopCatalogueTop - 18), SettingsMuted, .6f);
            for (int i = 0; i < count; i++)
            {
                var row = UIArcadeMenuGeometry.ShopItem(b, i, count);
                string badge = At(menu.EntryBadges, i);
                bool selected = menu.SelectedIndex == i;
                DrawStateFrame(spriteBatch, row, badge, selected);
                bool shortRow = row.Height < 60;
                DrawPreviewShape(spriteBatch, new Vector2(row.X + 32, row.Center.Y), At2(menu.EntryPreviewShapes, i), ShopTint(menu, i), shortRow ? 1f : 1.2f);
                // Name and state on the left, rank pips then price on the right (the name shrinks to the room it has).
                DrawFittedText(spriteBatch, font, At(menu.Entries, i), new Vector2(row.X + 62, row.Y + (shortRow ? 7 : 12)), row.Width - 62 - 156, badge == "LOCKED" ? ArcadeLocked : selected ? Color.White : new Color(220, 226, 236), .84f);
                DrawText(spriteBatch, font, badge, new Vector2(row.X + 62, row.Y + (shortRow ? 30 : 40)), StateColor(badge), .52f);
                DrawRankPips(spriteBatch, font, menu, i, new Point(row.Right - 112, row.Center.Y), 16, 8, 4, ColorAt(menu.EntryPreviewColors, i, Color.White));
                if (RankOf(menu, i) >= MaxRankOf(menu, i)) DrawBadge(spriteBatch, font, new Vector2(row.Right - 14, row.Center.Y - 8), "MAX", TextAlignment.Right);
                else DrawCurrency(spriteBatch, font, new Vector2(row.Right - 14, row.Center.Y - 9), CostOf(menu, i).ToString(), TextAlignment.Right, .74f);
            }
            int sel = Math.Clamp(menu.SelectedIndex == 999 ? 0 : menu.SelectedIndex, 0, Math.Max(0, count - 1));
            var strip = UIArcadeMenuGeometry.ShopDetail(b);
            DrawPanel(spriteBatch, strip, new Color(19, 22, 33, 248), new Color(79, 91, 112));
            DrawWrappedTextLeft(spriteBatch, font, At(menu.Details, sel), new Rectangle(strip.X + 18, strip.Y + 12, strip.Width - 330, 54), new Color(196, 204, 220), .7f);
            DrawShopActionBar(spriteBatch, font, menu, sel, new Rectangle(strip.Right - 300, strip.Y + 13, 286, 48));
        }

    }
}
