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
                default: return new[] { meta != null && meta.SentenceServed ? "CONTINUE  (SENTENCE SERVED)" : "BACK TO THE CELL BLOCK" };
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

        public static int Count(DigScreen screen, DigRunComponent run, DigMetaState meta) => screen switch
        {
            DigScreen.Title => Title.Length,
            DigScreen.Hub => HubCount,
            DigScreen.Summary => Summary(run, meta).Length,
            DigScreen.Win => Win.Length,
            _ => 0,
        };

        public static Rectangle Row(DigScreen screen, int index)
        {
            switch (screen)
            {
                case DigScreen.Title: return new Rectangle(450, 392 + index * 50, 380, 42);
                case DigScreen.Summary: return new Rectangle(440, 560 + index * 50, 400, 42);
                case DigScreen.Win: return new Rectangle(450, 470 + index * 50, 380, 42);
                case DigScreen.Hub:
                    if (index < HubTunnelIndex) return new Rectangle(300, 108 + index * 42, 560, 38);
                    if (index == HubTunnelIndex) return new Rectangle(300, 490, 275, 42);
                    if (index == HubStartAtIndex) return new Rectangle(585, 490, 275, 42);
                    if (index == HubStartIndex) return new Rectangle(300, 542, 560, 54);
                    return new Rectangle(300, 604, 560, 30);
                default: return Rectangle.Empty;
            }
        }

        public static Rectangle PauseRow(int index) => new Rectangle(450, 320 + index * 50, 380, 42);

        public static Rectangle PerkCard(int index) => new Rectangle(220 + index * 290, 250, 260, 190);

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
