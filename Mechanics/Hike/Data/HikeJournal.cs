using System;
using System.Collections.Generic;
using ECS_Base.Mechanics.Hike.Components;

namespace ECS_Base.Mechanics.Hike.Data
{
    public enum HikeJournalTab : byte { Quests, Gear, Collections, KeyItems, Creatures }

    /// <summary>Where the journal screen is: the tab and the selected row on each tab (kept while it is closed).</summary>
    public sealed class HikeJournalState
    {
        public HikeJournalTab Tab;
        public readonly int[] Row = new int[HikeJournal.Tabs.Length];
        public int Selected => Row[(int)Tab];
    }

    /// <summary>One row of a journal list: a title, a short right-side note, and whether it reads as found/done.</summary>
    public readonly struct HikeJournalRow
    {
        public readonly string Title, Note;
        public readonly bool Known, Done;
        /// <summary>Index into the tab's own table (quest, gear, collection, key item, creature or fish).</summary>
        public readonly int Index;
        /// <summary>A section header ("ACTIVE", "DONE", "CREATURES", "FISH"): not selectable.</summary>
        public readonly bool Header;
        public HikeJournalRow(string title, string note, bool known, bool done, int index, bool header = false)
        { Title = title; Note = note; Known = known; Done = done; Index = index; Header = header; }
    }

    /// <summary>A collection on the COLLECTIONS tab: found of total.</summary>
    public readonly struct HikeCollection
    {
        public readonly string Name, Text;
        public readonly int Found, Total;
        public HikeCollection(string name, string text, int found, int total) { Name = name; Text = text; Found = found; Total = total; }
    }

    /// <summary>
    /// The journal (round 4, pause > JOURNAL or the JOURNAL key): tabs QUESTS / GEAR / COLLECTIONS / KEY ITEMS /
    /// JOURNAL (creatures and fish). Structure after tabbed inventory screens: tabs on top switched with shoulder keys,
    /// a list on the left, a detail pane with a big icon and plain text on the right, counts as pips. This class
    /// builds the rows (pure data, no drawing) and moves the selection.
    /// </summary>
    public static class HikeJournal
    {
        public static readonly string[] Tabs = { "QUESTS", "GEAR", "COLLECTIONS", "KEY ITEMS", "JOURNAL" };

        /// <summary>Moves between tabs (wraps) and rows (skips headers, clamps).</summary>
        public static void Navigate(HikeJournalState s, int tabDelta, int rowDelta, IReadOnlyList<HikeJournalRow> rows)
        {
            if (tabDelta != 0)
            {
                int n = Tabs.Length;
                s.Tab = (HikeJournalTab)(((int)s.Tab + tabDelta % n + n) % n);
                return;
            }
            int t = (int)s.Tab;
            if (rows == null || rows.Count == 0) { s.Row[t] = 0; return; }
            int row = Math.Clamp(s.Row[t], 0, rows.Count - 1);
            if (rowDelta != 0)
            {
                int dir = Math.Sign(rowDelta);
                int at = row;
                for (int i = 0; i < rows.Count; i++)
                {
                    int next = at + dir;
                    if (next < 0 || next >= rows.Count) break;
                    at = next;
                    if (!rows[at].Header) { row = at; break; }
                }
            }
            if (rows[row].Header) row = FirstSelectable(rows, row);
            s.Row[t] = row;
        }

        private static int FirstSelectable(IReadOnlyList<HikeJournalRow> rows, int from)
        {
            for (int i = from; i < rows.Count; i++) if (!rows[i].Header) return i;
            for (int i = from; i >= 0; i--) if (!rows[i].Header) return i;
            return 0;
        }

        // ------------------------------------------------------------------ rows per tab

        public static List<HikeJournalRow> Rows(HikeJournalTab tab, HikeProgress p, HikeTerrain t) => tab switch
        {
            HikeJournalTab.Quests => QuestRows(p),
            HikeJournalTab.Gear => GearRows(p),
            HikeJournalTab.Collections => CollectionRows(p, t),
            HikeJournalTab.KeyItems => KeyItemRows(p),
            _ => CreatureRows(p),
        };

        /// <summary>Active quests first, then done ones (hidden quests are left out).</summary>
        public static List<HikeJournalRow> QuestRows(HikeProgress p)
        {
            var active = new List<HikeJournalRow>();
            var done = new List<HikeJournalRow>();
            for (int i = 0; i < HikeQuests.All.Count; i++)
            {
                var q = HikeQuests.All[i];
                var state = q.State(p);
                if (state == HikeQuestState.Active) active.Add(new HikeJournalRow(q.Title, "", true, false, i));
                else if (state == HikeQuestState.Done) done.Add(new HikeJournalRow(q.Title, "DONE", true, true, i));
            }
            var rows = new List<HikeJournalRow>();
            if (active.Count > 0) { rows.Add(new HikeJournalRow("ACTIVE", "", true, false, -1, true)); rows.AddRange(active); }
            if (done.Count > 0) { rows.Add(new HikeJournalRow("DONE", "", true, true, -1, true)); rows.AddRange(done); }
            return rows;
        }

        public static List<HikeJournalRow> GearRows(HikeProgress p)
        {
            var rows = new List<HikeJournalRow>();
            for (int i = 0; i < HikeContent.GearOrder.Length; i++)
            {
                var gear = HikeContent.GearOrder[i];
                bool owned = p.HasGear(HikeContent.AbilityOf(gear));
                rows.Add(new HikeJournalRow(owned ? HikeContent.GearName(gear) : "?", "", owned, owned, i));
            }
            rows.Add(new HikeJournalRow("STAMINA", $"{p.Segments}", true, true, rows.Count));
            return rows;
        }

        /// <summary>Found-of-total for each collection on the island.</summary>
        public static List<HikeCollection> Collections(HikeProgress p, HikeTerrain t)
        {
            int Found(char c) => HikeContent.Found(p, c);
            int Count(HikeMarker m) => t == null ? 0 : HikeContent.CountOnMap(t, m);
            int seedsOnMap = 0, seedsFound = 0;
            if (t != null)
                foreach (var m in t.Markers)
                    if (m.Kind == HikeMarker.Seed) { seedsOnMap++; if (p.Collected.Contains(m.Id)) seedsFound++; }
            return new List<HikeCollection>
            {
                new HikeCollection("SUNSEEDS", "Each one adds a stamina segment. Some are hidden, some are rewards.", p.Seeds, t == null ? p.Seeds : HikeContent.SeedTotal(t)),
                new HikeCollection("CAIRNS", "Top stones at the ends of the hard routes. Sorrel counts them.", Found('j'), Count(HikeMarker.Cairn)),
                new HikeCollection("LOOKOUTS", "Benches with a view. Sit at one for Aster.", Found('w'), Count(HikeMarker.Lookout)),
                new HikeCollection("FOSSILS", "Old bones in the deep. Rook wants them.", Found('f'), Count(HikeMarker.Fossil)),
                new HikeCollection("LENSES", "Pieces of the lighthouse lamp. Lumen lost them in the storm.", Found('p'), Count(HikeMarker.Lens)),
                new HikeCollection("LANTERNS", "Deep lanterns, put out by the damp. Walk up to one to light it.", Found('l'), Count(HikeMarker.Lantern)),
                new HikeCollection("LOST BEES", "Hollis's bees. Walk up to one and it follows you home.", HikeContent.BeesFound(p), Count(HikeMarker.Bee)),
                new HikeCollection("COIN CACHES", "Little hidden stashes of coins.", Found('n'), Count(HikeMarker.Cache)),
                new HikeCollection("CAMPFIRES", "Rest at one to save. Lit campfires are travel spots on the map.", p.Campfires.Count, Count(HikeMarker.Bench)),
            };
        }

        public static List<HikeJournalRow> CollectionRows(HikeProgress p, HikeTerrain t)
        {
            var rows = new List<HikeJournalRow>();
            var list = Collections(p, t);
            for (int i = 0; i < list.Count; i++)
                rows.Add(new HikeJournalRow(list[i].Name, $"{list[i].Found} / {list[i].Total}", true, list[i].Total > 0 && list[i].Found >= list[i].Total, i));
            return rows;
        }

        public static List<HikeJournalRow> KeyItemRows(HikeProgress p)
        {
            var rows = new List<HikeJournalRow>();
            for (int i = 0; i < HikeKeyItems.All.Count; i++)
                if (HikeKeyItems.All[i].Have(p)) rows.Add(new HikeJournalRow(HikeKeyItems.All[i].Name, "", true, false, i));
            return rows;
        }

        /// <summary>The creature book then the fish (unseen ones are "???").</summary>
        public static List<HikeJournalRow> CreatureRows(HikeProgress p)
        {
            var rows = new List<HikeJournalRow> { new HikeJournalRow("CREATURES", "", true, false, -1, true) };
            int i = 0;
            foreach (HikeCritterKind kind in Enum.GetValues(typeof(HikeCritterKind)))
            {
                var entry = HikeCritterBook.Of(kind);
                int n = CritterCount(p, kind);
                rows.Add(new HikeJournalRow(n > 0 ? entry.Name : "???", n > 0 ? n.ToString() : "", n > 0, false, i++));
            }
            rows.Add(new HikeJournalRow("FISH", "", true, false, -1, true));
            for (int f = 0; f < HikeFish.All.Length; f++)
            {
                int n = FishCount(p, HikeFish.All[f].Id);
                rows.Add(new HikeJournalRow(n > 0 ? HikeFish.All[f].Name : "???", n > 0 ? n.ToString() : "", n > 0, false, 1000 + f));
            }
            return rows;
        }

        public static int CritterCount(HikeProgress p, HikeCritterKind kind) =>
            p.CritterLog != null && p.CritterLog.TryGetValue(HikeCritterBook.LogKey(kind), out int n) ? n : 0;

        public static int FishCount(HikeProgress p, string id) =>
            p.FishLog != null && p.FishLog.TryGetValue(id, out int n) ? n : 0;

        /// <summary>Creature kinds in journal order (row index -> kind).</summary>
        public static HikeCritterKind CritterAt(int index) => (HikeCritterKind)Enum.GetValues(typeof(HikeCritterKind)).GetValue(index);
    }
}
