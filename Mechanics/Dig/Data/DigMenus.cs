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

        public static Rectangle Row(DigScreen screen, int index) => Row(screen, index, DigFrontStyles.Default);

        /// <summary>A row's rectangle in the given front-screen look (title, hub and summary differ per look).</summary>
        public static Rectangle Row(DigScreen screen, int index, DigFrontStyle style)
        {
            switch (screen)
            {
                case DigScreen.Title:
                    return style switch
                    {
                        DigFrontStyle.B => new Rectangle(150, 314 + index * 50, 420, 42),
                        DigFrontStyle.C => new Rectangle(80, 352 + index * 56, 440, 46),
                        _ => new Rectangle(64, 330 + index * 54, 380, 44),
                    };
                case DigScreen.Summary:
                    return style switch
                    {
                        DigFrontStyle.B => new Rectangle(150, 566 + index * 46, 420, 40),
                        DigFrontStyle.C => new Rectangle(80, 574 + index * 56, 440, 46),
                        _ => new Rectangle(440, 592 + index * 52, 400, 44),
                    };
                case DigScreen.Win: return new Rectangle(450, 470 + index * 50, 380, 42);
                case DigScreen.Hub: return HubRow(index, style);
                default: return Rectangle.Empty;
            }
        }

        /// <summary>Hub shop: the upgrade items (fitted into the look's shop area, see <see cref="HubItem"/>), then the
        /// tunneller, START AT, START SHIFT and TITLE rows.</summary>
        private static Rectangle HubRow(int index, DigFrontStyle style)
        {
            if (index < HubTunnelIndex) return HubItem(index, DigUpgrades.All.Count, style);
            switch (style)
            {
                case DigFrontStyle.B:
                    if (index == HubTunnelIndex) return new Rectangle(112, 470, 265, 34);
                    if (index == HubStartAtIndex) return new Rectangle(387, 470, 265, 34);
                    if (index == HubStartIndex) return new Rectangle(112, 516, 540, 46);
                    return new Rectangle(112, 572, 540, 30);
                case DigFrontStyle.C:
                    if (index == HubTunnelIndex) return new Rectangle(330, 434, 229, 60);
                    if (index == HubStartAtIndex) return new Rectangle(567, 434, 229, 60);
                    if (index == HubStartIndex) return new Rectangle(330, 506, 466, 84);
                    return new Rectangle(330, 602, 466, 34);
                default:
                    if (index == HubTunnelIndex) return new Rectangle(24, 476, 302, 54);
                    if (index == HubStartAtIndex) return new Rectangle(334, 476, 302, 54);
                    if (index == HubStartIndex) return new Rectangle(652, 476, 604, 74);
                    return new Rectangle(652, 646, 604, 34);
            }
        }

        /// <summary>The part of the hub each look gives to the shop items (above the tunneller / START AT rows, left
        /// of the detail panel). Every item is fitted inside it, whatever the count.</summary>
        public static Rectangle HubShopArea(DigFrontStyle style) => style switch
        {
            DigFrontStyle.B => new Rectangle(112, 150, 540, 312),
            DigFrontStyle.C => new Rectangle(330, 112, 466, 314),
            _ => new Rectangle(24, 96, 612, 372),
        };

        /// <summary>Gap between shop items (px).</summary>
        public const int HubItemGap = 8;

        /// <summary>Card height below which a card look (A, C) adds a column instead of shrinking further.</summary>
        public const int HubCardMinHeightA = 84, HubCardMinHeightC = 64;

        /// <summary>B: list row pitch below which the list splits into two columns.</summary>
        public const int HubListMinPitch = 20;

        /// <summary>
        /// Item <paramref name="index"/> of <paramref name="count"/> shop items, fitted into <see cref="HubShopArea"/>:
        /// A and C are a grid of cards that starts at 3 columns and adds a column whenever the rows would get shorter
        /// than the look's minimum card (9 = 3x3, 10-12 = 3x4, 13-16 = 4x4 ...); B is a list whose rows get tighter
        /// (34 px pitch for 9, down to 20) and then splits into two columns. Never overlaps, never leaves the area,
        /// so the economy can add items without touching the layout.
        /// </summary>
        public static Rectangle HubItem(int index, int count, DigFrontStyle style)
        {
            count = Math.Max(1, count);
            var area = HubShopArea(style);
            int cols, rows;
            if (style == DigFrontStyle.B)
            {
                cols = 1;
                while (cols < 4 && area.Height / (int)Math.Ceiling(count / (double)cols) < HubListMinPitch) cols++;
                rows = (int)Math.Ceiling(count / (double)cols);
                int pitch = Math.Min(34, area.Height / rows);
                int colW = (area.Width - HubItemGap * 2 * (cols - 1)) / cols;
                int col = index / rows, row = index % rows; // columns read top to bottom
                return new Rectangle(area.X + col * (colW + HubItemGap * 2), area.Y + row * pitch, colW, pitch - 4);
            }
            int minH = style == DigFrontStyle.C ? HubCardMinHeightC : HubCardMinHeightA;
            cols = 3;
            while (true)
            {
                rows = (int)Math.Ceiling(count / (double)cols);
                int h = (area.Height - HubItemGap * (rows - 1)) / rows;
                if (h >= minH || cols >= 8) break;
                cols++;
            }
            int cardW = (area.Width - HubItemGap * (cols - 1)) / cols;
            int cardH = Math.Min(style == DigFrontStyle.C ? 96 : 116, (area.Height - HubItemGap * (rows - 1)) / rows);
            return new Rectangle(area.X + index % cols * (cardW + HubItemGap), area.Y + index / cols * (cardH + HubItemGap), cardW, cardH);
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
