using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Dig.Components;
using Microsoft.Xna.Framework;

namespace ECS_Base.Mechanics.Dig.Data
{
    /// <summary>
    /// Menu rows and their on-screen rectangles (1280x720 frame), shared by the flow (input, hit tests) and the
    /// screen renderer, so what is drawn is what is clicked.
    /// </summary>
    public static class DigMenus
    {
        public static readonly string[] Title = { "PLAY", "DIVE  (variant)", "CONTRACT  (variant)", "QUIT" };
        public static readonly string[] Pause = { "RESUME", "ABANDON RUN", "QUIT TO TITLE" };
        public static readonly string[] Win = { "NEXT SENTENCE", "BACK TO TITLE" };

        public static string[] Summary(DigRunComponent run, DigMetaState meta)
        {
            switch (run.Mode)
            {
                case DigMode.Dive: return new[] { "DIVE AGAIN", "TITLE" };
                case DigMode.Contract: return run.Outcome == DigRunOutcome.Extracted ? new[] { "NEXT CONTRACT", "TITLE" } : new[] { "RETRY CONTRACT 1", "TITLE" };
                default:
                    if (meta != null && meta.SentenceServed) return new[] { "CONTINUE  (SENTENCE SERVED)" };
                    // Nothing to buy or choose in the hub yet: go straight to the next shift (DigHubAgenda).
                    return DigHubAgenda.HasSomethingToDo(meta) ? new[] { "BACK TO THE CELL BLOCK" } : new[] { "NEXT SHIFT", "TITLE" };
            }
        }

        /// <summary>Hub rows: every upgrade, then TUNNELLER and START AT (side by side), START SHIFT, TITLE.</summary>
        public static int HubCount => DigUpgrades.All.Count + 4;
        public static int HubTunnelIndex => DigUpgrades.All.Count;
        public static int HubStartAtIndex => DigUpgrades.All.Count + 1;
        public static int HubStartIndex => DigUpgrades.All.Count + 2;
        public static int HubTitleIndex => DigUpgrades.All.Count + 3;

        /// <summary>The tunneller overlay's rows: PAY IRON, DIVERT GOLD, BACK.</summary>
        public const int TunnelPayIron = 0, TunnelDivert = 1, TunnelBack = 2, TunnelRows = 3;
        public static readonly Rectangle TunnelPanel = new Rectangle(340, 104, 600, 520);
        public static Rectangle TunnelRow(int index) => new Rectangle(440, 452 + index * 52, 400, 44);

        /// <summary>The warden card (hub overlay while cards are pending) and its CONTINUE button.</summary>
        public static readonly Rectangle CardPanel = new Rectangle(300, 150, 680, 400);
        public static readonly Rectangle CardButton = new Rectangle(490, 482, 300, 44);

        /// <summary>The first-shift intake card (title overlay) and its START SHIFT button.</summary>
        public static readonly Rectangle IntroPanel = new Rectangle(290, 150, 700, 420);
        public static readonly Rectangle IntroButton = new Rectangle(490, 486, 300, 48);

        public static int Count(DigScreen screen, DigRunComponent run, DigMetaState meta) => screen switch
        {
            DigScreen.Title => Title.Length,
            DigScreen.Hub => HubCount,
            DigScreen.Summary => Summary(run, meta).Length,
            DigScreen.Win => Win.Length,
            _ => 0,
        };

        /// <summary>A row's rectangle (hub shop rows assume no scroll; the flow passes the selection, see <see cref="HubRow"/>).</summary>
        public static Rectangle Row(DigScreen screen, int index)
        {
            switch (screen)
            {
                case DigScreen.Title: return new Rectangle(80, 352 + index * 56, 440, 46);
                case DigScreen.Summary: return new Rectangle(440, 592 + index * 52, 400, 44);
                case DigScreen.Win: return new Rectangle(450, 470 + index * 50, 380, 42);
                case DigScreen.Hub: return HubRow(index, 0);
                default: return Rectangle.Empty;
            }
        }

        /// <summary>The hub's workshop: the one shop panel (<see cref="DigShop"/>), right of the shaft view.</summary>
        public static readonly Rectangle HubShopPanel = new Rectangle(300, 96, 940, 424);

        /// <summary>Hub row <paramref name="index"/>: upgrades are the shop panel's list rows (scrolled for
        /// <paramref name="selected"/>); then TUNNELLER, START AT, START SHIFT and TITLE side by side under the panel.</summary>
        public static Rectangle HubRow(int index, int selected)
        {
            int items = DigUpgrades.All.Count;
            if (index < items) return DigShop.Row(HubShopPanel, index, items, selected < items ? selected : -1);
            const int y = 536, h = 56;
            if (index == HubTunnelIndex) return new Rectangle(300, y, 228, h);
            if (index == HubStartAtIndex) return new Rectangle(540, y, 228, h);
            if (index == HubStartIndex) return new Rectangle(780, y, 300, h);
            if (index == HubTitleIndex) return new Rectangle(1092, y, 148, h);
            return Rectangle.Empty;
        }

        /// <summary>
        /// Hub navigation (pad and keys): up/down walk the shop list; down from its last row (or from anywhere in the
        /// list with the bottom row's own key) drops to START SHIFT; in the bottom row left/right step along it and up
        /// goes back to the list (the last item looked at). Returns the new index.
        /// </summary>
        public static int HubMove(int index, int dx, int dy, int lastItem)
        {
            int items = DigUpgrades.All.Count;
            if (index < items)
            {
                if (dy < 0) return Math.Max(0, index - 1);
                if (dy > 0) return index + 1 < items ? index + 1 : HubStartIndex;
                return index;
            }
            if (dy < 0) return items == 0 ? index : Math.Clamp(lastItem, 0, items - 1);
            if (dx != 0) return Math.Clamp(index + dx, HubTunnelIndex, HubTitleIndex);
            return index;
        }

        public static Rectangle PauseRow(int index) => new Rectangle(450, 320 + index * 50, 380, 42);

        public static Rectangle PerkCard(int index) => new Rectangle(220 + index * 290, 250, 260, 190);

        /// <summary>Spatial menu navigation: the rect nearest to <paramref name="current"/> in direction
        /// (<paramref name="dx"/>, <paramref name="dy"/>), or <paramref name="current"/> when there is none.</summary>
        public static int Spatial(IReadOnlyList<Rectangle> rects, int current, int dx, int dy)
        {
            if (rects == null || current < 0 || current >= rects.Count || (dx == 0 && dy == 0)) return current;
            var from = rects[current].Center.ToVector2();
            int best = current;
            float bestScore = float.MaxValue;
            for (int i = 0; i < rects.Count; i++)
            {
                if (i == current) continue;
                var d = rects[i].Center.ToVector2() - from;
                float along = d.X * dx + d.Y * dy;
                if (along <= 4f) continue;
                float across = System.Math.Abs(d.X * dy) + System.Math.Abs(d.Y * dx);
                float score = along + across * 2.5f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        public static int HitTest(IEnumerable<Rectangle> rows, Point pointer)
        {
            int i = 0;
            foreach (var r in rows)
            {
                if (r.Contains(pointer)) return i;
                i++;
            }
            return -1;
        }
    }
}
