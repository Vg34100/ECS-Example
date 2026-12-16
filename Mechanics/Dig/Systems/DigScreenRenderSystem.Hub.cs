using System;
using ECS_Base.Mechanics.Dig.Components;
using ECS_Base.Mechanics.Dig.Data;
using ECS_Base.Mechanics.Dig.Presentation.Ui;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Systems
{
    /// <summary>
    /// The start-shift hub (2026-12-15 pick): the terminal look in its calm palette, the shaft view on the left
    /// (biomes, start level, shortcuts owned, deepest reached), the workshop as the one shop panel (<see cref="DigShop"/>)
    /// and TUNNELLER / START AT / START SHIFT / TITLE under it. Kept short: the debt line on top, nothing else. The
    /// detail pane explains whatever is focused. Warden cards and the tunneller draw over it.
    /// </summary>
    public partial class DigScreenRenderSystem
    {
        /// <summary>Where hub notices (bought, not enough...) show: under the bottom row.</summary>
        private const float HubNoticeY = 626f;

        private DigShopPanel _shopPanel;

        private void DrawHub(DigScreenComponent screen, DigMetaState meta)
        {
            _shopPanel ??= new DigShopPanel(_ui);
            _ui.Rect(new Rectangle(0, 0, 1280, 720), DigTerminal.Back);
            int items = DigUpgrades.All.Count;
            bool onItem = screen.MenuIndex < items;

            // Top: the shift number and standing (left), the debt (right).
            int standing = DigMilestones.Standing(meta);
            _ui.Text($"SHIFT {meta.Runs + 1}", new Vector2(40, 26), DigTerminal.Bright, 3, false);
            _ui.Text(DigMilestones.StandingName(standing), new Vector2(40, 56), DigTerminal.Dim, 1, false);
            _ui.Text("DEBT PAID", new Vector2(300, 26), DigTerminal.Dim, 1, false);
            _ui.Text($"{meta.DebtPaid} / {meta.DebtTotal}", new Vector2(300, 40), DigUiPalette.Gold, 2, false);
            string next = NextMilestoneLine(meta);
            _ui.TextRight(next, new Vector2(1240, 44), DigTerminal.Dim, DigUiPainter.FitScale(next, 600, 1), false);
            var rule = new Rectangle(300, 64, 940, 2);
            DigTerminal.Rule(_ui, rule, DebtShare(meta), DigTerminal.Text);
            MilestoneTicks(new Rectangle(rule.X - 2, rule.Y - 2, rule.Width + 4, 4), meta, DigTerminal.Text, DigTerminal.Line);

            ShaftView(DigFrontScreens.HubShaft, MarksFor(meta));

            var view = new DigShopView
            {
                Title = "WORKSHOP",
                Offers = DigShop.HubOffers(meta),
                Selected = onItem ? screen.MenuIndex : -1,
                Wallet = DigShop.HubWallet(meta),
                Hint = HubHint(screen.MenuIndex, meta),
            };
            _shopPanel.Draw(DigMenus.HubShopPanel, view, DigPrompts.Pad);

            BottomRow(screen, meta);
            if (meta.PendingCards != null && meta.PendingCards.Count > 0) WardenCard(screen, meta);
            else if (screen.Tunneller) TunnellerPanel(screen, meta);
            else PromptBar(DigPrompts.Hub(DigPrompts.Pad, onItem, screen.MenuIndex == DigMenus.HubStartAtIndex), new Vector2(770, 696));
        }

        /// <summary>TUNNELLER, START AT, START SHIFT, TITLE under the workshop.</summary>
        private void BottomRow(DigScreenComponent screen, DigMetaState meta)
        {
            bool open = DigShortcuts.Open(meta);
            Tile(DigMenus.HubTunnelIndex, "TUNNELLER", open ? "SHORTCUT TUNNELS" : "LOCKED", open);
            bool any = meta.Shortcuts > 0;
            Tile(DigMenus.HubStartAtIndex, "START AT", DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name, any);
            DigTerminal.Button(_ui, DigMenus.HubRow(DigMenus.HubStartIndex, screen.MenuIndex), "START SHIFT", screen.MenuIndex == DigMenus.HubStartIndex);
            DigTerminal.Row(_ui, DigMenus.HubRow(DigMenus.HubTitleIndex, screen.MenuIndex), "TITLE", screen.MenuIndex == DigMenus.HubTitleIndex, true, 1f, 2);

            void Tile(int index, string title, string sub, bool enabled)
            {
                var r = DigMenus.HubRow(index, screen.MenuIndex);
                bool focused = screen.MenuIndex == index;
                _ui.Rect(r, (focused ? DigTerminal.Raised : DigTerminal.Panel));
                _ui.Frame(r, focused ? DigTerminal.Focus : DigTerminal.Line, focused ? 2 : 1);
                _ui.Text(title, new Vector2(r.X + 14, r.Y + 10), focused ? DigTerminal.Bright : enabled ? DigTerminal.Text : DigTerminal.Dim, 2, false);
                _ui.Text(sub, new Vector2(r.X + 14, r.Y + 34), enabled ? DigTerminal.Text : DigTerminal.Dim, DigUiPainter.FitScale(sub, r.Width - 28, 1), false);
            }
        }

        /// <summary>The detail pane's text while the focus is on the row under the workshop.</summary>
        private static string HubHint(int index, DigMetaState meta)
        {
            if (index == DigMenus.HubTunnelIndex)
            {
                if (!DigShortcuts.Open(meta)) return "THE TUNNELLER DIGS SHORTCUTS SO SHIFTS CAN START DEEPER. OPENS WITH THE WORK CREW.";
                return DigShortcuts.Project(meta) is DigShortcut p
                    ? $"TUNNEL TO {p.Name}: {meta.TunnelGold}/{p.Gold} GOLD, {meta.TunnelIron}/{p.Iron} IRON PAID."
                    : meta.Shortcuts >= DigShortcuts.All.Count ? "EVERY SHORTCUT IS DUG." : "NO NEW TUNNEL YET. THE NEXT ROUTE OPENS AT A LATER DEBT MILESTONE.";
            }
            if (index == DigMenus.HubStartAtIndex)
                return meta.Shortcuts > 0
                    ? $"SHIFTS START IN {DigShiftRules.Biomes[DigShortcuts.StartBiome(meta)].Name}. CHANGE IT HERE."
                    : "SHIFTS START IN TOPSOIL. PAY THE TUNNELLER FOR A SHORTCUT TO START DEEPER.";
            if (index == DigMenus.HubTitleIndex) return "BACK TO THE TITLE SCREEN.";
            int first = DigShortcuts.StartLevel(meta);
            string levels = first == 0 ? $"{DigShiftRules.LevelCount} LEVELS" : $"LEVELS {first + 1}-{DigShiftRules.LevelCount}";
            return $"NEXT SHIFT: {levels}. CLOCK OUT AT ANY LIFT TO BANK WHAT YOU CARRY, OR GO DEEPER FOR A BONUS. A STATION EVERY {DigShiftRules.StationEvery} LEVELS.";
        }
    }
}
