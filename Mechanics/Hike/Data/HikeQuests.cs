using System;
using System.Collections.Generic;

namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeQuestState : byte { Hidden, Active, Done }

    /// <summary>
    /// One quest for the journal: who gives it (NPC id, for the portrait), where its pin goes (a
    /// <see cref="HikeWorldMap.Spots"/> name, or "marker:&lt;char&gt;" for the first marker with that char), its state and the
    /// current step in one plain line. <see cref="PinNow"/> moves the pin as the quest goes on (null = <see cref="Spot"/>).
    /// </summary>
    public sealed class HikeQuest
    {
        public string Id, Title;
        public int Giver;
        public string Spot;
        public Func<HikeProgress, string> PinNow;
        public Func<HikeProgress, HikeQuestState> State;
        public Func<HikeProgress, string> Step;
        /// <summary>The main quest (listed first among the active ones).</summary>
        public bool Main;

        public string PinFor(HikeProgress p) => PinNow?.Invoke(p) ?? Spot;
    }

    /// <summary>
    /// Every quest as data (round 4 journal). A quest is Hidden until you met its giver or found its item; the lead
    /// appends new ones here. Rewards follow the round-4 plan: Bram gives the claws for Nettle's lunch, Tansy the stone
    /// boots for Wren's letter.
    /// </summary>
    public static class HikeQuests
    {
        private static bool Met(HikeProgress p, int npc) => p.Has(HikeFlags.Met(npc));

        private static HikeQuestState Is(bool visible, bool done) => done ? HikeQuestState.Done : visible ? HikeQuestState.Active : HikeQuestState.Hidden;

        /// <summary>A "find N for an NPC" quest (counts collected markers of one char).</summary>
        private static HikeQuest Count(string id, string title, int npc, string spot, char marker, int needed, string doneFlag, string noun, string where)
        {
            return new HikeQuest
            {
                Id = id, Title = title, Giver = npc, Spot = spot,
                State = p => Is(Met(p, npc), p.Has(doneFlag)),
                Step = p =>
                {
                    int found = HikeContent.Found(p, marker);
                    if (p.Has(doneFlag)) return $"Done. {found} {noun} found.";
                    return found >= needed ? $"{found} of {needed}. Go back and tell {HikeContent.Npc(npc).Name}." : $"{found} of {needed} {noun}. {where}";
                },
            };
        }

        public static readonly List<HikeQuest> All = new List<HikeQuest>
        {
            new HikeQuest
            {
                Id = "summit", Title = "THE SUMMIT", Giver = 1, Spot = "summit", Main = true,
                State = p => Is(true, p.Has(HikeFlags.Summit)),
                Step = p =>
                {
                    if (p.Has(HikeFlags.Summit)) return "You reached the top of Highpine.";
                    if (!p.HasGear(HikeGear.Climb)) return "Find a way to climb walls. Bram in the mine has spare claws.";
                    if (!p.HasGear(HikeGear.Glide)) return "Juniper the tailor on the forest shelf can sew a cape.";
                    if (!p.HasGear(HikeGear.Pound)) return "Tansy at the old watch has stone boots for whoever brings Wren's letter.";
                    if (!p.HasGear(HikeGear.Swim)) return "Ferris on the east dock has dive goggles.";
                    if (!p.HasGear(HikeGear.Dash)) return "A gust charm lies at the bottom of the deep spring.";
                    if (p.Segments < HikeTuning.SummitSegments) return $"The last climb needs {HikeTuning.SummitSegments} stamina segments. You have {p.Segments}.";
                    return "Climb to the summit. The way up starts in the ice cave.";
                },
            },
            new HikeQuest
            {
                Id = "lunch", Title = "NETTLE'S LUNCH", Giver = 3, Spot = "nettle",
                PinNow = p => p.Has(HikeFlags.LunchCarried) && !p.Has(HikeFlags.LunchDelivered) ? "bram" : "nettle",
                State = p => Is(Met(p, 3) || p.Has(HikeFlags.LunchCarried), p.Has(HikeFlags.LunchDelivered)),
                Step = p => p.Has(HikeFlags.LunchDelivered) ? "Bram got his lunch and gave you his climbing claws."
                    : p.Has(HikeFlags.LunchCarried) ? "Take the lunch to Bram in the mine, at the east end of the village."
                    : "Nettle has a lunch for Bram.",
            },
            new HikeQuest
            {
                Id = "letter", Title = "WREN'S LETTER", Giver = 9, Spot = "wren",
                PinNow = p => p.Has(HikeFlags.LetterCarried) && !p.Has(HikeFlags.LetterDelivered) ? "tansy" : "wren",
                State = p => Is(Met(p, 9) || p.Has(HikeFlags.LetterCarried), p.Has(HikeFlags.LetterDelivered)),
                Step = p => p.Has(HikeFlags.LetterDelivered) ? "Tansy read Wren's letter and gave you her stone boots."
                    : p.Has(HikeFlags.LetterCarried) ? "Carry the letter up to Tansy at the top of the old watch."
                    : "Wren has a letter that needs carrying uphill.",
            },
            new HikeQuest
            {
                Id = "spool", Title = "JUNIPER'S SPOOL", Giver = 5, Spot = "juniper",
                PinNow = p => p.Has(HikeFlags.SpoolAsked) && !p.Has(HikeFlags.SpoolCarried) && !p.Has(HikeFlags.SpoolDelivered) ? "marker:G" : "juniper",
                State = p => Is(Met(p, 5) || p.Has(HikeFlags.SpoolCarried), p.Has(HikeFlags.SpoolDelivered)),
                Step = p => p.Has(HikeFlags.SpoolDelivered) ? "Juniper sewed you a leaf cape."
                    : p.Has(HikeFlags.SpoolCarried) ? "Bring the spool back to Juniper on the forest shelf."
                    : p.Has(HikeFlags.SpoolAsked) ? "The spool rolled into the hollow under the forest."
                    : "Juniper the tailor needs a hand.",
            },
            new HikeQuest
            {
                Id = "fish", Title = "FERRIS'S FISH", Giver = 4, Spot = "ferris",
                State = p => Is(Met(p, 4), p.Has(HikeFlags.FishingDone)),
                Step = p => p.Has(HikeFlags.FishingDone) ? $"Ferris gave you his dive goggles. He buys every fish now. {p.FishCaught} caught."
                    : p.FishCaught >= HikeTuning.FishNeeded ? "Show Ferris your catch."
                    : $"Catch fish for Ferris: {p.FishCaught} of {HikeTuning.FishNeeded}. Any fishing spot works.",
            },
            new HikeQuest
            {
                Id = "charm", Title = "THE GUST CHARM", Giver = 1, Spot = "marker:Q",
                State = p => Is(Met(p, 1) && p.HasGear(HikeGear.Swim), p.HasGear(HikeGear.Dash)),
                Step = p => p.HasGear(HikeGear.Dash) ? "You found the gust charm. Press {Dash} to dash."
                    : "Odo says it fell in the high terrace lake. Follow the water down into the deep spring.",
            },
            new HikeQuest
            {
                Id = "kite", Title = "PEBBLE'S KITE", Giver = 8, Spot = "pebble",
                PinNow = p => p.Has(HikeFlags.KiteAsked) && !p.Has(HikeFlags.KiteCarried) && !p.Has(HikeFlags.KiteDelivered) ? "marker:K" : "pebble",
                State = p => Is(Met(p, 8) || p.Has(HikeFlags.KiteCarried), p.Has(HikeFlags.KiteDelivered)),
                Step = p => p.Has(HikeFlags.KiteDelivered) ? "Pebble has the kite back."
                    : p.Has(HikeFlags.KiteCarried) ? "Take the kite back to Pebble on the east beach."
                    : "The kite is stuck on a ledge on the summit wall, above the snow col.",
            },
            new HikeQuest
            {
                Id = "bell", Title = "TANSY'S BELL", Giver = 10, Spot = "tansy",
                PinNow = p => p.Has(HikeFlags.BellAsked) && !p.Has(HikeFlags.BellCarried) && !p.Has(HikeFlags.BellDelivered) ? "marker:L" : "tansy",
                State = p => Is(p.Has(HikeFlags.BellAsked) || p.Has(HikeFlags.BellCarried), p.Has(HikeFlags.BellDelivered)),
                Step = p => p.Has(HikeFlags.BellDelivered) ? "The bell is back on its post."
                    : p.Has(HikeFlags.BellCarried) ? "Bring the bell back to Tansy at the old watch."
                    : "The storm dropped Tansy's bell on the snow col, east of the summit.",
            },
            new HikeQuest
            {
                Id = "bees", Title = "HOLLIS'S BEES", Giver = 11, Spot = "hollis",
                State = p => Is(Met(p, 11) || HikeContent.BeesFound(p) > 0, p.Has(HikeFlags.BeesDelivered)),
                Step = p =>
                {
                    int found = HikeContent.BeesFound(p);
                    if (p.Has(HikeFlags.BeesDelivered)) return "All three bees are home.";
                    return found >= HikeContent.BeesNeeded ? "All three bees follow you. Take them to Hollis."
                        : $"Lost bees: {found} of {HikeContent.BeesNeeded}. One went to the meadow, one to the cliffs, one into the hollow.";
                },
            },
            new HikeQuest
            {
                Id = "race", Title = "KIP'S RACE", Giver = 7, Spot = "kip",
                State = p => Is(Met(p, 7), p.Has(HikeFlags.RaceWon)),
                Step = p => p.Has(HikeFlags.RaceWon) ? $"You beat Kip. Best time {p.BestRace:0.0} s."
                    : !p.HasGear(HikeGear.Glide) ? "Kip races up the updraft. You'll need a cape to keep up."
                    : $"Beat Kip to the flag on the high terrace in {HikeTuning.RaceLimit:0} seconds.",
            },
            Count("cairns", "SORREL'S CAIRNS", 12, "cairn-root-crawl", 'j', HikeContent.CairnsNeeded, HikeFlags.CairnsDone, "cairns", "Cairns stand at the ends of the hardest routes."),
            Count("lookouts", "ASTER'S LOOKOUTS", 13, "look-cove", 'w', HikeContent.LookoutsNeeded, HikeFlags.LookoutsDone, "lookouts", "Sit at a bench with a view."),
            Count("lenses", "LUMEN'S LENSES", 14, "lumen", 'p', HikeContent.LensesNeeded, HikeFlags.LensesDone, "lenses", "The wreck, a gull nest, the tide caves."),
            Count("fossils", "ROOK'S FOSSILS", 15, "rook", 'f', HikeContent.FossilsNeeded, HikeFlags.FossilsDone, "pieces", "The fossil hall, the still water, the sea cave."),
            Count("lanterns", "GLIM'S LANTERNS", 16, "glim", 'l', HikeContent.LanternsNeeded, HikeFlags.LanternsDone, "lanterns", "Two in the root cathedral, one in the grotto, one by the still water."),
        };

        public static HikeQuest Of(string id) => All.Find(q => q.Id == id);
    }

    /// <summary>A key item: shown on the KEY ITEMS tab while <see cref="Have"/> is true.</summary>
    public sealed class HikeKeyItem
    {
        public string Name, Text;
        public Func<HikeProgress, bool> Have;
        public HikeKeyItem(string name, string text, Func<HikeProgress, bool> have) { Name = name; Text = text; Have = have; }
    }

    /// <summary>Key items as data (carried errand items, tools). The lead appends new ones.</summary>
    public static class HikeKeyItems
    {
        public static readonly List<HikeKeyItem> All = new List<HikeKeyItem>
        {
            new HikeKeyItem("TRAIL MAP", "Odo's old map. It fills in as you explore. Press {Map} to open it.", p => p.Has(HikeFlags.Met(1))),
            new HikeKeyItem("FISHING ROD", "Ferris's spare rod. Use it at any fishing spot.", p => p.Has(HikeFlags.Met(4))),
            new HikeKeyItem("SEED COMPASS", "Marks every sunseed on your map.", p => p.Has(HikeFlags.CompassBought)),
            new HikeKeyItem("BRAM'S LUNCH", "Still warm. Bram is down the mine.", p => p.Has(HikeFlags.LunchCarried) && !p.Has(HikeFlags.LunchDelivered)),
            new HikeKeyItem("WREN'S LETTER", "For Tansy at the old watch.", p => p.Has(HikeFlags.LetterCarried) && !p.Has(HikeFlags.LetterDelivered)),
            new HikeKeyItem("JUNIPER'S SPOOL", "Good thread. Juniper wants it back.", p => p.Has(HikeFlags.SpoolCarried) && !p.Has(HikeFlags.SpoolDelivered)),
            new HikeKeyItem("PEBBLE'S KITE", "A little torn, but it still flies.", p => p.Has(HikeFlags.KiteCarried) && !p.Has(HikeFlags.KiteDelivered)),
            new HikeKeyItem("TANSY'S BELL", "Heavy and very loud.", p => p.Has(HikeFlags.BellCarried) && !p.Has(HikeFlags.BellDelivered)),
            new HikeKeyItem("STRONG LINE", "Fishing line that takes more pull before it snaps.", p => p.Has(HikeFishGear.Line)),
            new HikeKeyItem("NIGHT LURE", "Night fish bite it more often.", p => p.Has(HikeFishGear.Lure)),
            new HikeKeyItem("QUICK REEL", "Reels fish in faster.", p => p.Has(HikeFishGear.Reel)),
        };
    }
}
