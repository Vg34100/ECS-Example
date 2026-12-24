using System.Collections.Generic;
using ECS_Base.Mechanics.Hike.Components;

namespace ECS_Base.Mechanics.Hike.Data
{
    /// <summary>One creature journal entry: name, a plain line about it, where it lives, night only.</summary>
    public readonly struct HikeCritterEntry
    {
        public readonly string Name, Text, Where;
        public readonly bool NightOnly;
        public HikeCritterEntry(string name, string text, string where, bool nightOnly = false) { Name = name; Text = text; Where = where; NightOnly = nightOnly; }
    }

    /// <summary>
    /// The creature journal (round 4): one entry per <see cref="HikeCritterKind"/>. Knock-outs are counted in
    /// <see cref="HikeProgress.CritterLog"/> under the kind's enum name. New kinds add a line here.
    /// </summary>
    public static class HikeCritterBook
    {
        public static readonly Dictionary<HikeCritterKind, HikeCritterEntry> Entries = new Dictionary<HikeCritterKind, HikeCritterEntry>
        {
            [HikeCritterKind.Beetle] = new HikeCritterEntry("BEETLE", "Walks back and forth. One bonk sends it off.", "Caves and the shore"),
            [HikeCritterKind.Hopper] = new HikeCritterEntry("FROG", "Hops toward you when you get close.", "Forest, meadow, caves"),
            [HikeCritterKind.Moth] = new HikeCritterEntry("MOTH", "Flutters in loops. Bonk it in the air.", "Everywhere"),
            [HikeCritterKind.Crab] = new HikeCritterEntry("SHELL CRAB", "Its shell is too hard to bonk. Jump on it.", "Beaches and tide caves"),
            // Round 4 (creatures helper).
            [HikeCritterKind.Swift] = new HikeCritterEntry("DIVING SWIFT", "Perches up high and dives at you. Bonk it while it rests on the ground.", "Gull cliffs, the old watch"),
            [HikeCritterKind.PillBug] = new HikeCritterEntry("PILL BUG", "Curls into a ball and rolls when startled. Jump over the ball.", "Meadow and orchard slopes"),
            [HikeCritterKind.WallSnail] = new HikeCritterEntry("WALL SNAIL", "Crawls slowly over walls and ceilings around its rock.", "Lower caves, root cathedral"),
            [HikeCritterKind.Bat] = new HikeCritterEntry("CAVE BAT", "Hangs from the ceiling and swoops when you pass below.", "Caves"),
            [HikeCritterKind.Jelly] = new HikeCritterEntry("JELLY", "Drifts in deep water and pushes swimmers away. Harmless on land.", "Tide caves, sea cave, still water"),
            [HikeCritterKind.Wisp] = new HikeCritterEntry("WISP", "A soft light that drifts about. Only out at night.", "Forest and meadow", nightOnly: true),
        };

        public static HikeCritterEntry Of(HikeCritterKind kind) =>
            Entries.TryGetValue(kind, out var e) ? e : new HikeCritterEntry(kind.ToString().ToUpperInvariant(), "", "");

        public static string LogKey(HikeCritterKind kind) => kind.ToString();
    }
}
