using ECS_Base.Mechanics.Campaign.Data;

namespace ECS_Base.Mechanics.VectorArena.Data
{
    /// <summary>
    /// VECTOR's route map (round 2, Star Fox style): which mission follows which, the secret paths and where every node
    /// sits on the map (column left to right, row 0 = main line, row 1 = secret line). Keys are secret trigger ids
    /// (StoryMission.Secret.Id, saved in vector_story.json); <see cref="TrueRoute"/> is earned by clearing THE CHORUS
    /// after both Act III secret missions. Mission ids are save keys: never rename.
    /// </summary>
    public static class StoryRouteMap
    {
        public const string DebrisCores = "debris-cores", DarkNoLoss = "dark-no-loss", EchoClean = "echo-clean",
            HiveFive = "hive-five", RelayGhost = "relay-ghost", TrueRoute = "true-route";

        public const string TrueEnding = "the-key";

        private static RouteNode N(string id, int act, int column, int row = 0, bool secret = false) =>
            new RouteNode { Id = id, Group = act, Column = column, Row = row, Secret = secret };

        private static RouteEdge E(string from, string to, string key = null, string replaces = null) =>
            new RouteEdge { From = from, To = to, Key = key, Replaces = replaces };

        public static readonly RouteGraph Graph = new RouteGraph(
            new[]
            {
                N("signal-wake", 1, 0), N("debris-run", 1, 1), N("relay-siege", 1, 2), N("scrap-field", 1, 2, 1, true), N("the-fork", 1, 3), N("the-watcher", 1, 4),
                N("dark-sector", 2, 0), N("courier", 2, 1), N("lantern-line", 2, 1, 1, true), N("echo", 2, 2), N("collapse", 2, 3), N("split-signal", 2, 3, 1, true), N("the-divider", 2, 4),
                N("false-signal", 3, 0), N("hive", 3, 1), N("last-relay", 3, 2), N("ghost-relay", 3, 3, 1, true), N("the-throne", 3, 4), N("the-quiet", 3, 4, 1, true), N("the-chorus", 3, 5), N(TrueEnding, 3, 6, 1, true),
            },
            new[]
            {
                E("signal-wake", "debris-run"),
                E("debris-run", "relay-siege"), E("debris-run", "scrap-field", DebrisCores, "relay-siege"),
                E("relay-siege", "the-fork"), E("scrap-field", "the-fork"),
                E("the-fork", "the-watcher"),
                E("the-watcher", "dark-sector"),
                E("dark-sector", "courier"), E("dark-sector", "lantern-line", DarkNoLoss, "courier"),
                E("courier", "echo"), E("lantern-line", "echo"),
                E("echo", "collapse"), E("echo", "split-signal", EchoClean, "collapse"),
                E("collapse", "the-divider"), E("split-signal", "the-divider"),
                E("the-divider", "false-signal"),
                E("false-signal", "hive"), E("hive", "last-relay"),
                // Order matters for Next(): the first open secret edge wins (GHOST RELAY comes before THE QUIET).
                E("last-relay", "ghost-relay", RelayGhost), E("last-relay", "the-throne"), E("last-relay", "the-quiet", HiveFive, "the-throne"),
                E("ghost-relay", "the-throne"), E("ghost-relay", "the-quiet", HiveFive, "the-throne"),
                E("the-throne", "the-chorus"), E("the-quiet", "the-chorus"),
                E("the-chorus", TrueEnding, TrueRoute),
            });
    }
}
