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
        /// <summary>The hub room wall by standing: grey cell bricks (CELL BLOCK), warm barracks bricks (WORK CREW),
        /// wood panelling (TRUSTEE). Only the wall: the standing itself is named on the top bar's tag, so no
        /// unlabelled furniture boxes (the old rug / window / bunk placeholders read as glitches and were removed).</summary>
        private void HubBackdrop(int standing)
        {
            if (standing >= 2)
            {
                _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(46, 34, 28));
                for (int y = 0; y < 720; y += 24)
                {
                    int shade = (y / 24 % 3) * 4;
                    _ui.Rect(new Rectangle(0, y + 1, 1280, 22), new Color(70 + shade, 50 + shade, 38 + shade));
                }
                return;
            }
            _ui.Rect(new Rectangle(0, 0, 1280, 720), standing == 1 ? new Color(34, 32, 30) : new Color(30, 30, 36));
            for (int y = 0; y < 720; y += 20)
            {
                int offset = (y / 20 % 2) * 30;
                for (int x = -offset; x < 1280; x += 60)
                {
                    int shade = (Math.Abs(x * 7 + y * 13) / 60 % 3) * 3;
                    var brick = standing == 1 ? new Color(52 + shade, 46 + shade, 40 + shade) : new Color(40 + shade, 41 + shade, 48 + shade);
                    _ui.Rect(new Rectangle(x + 2, y + 2, 56, 16), brick);
                }
            }
        }

        private static string RewardSummary(DigMilestone m)
        {
            var parts = new List<string>();
            foreach (var r in m.Rewards) parts.Add(r.Text);
            return string.Join(", ", parts);
        }

        /// <summary>TUNNELLER and START AT, side by side above START SHIFT.</summary>
        private void HubTunnelRows(DigScreenComponent screen, DigMetaState meta, DigFrontStyle style)
        {
            var tunnel = DigMenus.Row(DigScreen.Hub, DigMenus.HubTunnelIndex, style);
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

            var startAt = DigMenus.Row(DigScreen.Hub, DigMenus.HubStartAtIndex, style);
            bool any = meta.Shortcuts > 0;
            bool selStart = screen.MenuIndex == DigMenus.HubStartAtIndex;
            _ui.Plate(startAt, 1f, selStart ? new Color(70, 54, 38) : any ? (Color?)null : new Color(30, 30, 34), rivets: false);
            if (selStart) _ui.Frame(startAt, DigUiPalette.Orange, 2);
            var biome = DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)];
            string start = $"START: {biome.Name}";
            _ui.Text(start, new Vector2(startAt.X + 12, startAt.Y + 7), any ? biome.Accent : DigUiPalette.Dim, DigUiPainter.FitScale(start, startAt.Width - 24, 2));
            if (any)
            {
                var change = DigPrompts.ChooseSideways(DigPrompts.Pad, "CHANGE");
                _ui.Prompts(new[] { change }, new Vector2(startAt.X + 12 + DigUiPainter.PromptWidth(change, 1) / 2f, startAt.Y + 30), DigUiPalette.Dim, 1);
            }
            else _ui.Text("NO SHORTCUTS YET", new Vector2(startAt.X + 12, startAt.Y + 27), DigUiPalette.Dim, 1);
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
            var well = new Rectangle(panel.X + 24, panel.Y + _ui.HeaderHeight(3) + 14, panel.Width - 48, height);
            _ui.Inset(well, fade);
            _ui.Text(card.Title, new Vector2(well.X + 24, well.Y + 14), DigUiPalette.Hazard * fade, DigUiPainter.FitScale(card.Title, well.Width - 48, 3));
            int y = well.Y + 56;
            for (int i = 0; i < lines.Count && i < 4; i++, y += 26) _ui.Text(lines[i], new Vector2(well.X + 24, y), DigUiPalette.Ink * fade, 2);
            y += 8;
            foreach (var reward in card.Rewards)
            {
                string text = reward.StartsWith("+") ? reward : "+ " + reward; // reward texts may carry their own sign
                _ui.Text(text, new Vector2(well.X + 24, y), DigUiPalette.Mint * fade, DigUiPainter.FitScale(text, well.Width - 48, 2));
                y += 26;
            }
            string more = meta.PendingCards.Count > 1 ? $"CONTINUE  ({meta.PendingCards.Count - 1} MORE)" : "CONTINUE";
            var button = DigMenus.CardButton;
            _ui.MenuRow(button, more, true, fade);
            _ui.Prompts(DigPrompts.Continue(DigPrompts.Pad), new Vector2(640, panel.Bottom + 24), DigUiPalette.Ink, 2, fade);
        }

        /// <summary>The tunneller: the current project (gold and iron bars), PAY IRON, DIVERT GOLD, BACK.</summary>
        private void TunnellerPanel(DigScreenComponent screen, DigMetaState meta)
        {
            _ui.Rect(new Rectangle(0, 0, 1280, 720), new Color(0, 0, 0, 160));
            var panel = DigMenus.TunnelPanel;
            _ui.HeaderPlate(panel, "THE TUNNELLER", 1f, 3);
            var well = new Rectangle(panel.X + 24, panel.Y + _ui.HeaderHeight(3) + 12, panel.Width - 48, 270);
            _ui.Inset(well);
            int y = well.Y + 14;
            var project = DigShortcuts.Project(meta);
            string say = project != null
                ? $"A TUNNEL TO {project.Name} COSTS {project.Gold} GOLD AND {project.Iron} IRON. PAY ANY AMOUNT EACH SHIFT. WHEN IT IS PAID, YOUR SHIFTS CAN START THERE."
                : meta.Shortcuts >= DigShortcuts.All.Count ? "EVERY SHORTCUT IS DUG. PICK WHERE SHIFTS START WITH START AT."
                : "NO NEW TUNNEL YET. THE NEXT ROUTE OPENS AT A LATER DEBT MILESTONE.";
            var lines = DigPixelFont.Wrap(say, well.Width - 48, 2);
            foreach (var line in lines) { _ui.Text(line, new Vector2(well.X + 24, y), DigUiPalette.Ink, 2); y += 24; }
            y += 6;
            if (project != null)
            {
                Bar("GOLD", meta.TunnelGold, project.Gold, DigUiPalette.Gold);
                Bar("IRON", meta.TunnelIron, project.Iron, DigUiPalette.Iron);
            }
            string owned = meta.Shortcuts == 0 ? "SHORTCUTS: NONE" : $"SHORTCUTS: {meta.Shortcuts} (START AT {DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name})";
            _ui.Text(owned, new Vector2(well.X + 24, well.Bottom - 30), DigUiPalette.Dim, DigUiPainter.FitScale(owned, well.Width - 48, 2));

            string[] rows =
            {
                project == null ? "PAY IRON: -" : DigShortcuts.IronOwed(meta) <= 0 ? "IRON PAID IN FULL" : $"PAY IRON: {Math.Min(meta.Iron, DigShortcuts.IronOwed(meta))} OF {DigShortcuts.IronOwed(meta)} OWED",
                $"DIVERT GOLD: {meta.TunnelDivert}%",
                "BACK",
            };
            for (int i = 0; i < rows.Length; i++) _ui.MenuRow(DigMenus.TunnelRow(i), rows[i], screen.TunnelIndex == i);
            _ui.TextCentered("AT CLOCK-OUT, DIVERTED GOLD PAYS THE TUNNEL INSTEAD OF THE DEBT", new Vector2(640, panel.Bottom - 12), DigUiPalette.Dim, 1);
            _ui.Prompts(DigPrompts.Menu(DigPrompts.Pad, "CONFIRM", "CLOSE"), new Vector2(640, panel.Bottom + 24), DigUiPalette.Ink, 2);

            void Bar(string label, int have, int need, Color color)
            {
                _ui.Text(label, new Vector2(well.X + 24, y + 2), DigUiPalette.Ink, 2);
                var r = new Rectangle(well.X + 100, y, well.Width - 250, 18);
                _ui.Rect(r, DigUiPalette.Edge);
                _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), DigUiPalette.SteelDark);
                _ui.Rect(new Rectangle(r.X + 2, r.Y + 2, (int)((r.Width - 4) * MathHelper.Clamp(have / (float)Math.Max(1, need), 0f, 1f)), r.Height - 4), color);
                _ui.TextRight($"{have}/{need}", new Vector2(well.Right - 24, y + 2), DigUiPalette.Ink, 2);
                y += 28;
            }
        }
    }
}
